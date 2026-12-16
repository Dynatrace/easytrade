package com.dynatrace.easytrade.creditcardorderservice;

import com.dynatrace.openfeature.DynatraceProvider;
import com.dynatrace.openfeature.DynatraceProviderOptions;
import dev.openfeature.sdk.FeatureProvider;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;

import java.util.Map;
import java.util.function.UnaryOperator;

public final class FeatureManagementProvider {
    static final String SDK_KEY = "DT_FM_SDK_KEY";
    static final String CONFIG_ORIGIN = "DT_FM_CONFIG_ORIGIN";
    static final String METRICS_ORIGIN = "DT_FM_METRICS_ORIGIN";
    private static final Logger logger = LoggerFactory.getLogger(FeatureManagementProvider.class);

    private FeatureManagementProvider() {
    }

    /**
     * Chooses where flag values come from:
     * <ul>
     * <li>SDK key set: the Dynatrace Feature Management provider (ENABLE_* variables are
     * ignored), or null when the configuration is invalid (every flag then keeps its
     * code default).</li>
     * <li>No SDK key: static values from the ENABLE_* variables, read once at startup.</li>
     * </ul>
     */
    public static FeatureProvider fromEnvironment(UnaryOperator<String> env) {
        Map<String, Boolean> envFlags = EnvironmentFlags.read(env);
        String enabled = EnvironmentFlags.enabledVariables(envFlags);

        String sdkKey = nullIfBlank(env.apply(SDK_KEY));
        if (sdkKey == null) {
            logger.info("{} not set; feature flags come from ENABLE_* environment variables (enabled: {})",
                    SDK_KEY, enabled.isEmpty() ? "none" : enabled);
            return EnvironmentFlags.createProvider(envFlags);
        }
        if (!enabled.isEmpty()) {
            logger.warn("{} is set, so Dynatrace Feature Management controls the flags and {} is ignored",
                    SDK_KEY, enabled);
        }

        try {
            DynatraceProviderOptions.Builder options = DynatraceProviderOptions.builder();
            String configOrigin = nullIfBlank(env.apply(CONFIG_ORIGIN));
            if (configOrigin != null) {
                options.configOrigin(configOrigin);
            }
            String metricsOrigin = nullIfBlank(env.apply(METRICS_ORIGIN));
            if (metricsOrigin != null) {
                options.metricsOrigin(metricsOrigin);
            }
            return new DynatraceProvider(sdkKey, options.build());
        } catch (RuntimeException e) {
            // A malformed key or origin must not stop the service from starting.
            logger.error("Invalid Feature Management configuration ({} or origin); feature flags use their code defaults (all problem patterns off)",
                    SDK_KEY, e);
            return null;
        }
    }

    // Trimmed here rather than relying on the provider to do it: a key pasted into a
    // secret often ends in a newline.
    private static String nullIfBlank(String value) {
        return value == null || value.isBlank() ? null : value.strip();
    }
}
