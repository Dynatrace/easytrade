using OpenFeature.Providers.Memory;

namespace EasyTrade.BrokerService.ProblemPatterns.OpenFeature;

/// <summary>
/// Static flag values for deployments without Dynatrace Feature Management: each
/// problem-pattern flag is read once at startup from its ENABLE_* environment variable.
/// </summary>
public static class EnvironmentFlags
{
    // Flag key -> environment variable. Every flag-reading service reads all seven,
    // so a deployment can set them once for all services.
    public static readonly IReadOnlyDictionary<string, string> Variables = new Dictionary<
        string,
        string
    >
    {
        ["db_not_responding"] = "ENABLE_DB_NOT_RESPONDING",
        ["ergo_aggregator_slowdown"] = "ENABLE_ERGO_AGGREGATOR_SLOWDOWN",
        ["factory_crisis"] = "ENABLE_FACTORY_CRISIS",
        ["high_cpu_usage"] = "ENABLE_HIGH_CPU_USAGE",
        ["credit_card_meltdown"] = "ENABLE_CREDIT_CARD_MELTDOWN",
        ["credit_card_memory_leak"] = "ENABLE_CREDIT_CARD_MEMORY_LEAK",
        ["credit_card_validation"] = "ENABLE_CREDIT_CARD_VALIDATION",
    };

    /// <summary>
    /// Reads every flag's ENABLE_* value. Unset counts as false; anything other than
    /// "true" or "false" (case-insensitive) is logged and counts as false.
    /// </summary>
    public static IReadOnlyDictionary<string, bool> Read(IConfiguration config, ILogger logger)
    {
        var values = new Dictionary<string, bool>();
        foreach (var (key, variable) in Variables)
        {
            var raw = config[variable]?.Trim();
            if (
                string.IsNullOrEmpty(raw)
                || string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase)
            )
            {
                values[key] = false;
            }
            else if (string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase))
            {
                values[key] = true;
            }
            else
            {
                logger.LogWarning(
                    "{Variable}={Value} is not true or false; flag {Flag} is off",
                    variable,
                    raw,
                    key
                );
                values[key] = false;
            }
        }
        return values;
    }

    /// <summary>Builds an in-memory provider that serves the given static flag values.</summary>
    public static InMemoryProvider CreateProvider(IReadOnlyDictionary<string, bool> values) =>
        new(
            values.ToDictionary(
                entry => entry.Key,
                entry =>
                    (Flag)
                        new Flag<bool>(
                            new Dictionary<string, bool> { ["on"] = true, ["off"] = false },
                            entry.Value ? "on" : "off"
                        )
            )
        );

    /// <summary>The ENABLE_* variables set to true, for log messages.</summary>
    public static IEnumerable<string> EnabledVariables(IReadOnlyDictionary<string, bool> values) =>
        values.Where(entry => entry.Value).Select(entry => Variables[entry.Key]);
}
