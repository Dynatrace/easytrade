ddusing Dynatrace.OpenFeature;
using EasyTrade.BrokerService.Helpers;
using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OpenFeature;
using OpenFeature.Model;
using OpenFeature.Providers.Memory;

namespace EasyTrade.BrokerService.Test.UnitTests;

// OpenFeature's API is a process-wide singleton, so these classes must not run in parallel.
[Collection("OpenFeature")]
public class OpenFeatureTests : IAsyncLifetime
{
    // Well-formed but fake SDK key; nothing is fetched in these tests.
    private const string FakeSdkKey =
        "dt01.server_us_abcdefghij12.0123456789abcdef0123456789abcdef_abcdef1234";

    // OpenFeature's API is a process-wide singleton: reset it around every test.
    public Task InitializeAsync() => Api.Instance.ShutdownAsync();

    public Task DisposeAsync() => Api.Instance.ShutdownAsync();

    [Fact]
    public async Task GetPluginState_FlagOn_ReturnsTrue()
    {
        var pluginManager = await BuildPluginManager(WithFlag(Constants.DbNotResponding, true));

        var value = await pluginManager.GetPluginState(Constants.DbNotResponding, false);

        Assert.True(value);
    }

    [Fact]
    public async Task GetPluginState_FlagOff_ReturnsFalse()
    {
        var pluginManager = await BuildPluginManager(WithFlag(Constants.DbNotResponding, false));

        var value = await pluginManager.GetPluginState(Constants.DbNotResponding, true);

        Assert.False(value);
    }

    [Fact]
    public async Task GetPluginState_FlagMissing_ReturnsDefault()
    {
        var pluginManager = await BuildPluginManager(
            new InMemoryProvider(new Dictionary<string, Flag>())
        );

        var value = await pluginManager.GetPluginState(Constants.DbNotResponding, true);

        Assert.True(value);
    }

    [Fact]
    public async Task GetPluginState_NoProvider_ReturnsDefault()
    {
        var pluginManager = await BuildPluginManager(provider: null);

        var value = await pluginManager.GetPluginState(Constants.DbNotResponding, true);

        Assert.True(value);
    }

    [Fact]
    public async Task GetStringValue_FlagSet_ReturnsVariantValue()
    {
        var pluginManager = await BuildPluginManager(
            WithStringFlag(Constants.TradingSignals, _ => "v2"),
            featureManagement: true
        );

        var value = await pluginManager.GetStringValue(Constants.TradingSignals, "off");

        Assert.Equal("v2", value);
    }

    [Fact]
    public async Task GetStringValue_FlagMissing_ReturnsDefault()
    {
        var pluginManager = await BuildPluginManager(
            new InMemoryProvider(new Dictionary<string, Flag>()),
            featureManagement: true
        );

        var value = await pluginManager.GetStringValue(Constants.TradingSignals, "off");

        Assert.Equal("off", value);
    }

    [Fact]
    public async Task GetStringValue_WithTargetingKey_ServesVariantForThatKey()
    {
        var pluginManager = await BuildPluginManager(
            WithStringFlag(
                Constants.TradingSignals,
                context => context.TargetingKey == "account-a" ? "v1" : "v2"
            ),
            featureManagement: true
        );

        var forA = await pluginManager.GetStringValue(Constants.TradingSignals, "off", "account-a");
        var forB = await pluginManager.GetStringValue(Constants.TradingSignals, "off", "account-b");

        Assert.Equal(("v1", "v2"), (forA, forB));
    }

    [Fact]
    public async Task GetNumberValue_FlagSet_ReturnsValue()
    {
        var pluginManager = await BuildPluginManager(
            WithNumberFlag(Constants.QuickBuyOrderLimit, _ => "low"),
            featureManagement: true
        );

        var value = await pluginManager.GetNumberValue(
            Constants.QuickBuyOrderLimit,
            double.PositiveInfinity
        );

        Assert.Equal(100, value);
    }

