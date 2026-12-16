using EasyTrade.BrokerService.Entities.Instruments;
using EasyTrade.BrokerService.Entities.Prices;
using EasyTrade.BrokerService.Entities.Signals;
using EasyTrade.BrokerService.Entities.Signals.DTO;
using EasyTrade.BrokerService.Entities.Signals.Service;
using EasyTrade.BrokerService.Helpers;
using EasyTrade.BrokerService.Test.Fakes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace EasyTrade.BrokerService.Test.UnitTests;

public class TradingSignalTests
{
    private static readonly Guid RisingId = Guid.NewGuid();
    private static readonly Guid FallingId = Guid.NewGuid();
    private static readonly Guid ShortHistoryId = Guid.NewGuid();
    private static readonly Guid ProductId = Guid.NewGuid();

    private static readonly Instrument[] Instruments =
    [
        new(RisingId, ProductId, "RISE", "Rising", "desc"),
        new(FallingId, ProductId, "FALL", "Falling", "desc"),
        new(ShortHistoryId, ProductId, "NEW", "Short history", "desc"),
    ];

    // One price per minute up to now: two hours rising, two hours falling, and too few
    // prices for a signal.
    private static readonly List<Price> Prices =
    [
        .. PriceSeries(RisingId, Enumerable.Range(0, 120).Select(i => 100M + i * 0.2M)),
        .. PriceSeries(FallingId, Enumerable.Range(0, 120).Select(i => 100M - i * 0.2M)),
        .. PriceSeries(ShortHistoryId, Enumerable.Repeat(100M, TradingSignal.SlowPeriod - 1)),
    ];

    // Steady trends: every Buy/Sell call was right.
    private static readonly TradingSignalDTO[] ExpectedSignals =
    [
        new(RisingId, TradingSignal.Buy, 1.00M),
        new(FallingId, TradingSignal.Sell, 1.00M),
    ];

    [Theory]
    [InlineData(1, TradingSignal.SlowPeriod)]
    [InlineData(2, 100)]
    [InlineData(3, 400)]
    public void CalculateV1_RandomPrices_SameResultAsV2(int seed, int count)
    {
        var closes = RandomWalk(seed, count);

        Assert.Equal(TradingSignal.CalculateV2(closes), TradingSignal.CalculateV1(closes));
    }

    [Fact]
    public void CalculateV2_RisingPrices_ReturnsBuy()
    {
        var closes = Enumerable.Range(0, 60).Select(i => 100M + i * 0.2M).ToList();

        Assert.Equal(TradingSignal.Buy, TradingSignal.CalculateV2(closes)?.Signal);
    }

    [Fact]
    public void CalculateV2_FallingPrices_ReturnsSell()
    {
        var closes = Enumerable.Range(0, 60).Select(i => 100M - i * 0.2M).ToList();

        Assert.Equal(TradingSignal.Sell, TradingSignal.CalculateV2(closes)?.Signal);
    }

    [Fact]
    public void CalculateV2_FlatPrices_ReturnsHoldWithoutHitRate()
    {
        var closes = Enumerable.Repeat(100M, 60).ToList();

        Assert.Equal(new SignalResult(TradingSignal.Hold, null), TradingSignal.CalculateV2(closes));
    }

    [Fact]
    public void CalculateV2_TrendReversal_CountsWrongCallsInHitRate()
    {
        // The EMAs lag behind the turn, so Sell calls right before and after it are wrong.
        var closes = Enumerable
            .Range(0, 120)
            .Select(i => 100M - i * 0.2M)
            .Concat(Enumerable.Range(1, 60).Select(i => 76M + i * 0.2M))
            .ToList();

        var hitRate = TradingSignal.CalculateV2(closes)?.HitRate;

        Assert.InRange(hitRate ?? 1M, 0M, 0.99M);
    }

    [Fact]
    public void Calculate_FewerThanSlowPeriod_ReturnsNull()
    {
        var closes = Enumerable.Repeat(100M, TradingSignal.SlowPeriod - 1).ToList();

        Assert.Equal(
            (null, null),
            (TradingSignal.CalculateV1(closes), TradingSignal.CalculateV2(closes))
        );
    }

