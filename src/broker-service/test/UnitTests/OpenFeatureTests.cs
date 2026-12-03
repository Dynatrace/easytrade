using Dynatrace.OpenFeature;
using EasyTrade.BrokerService.Helpers;
using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OpenFeature;
using OpenFeature.Providers.Memory;

namespace EasyTrade.BrokerService.Test.UnitTests;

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
        var pluginManager = await BuildPluginManager(new InMemoryProvider(new Dictionary<string, Flag>()));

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
