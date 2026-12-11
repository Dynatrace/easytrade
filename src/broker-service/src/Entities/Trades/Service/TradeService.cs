using EasyTrade.BrokerService.Entities.Balances;
using EasyTrade.BrokerService.Entities.Balances.Repository;
using EasyTrade.BrokerService.Entities.Instruments.Repository;
using EasyTrade.BrokerService.Entities.Prices.ServiceConnector;
using EasyTrade.BrokerService.Entities.Products;
using EasyTrade.BrokerService.Entities.Products.Repository;
using EasyTrade.BrokerService.Entities.Trades.Repository;
using EasyTrade.BrokerService.ExceptionHandling.Exceptions;
using EasyTrade.BrokerService.Helpers;
using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

namespace EasyTrade.BrokerService.Entities.Trades.Service;

public class TradeService(
    IBalanceRepository balanceRepository,
    IInstrumentRepository instrumentRepository,
    IPriceServiceConnector priceService,
    IProductRepository productRepository,
    ITradeRepository tradeRepository,
    IPluginManager pluginManager,
    ILogger<TradeService> logger
)
    : TradeServiceBase(
        balanceRepository,
        instrumentRepository,
        priceService,
        productRepository,
        tradeRepository,
        logger
    ),
        ITradeService
{
    public async Task<IEnumerable<Trade>> GetTradesOfAccount(
        Guid accountId,
        int count,
        int page,
        bool onlyOpen = false,
        bool onlyLong = false
    )
    {
        _logger.LogInformation(
            "Getting trades with account ID [{accountId}], count [{count}], page [{page}], open [{open}], long [{long}]",
            accountId,
            count,
            page,
            onlyOpen,
            onlyLong
        );

        var trades = await _tradeRepository.GetAccountTradesAsync(accountId, onlyOpen, onlyLong);
        return [.. trades
            .OrderByDescending(x => x.TimestampClose)
            .ThenByDescending(x => x.Id)
            .Skip(count * page)
            .Take(count)];
    }

    public Task<Trade> BuyAssets(Guid accountId, Guid instrumentId, decimal amount) =>
        ProcessQuickTrade(accountId, instrumentId, amount, "buy", ExecuteQuickBuy);

    public Task<Trade> SellAssets(Guid accountId, Guid instrumentId, decimal amount) =>
        ProcessQuickTrade(accountId, instrumentId, amount, "sell", ExecuteQuickSell);

    private async Task<Trade> ProcessQuickTrade(
        Guid accountId,
        Guid instrumentId,
        decimal amount,
        string action,
        Func<Guid, Guid, decimal, QuickTradeContext, Task<Trade>> execute
    )
    {
        _logger.LogInformation(
            "Quick {action} with account ID [{accountId}], instrument ID [{instrumentId}], amount [{amount}]",
            action,
            accountId,
            instrumentId,
            amount
        );
        ValidateInput(amount);
        var ctx = await FetchQuickTradeContext(accountId, instrumentId);
        return await execute(accountId, instrumentId, amount, ctx);
    }

    private async Task<Trade> ExecuteQuickBuy(
        Guid accountId,
        Guid instrumentId,
        decimal amount,
        QuickTradeContext ctx
    )
    {
        var cost = amount * ctx.OpenPrice;
        await EnforceOrderLimit(accountId, cost);
        if (cost + ctx.Product.Ppt > ctx.Balance.Value)
            throw new NotEnoughMoneyException(
                $"Not enough money to buy this asset (missing {cost + ctx.Product.Ppt - ctx.Balance.Value})"
            );

        var trade = await _tradeRepository.CreateTradeAsync(
            Trade.QuickTrade(accountId, instrumentId, ActionType.Buy, ctx.OpenPrice, amount)
        );
        await UpdateBalance(ctx.Balance, cost, ctx.Product.Ppt, ActionType.Buy);
        await UpdateOwnedInstrument(accountId, instrumentId, amount);
        return trade;
    }

    /// <summary>
    /// Rejects a quick buy worth more than the quick_buy_order_limit flag allows. Runs before
    /// anything is written, so a rejected order leaves no trade, balance or holding behind.
    /// A missing flag, or Feature Management not being configured, means no limit. A negative
    /// limit counts as 0, and a value that isn't a number (NaN) as no limit. Both are compared
    /// in cents, as the rejection message shows them, so an order is never rejected with
    /// "100.00 exceeds the order limit of 100.00".
    /// </summary>
    private async Task EnforceOrderLimit(Guid accountId, decimal orderValue)
    {
        var limit = await pluginManager.GetNumberValue(
            Constants.QuickBuyOrderLimit,
            double.PositiveInfinity,
            accountId.ToString()
        );
        // Also handles infinite and huge limits, which don't fit in a decimal.
        if (double.IsNaN(limit) || (double)orderValue <= limit)
            return;
        // Below the order value here, so it fits in a decimal.
        var limitInCents = ToCents((decimal)Math.Max(limit, 0));
        if (ToCents(orderValue) <= limitInCents)
            return;

        _logger.LogWarning(
            "Quick buy rejected: order value [{orderValue}] exceeds the order limit [{orderLimit}] for account ID [{accountId}]",
            orderValue,
            limitInCents,
            accountId
        );
        throw new OrderLimitExceededException(orderValue, limitInCents);
    }

    // Rounds like the "0.00" format of the rejection message.
    private static decimal ToCents(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private async Task<Trade> ExecuteQuickSell(
        Guid accountId,
        Guid instrumentId,
        decimal amount,
        QuickTradeContext ctx
    )
    {
        var ownedInstrument = await GetOwnedInstrumentOrThrow(accountId, instrumentId);

        if (ownedInstrument.Quantity < amount)
            throw new NotEnoughAssetsException();

        var income = ctx.OpenPrice * amount;
        var trade = await _tradeRepository.CreateTradeAsync(
            Trade.QuickTrade(accountId, instrumentId, ActionType.Sell, ctx.OpenPrice, amount)
        );
        await UpdateBalance(ctx.Balance, income, ctx.Product.Ppt, ActionType.Sell);
        await UpdateOwnedInstrument(ownedInstrument, -amount);
        return trade;
    }

    private async Task<QuickTradeContext> FetchQuickTradeContext(Guid accountId, Guid instrumentId)
    {
        var balance = await GetBalanceOrThrow(accountId);
        var instrument = await GetInstrumentOrThrow(instrumentId);
        var openPrice = (await GetLastPriceOrThrow(instrumentId)).Open;
        var product = await GetProductOrThrow(instrument.ProductId);
        return new(balance, openPrice, product);
    }

    private static bool ValidateInput(decimal amount)
    {
        if (amount < 0)
        {
            throw new NegativeAmountException();
        }
        return true;
    }

    private record QuickTradeContext(Balance Balance, decimal OpenPrice, Product Product);
}