    [Fact]
    public async Task GetNumberValue_FlagMissing_ReturnsDefault()
    {
        var pluginManager = await BuildPluginManager(
            new InMemoryProvider(new Dictionary<string, Flag>()),
            featureManagement: true
        );

        var value = await pluginManager.GetNumberValue(
            Constants.QuickBuyOrderLimit,
            double.PositiveInfinity
        );

        Assert.Equal(double.PositiveInfinity, value);
    }

    [Fact]
    public async Task GetNumberValue_WithTargetingKey_ServesValueForThatKey()
    {
        var pluginManager = await BuildPluginManager(
            WithNumberFlag(
                Constants.QuickBuyOrderLimit,
                context => context.TargetingKey == "account-a" ? "low" : "high"
            ),
            featureManagement: true
        );

        var forA = await pluginManager.GetNumberValue(Constants.QuickBuyOrderLimit, 0, "account-a");
        var forB = await pluginManager.GetNumberValue(Constants.QuickBuyOrderLimit, 0, "account-b");

        Assert.Equal((100d, 100_000d), (forA, forB));
    }

    [Fact]
    public async Task GetStringValue_NoFeatureManagement_ReturnsDefault()
    {
        // The ENABLE_* provider only holds the problem patterns; even a provider that has the
        // flag isn't asked without Feature Management.
        var pluginManager = await BuildPluginManager(
            WithStringFlag(Constants.TradingSignals, _ => "v2")
        );

        var value = await pluginManager.GetStringValue(
            Constants.TradingSignals,
            "off",
            "account-a"
        );

        Assert.Equal("off", value);
    }

    [Fact]
    public async Task GetNumberValue_NoFeatureManagement_ReturnsDefault()
    {
        var pluginManager = await BuildPluginManager(
            FeatureManagementProvider.FromConfiguration(
                Configuration(sdkKey: ""),
                NullLoggerFactory.Instance
            )
        );

        var value = await pluginManager.GetNumberValue(
            Constants.QuickBuyOrderLimit,
            double.PositiveInfinity,
            "account-a"
        );

        Assert.Equal(double.PositiveInfinity, value);
    }

    // The expected flag keys and variables, written out by hand on purpose: a typo in
    // EnvironmentFlags must fail here rather than silently leave a pattern off.
    private static readonly string[] AllFlags =
    [
        "db_not_responding",
        "ergo_aggregator_slowdown",
        "factory_crisis",
        "high_cpu_usage",
        "credit_card_meltdown",
        "credit_card_memory_leak",
        "credit_card_validation",
    ];

    [Fact]
    public void Variables_Always_HasExactlyTheSevenKnownFlags()
    {
        Assert.Equal(AllFlags.Order(), EnvironmentFlags.Variables.Keys.Order());
    }

    [Theory]
    [InlineData("db_not_responding", "ENABLE_DB_NOT_RESPONDING")]
    [InlineData("ergo_aggregator_slowdown", "ENABLE_ERGO_AGGREGATOR_SLOWDOWN")]
    [InlineData("factory_crisis", "ENABLE_FACTORY_CRISIS")]
    [InlineData("high_cpu_usage", "ENABLE_HIGH_CPU_USAGE")]
    [InlineData("credit_card_meltdown", "ENABLE_CREDIT_CARD_MELTDOWN")]
    [InlineData("credit_card_memory_leak", "ENABLE_CREDIT_CARD_MEMORY_LEAK")]
    [InlineData("credit_card_validation", "ENABLE_CREDIT_CARD_VALIDATION")]
    public async Task FromConfiguration_NoSdkKeyOnlyOneEnvFlagTrue_OnlyThatFlagOn(
        string flag,
        string variable
    )
    {
        var pluginManager = await BuildPluginManager(
            FeatureManagementProvider.FromConfiguration(
                Configuration(sdkKey: "", (variable, "true")),
                NullLoggerFactory.Instance
            )
        );

        foreach (var other in AllFlags)
        {
            var expected = other == flag;
            // The default is the opposite of the expectation, so a flag missing from
            // the provider fails the comparison.
            var value = await pluginManager.GetPluginState(other, !expected);
            Assert.Equal(expected, value);
        }
    }

