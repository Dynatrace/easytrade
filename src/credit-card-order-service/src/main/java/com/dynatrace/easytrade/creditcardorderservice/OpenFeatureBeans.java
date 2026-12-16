package com.dynatrace.easytrade.creditcardorderservice;

import dev.openfeature.sdk.FeatureProvider;
import dev.openfeature.sdk.OpenFeatureAPI;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

@Configuration
public class OpenFeatureBeans {
    @Bean
    public OpenFeatureAPI OpenFeatureAPI() {
        final OpenFeatureAPI openFeatureAPI = OpenFeatureAPI.getInstance();

        // Dynatrace Feature Management with an SDK key, static ENABLE_* values without one,
        // or null when the Feature Management configuration is invalid (already logged):
        // every flag then keeps its code default.
        FeatureProvider provider = FeatureManagementProvider.fromEnvironment(System::getenv);
        if (provider != null) {
            // Non-blocking: startup doesn't wait for the first flag configuration.
            // Until the provider is ready, every flag keeps its code default
            // (the static ENABLE_* provider is ready immediately).
            openFeatureAPI.setProvider(provider);
        }

        return openFeatureAPI;
    }
}
