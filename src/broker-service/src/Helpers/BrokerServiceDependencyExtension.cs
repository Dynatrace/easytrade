using EasyTrade.BrokerService.Entities.Balances.Repository;
using EasyTrade.BrokerService.Entities.Balances.Service;
using EasyTrade.BrokerService.Entities.Instruments.Repository;
using EasyTrade.BrokerService.Entities.Instruments.Service;
using EasyTrade.BrokerService.Entities.Portfolio.Service;
using EasyTrade.BrokerService.Entities.Prices.ServiceConnector;
using EasyTrade.BrokerService.Entities.Products.Repository;
using EasyTrade.BrokerService.Entities.Signals;
using EasyTrade.BrokerService.Entities.Signals.Service;
using EasyTrade.BrokerService.Entities.Trades.Notification;
using EasyTrade.BrokerService.Entities.Trades.Repository;
using EasyTrade.BrokerService.Entities.Trades.Scheduler;
using EasyTrade.BrokerService.Entities.Trades.Service;
using EasyTrade.BrokerService.Middleware.CreditCardValidation;
using EasyTrade.BrokerService.ProblemPatterns.OpenFeature;
using HostInitActions;

namespace EasyTrade.BrokerService.Helpers;

// Extension for grouping Dependency Injection for this project
public static class BrokerServiceDependencyExtension
{
    public static IServiceCollection AddBrokerServiceDependencyGroup(
        this IServiceCollection services
    )
    {
        services
            .AddInstrumentDependency()
            .AddBalanceDependency()
            .AddPriceDependency()
            .AddProductDependency()
            .AddTradesDependency()
            .AddPortfolioDependency()
            .AddProblemPatternsDependency()
            .AddMiddlewareDependency();
        return services;
    }

    private static IServiceCollection AddBalanceDependency(this IServiceCollection services) =>
        services
            .AddTransient<IBalanceRepository, BalanceRepository>()
            .AddTransient<IBalanceService, BalanceService>();

    private static IServiceCollection AddInstrumentDependency(this IServiceCollection services) =>
        services
            .AddTransient<IInstrumentRepository, InstrumentRepository>()
            .AddTransient<IInstrumentService, InstrumentService>()
            .AddTransient<ITradingSignalService, TradingSignalService>()
            .AddSingleton(sp =>
                TradingSignalSettings.FromConfiguration(
                    sp.GetRequiredService<IConfiguration>(),
                    sp.GetRequiredService<ILogger<TradingSignalSettings>>()
                )
            );

    private static IServiceCollection AddPriceDependency(this IServiceCollection services) =>
        services.AddTransient<IPriceServiceConnector, PriceServiceConnector>();

    private static IServiceCollection AddProductDependency(this IServiceCollection services) =>
        services.AddTransient<IProductRepository, ProductRepository>();

    private static IServiceCollection AddTradesDependency(this IServiceCollection services)
    {
        services
            .AddTransient<ITradeRepository, TradeRepositoryWithDbNotResponding>()
            .AddTransient<ITradeService, TradeService>()
            .AddTransient<ILongTradeService, LongTradeService>()
            .AddTransient<ITradeNotificationService, TradeNotificationService>()
            .AddHostedService<LongTradeSchedulerService>();

        return services;
    }

    private static IServiceCollection AddProblemPatternsDependency(this IServiceCollection services)
    {
        services.AddSingleton<IPluginManager>(sp => new PluginManager(
            FeatureManagementProvider.FromConfiguration(
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<ILoggerFactory>()
            ),
            sp.GetRequiredService<ILogger<PluginManager>>()
        ));
        services
            .AddAsyncServiceInitialization()
            .AddInitAction<IPluginManager>(async (service) => await service.InitializeAsync());
        return services;
    }

    private static IServiceCollection AddPortfolioDependency(this IServiceCollection services) =>
        services.AddTransient<IPortfolioService, PortfolioService>();

    private static IServiceCollection AddMiddlewareDependency(this IServiceCollection services) =>
        services
            .AddSingleton<IMainframeServiceConnector, MainframeServiceConnector>()
            .AddSingleton<CreditCardValidationMiddleware>();
}
