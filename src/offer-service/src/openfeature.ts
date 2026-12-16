import { OpenFeature } from "@openfeature/server-sdk"
import { createFeatureManagementProvider } from "./featureManagementProvider"

// ---------------------------------------------------------------------------
// Initialise once — import this module before anything uses the client
// ---------------------------------------------------------------------------

// Undefined when the Feature Management configuration is invalid (already
// logged): every flag then keeps its code default.
const provider = createFeatureManagementProvider(process.env)
if (provider !== undefined) {
    // Non-blocking: startup doesn't wait for the first flag configuration.
    // Until the provider is ready, every flag keeps its code default (the
    // static ENABLE_* provider is ready immediately).
    OpenFeature.setProvider(provider)
}

export const openFeatureClient = OpenFeature.getClient("offer-service")
