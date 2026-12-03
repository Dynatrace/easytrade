package com.dynatrace.easytrade.creditcardorderservice;

import com.dynatrace.openfeature.DynatraceProvider;
import dev.openfeature.sdk.FeatureProvider;
import dev.openfeature.sdk.OpenFeatureAPI;
import dev.openfeature.sdk.providers.memory.InMemoryProvider;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.TestInfo;

import java.util.Map;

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
