using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

namespace EasyTrade.BrokerService.Test.Fakes;

/// <summary>
/// Serves string flags from a function of (flag key, targeting key), so tests don't
/// touch OpenFeature's process-wide singleton. Boolean flags return their default.
/// </summary>
public class FakePluginManager(Func<string, string?, string?> stringValue) : IPluginManager
{
    public FakePluginManager(string value)
        : this((_, _) => value) { }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task<bool> GetPluginState(string pluginName, bool defaultValue) =>
        Task.FromResult(defaultValue);

    public Task<string> GetStringValue(
        string flagKey,
        string defaultValue,
        string? targetingKey = null
    ) => Task.FromResult(stringValue(flagKey, targetingKey) ?? defaultValue);
}