    [Fact]
    public async Task FromConfiguration_NoSdkKeyEnvFlagTrue_FlagOn()
    {
        var pluginManager = await BuildPluginManager(
            FeatureManagementProvider.FromConfiguration(
                Configuration(sdkKey: "", ("ENABLE_HIGH_CPU_USAGE", "true")),
                NullLoggerFactory.Instance
            )
        );

        var value = await pluginManager.GetPluginState(Constants.HighCpuUsage, false);

        Assert.True(value);
    }

    [Fact]
    public async Task FromConfiguration_NoSdkKeyEnvFlagUppercase_FlagOn()
    {
        var pluginManager = await BuildPluginManager(
            FeatureManagementProvider.FromConfiguration(
                Configuration(sdkKey: "", ("ENABLE_HIGH_CPU_USAGE", " TRUE ")),
                NullLoggerFactory.Instance
            )
        );

        var value = await pluginManager.GetPluginState(Constants.HighCpuUsage, false);

        Assert.True(value);
    }

    [Fact]
    public async Task FromConfiguration_NoSdkKeyEnvFlagUnset_FlagOff()
    {
        var pluginManager = await BuildPluginManager(
            FeatureManagementProvider.FromConfiguration(
                Configuration(sdkKey: ""),
                NullLoggerFactory.Instance
            )
        );

        var value = await pluginManager.GetPluginState(Constants.HighCpuUsage, true);

        Assert.False(value);
    }

    [Fact]
    public async Task FromConfiguration_NoSdkKeyEnvFlagInvalid_FlagOff()
    {
        var pluginManager = await BuildPluginManager(
            FeatureManagementProvider.FromConfiguration(
                Configuration(sdkKey: "", ("ENABLE_HIGH_CPU_USAGE", "yes")),
                NullLoggerFactory.Instance
            )
        );

        var value = await pluginManager.GetPluginState(Constants.HighCpuUsage, true);

        Assert.False(value);
    }

    [Fact]
    public void FromConfiguration_SdkKeyAndEnvFlagSet_ReturnsDynatraceProvider()
    {
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration(FakeSdkKey, ("ENABLE_HIGH_CPU_USAGE", "true")),
            NullLoggerFactory.Instance
        );

