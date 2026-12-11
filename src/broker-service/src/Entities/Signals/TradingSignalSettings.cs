using EasyTrade.BrokerService.Helpers;

namespace EasyTrade.BrokerService.Entities.Signals;

/// <summary>How many hours of prices each trading signal replays.</summary>
public record TradingSignalSettings(int ReplayHours)
{
    // v1's cost grows with the square of the window: on a 600m CPU limit, 12 hours take
    // ~1.7 s per request, 8 hours ~0.7 s, 24 hours ~7 s.
    public const int DefaultReplayHours = 12;

    // Price history is kept for one day.
    public const int MaxReplayHours = 24;

    public int ReplayPrices => ReplayHours * 60;

    /// <summary>
    /// Reads TRADING_SIGNALS_REPLAY_HOURS. Unset means the default; anything other than a
    /// whole number from 1 to 24 is logged and also means the default.
    /// </summary>
    public static TradingSignalSettings FromConfiguration(IConfiguration config, ILogger logger)
    {
        var raw = config[Constants.TradingSignalsReplayHours];
        if (string.IsNullOrWhiteSpace(raw))
            return new(DefaultReplayHours);

        if (int.TryParse(raw.Trim(), out var hours) && hours is >= 1 and <= MaxReplayHours)
            return new(hours);

        logger.LogWarning(
            "{Variable}={Value} is not a whole number from 1 to {Max}; using {Default}",
            Constants.TradingSignalsReplayHours,
            raw,
            MaxReplayHours,
            DefaultReplayHours
        );
        return new(DefaultReplayHours);
    }
}