    [Theory]
    [InlineData(null, TradingSignalSettings.DefaultReplayHours)]
    [InlineData("8", 8)]
    [InlineData(" 24 ", 24)]
    [InlineData("0", TradingSignalSettings.DefaultReplayHours)]
    [InlineData("25", TradingSignalSettings.DefaultReplayHours)]
    [InlineData("twelve", TradingSignalSettings.DefaultReplayHours)]
    public void SettingsFromConfiguration_ReplayHoursValue_ReturnsValidHoursOrDefault(
        string? value,
        int expected
    )
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { [Constants.TradingSignalsReplayHours] = value }
            )
            .Build();

        var settings = TradingSignalSettings.FromConfiguration(config, NullLogger.Instance);

        Assert.Equal(expected, settings.ReplayHours);
    }

    [Theory]
    [InlineData(TradingSignalService.V1)]
    [InlineData(TradingSignalService.V2)]
    public async Task GetSignals_ReleasedVersion_ReturnsSignalPerInstrumentWithEnoughHistory(
        string version
    )
    {
        var service = BuildService(new FakePluginManager(version), Prices);

        var signals = await service.GetSignals(Guid.NewGuid());

        Assert.Equal(
            ExpectedSignals.OrderBy(s => s.InstrumentId),
            signals.OrderBy(s => s.InstrumentId)
        );
    }

    [Theory]
    [InlineData(TradingSignalService.V1)]
    [InlineData(TradingSignalService.V2)]
    public async Task GetSignals_ReplayWindow_IgnoresOlderPrices(string version)
    {
        // Two hours falling, then one hour rising. A one-hour window sees only the rise,
        // so every call in it is a right Buy; the whole history would include wrong calls.
        var prices = PriceSeries(
                RisingId,
                Enumerable
                    .Range(0, 120)
                    .Select(i => 100M - i * 0.2M)
                    .Concat(Enumerable.Range(1, 60).Select(i => 76M + i * 0.2M))
            )
            .ToList();
        var service = BuildService(new FakePluginManager(version), prices, replayHours: 1);

        var signals = await service.GetSignals(Guid.NewGuid());

        Assert.Equal([new TradingSignalDTO(RisingId, TradingSignal.Buy, 1.00M)], signals);
    }

    [Theory]
    [InlineData(TradingSignalService.Off)]
    [InlineData("v3")]
    [InlineData("")]
    public async Task GetSignals_OffOrUnknownVersion_ReturnsNoSignals(string version)
    {
        var service = BuildService(new FakePluginManager(version), Prices);

        var signals = await service.GetSignals(Guid.NewGuid());

        Assert.Empty(signals);
    }

    [Fact]
    public async Task GetSignals_FlagNotSet_ReturnsNoSignals()
    {
        var service = BuildService(new FakePluginManager((_, _) => null), Prices);

        var signals = await service.GetSignals(Guid.NewGuid());

        Assert.Empty(signals);
    }

    [Fact]
    public async Task GetSignals_NoAccount_ReturnsNoSignals()
    {
        var service = BuildService(new FakePluginManager(TradingSignalService.V2), Prices);

        var signals = await service.GetSignals(null);

        Assert.Empty(signals);
    }

    [Fact]
    public async Task GetSignals_VersionTargetedToOneAccount_OnlyThatAccountGetsSignals()
    {
        var targetedAccount = Guid.NewGuid();
        var service = BuildService(
            new FakePluginManager(
                (flag, targetingKey) =>
                    flag == Constants.TradingSignals && targetingKey == targetedAccount.ToString()
                        ? TradingSignalService.V1
                        : null
            ),
            Prices
        );

        var targeted = await service.GetSignals(targetedAccount);
        var other = await service.GetSignals(Guid.NewGuid());

        Assert.Equal((ExpectedSignals.Length, 0), (targeted.Count(), other.Count()));
    }

    private static TradingSignalService BuildService(
        FakePluginManager pluginManager,
        List<Price> prices,
        int replayHours = TradingSignalSettings.DefaultReplayHours
    ) =>
        new(
            pluginManager,
            new FakeInstrumentRepository([.. Instruments], []),
            new FakePriceServiceConnector([.. prices]),
            new TradingSignalSettings(replayHours),
            NullLogger<TradingSignalService>.Instance
        );

    private static IEnumerable<Price> PriceSeries(Guid instrumentId, IEnumerable<decimal> closes)
    {
        var closeList = closes.ToList();
        var now = DateTimeOffset.UtcNow;
        return closeList.Select(
            (close, i) =>
                new Price(
                    instrumentId,
                    now.AddMinutes(i - closeList.Count),
                    close,
                    close,
                    close,
                    close
                )
        );
    }

    // Like the generated prices: ~0.3% noise per minute.
    private static List<decimal> RandomWalk(int seed, int count)
    {
        var random = new Random(seed);
        var price = 100.0;
        var closes = new List<decimal>(count);
        for (var i = 0; i < count; i++)
        {
            price *= 1 + 0.003 * (random.NextDouble() * 2 - 1);
            closes.Add(Math.Round((decimal)price, 8));
        }
        return closes;
    }
}
