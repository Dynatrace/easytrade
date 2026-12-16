package com.dynatrace.easytrade.creditcardorderservice;

import com.dynatrace.openfeature.DynatraceProvider;
import dev.openfeature.sdk.Client;
import dev.openfeature.sdk.FeatureProvider;
import dev.openfeature.sdk.OpenFeatureAPI;
import dev.openfeature.sdk.providers.memory.InMemoryProvider;
import org.junit.jupiter.api.DynamicTest;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.TestFactory;
import org.junit.jupiter.api.TestInfo;

import java.util.Map;
import java.util.stream.Stream;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertInstanceOf;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

class FeatureManagementProviderTest {
    // Well-formed but fake SDK key; nothing is fetched in these tests.
    private static final String FAKE_SDK_KEY =
            "dt01.server_us_abcdefghij12.0123456789abcdef0123456789abcdef_abcdef1234";

    private static final String MELTDOWN_FLAG = "credit_card_meltdown";
    private static final String MELTDOWN_VAR = "ENABLE_CREDIT_CARD_MELTDOWN";

    // The expected flag -> variable mapping, written out by hand on purpose: a typo in
    // EnvironmentFlags must fail here rather than silently leave a pattern off.
    private static final Map<String, String> EXPECTED_ENV_VARS = Map.of(
            "db_not_responding", "ENABLE_DB_NOT_RESPONDING",
            "ergo_aggregator_slowdown", "ENABLE_ERGO_AGGREGATOR_SLOWDOWN",
            "factory_crisis", "ENABLE_FACTORY_CRISIS",
            "high_cpu_usage", "ENABLE_HIGH_CPU_USAGE",
            "credit_card_meltdown", "ENABLE_CREDIT_CARD_MELTDOWN",
            "credit_card_memory_leak", "ENABLE_CREDIT_CARD_MEMORY_LEAK",
            "credit_card_validation", "ENABLE_CREDIT_CARD_VALIDATION");

    @Test
    void environmentFlags_variables_matchExpectedMapping() {
        assertEquals(EXPECTED_ENV_VARS, EnvironmentFlags.VARIABLES);
    }

    @TestFactory
    Stream<DynamicTest> fromEnvironment_noSdkKeyOnlyOneEnvFlagTrue_onlyThatFlagOn() {
        return EXPECTED_ENV_VARS.entrySet().stream().sorted(Map.Entry.comparingByKey()).map(entry ->
                DynamicTest.dynamicTest(entry.getKey(), () -> {
                    String domain = "mapping-" + entry.getKey();
                    FeatureProvider provider = FeatureManagementProvider.fromEnvironment(
                            Map.of(entry.getValue(), "true")::get);
                    OpenFeatureAPI api = OpenFeatureAPI.getInstance();
                    api.setProviderAndWait(domain, provider);
                    try {
                        Client client = api.getClient(domain);
                        for (String other : EXPECTED_ENV_VARS.keySet()) {
                            boolean expected = other.equals(entry.getKey());
                            // The default is the opposite of the expectation, so a flag
                            // missing from the provider fails the comparison.
                            assertEquals(expected, client.getBooleanValue(other, !expected),
                                    entry.getValue() + "=true: flag " + other);
                        }
                    } finally {
                        provider.shutdown();
                    }
                }));
    }

    @Test
    void fromEnvironment_noSdkKey_returnsEnvironmentProvider() {
        assertInstanceOf(InMemoryProvider.class,
                FeatureManagementProvider.fromEnvironment(Map.<String, String>of()::get));
    }

    @Test
    void fromEnvironment_blankSdkKey_returnsEnvironmentProvider() {
        assertInstanceOf(InMemoryProvider.class, FeatureManagementProvider.fromEnvironment(
                Map.of(FeatureManagementProvider.SDK_KEY, " ")::get));
    }

    @Test
    void fromEnvironment_noSdkKeyEnvFlagTrue_flagOn(TestInfo test) {
        FeatureProvider provider = FeatureManagementProvider.fromEnvironment(
                Map.of(MELTDOWN_VAR, "true")::get);

        assertTrue(evaluate(test, provider, false));
    }

    @Test
    void fromEnvironment_noSdkKeyEnvFlagUppercase_flagOn(TestInfo test) {
        FeatureProvider provider = FeatureManagementProvider.fromEnvironment(
                Map.of(MELTDOWN_VAR, " TRUE ")::get);

        assertTrue(evaluate(test, provider, false));
    }

    @Test
    void fromEnvironment_noSdkKeyEnvFlagUnset_flagOff(TestInfo test) {
        FeatureProvider provider = FeatureManagementProvider.fromEnvironment(Map.<String, String>of()::get);

        assertFalse(evaluate(test, provider, true));
    }

    @Test
    void fromEnvironment_noSdkKeyEnvFlagInvalid_flagOff(TestInfo test) {
        FeatureProvider provider = FeatureManagementProvider.fromEnvironment(
                Map.of(MELTDOWN_VAR, "yes")::get);

        assertFalse(evaluate(test, provider, true));
    }

    @Test
    void fromEnvironment_malformedSdkKey_returnsNull() {
        assertNull(FeatureManagementProvider.fromEnvironment(
                Map.of(FeatureManagementProvider.SDK_KEY, "dt01.web_us_not-a-server-key")::get));
    }

    @Test
    void fromEnvironment_sdkKeySet_returnsDynatraceProvider() {
        assertInstanceOf(DynatraceProvider.class, FeatureManagementProvider.fromEnvironment(
                Map.of(FeatureManagementProvider.SDK_KEY, FAKE_SDK_KEY)::get));
    }

    @Test
    void fromEnvironment_sdkKeyAndEnvFlagSet_returnsDynatraceProvider() {
        assertInstanceOf(DynatraceProvider.class, FeatureManagementProvider.fromEnvironment(
                Map.of(FeatureManagementProvider.SDK_KEY, FAKE_SDK_KEY, MELTDOWN_VAR, "true")::get));
    }

    @Test
    void fromEnvironment_sdkKeyWithSurroundingWhitespace_returnsDynatraceProvider() {
        // A key pasted into a secret often ends in a newline.
        assertInstanceOf(DynatraceProvider.class, FeatureManagementProvider.fromEnvironment(
                Map.of(FeatureManagementProvider.SDK_KEY, " " + FAKE_SDK_KEY + "\n")::get));
    }

    @Test
    void fromEnvironment_originWithSurroundingWhitespace_returnsDynatraceProvider() {
        assertInstanceOf(DynatraceProvider.class, FeatureManagementProvider.fromEnvironment(
                Map.of(FeatureManagementProvider.SDK_KEY, FAKE_SDK_KEY,
                        FeatureManagementProvider.CONFIG_ORIGIN, " https://config.example.com\n",
                        FeatureManagementProvider.METRICS_ORIGIN, " https://metrics.example.com\n")::get));
    }

    // Evaluates the meltdown flag through OpenFeature, under a domain unique to the test.
    private static boolean evaluate(TestInfo test, FeatureProvider provider, boolean defaultValue) {
        String domain = test.getDisplayName();
        OpenFeatureAPI api = OpenFeatureAPI.getInstance();
        api.setProviderAndWait(domain, provider);
        try {
            return api.getClient(domain).getBooleanValue(MELTDOWN_FLAG, defaultValue);
        } finally {
            provider.shutdown();
        }
    }
}
