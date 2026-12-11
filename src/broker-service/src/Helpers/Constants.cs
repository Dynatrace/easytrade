namespace EasyTrade.BrokerService.Helpers
{
    public static class Constants
    {
        public const string PricingServiceAddress = "PRICING_SERVICE_ADDRESS";
        public const string DbAdapterAddress = "DB_ADAPTER_ADDRESS";
        public const string FeatureManagementSdkKey = "DT_FM_SDK_KEY";
        public const string FeatureManagementConfigOrigin = "DT_FM_CONFIG_ORIGIN";
        public const string FeatureManagementMetricsOrigin = "DT_FM_METRICS_ORIGIN";
        public const string HighCpuUsageRequestDelayMs = "HIGH_CPU_USAGE_REQUEST_DELAY_MS";
        public const string HighCpuUsageConcurrency = "HIGH_CPU_USAGE_CONCURRENCY";
        public const string TradingSignalsReplayHours = "TRADING_SIGNALS_REPLAY_HOURS";
        public static readonly Guid OwnerId = Guid.Parse("a0000000-0000-4000-8000-000000000000");

        public const string InvalidAccountId = "-1";
        public const string DbNotResponding = "db_not_responding";
        public const string HighCpuUsage = "high_cpu_usage";
        public const string CreditCardValidation = "credit_card_validation";
        public const string TradingSignals = "trading_signals";
        public const string QuickBuyOrderLimit = "quick_buy_order_limit";
        public const string MainframeServiceAddress = "MAINFRAME_SERVICE_ADDRESS";
        public const string BuildVersion = "BuildVersion";
        public const string BuildDate = "BuildDate";
        public const string BuildCommit = "BuildCommit";
    }
}
