import { services } from "../http"

/** Server-sent event the broker sends when Feature Management flags change. */
export const FLAGS_CHANGED_EVENT = "flags-changed"

/** The broker's stream of flag changes (answers 204 without Feature Management). */
export function flagEventsUrl(): string {
    return `${services.broker()}/feature-flags/events`
}

/**
 * The changed flag keys from a flags-changed event. An empty list means the broker
 * doesn't know which flags changed, so any of them may have.
 */
export function parseChangedFlags(data: string): string[] {
    const parsed: unknown = JSON.parse(data)
    if (
        typeof parsed === "object" &&
        parsed !== null &&
        "flags" in parsed &&
        Array.isArray(parsed.flags)
    ) {
        return parsed.flags.filter(
            (flag): flag is string => typeof flag === "string"
        )
    }
    throw new Error(`Unexpected ${FLAGS_CHANGED_EVENT} data: ${data}`)
}
