namespace EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

public interface IPluginManager
{
    Task InitializeAsync();
    Task<bool> GetPluginState(string pluginName, bool defaultValue);

    /// <summary>
    /// Evaluates a string flag. The targeting key (e.g. an account ID) lets Feature
    /// Management serve different variants to different callers.
    /// </summary>
    Task<string> GetStringValue(string flagKey, string defaultValue, string? targetingKey = null);
}
