import {
    InMemoryFlagConfiguration,
    TypedInMemoryProvider,
} from "@openfeature/server-sdk"
import { logger } from "./logger"

// Static flag values for deployments without Dynatrace Feature Management: each
// problem-pattern flag is read once at startup from its ENABLE_* environment
// variable. Every flag-reading service reads all seven, so a deployment can set
// them once for all services.
export const ENV_FLAG_VARIABLES: Readonly<Record<string, string>> = {
    db_not_responding: "ENABLE_DB_NOT_RESPONDING",
    ergo_aggregator_slowdown: "ENABLE_ERGO_AGGREGATOR_SLOWDOWN",
    factory_crisis: "ENABLE_FACTORY_CRISIS",
    high_cpu_usage: "ENABLE_HIGH_CPU_USAGE",
    credit_card_meltdown: "ENABLE_CREDIT_CARD_MELTDOWN",
    credit_card_memory_leak: "ENABLE_CREDIT_CARD_MEMORY_LEAK",
    credit_card_validation: "ENABLE_CREDIT_CARD_VALIDATION",
}

type OnOff = Record<"on" | "off", boolean>

/**
 * Reads every flag's ENABLE_* value. Unset counts as false; anything other
 * than "true" or "false" (case-insensitive) is logged and counts as false.
 */
export function readEnvFlags(env: NodeJS.ProcessEnv): Record<string, boolean> {
    const values: Record<string, boolean> = {}
    for (const [key, variable] of Object.entries(ENV_FLAG_VARIABLES)) {
        const raw = env[variable]?.trim() ?? ""
        const normalized = raw.toLowerCase()
        if (normalized === "" || normalized === "false") {
            values[key] = false
        } else if (normalized === "true") {
            values[key] = true
        } else {
            logger.warn(
                `${variable}=${raw} is not true or false; flag ${key} is off`
            )
            values[key] = false
        }
    }
    return values
}

/** Builds an in-memory provider that serves the given static flag values. */
export function createEnvProvider(
    values: Record<string, boolean>
): TypedInMemoryProvider<Record<string, OnOff>> {
    const flags: InMemoryFlagConfiguration<Record<string, OnOff>> = {}
    for (const [key, enabled] of Object.entries(values)) {
        flags[key] = {
            variants: { on: true, off: false },
            defaultVariant: enabled ? "on" : "off",
            disabled: false,
        }
    }
    return new TypedInMemoryProvider(flags)
}

/** The ENABLE_* variables set to true, for log messages. */
export function enabledVariables(values: Record<string, boolean>): string {
    return Object.entries(values)
        .filter(([, enabled]) => enabled)
        .map(([key]) => ENV_FLAG_VARIABLES[key])
        .join(", ")
}
