import { useEffect, useRef } from "react"
import {
    FLAGS_CHANGED_EVENT,
    flagEventsUrl,
    parseChangedFlags,
} from "../api/featureFlags"

/**
 * Calls `onChange` when Feature Management reports a change to `flagKey`, while the
 * calling component is mounted. Uses the broker's server-sent event stream; the
 * browser reconnects on its own after a dropped connection. Without Feature Management
 * the broker answers 204 and the browser closes the stream for good, so nothing fires.
 */
export function useFlagChanges(flagKey: string, onChange: () => void) {
    const latestOnChange = useRef(onChange)
    useEffect(() => {
        latestOnChange.current = onChange
    }, [onChange])

    useEffect(() => {
        // Not available in every environment (for example jsdom in tests).
        if (typeof EventSource === "undefined") {
            return
        }
        const source = new EventSource(flagEventsUrl())
        const handleChange = (event: MessageEvent<string>) => {
            let flags: string[]
            try {
                flags = parseChangedFlags(event.data)
            } catch (error) {
                // Unreadable event: treat it as "some flag changed" rather than miss it.
                console.error("[flagChanges] unreadable event", error)
                flags = []
            }
            if (flags.length === 0 || flags.includes(flagKey)) {
                latestOnChange.current()
            }
        }
        source.addEventListener(FLAGS_CHANGED_EVENT, handleChange)
        return () => {
            source.removeEventListener(FLAGS_CHANGED_EVENT, handleChange)
            source.close()
        }
    }, [flagKey])
}
