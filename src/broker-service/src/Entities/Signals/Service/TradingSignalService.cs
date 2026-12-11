using EasyTrade.BrokerService.Entities.Instruments.Repository;
using EasyTrade.BrokerService.Entities.Prices.ServiceConnector;
using EasyTrade.BrokerService.Entities.Signals.DTO;
using EasyTrade.BrokerService.Helpers;
using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

namespace EasyTrade.BrokerService.Entities.Signals.Service;

/// <summary>
/// Trading Signals feature, released through the <c>trading_signals</c> flag:
/// <list type="bullet">
/// <item><c>off</c>: no signals.</item>
/// <item><c>v1</c>: first release. Fetches prices one instrument at a time and computes
/// each signal with <see cref="TradingSignal.CalculateV1"/>, so the request is slow.</item>
/// <item><c>v2</c>: fixed release. One batched price request and
/// <see cref="TradingSignal.CalculateV2"/>.</item>
/// </list>
/// Both releases compute the same signals from the same prices. v2's prices come from a
/// shared cache and can be up to a minute older, so the newest minute can differ.
/// </summary>
public class TradingSignalService(
    IPluginManager pluginManager,
    IInstrumentRepository instrumentRepository,
    IPriceServiceConnector priceServiceConnector,
    TradingSignalSettings settings,
    ILogger<TradingSignalService> logger
) : ITradingSignalService
{
    public const string Off = "off";
    public const string V1 = "v1";
    public const string V2 = "v2";

    // The portfolio chart's window: the connector caches one all-instrument result
    // regardless of the window, so v2 must ask for the same one and trim it.
    private static readonly TimeSpan BatchedPriceWindow = TimeSpan.FromDays(1);

    public async Task<IEnumerable<TradingSignalDTO>> GetSignals(Guid? accountId)
    {
        if (!accountId.HasValue)
            return [];

        var version = await pluginManager.GetStringValue(
            Constants.TradingSignals,
            Off,
            accountId.Value.ToString()
        );
        logger.LogInformation(
            "Get trading signals ({version}) for account ID [{accountId}]",
            version,
            accountId
        );

        switch (version)
        {
            case V1:
                return await GetSignalsV1();
            case V2:
                return await GetSignalsV2();
            case Off:
                return [];
            default:
                logger.LogWarning(
                    "Unknown {flag} value [{version}]; trading signals are off",
                    Constants.TradingSignals,
                    version
                );
                return [];
        }
    }

    private async Task<List<TradingSignalDTO>> GetSignalsV1()
    {
        var result = new List<TradingSignalDTO>();
        foreach (var instrument in await instrumentRepository.GetAllInstrumentsAsync())
        {
            var prices = await priceServiceConnector.GetPricesByInstrumentId(
                instrument.Id,
                settings.ReplayPrices
            );
            var closes = prices.OrderBy(price => price.Timestamp).Select(price => price.Close);
            AddSignal(result, instrument.Id, TradingSignal.CalculateV1([.. closes]));
        }
        return result;
    }

    private async Task<List<TradingSignalDTO>> GetSignalsV2()
    {
        var pricesByInstrument = await priceServiceConnector.GetAllPricesAscByTimestamp(
            DateTimeOffset.UtcNow - BatchedPriceWindow
        );
        var result = new List<TradingSignalDTO>();
        foreach (var (instrumentId, prices) in pricesByInstrument)
        {
            var closes = prices.TakeLast(settings.ReplayPrices).Select(price => price.Close);
            AddSignal(result, instrumentId, TradingSignal.CalculateV2([.. closes]));
        }
        return result;
    }

    private static void AddSignal(
        List<TradingSignalDTO> result,
        Guid instrumentId,
        SignalResult? signal
    )
    {
        if (signal is not null)
        {
            result.Add(new TradingSignalDTO(instrumentId, signal.Signal, signal.HitRate));
        }
    }
}
