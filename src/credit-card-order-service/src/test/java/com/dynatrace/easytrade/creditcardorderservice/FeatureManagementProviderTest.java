package com.dynatrace.easytrade.creditcardorderservice;

import com.dynatrace.openfeature.DynatraceProvider;
import org.junit.jupiter.api.Test;

import java.util.Map;

import static org.junit.jupiter.api.Assertions.assertInstanceOf;
import static org.junit.jupiter.api.Assertions.assertNull;

class FeatureManagementProviderTest {
    // Well-formed but fake SDK key; nothing is fetched in these tests.
    private static final String FAKE_SDK_KEY =
            "dt01.server_us_abcdefghij12.0123456789abcdef0123456789abcdef_abcdef1234";

    @Test
    void fromEnvironment_noSdkKey_returnsNull() {
        assertNull(FeatureManagementProvider.fromEnvironment(Map.<String, String>of()::get));
    }

    @Test
    void fromEnvironment_blankSdkKey_returnsNull() {
        assertNull(FeatureManagementProvider.fromEnvironment(
                Map.of(FeatureManagementProvider.SDK_KEY, " ")::get));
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
}
