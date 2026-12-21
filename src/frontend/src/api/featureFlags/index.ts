import { services } from "../http"

/** Server-sent event the broker sends when Feature Management flags change. */
export const FLAGS_CHANGED_EVENT = "flags-changed"

/**
 * The broker's only event without Feature Management: flags can't change at runtime, so
 * there is nothing to listen for.
 */
export const FLAGS_UNSUPPORTED_EVENT = "flags-unsupported"

/** The broker's stream of flag changes. */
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