        Assert.IsType<DynatraceProvider>(provider);
    }

    [Fact]
    public void FromConfiguration_MalformedSdkKey_ReturnsNull()
    {
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration(sdkKey: "not-a-valid-key"),
            NullLoggerFactory.Instance
        );

        Assert.Null(provider);
    }

    [Fact]
    public void FromConfiguration_SdkKeySet_ReturnsDynatraceProvider()
    {
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration(FakeSdkKey),
            NullLoggerFactory.Instance
        );

        Assert.IsType<DynatraceProvider>(provider);
    }

    [Fact]
    public async Task SupportsLiveUpdates_NoSdkKey_False()
    {
        var pluginManager = await BuildPluginManager(
            FeatureManagementProvider.FromConfiguration(
                Configuration(sdkKey: "", ("ENABLE_HIGH_CPU_USAGE", "true")),
                NullLoggerFactory.Instance
            )
        );

        Assert.False(pluginManager.SupportsLiveUpdates);
    }

    [Fact]
    public async Task SupportsLiveUpdates_NoProvider_False()
    {
        var pluginManager = await BuildPluginManager(provider: null);

        Assert.False(pluginManager.SupportsLiveUpdates);
    }

    [Fact]
    public void SupportsLiveUpdates_SdkKeySet_True()
    {
        // Not initialized: that would fetch the configuration.
        var pluginManager = new PluginManager(
            FeatureManagementProvider.FromConfiguration(
                Configuration(FakeSdkKey),
                NullLoggerFactory.Instance
            ),
            NullLogger<PluginManager>.Instance
        );

        Assert.True(pluginManager.SupportsLiveUpdates);
    }

    [Fact]
    public async Task FlagsChanged_ProviderConfigurationChanged_RaisedWithChangedFlags()
    {
        var provider = WithFlag(Constants.HighCpuUsage, false);
        var pluginManager = await BuildPluginManager(provider);
        var changed = new TaskCompletionSource<IReadOnlyList<string>>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        pluginManager.FlagsChanged += flags => changed.TrySetResult(flags);

        await provider.UpdateFlagsAsync(
            new Dictionary<string, Flag>
            {
                [Constants.TradingSignals] = new Flag<string>(
                    new Dictionary<string, string> { ["v1"] = "v1" },
                    "v1"
                ),
            }
        );
        var flags = await changed.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Contains(Constants.TradingSignals, flags);
    }

    [Fact]
    public async Task ConfigurationVersion_ProviderConfigurationChanged_CountedBeforeListenersRun()
    {
        var provider = WithFlag(Constants.HighCpuUsage, false);
        var pluginManager = await BuildPluginManager(provider);
        var seen = new TaskCompletionSource<long>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        pluginManager.FlagsChanged += _ => seen.TrySetResult(pluginManager.ConfigurationVersion);

        await provider.UpdateFlagsAsync(new Dictionary<string, Flag>());
        var version = await seen.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(1, version);
    }

    [Fact]
    public void FromConfiguration_SdkKeyWithSurroundingWhitespace_ReturnsDynatraceProvider()
    {
        // A key pasted into a secret often ends in a newline.
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration($" {FakeSdkKey}\n"),
            NullLoggerFactory.Instance
        );

        Assert.IsType<DynatraceProvider>(provider);
    }

    [Fact]
    public void FromConfiguration_OriginWithSurroundingWhitespace_ReturnsDynatraceProvider()
    {
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration(
                FakeSdkKey,
                (Constants.FeatureManagementConfigOrigin, " https://config.example.com\n"),
                (Constants.FeatureManagementMetricsOrigin, " https://metrics.example.com\n")
            ),
            NullLoggerFactory.Instance
        );

        Assert.IsType<DynatraceProvider>(provider);
    }

    private static InMemoryProvider WithFlag(string key, bool enabled) =>
        new(
            new Dictionary<string, Flag>
            {
                [key] = new Flag<bool>(
                    new Dictionary<string, bool> { ["on"] = true, ["off"] = false },
                    enabled ? "on" : "off"
                ),
            }
        );

    // Variants named after their values (off, v1, v2); the evaluator picks one per context.
    private static InMemoryProvider WithStringFlag(
        string key,
        Func<EvaluationContext, string> variantFor
    ) =>
        new(
            new Dictionary<string, Flag>
            {
                [key] = new Flag<string>(
                    new Dictionary<string, string>
                    {
                        ["off"] = "off",
                        ["v1"] = "v1",
                        ["v2"] = "v2",
                    },
                    "off",
                    variantFor
                ),
            }
        );

    private static InMemoryProvider WithNumberFlag(
        string key,
        Func<EvaluationContext, string> variantFor
    ) =>
        new(
            new Dictionary<string, Flag>
            {
                [key] = new Flag<double>(
                    new Dictionary<string, double> { ["low"] = 100, ["high"] = 100_000 },
                    "low",
                    variantFor
                ),
            }
        );

    private static IConfiguration Configuration(
        string sdkKey,
        params (string Key, string Value)[] env
    )
    {
        var values = new Dictionary<string, string?>
        {
            [Constants.FeatureManagementSdkKey] = sdkKey,
        };
        foreach (var (key, value) in env)
        {
            values[key] = value;
        }
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    // featureManagement: true lets an in-memory provider stand in for Feature Management.
    private static async Task<IPluginManager> BuildPluginManager(
        FeatureProvider? provider,
        bool? featureManagement = null
    )
    {
        var manager = new PluginManager(
            provider,
            NullLogger<PluginManager>.Instance,
            featureManagement
        );

        var value = await pluginManager.GetPluginState(Constants.HighCpuUsage, false);

        Assert.True(value);
    }

    [Fact]
    public async Task FromConfiguration_NoSdkKeyEnvFlagUppercase_FlagOn()
    {
        var pluginManager = await BuildPluginManager(
            FeatureManagementProvider.FromConfiguration(
                Configuration(sdkKey: "", ("ENABLE_HIGH_CPU_USAGE", " TRUE ")),
                NullLoggerFactory.Instance
            )
        );

        var value = await pluginManager.GetPluginState(Constants.HighCpuUsage, false);

        Assert.True(value);
    }

    [Fact]
    public async Task FromConfiguration_NoSdkKeyEnvFlagUnset_FlagOff()
    {
        var pluginManager = await BuildPluginManager(
            FeatureManagementProvider.FromConfiguration(
                Configuration(sdkKey: ""),
                NullLoggerFactory.Instance
            )
        );

        var value = await pluginManager.GetPluginState(Constants.HighCpuUsage, true);

        Assert.False(value);
    }

    [Fact]
    public async Task FromConfiguration_NoSdkKeyEnvFlagInvalid_FlagOff()
    {
        var pluginManager = await BuildPluginManager(
            FeatureManagementProvider.FromConfiguration(
                Configuration(sdkKey: "", ("ENABLE_HIGH_CPU_USAGE", "yes")),
                NullLoggerFactory.Instance
            )
        );

        var value = await pluginManager.GetPluginState(Constants.HighCpuUsage, true);

        Assert.False(value);
    }

    [Fact]
    public void FromConfiguration_SdkKeyAndEnvFlagSet_ReturnsDynatraceProvider()
    {
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration(FakeSdkKey, ("ENABLE_HIGH_CPU_USAGE", "true")),
            NullLoggerFactory.Instance
        );

        Assert.IsType<DynatraceProvider>(provider);
    }

    [Fact]
    public void FromConfiguration_MalformedSdkKey_ReturnsNull()
    {
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration(sdkKey: "not-a-valid-key"),
            NullLoggerFactory.Instance
        );

        Assert.Null(provider);
    }

    [Fact]
    public void FromConfiguration_SdkKeySet_ReturnsDynatraceProvider()
    {
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration(FakeSdkKey),
            NullLoggerFactory.Instance
        );

        Assert.IsType<DynatraceProvider>(provider);
    }

    [Fact]
    public void FromConfiguration_SdkKeyWithSurroundingWhitespace_ReturnsDynatraceProvider()
    {
        // A key pasted into a secret often ends in a newline.
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration($" {FakeSdkKey}\n"),
            NullLoggerFactory.Instance
        );

        Assert.IsType<DynatraceProvider>(provider);
    }

    [Fact]
    public void FromConfiguration_OriginWithSurroundingWhitespace_ReturnsDynatraceProvider()
    {
        var provider = FeatureManagementProvider.FromConfiguration(
            Configuration(
                FakeSdkKey,
                (Constants.FeatureManagementConfigOrigin, " https://config.example.com\n"),
                (Constants.FeatureManagementMetricsOrigin, " https://metrics.example.com\n")
            ),
            NullLoggerFactory.Instance
        );

        Assert.IsType<DynatraceProvider>(provider);
    }

    private static InMemoryProvider WithFlag(string key, bool enabled) =>
        new(
            new Dictionary<string, Flag>
            {
                [key] = new Flag<bool>(
                    new Dictionary<string, bool> { ["on"] = true, ["off"] = false },
                    enabled ? "on" : "off"
                ),
            }
        );

    private static IConfiguration Configuration(
        string sdkKey,
        params (string Key, string Value)[] env
    )
    {
        var values = new Dictionary<string, string?> { [Constants.FeatureManagementSdkKey] = sdkKey };
        foreach (var (key, value) in env)
        {
            values[key] = value;
        }
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static async Task<IPluginManager> BuildPluginManager(FeatureProvider? provider)
    {
        var manager = new PluginManager(provider, NullLogger<PluginManager>.Instance);
        await manager.InitializeAsync();
        return manager;
    }
}
