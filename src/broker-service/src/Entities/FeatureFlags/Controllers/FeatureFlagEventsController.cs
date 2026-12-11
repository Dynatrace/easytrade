using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;
using Microsoft.AspNetCore.Mvc;

namespace EasyTrade.BrokerService.Entities.FeatureFlags.Controllers;

[ApiController]
[Route(Path)]
public class FeatureFlagEventsController(IPluginManager pluginManager) : ControllerBase
{
    public const string Path = "v1/feature-flags/events";

    /// <summary>
    /// Server-sent events announcing Feature Management flag changes (event
    /// <c>flags-changed</c>, data <c>{"flags":[...]}</c>). Each connection ends after a few
    /// minutes and the browser reconnects. Answers 204 when flags can't change at runtime
    /// (no Feature Management). The stream also ends when the service starts shutting down:
    /// Kestrel waits for open requests, so otherwise a stopping pod would hang around until
    /// the shutdown timeout.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/event-stream")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task Get([FromServices] IHostApplicationLifetime lifetime)
    {
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(
            HttpContext.RequestAborted,
            lifetime.ApplicationStopping
        );
        await FlagChangeStream.WriteAsync(
            Response,
            pluginManager,
            FlagChangeStream.HeartbeatInterval,
            FlagChangeStream.MaxLifetime,
            ended.Token
        );
    }
}
