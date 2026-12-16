using Dynatrace.OpenFeature;
using EasyTrade.BrokerService.Helpers;
using OpenFeature;

namespace EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

public static class FeatureManagementProvider
{
    /// <summary>
    /// Chooses where flag values come from:
    /// <list type="bullet">
    /// <item>SDK key set: the Dynatrace Feature Management provider (ENABLE_* variables
    /// are ignored), or null when the configuration is invalid (every flag then keeps
    /// its code default).</item>
    /// <item>No SDK key: static values from the ENABLE_* variables, read once at startup.</item>
    /// </list>
    /// </summary>
    public static FeatureProvider? FromConfiguration(
        IConfiguration config,
        ILoggerFactory loggerFactory
    )
    {
        var logger = loggerFactory.CreateLogger(typeof(FeatureManagementProvider));
        var envFlags = EnvironmentFlags.Read(config, logger);
        var enabled = string.Join(", ", EnvironmentFlags.EnabledVariables(envFlags));

        var sdkKey = NullIfBlank(config[Constants.FeatureManagementSdkKey]);
        if (sdkKey is null)
        {
            var enabledOrNone = enabled.Length > 0 ? enabled : "none";
            logger.LogInformation(
                "{SdkKey} not set; feature flags come from ENABLE_* environment variables (enabled: {Enabled})",
                Constants.FeatureManagementSdkKey,
                enabledOrNone
            );
            return EnvironmentFlags.CreateProvider(envFlags);
        }

        if (enabled.Length > 0)
        {
            logger.LogWarning(
                "{SdkKey} is set, so Dynatrace Feature Management controls the flags and {Enabled} is ignored",
                Constants.FeatureManagementSdkKey,
                enabled
            );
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
            logger.LogError(
                e,
                "Invalid Feature Management configuration ({SdkKey} or origin); feature flags use their code defaults (all problem patterns off)",
                Constants.FeatureManagementSdkKey
            );
            return null;
        }
    }

    // Trimmed here rather than relying on the provider to do it: a key pasted into a
    // secret often ends in a newline.
    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
