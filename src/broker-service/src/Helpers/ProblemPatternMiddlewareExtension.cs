using EasyTrade.BrokerService.Entities.FeatureFlags.Controllers;
using EasyTrade.BrokerService.Middleware.CreditCardValidation;
using EasyTrade.BrokerService.ProblemPatterns.HighCpuUsage;

namespace EasyTrade.BrokerService.Helpers;

public static class ProblemPatternMiddlewareExtension
{
    private static readonly PathString FlagEventsPath = "/" + FeatureFlagEventsController.Path;

    /// <summary>
    /// Adds the per-request problem-pattern middleware (HighCpuUsage, CreditCardValidation)
    /// for every request except the flag-change event stream. That stream stays open for
    /// minutes and is opened on every visit to the Instruments page, so HighCpuUsage would
    /// otherwise burn extra CPU on each connection.
    /// </summary>
    public static IApplicationBuilder UseProblemPatterns(this IApplicationBuilder app) =>
        app.UseWhen(
            context => !IsFlagEventsRequest(context.Request),
            branch =>
            {
                branch.UseMiddleware<HighCpuUsageMiddleware>();
                branch.UseMiddleware<CreditCardValidationMiddleware>();
            }
        );

    // Routing also matches the path with a trailing slash. Not StartsWithSegments: that
    // would also exempt paths below the stream, which no route serves.
    public static bool IsFlagEventsRequest(HttpRequest request) =>
        string.Equals(
            request.Path.Value?.TrimEnd('/'),
            FlagEventsPath.Value,
            StringComparison.OrdinalIgnoreCase
        );
}
