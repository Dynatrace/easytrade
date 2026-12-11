using System.Text.Json;
using System.Threading.Channels;
using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

namespace EasyTrade.BrokerService.Entities.FeatureFlags;

/// <summary>
/// Server-sent events that tell the frontend when a Feature Management flag changed, so a
/// page can reload its data without the user refreshing. Each change is one
/// <c>flags-changed</c> event with the changed flag keys: <c>{"flags":["trading_signals"]}</c>
/// (an empty list when the provider doesn't say which flags changed).
/// <para>
/// Every event carries the configuration version as its ID, which the browser sends back
/// as <c>Last-Event-ID</c> when it reconnects. If the configuration changed while it was
/// away, the new connection starts with a <c>flags-changed</c> event with an empty list,
/// so a change between two connections isn't lost.
/// </para>
/// </summary>
public static class FlagChangeStream
{
    public const string EventName = "flags-changed";

    /// <summary>First event of every connection; carries the current version as its ID.</summary>
    public const string ConnectedEventName = "flags-connected";

    /// <summary>
    /// The only event without Feature Management: flags can't change at runtime, so the
    /// page should stop listening. A 200 with this event rather than a 204, because the
    /// browser treats every non-200 answer alike (a 502 while the broker restarts too) and
    /// the page needs to tell them apart.
    /// </summary>
    public const string UnsupportedEventName = "flags-unsupported";

    // Identifies this process in event IDs: after a restart (or on another replica) the
    // version count starts over, so a version alone could match by accident.
    private static readonly string InstanceId = Guid.NewGuid().ToString("N")[..8];

    // A comment line keeps idle proxies and load balancers from closing the connection
    // (nginx's default read timeout is 60 seconds).
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(15);

    // Each connection ends after a few minutes and the browser reconnects, so a single
    // request never stays open for long.
    public static readonly TimeSpan MaxLifetime = TimeSpan.FromMinutes(5);

    // How long the browser waits before reconnecting.
    private const int RetryMs = 1000;

    /// <summary>The event ID for a configuration version of this process.</summary>
    public static string EventId(long configurationVersion) =>
        $"{InstanceId}.{configurationVersion}";

    /// <summary>
    /// Streams flag changes until the client disconnects or <paramref name="maxLifetime"/>
    /// passes. Without live updates (ENABLE_* values or no provider) it sends a single
    /// <see cref="UnsupportedEventName"/> event and ends.
    /// </summary>
    public static async Task WriteAsync(
        HttpResponse response,
        IPluginManager pluginManager,
        TimeSpan heartbeatInterval,
        TimeSpan maxLifetime,
        CancellationToken cancellationToken
    )
    {
        response.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache";
        // Tells nginx (the reverse proxy) to pass events through instead of buffering them.
        response.Headers["X-Accel-Buffering"] = "no";

        if (!pluginManager.SupportsLiveUpdates)
        {
            await WriteAndFlushAsync(
                response,
                $"event: {UnsupportedEventName}\ndata: {{}}\n\n",
                cancellationToken
            );
            return;
        }

        var changes = Channel.CreateUnbounded<IReadOnlyList<string>>();
        void OnFlagsChanged(IReadOnlyList<string> flags) => changes.Writer.TryWrite(flags);
        // Subscribe before reading the version: a change in between then shows up both in
        // the version and as an event, rather than in neither.
        pluginManager.FlagsChanged += OnFlagsChanged;

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lifetime.CancelAfter(maxLifetime);
        try
        {
            // Sends the headers right away, so the browser knows the stream is open.
            await WriteAndFlushAsync(
                response,
                Opening(pluginManager, LastEventId(response)),
                lifetime.Token
            );
            while (true)
            {
                var flags = await NextChangeOrHeartbeatAsync(
                    changes.Reader,
                    heartbeatInterval,
                    lifetime.Token
                );
                var message = flags is null
                    ? ": heartbeat\n\n"
                    : FlagsChanged(pluginManager.ConfigurationVersion, flags);
                await WriteAndFlushAsync(response, message, lifetime.Token);
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            // The client left or the connection reached its maximum lifetime.
        }
        finally
        {
            pluginManager.FlagsChanged -= OnFlagsChanged;
        }
    }

    /// <summary>
    /// The start of a connection: the reconnect delay, the connected event with the current
    /// version, and a change with unknown flags if the version moved on since
    /// <paramref name="lastEventId"/>. One write, so a client that saw the connected event
    /// has seen that change too.
    /// </summary>
    private static string Opening(IPluginManager pluginManager, string? lastEventId)
    {
        var version = pluginManager.ConfigurationVersion;
        var opening =
            $"retry: {RetryMs}\n\nid: {EventId(version)}\nevent: {ConnectedEventName}\ndata: {{}}\n\n";
        var missedChanges = !string.IsNullOrEmpty(lastEventId) && lastEventId != EventId(version);
        return missedChanges ? opening + FlagsChanged(version, []) : opening;
    }

    private static string FlagsChanged(long version, IReadOnlyList<string> flags) =>
        $"id: {EventId(version)}\nevent: {EventName}\ndata: {JsonSerializer.Serialize(new { flags })}\n\n";

    // The browser sends the ID of the last event it saw when it reconnects on its own.
    private static string? LastEventId(HttpResponse response) =>
        response.HttpContext.Request.Headers["Last-Event-ID"].FirstOrDefault();

    /// <summary>The next change, or null when the heartbeat interval passes first.</summary>
    private static async Task<IReadOnlyList<string>?> NextChangeOrHeartbeatAsync(
        ChannelReader<IReadOnlyList<string>> reader,
        TimeSpan heartbeatInterval,
        CancellationToken lifetime
    )
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        wait.CancelAfter(heartbeatInterval);
        try
        {
            return await reader.ReadAsync(wait.Token);
        }
        catch (OperationCanceledException) when (!lifetime.IsCancellationRequested)
        {
            return null;
        }
    }

    private static async Task WriteAndFlushAsync(
        HttpResponse response,
        string text,
        CancellationToken cancellationToken
    )
    {
        await response.WriteAsync(text, cancellationToken);
        await response.Body.FlushAsync(cancellationToken);
    }
}
