using System.Text;
using EasyTrade.BrokerService.Entities.FeatureFlags;
using EasyTrade.BrokerService.Entities.FeatureFlags.Controllers;
using EasyTrade.BrokerService.Helpers;
using EasyTrade.BrokerService.Middleware.CreditCardValidation;
using EasyTrade.BrokerService.ProblemPatterns.HighCpuUsage;
using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;
using EasyTrade.BrokerService.Test.Fakes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace EasyTrade.BrokerService.Test.UnitTests;

public class FeatureFlagEventsTests
{
    private static readonly TimeSpan Long = TimeSpan.FromMinutes(5);

    // Upper bound for waits on the stream, so a broken stream fails the test instead of hanging.
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task WriteAsync_NoLiveUpdates_SendsUnsupportedEventAndEnds()
    {
        var (context, body) = ContextWithBody();

        await FlagChangeStream
            .WriteAsync(
                context.Response,
                new FakePluginManager { SupportsLiveUpdates = false },
                Long,
                Long,
                CancellationToken.None
            )
            .WaitAsync(TestTimeout);

        Assert.Equal("event: flags-unsupported\ndata: {}\n\n", body.Text);
    }

    [Fact]
    public async Task WriteAsync_Connected_SendsConnectedEventWithCurrentVersion()
    {
        var plugins = new FakePluginManager
        {
            SupportsLiveUpdates = true,
            ConfigurationVersion = 3,
        };
        var (context, body) = ContextWithBody();

        var text = await ConnectAndReadOpening(plugins, context, body);

        Assert.Contains(
            $"id: {FlagChangeStream.EventId(3)}\nevent: flags-connected\ndata: {{}}\n\n",
            text
        );
    }

    [Fact]
    public async Task WriteAsync_ReconnectAfterChange_StartsWithChangeOfUnknownFlags()
    {
        var plugins = new FakePluginManager
        {
            SupportsLiveUpdates = true,
            ConfigurationVersion = 3,
        };
        var (context, body) = ContextWithBody(lastEventId: FlagChangeStream.EventId(2));

        var text = await ConnectAndReadOpening(plugins, context, body);

        Assert.Contains(
            $"id: {FlagChangeStream.EventId(3)}\nevent: flags-changed\ndata: {{\"flags\":[]}}\n\n",
            text
        );
    }

    [Fact]
    public async Task WriteAsync_ReconnectFromAnotherProcess_StartsWithChangeOfUnknownFlags()
    {
        // Same version, but counted by a broker that has restarted since (or another replica).
        var plugins = new FakePluginManager
        {
            SupportsLiveUpdates = true,
            ConfigurationVersion = 3,
        };
        var (context, body) = ContextWithBody(lastEventId: "0123abcd.3");

        var text = await ConnectAndReadOpening(plugins, context, body);

        Assert.Contains("event: flags-changed\ndata: {\"flags\":[]}\n\n", text);
    }

    [Fact]
    public async Task WriteAsync_ReconnectWithoutChange_StartsWithoutChange()
    {
        var plugins = new FakePluginManager
        {
            SupportsLiveUpdates = true,
            ConfigurationVersion = 3,
        };
        var (context, body) = ContextWithBody(lastEventId: FlagChangeStream.EventId(3));

        var text = await ConnectAndReadOpening(plugins, context, body);

        Assert.DoesNotContain("event: flags-changed", text);
    }

    [Fact]
    public async Task WriteAsync_LiveUpdates_SendsEventStreamUnbuffered()
    {
        var plugins = new FakePluginManager { SupportsLiveUpdates = true };
        var context = new DefaultHttpContext();
        using var client = new CancellationTokenSource();

        var stream = FlagChangeStream.WriteAsync(
            context.Response,
            plugins,
            Long,
            Long,
            client.Token
        );
        await plugins.Subscribed.WaitAsync(TestTimeout);
        await client.CancelAsync();
        await stream.WaitAsync(TestTimeout);

        Assert.Equal(
            ("text/event-stream", "no"),
            (context.Response.ContentType, context.Response.Headers["X-Accel-Buffering"].ToString())
        );
    }

