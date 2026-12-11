namespace EasyTrade.BrokerService.Entities.Signals.DTO;

public class TradingSignalsResultDTO(IEnumerable<TradingSignalDTO> results)
{
    public IEnumerable<TradingSignalDTO> Results { get; set; } = results;
}
