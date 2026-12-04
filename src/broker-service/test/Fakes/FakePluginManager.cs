using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

namespace EasyTrade.BrokerService.Test.Fakes;

/// <summary>
/// Serves string flags from a function of (flag key, targeting key), so tests don't
/// touch OpenFeature's process-wide singleton. Boolean flags return their default and
/// are recorded in <see cref="EvaluatedBooleanFlags"/>.
/// </summary>
public class FakePluginManager(Func<string, string?, string?> stringValue) : IPluginManager
{
    private readonly TaskCompletionSource _subscribed = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );
    private Action<IReadOnlyList<string>>? _flagsChanged;

    public FakePluginManager(string value)
        : this((_, _) => value) { }

    public FakePluginManager()
        : this((_, _) => null) { }

    public List<string> EvaluatedBooleanFlags { get; } = [];

    public bool SupportsLiveUpdates { get; init; }

    /// <summary>Completes once something subscribes to <see cref="FlagsChanged"/>.</summary>
    public Task Subscribed => _subscribed.Task;

    public bool HasSubscribers => _flagsChanged is not null;

    public event Action<IReadOnlyList<string>>? FlagsChanged
    {
        add
        {
            _flagsChanged += value;
            _subscribed.TrySetResult();
        }
        remove => _flagsChanged -= value;
    }

    public void RaiseFlagsChanged(params string[] flags) => _flagsChanged?.Invoke(flags);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task<bool> GetPluginState(string pluginName, bool defaultValue)
    {
        lock (EvaluatedBooleanFlags)
        {
            EvaluatedBooleanFlags.Add(pluginName);
        }
        return Task.FromResult(defaultValue);
    }

    public Task<string> GetStringValue(
        string flagKey,
        string defaultValue,
        string? targetingKey = null
    ) => Task.FromResult(stringValue(flagKey, targetingKey) ?? defaultValue);
}