    [Fact]
    public async Task WriteAsync_FlagChanged_WritesFlagsChangedEvent()
    {
        var plugins = new FakePluginManager { SupportsLiveUpdates = true };
        var (context, body) = ContextWithBody();
        using var client = new CancellationTokenSource();

        var stream = FlagChangeStream.WriteAsync(
            context.Response,
            plugins,
            Long,
            Long,
            client.Token
        );
        await plugins.Subscribed.WaitAsync(TestTimeout);
        plugins.RaiseFlagsChanged(Constants.TradingSignals);
        await body.WaitForAsync("\n\n", after: "event: flags-changed").WaitAsync(TestTimeout);
        await client.CancelAsync();
        await stream.WaitAsync(TestTimeout);

        Assert.Contains(
            $"id: {FlagChangeStream.EventId(1)}\nevent: flags-changed\ndata: {{\"flags\":[\"trading_signals\"]}}\n\n",
            body.Text
        );
    }

    [Fact]
    public async Task WriteAsync_NoChangeWithinInterval_WritesHeartbeat()
    {
        var plugins = new FakePluginManager { SupportsLiveUpdates = true };
        var (context, body) = ContextWithBody();
        using var client = new CancellationTokenSource();

        var stream = FlagChangeStream.WriteAsync(
            context.Response,
            plugins,
            TimeSpan.FromMilliseconds(10),
            Long,
            client.Token
        );
        await body.WaitForAsync(": heartbeat\n\n").WaitAsync(TestTimeout);
        await client.CancelAsync();
        await stream.WaitAsync(TestTimeout);

        Assert.DoesNotContain("event: flags-changed", body.Text);
    }

    [Fact]
    public async Task WriteAsync_MaxLifetimeReached_EndsAndUnsubscribes()
    {
        var plugins = new FakePluginManager { SupportsLiveUpdates = true };
        var context = new DefaultHttpContext();

        await FlagChangeStream
            .WriteAsync(
                context.Response,
                plugins,
                Long,
                TimeSpan.FromMilliseconds(50),
                CancellationToken.None
            )
            .WaitAsync(TestTimeout);

        Assert.False(plugins.HasSubscribers);
    }

    [Fact]
    public async Task WriteAsync_ClientDisconnects_Unsubscribes()
    {
        var plugins = new FakePluginManager { SupportsLiveUpdates = true };
        var context = new DefaultHttpContext();
        using var client = new CancellationTokenSource();

        var stream = FlagChangeStream.WriteAsync(
            context.Response,
            plugins,
            Long,
            Long,
            client.Token
        );
        await plugins.Subscribed.WaitAsync(TestTimeout);
        await client.CancelAsync();
        await stream.WaitAsync(TestTimeout);

        Assert.False(plugins.HasSubscribers);
    }

    [Fact]
    public async Task Get_ServiceStopping_EndsTheStreamAndUnsubscribes()
    {
        var plugins = new FakePluginManager { SupportsLiveUpdates = true };
        using var stopping = new CancellationTokenSource();
        var lifetime = new Mock<IHostApplicationLifetime>();
        lifetime.SetupGet(l => l.ApplicationStopping).Returns(stopping.Token);
        var controller = new FeatureFlagEventsController(plugins)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var stream = controller.Get(lifetime.Object);
        await plugins.Subscribed.WaitAsync(TestTimeout);
        await stopping.CancelAsync();
        await stream.WaitAsync(TestTimeout);

        Assert.False(plugins.HasSubscribers);
    }

    [Theory]
    [InlineData("/v1/feature-flags/events")]
    [InlineData("/v1/feature-flags/events/")]
    [InlineData("/V1/Feature-Flags/Events")]
    public async Task UseProblemPatterns_FlagEventsRequest_SkipsProblemPatterns(string path)
    {
        var plugins = new FakePluginManager();

        await RunPipeline(plugins, path);

        Assert.Empty(plugins.EvaluatedBooleanFlags);
    }

