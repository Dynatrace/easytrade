namespace EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

public interface IPluginManager
{
    Task InitializeAsync();
    Task<bool> GetPluginState(string pluginName, bool defaultValue);

    /// <summary>
    /// Evaluates a string flag. The targeting key (e.g. an account ID) lets Feature
    /// Management serve different variants to different callers. Without Feature
    /// Management it returns <paramref name="defaultValue"/> without evaluating.
    /// </summary>
    Task<string> GetStringValue(string flagKey, string defaultValue, string? targetingKey = null);

    /// <summary>
    /// Evaluates a number flag. The targeting key (e.g. an account ID) lets Feature
    /// Management serve different values to different callers. Without Feature
    /// Management it returns <paramref name="defaultValue"/> without evaluating.
    /// </summary>
    Task<double> GetNumberValue(string flagKey, double defaultValue, string? targetingKey = null);

    /// <summary>
    /// Whether flag values can change while the service runs: true with Dynatrace Feature
    /// Management, false for ENABLE_* values (read once at startup) or without a provider.
    /// </summary>
    bool SupportsLiveUpdates { get; }

    /// <summary>
    /// How many flag configuration changes the service has seen since it started. Raised
    /// before <see cref="FlagsChanged"/>, so a listener sees the new count.
    /// </summary>
    long ConfigurationVersion { get; }

    /// <summary>
    /// Raised when the flag configuration changes, with the keys of the changed flags.
    /// The list is empty when the provider doesn't say which flags changed.
    /// </summary>
    event Action<IReadOnlyList<string>>? FlagsChanged;
}
