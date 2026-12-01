using Dynatrace.OpenFeature;
using EasyTrade.BrokerService.Helpers;
using OpenFeature;

namespace EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

public static class FeatureManagementProvider
{
    /// <summary>
    /// Creates the Dynatrace Feature Management provider from configuration, or returns
    /// null when no SDK key is configured or the configuration is invalid (every flag
    /// then keeps its code default).
    /// </summary>
    public static FeatureProvider? FromConfiguration(
        IConfiguration config,
        ILoggerFactory loggerFactory
    )
    {
        var sdkKey = config[Constants.FeatureManagementSdkKey];
        if (string.IsNullOrWhiteSpace(sdkKey))
        {
            loggerFactory
                .CreateLogger(typeof(FeatureManagementProvider))
                .LogInformation(
                    "{SdkKey} not set; feature flags use their code defaults (all problem patterns off)",
                    Constants.FeatureManagementSdkKey
                );
            return null;
        }

        try
        {
            return new DynatraceProvider(
                sdkKey,
                new DynatraceProviderOptions
                {
                    ConfigOrigin = NullIfBlank(config[Constants.FeatureManagementConfigOrigin]),
                    MetricsOrigin = NullIfBlank(config[Constants.FeatureManagementMetricsOrigin]),
                    Logger = loggerFactory.CreateLogger<DynatraceProvider>(),
                }
            );
        }
        catch (Exception e)
        {
            // A malformed key or origin must not stop the service from starting.
            loggerFactory
                .CreateLogger(typeof(FeatureManagementProvider))
                .LogError(
                    e,
                    "Invalid Feature Management configuration ({SdkKey} or origin); feature flags use their code defaults (all problem patterns off)",
                    Constants.FeatureManagementSdkKey
                );
            return null;
        }
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