    [Theory]
    [InlineData("/v1/instrument/signals")]
    // Not the stream: no route matches it, so it still runs the problem patterns.
    [InlineData("/v1/feature-flags/events/other")]
    public async Task UseProblemPatterns_OtherRequest_EvaluatesProblemPatternFlags(string path)
    {
        var plugins = new FakePluginManager();

        await RunPipeline(plugins, path);

        Assert.Equal(
            [Constants.HighCpuUsage, Constants.CreditCardValidation],
            plugins.EvaluatedBooleanFlags
        );
    }

    // Runs one request through the problem-pattern middleware, ending in an empty endpoint.
    private static async Task RunPipeline(IPluginManager plugins, string path)
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddSingleton(plugins)
            .AddSingleton(Mock.Of<IMainframeServiceConnector>())
            .AddSingleton<IMiddlewareFactory, MiddlewareFactory>()
            .AddTransient<HighCpuUsageMiddleware>()
            .AddSingleton<CreditCardValidationMiddleware>()
            .BuildServiceProvider();
        var app = new ApplicationBuilder(services);
        app.UseProblemPatterns();
        app.Run(_ => Task.CompletedTask);

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = path;
        await app.Build()(context);
    }

    private static (DefaultHttpContext, ObservableStream) ContextWithBody(
        string? lastEventId = null
    )
    {
        var body = new ObservableStream();
        var context = new DefaultHttpContext();
        context.Response.Body = body;
        if (lastEventId is not null)
        {
            context.Request.Headers["Last-Event-ID"] = lastEventId;
        }
        return (context, body);
    }

    /// <summary>
    /// Opens a stream, waits for its connected event (written together with anything else
    /// the connection starts with), then disconnects and returns what was written.
    /// </summary>
    private static async Task<string> ConnectAndReadOpening(
        FakePluginManager plugins,
        DefaultHttpContext context,
        ObservableStream body
    )
    {
        using var client = new CancellationTokenSource();
        var stream = FlagChangeStream.WriteAsync(
            context.Response,
            plugins,
            Long,
            Long,
            client.Token
        );
        await body.WaitForAsync("\n\n", after: "event: flags-connected").WaitAsync(TestTimeout);
        await client.CancelAsync();
        await stream.WaitAsync(TestTimeout);
        return body.Text;
    }

    /// <summary>A response body that lets a test wait until some text has been written.</summary>
    private sealed class ObservableStream : MemoryStream
    {
        private readonly List<(Func<string, bool> Done, TaskCompletionSource Signal)> _waiters = [];

        public string Text
        {
            get
            {
                lock (_waiters)
                {
                    return Encoding.UTF8.GetString(ToArray());
                }
            }
        }

        /// <summary>
        /// Completes once the body contains <paramref name="text"/>, after
        /// <paramref name="after"/> when given.
        /// </summary>
        public Task WaitForAsync(string text, string? after = null)
        {
            bool Done(string written)
            {
                var start = after is null ? 0 : written.IndexOf(after, StringComparison.Ordinal);
                return start >= 0 && written.IndexOf(text, start, StringComparison.Ordinal) >= 0;
            }

            var signal = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            lock (_waiters)
            {
                if (Done(Encoding.UTF8.GetString(ToArray())))
                    return Task.CompletedTask;
                _waiters.Add((Done, signal));
            }
            return signal.Task;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            lock (_waiters)
            {
                base.Write(buffer, offset, count);
                var written = Encoding.UTF8.GetString(ToArray());
                foreach (var waiter in _waiters.Where(w => w.Done(written)).ToList())
                {
                    waiter.Signal.TrySetResult();
                    _waiters.Remove(waiter);
                }
            }
        }

        public override Task WriteAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken
        )
        {
            Write(buffer, offset, count);
            return Task.CompletedTask;
        }

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            Write(buffer.ToArray(), 0, buffer.Length);
            return ValueTask.CompletedTask;
        }
    }
}
