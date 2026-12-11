namespace EasyTrade.BrokerService.Entities.Signals;

/// <summary>A Buy/Hold/Sell signal and how often the strategy's calls were right.</summary>
/// <param name="Signal">The signal at the latest price.</param>
/// <param name="HitRate">
/// Share (0 to 1) of the Buy/Sell calls in the replayed prices that were right
/// <see cref="TradingSignal.HorizonMinutes"/> minutes later; null when there were none.
/// </param>
public record SignalResult(string Signal, decimal? HitRate);

/// <summary>
/// Trend-following signal: compares a fast and a slow exponential moving average (EMA)
/// of closing prices. The strategy is replayed over every price to score its hit rate.
/// <see cref="CalculateV1"/> and <see cref="CalculateV2"/> return the same result;
/// v1 is the slow first release, v2 the fixed one.
/// </summary>
public static class TradingSignal
{
    public const string Buy = "buy";
    public const string Hold = "hold";
    public const string Sell = "sell";

    public const int FastPeriod = 12;
    public const int SlowPeriod = 26;

    // Relative gap between the two EMAs before the signal leaves "hold". With the
    // generated prices (~0.3% noise per minute) this gives roughly 27% buy, 47% hold,
    // 26% sell.
    public const decimal Threshold = 0.002M;

    // A call is right if the price moved its way this many minutes (prices) later.
    public const int HorizonMinutes = 15;

    /// <summary>
    /// v1: recomputes both EMAs from the first price for every minute it replays, so the
    /// work grows with the square of the number of prices: 720 prices take ~260,000
    /// steps instead of 720.
    /// </summary>
    /// <param name="closesOldestFirst">Closing prices, one per minute, oldest first.</param>
    public static SignalResult? CalculateV1(IReadOnlyList<decimal> closesOldestFirst)
    {
        if (closesOldestFirst.Count < SlowPeriod)
            return null;

        var signals = new string[closesOldestFirst.Count];
        for (var minute = 0; minute < closesOldestFirst.Count; minute++)
        {
            signals[minute] = Classify(
                EmaFromFirstPrice(closesOldestFirst, FastPeriod, minute),
                EmaFromFirstPrice(closesOldestFirst, SlowPeriod, minute)
            );
        }
        return Score(closesOldestFirst, signals);
    }

    /// <summary>v2: carries both EMAs forward in a single pass over the prices.</summary>
    /// <param name="closesOldestFirst">Closing prices, one per minute, oldest first.</param>
    public static SignalResult? CalculateV2(IReadOnlyList<decimal> closesOldestFirst)
    {
        if (closesOldestFirst.Count < SlowPeriod)
            return null;

        var (fastAlpha, slowAlpha) = (Alpha(FastPeriod), Alpha(SlowPeriod));
        var fast = closesOldestFirst[0];
        var slow = closesOldestFirst[0];
        var signals = new string[closesOldestFirst.Count];
        for (var minute = 0; minute < closesOldestFirst.Count; minute++)
        {
            if (minute > 0)
            {
                fast = NextEma(fastAlpha, closesOldestFirst[minute], fast);
                slow = NextEma(slowAlpha, closesOldestFirst[minute], slow);
            }
            signals[minute] = Classify(fast, slow);
        }
        return Score(closesOldestFirst, signals);
    }

    // The EMA at `minute`, computed by walking every price from the first one.
    private static decimal EmaFromFirstPrice(IReadOnlyList<decimal> closes, int period, int minute)
    {
        var alpha = Alpha(period);
        var ema = closes[0];
        for (var i = 1; i <= minute; i++)
            ema = NextEma(alpha, closes[i], ema);
        return ema;
    }

    private static decimal Alpha(int period) => 2M / (period + 1);

    private static decimal NextEma(decimal alpha, decimal close, decimal previous) =>
        alpha * close + (1 - alpha) * previous;

    private static string Classify(decimal fast, decimal slow)
    {
        if (slow == 0)
            return Hold;
        var gap = (fast - slow) / slow;
        if (gap > Threshold)
            return Buy;
        if (gap < -Threshold)
            return Sell;
        return Hold;
    }

    // The signal at the latest price, plus the hit rate of every Buy/Sell call made once
    // the slow EMA had warmed up and whose outcome is already known.
    private static SignalResult Score(IReadOnlyList<decimal> closes, string[] signals)
    {
        int hits = 0,
            calls = 0;
        for (var minute = SlowPeriod; minute + HorizonMinutes < closes.Count; minute++)
        {
            var direction = signals[minute] switch
            {
                Buy => 1,
                Sell => -1,
                _ => 0,
            };
            if (direction == 0)
                continue;
            calls++;
            if (Math.Sign(closes[minute + HorizonMinutes] - closes[minute]) == direction)
                hits++;
        }
        decimal? hitRate = calls == 0 ? null : Math.Round((decimal)hits / calls, 2);
        return new SignalResult(signals[^1], hitRate);
    }
}
