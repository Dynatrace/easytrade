using EasyTrade.BrokerService.Entities.Signals.DTO;
using EasyTrade.BrokerService.Entities.Signals.Service;
using EasyTrade.BrokerService.ExceptionHandling;
using Microsoft.AspNetCore.Mvc;

namespace EasyTrade.BrokerService.Entities.Signals.Controllers;

[ApiController]
[Route("v1/instrument/signals")]
[TypeFilter(typeof(BrokerExceptionFilter))]
public class TradingSignalController(ITradingSignalService tradingSignalService) : ControllerBase
{
    /// <summary>
    /// Get Buy/Hold/Sell signals for all instruments. Empty while the trading_signals flag is off.
    /// </summary>
    /// <param name="accountId">Account ID, also used as the flag's targeting key</param>
    /// <returns>One signal per instrument with enough price history</returns>
    [ProducesResponseType(typeof(TradingSignalsResultDTO), StatusCodes.Status200OK)]
    [HttpGet]
    public async Task<TradingSignalsResultDTO> GetSignals([FromQuery] Guid? accountId = null) =>
        new(await tradingSignalService.GetSignals(accountId));
}
