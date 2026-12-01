import { OpenFeature, Provider } from "@openfeature/server-sdk"
import { DynatraceProvider } from "@dynatrace/openfeature-provider-node"
import { logger } from "./logger"

export const SDK_KEY_ENV = "DT_FM_SDK_KEY"
const CONFIG_ORIGIN_ENV = "DT_FM_CONFIG_ORIGIN"
const METRICS_ORIGIN_ENV = "DT_FM_METRICS_ORIGIN"

function nonBlank(value: string | undefined): string | undefined {
    const trimmed = value?.trim()
    return trimmed ? trimmed : undefined
}

/**
 * Creates the Dynatrace Feature Management provider from the environment, or
 * returns undefined when no SDK key is configured or the configuration is
 * invalid (every flag then keeps its code default).
 */
export function createFeatureManagementProvider(
    env: NodeJS.ProcessEnv
): Provider | undefined {
    const sdkKey = nonBlank(env[SDK_KEY_ENV])
    if (sdkKey === undefined) {
        logger.info(
            `${SDK_KEY_ENV} not set; feature flags use their code defaults (all problem patterns off)`
        )
        return undefined
    }
    try {
        return new DynatraceProvider(sdkKey, {
            configOrigin: nonBlank(env[CONFIG_ORIGIN_ENV]),
            metricsOrigin: nonBlank(env[METRICS_ORIGIN_ENV]),
        })
    } catch (error) {
        // A malformed key or origin must not stop the service from starting.
        logger.error(
            `Invalid Feature Management configuration (${SDK_KEY_ENV} or origin); feature flags use their code defaults (all problem patterns off)`,
            error
        )
        return undefined
    }
}

// ---------------------------------------------------------------------------
// Initialise once — import this module before anything uses the client
// ---------------------------------------------------------------------------

// Undefined when there is no SDK key or the configuration is invalid (already
// logged): every flag then keeps its code default.
const provider = createFeatureManagementProvider(process.env)
if (provider !== undefined) {
    // Non-blocking: startup doesn't wait for the first flag configuration.
    // Until the provider is ready, every flag keeps its code default.
    OpenFeature.setProvider(provider)
}

export const openFeatureClient = OpenFeature.getClient("offer-service")
