package com.dynatrace.easytrade.creditcardorderservice;

import dev.openfeature.sdk.providers.memory.Flag;
import dev.openfeature.sdk.providers.memory.InMemoryProvider;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;

import java.util.LinkedHashMap;
import java.util.Map;
import java.util.function.UnaryOperator;
import java.util.stream.Collectors;

/**
 * Static flag values for deployments without Dynatrace Feature Management: each
 * problem-pattern flag is read once at startup from its ENABLE_* environment variable.
 */
public final class EnvironmentFlags {
    // Flag key -> environment variable. Every flag-reading service reads all seven,
    // so a deployment can set them once for all services.
    static final Map<String, String> VARIABLES = Map.of(
            "db_not_responding", "ENABLE_DB_NOT_RESPONDING",
            "ergo_aggregator_slowdown", "ENABLE_ERGO_AGGREGATOR_SLOWDOWN",
            "factory_crisis", "ENABLE_FACTORY_CRISIS",
            "high_cpu_usage", "ENABLE_HIGH_CPU_USAGE",
            "credit_card_meltdown", "ENABLE_CREDIT_CARD_MELTDOWN",
            "credit_card_memory_leak", "ENABLE_CREDIT_CARD_MEMORY_LEAK",
            "credit_card_validation", "ENABLE_CREDIT_CARD_VALIDATION");

    private static final Logger logger = LoggerFactory.getLogger(EnvironmentFlags.class);

    private EnvironmentFlags() {
    }

    /**
     * Reads every flag's ENABLE_* value. Unset counts as false; anything other than
     * "true" or "false" (case-insensitive) is logged and counts as false.
     */
    static Map<String, Boolean> read(UnaryOperator<String> env) {
        Map<String, Boolean> values = new LinkedHashMap<>();
        VARIABLES.entrySet().stream().sorted(Map.Entry.comparingByKey()).forEach(entry -> {
            String raw = env.apply(entry.getValue());
            raw = raw == null ? "" : raw.trim();
            if (raw.isEmpty() || raw.equalsIgnoreCase("false")) {
                values.put(entry.getKey(), false);
            } else if (raw.equalsIgnoreCase("true")) {
                values.put(entry.getKey(), true);
            } else {
                logger.warn("{}={} is not true or false; flag {} is off", entry.getValue(), raw, entry.getKey());
                values.put(entry.getKey(), false);
            }
        });
        return values;
    }

    /** Builds an in-memory provider that serves the given static flag values. */
    static InMemoryProvider createProvider(Map<String, Boolean> values) {
        Map<String, Flag<?>> flags = new LinkedHashMap<>();
        values.forEach((key, enabled) -> flags.put(key, Flag.<Boolean>builder()
                .variant("on", true)
                .variant("off", false)
                .defaultVariant(enabled ? "on" : "off")
                .build()));
        return new InMemoryProvider(flags);
    }

    /** The ENABLE_* variables set to true, for log messages. */
    static String enabledVariables(Map<String, Boolean> values) {
        return values.entrySet().stream()
                .filter(Map.Entry::getValue)
                .map(entry -> VARIABLES.get(entry.getKey()))
                .collect(Collectors.joining(", "));
    }
}
