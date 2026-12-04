using EasyTrade.BrokerService.Entities.Signals.DTO;

namespace EasyTrade.BrokerService.Entities.Signals.Service;

public interface ITradingSignalService
{
    public Task<IEnumerable<TradingSignalDTO>> GetSignals(Guid? accountId);
}
