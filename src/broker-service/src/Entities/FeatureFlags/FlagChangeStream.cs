using System.Text.Json;
using System.Threading.Channels;
using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

namespace EasyTrade.BrokerService.Entities.FeatureFlags;

/// <summary>
/// Server-sent events that tell the frontend when a Feature Management flag changed, so a
/// page can reload its data without the user refreshing. Each change is one
/// <c>flags-changed</c> event with the changed flag keys: <c>{"flags":["trading_signals"]}</c>
/// (an empty list when the provider doesn't say which flags changed).
/// </summary>
public static class FlagChangeStream
{
    public const string EventName = "flags-changed";

    // A comment line keeps idle proxies and load balancers from closing the connection
    // (nginx's default read timeout is 60 seconds).
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(15);

    // Each connection ends after a few minutes and the browser reconnects, so a single
    // request never stays open for long.
    public static readonly TimeSpan MaxLifetime = TimeSpan.FromMinutes(5);

    // How long the browser waits before reconnecting.
    private const int RetryMs = 1000;

    /// <summary>
    /// Streams flag changes until the client disconnects or <paramref name="maxLifetime"/>
    /// passes. Without live updates (ENABLE_* values or no provider) it answers
    /// 204 No Content, which tells the browser's EventSource not to reconnect.
    /// </summary>
    public static async Task WriteAsync(
        HttpResponse response,
        IPluginManager pluginManager,
        TimeSpan heartbeatInterval,
        TimeSpan maxLifetime,
        CancellationToken cancellationToken
    )
    {
        if (!pluginManager.SupportsLiveUpdates)
        {
            response.StatusCode = StatusCodes.Status204NoContent;
            return;
        }

        response.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache";
        // Tells nginx (the reverse proxy) to pass events through instead of buffering them.
        response.Headers["X-Accel-Buffering"] = "no";

        var changes = Channel.CreateUnbounded<IReadOnlyList<string>>();
        void OnFlagsChanged(IReadOnlyList<string> flags) => changes.Writer.TryWrite(flags);
        pluginManager.FlagsChanged += OnFlagsChanged;

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lifetime.CancelAfter(maxLifetime);
        try
        {
            // Sends the headers right away, so the browser knows the stream is open.
            await WriteAndFlushAsync(response, $"retry: {RetryMs}\n\n", lifetime.Token);
            while (true)
            {
                var flags = await NextChangeOrHeartbeatAsync(
                    changes.Reader,
                    heartbeatInterval,
                    lifetime.Token
                );
                var message = flags is null
                    ? ": heartbeat\n\n"
                    : $"event: {EventName}\ndata: {JsonSerializer.Serialize(new { flags })}\n\n";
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
