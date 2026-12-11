using Dynatrace.OpenFeature;
using OpenFeature;
using OpenFeature.Constant;
using OpenFeature.Model;

namespace EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

public class PluginManager(FeatureProvider? provider, ILogger<PluginManager> logger)
    : IPluginManager
{
    // Upper bound on how long startup waits for the first flag configuration.
    // Until the provider is ready, every flag keeps its code default.
    private static readonly TimeSpan InitializationTimeout = TimeSpan.FromSeconds(5);

    private readonly Api _openFeature = Api.Instance;
    private bool _initialized = false;

    // Only Feature Management changes flags at runtime. The in-memory provider could, but
    // it's filled once from ENABLE_* at startup and never updated.
    public bool SupportsLiveUpdates => provider is DynatraceProvider;

    public event Action<IReadOnlyList<string>>? FlagsChanged;

    public Task<bool> GetPluginState(string pluginName, bool defaultValue) =>
        _openFeature.GetClient().GetBooleanValueAsync(pluginName, defaultValue);

    public Task<string> GetStringValue(
        string flagKey,
        string defaultValue,
        string? targetingKey = null
    ) =>
        _openFeature
            .GetClient()
            .GetStringValueAsync(
                flagKey,
                defaultValue,
                targetingKey is null
                    ? null
                    : EvaluationContext.Builder().SetTargetingKey(targetingKey).Build()
            );

    public Task<double> GetNumberValue(
        string flagKey,
        double defaultValue,
        string? targetingKey = null
    ) =>
        _openFeature
            .GetClient()
            .GetDoubleValueAsync(
                flagKey,
                defaultValue,
                targetingKey is null
                    ? null
                    : EvaluationContext.Builder().SetTargetingKey(targetingKey).Build()
            );

    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;

        // No provider (invalid Feature Management configuration, already logged): flags keep their code defaults.
        if (provider is null)
        {
            return;
        }

        _openFeature.AddHandler(
            ProviderEventTypes.ProviderConfigurationChanged,
            OnConfigurationChanged
        );

        var setProvider = _openFeature.SetProviderAsync(provider);
        var finished = await Task.WhenAny(setProvider, Task.Delay(InitializationTimeout));
        if (finished != setProvider)
        {
            logger.LogWarning(
                "Feature flag provider not ready after {Timeout}; flags use their code defaults until it is",
                InitializationTimeout
            );
            return;
        }
        // A failed initialization doesn't fault SetProviderAsync; it leaves the provider in
        // the Error state, so check the status rather than the task.
        if (
            setProvider.IsFaulted
            || _openFeature.GetClient().ProviderStatus == ProviderStatus.Error
        )
        {
            logger.LogWarning(
                setProvider.Exception,
                "Feature flag provider failed to initialize; flags use their code defaults until it recovers"
            );
        }
    }

    private void OnConfigurationChanged(ProviderEventPayload? payload)
    {
        // Empty when the provider doesn't say which flags changed.
        var flags = payload?.FlagsChanged ?? [];
        logger.LogInformation("Feature flag configuration changed (flags: {Flags})", flags);
        try
        {
            FlagsChanged?.Invoke(flags);
        }
        catch (Exception e)
        {
            // A failing listener must not break the provider's event dispatch.
            logger.LogWarning(e, "A feature flag change listener failed");
        }
    }
}
