namespace EasyTrade.BrokerService.Entities.Signals.DTO;

/// <param name="InstrumentId">The instrument.</param>
/// <param name="Signal">buy, hold or sell.</param>
/// <param name="HitRate">Share (0 to 1) of the replayed Buy/Sell calls that were right; null if none.</param>
public record TradingSignalDTO(Guid InstrumentId, string Signal, decimal? HitRate);
