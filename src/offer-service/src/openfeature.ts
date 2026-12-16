import { OpenFeature, Provider } from "@openfeature/server-sdk"
import { DynatraceProvider } from "@dynatrace/openfeature-provider-node"
import { logger } from "./logger"
import {
    createEnvProvider,
    enabledVariables,
    readEnvFlags,
} from "./environmentFlags"

export const SDK_KEY_ENV = "DT_FM_SDK_KEY"
const CONFIG_ORIGIN_ENV = "DT_FM_CONFIG_ORIGIN"
const METRICS_ORIGIN_ENV = "DT_FM_METRICS_ORIGIN"

function nonBlank(value: string | undefined): string | undefined {
    const trimmed = value?.trim()
    return trimmed ? trimmed : undefined
}

/**
 * Chooses where flag values come from:
 * - SDK key set: the Dynatrace Feature Management provider (ENABLE_* variables
 *   are ignored), or undefined when the configuration is invalid (every flag
 *   then keeps its code default).
 * - No SDK key: static values from the ENABLE_* variables, read once at startup.
 */
export function createFeatureManagementProvider(
    env: NodeJS.ProcessEnv
): Provider | undefined {
    const envFlags = readEnvFlags(env)
    const enabled = enabledVariables(envFlags)

    const sdkKey = nonBlank(env[SDK_KEY_ENV])
    if (sdkKey === undefined) {
        logger.info(
            `${SDK_KEY_ENV} not set; feature flags come from ENABLE_* environment variables (enabled: ${enabled || "none"})`
        )
        return createEnvProvider(envFlags)
    }
    if (enabled) {
        logger.warn(
            `${SDK_KEY_ENV} is set, so Dynatrace Feature Management controls the flags and ${enabled} is ignored`
        )
    }
    try {
        return new DynatraceProvider(sdkKey, {
            configOrigin: nonBlank(env[CONFIG_ORIGIN_ENV]),
            metricsOrigin: nonBlank(env[METRICS_ORIGIN_ENV]),
        })
    } catch (error) {
        // A malformed key or origin must not stop the service from starting.
        // Two calls: the log format prints an error's stack instead of the message
        // passed with it, so the context would be lost in a single call.
        logger.error(
            `Invalid Feature Management configuration (${SDK_KEY_ENV} or origin); feature flags use their code defaults (all problem patterns off)`
        )
        logger.error(error)
        return undefined
    }
}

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
