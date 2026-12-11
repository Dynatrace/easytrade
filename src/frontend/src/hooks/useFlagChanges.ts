import { useEffect, useRef } from "react"
import {
    FLAGS_CHANGED_EVENT,
    FLAGS_UNSUPPORTED_EVENT,
    flagEventsUrl,
    parseChangedFlags,
} from "../api/featureFlags"

/**
 * What a change means for the flag a component listens to: `"flag"` when it changed for
 * sure, `"unknown"` when some flag changed but it isn't known which (the provider didn't
 * say, the event was unreadable, or the stream was down for a while).
 */
export type FlagChange = "flag" | "unknown"

// Delays before opening a new stream after the browser gave up on one, doubling per attempt.
export const RECONNECT_MIN_MS = 1_000
export const RECONNECT_MAX_MS = 30_000

/**
 * Calls `onChange` when Feature Management reports a change to `flagKey`, while the
 * calling component is mounted. Uses the broker's server-sent event stream.
 *
 * The browser reconnects a dropped stream on its own, and the broker reports anything
 * that changed in between. After an error answer, such as a 502 while the broker
 * restarts, the browser gives up for good; then this opens a new stream with backoff and
 * reports an `"unknown"` change once it's open. Without Feature Management the broker
 * says so and the stream is closed for good.
 */
export function useFlagChanges(
    flagKey: string,
    onChange: (change: FlagChange) => void
) {
    const latestOnChange = useRef(onChange)
    useEffect(() => {
        latestOnChange.current = onChange
    }, [onChange])

    useEffect(() => {
        // Not available in every environment (for example jsdom in tests).
        if (typeof EventSource === "undefined") {
            return
        }
        let source: EventSource
        let stopped = false
        let reconnectTimer: ReturnType<typeof setTimeout> | undefined
        let reconnectDelay = RECONNECT_MIN_MS
        // Set while a stream replaces one the browser gave up on.
        let replacing = false

        const handleChange = (event: MessageEvent<string>) => {
            let flags: string[]
            try {
                flags = parseChangedFlags(event.data)
            } catch (error) {
                // Unreadable event: treat it as "some flag changed" rather than miss it.
                console.error("[flagChanges] unreadable event", error)
                flags = []
            }
            if (flags.includes(flagKey)) {
                latestOnChange.current("flag")
            } else if (flags.length === 0) {
                latestOnChange.current("unknown")
            }
        }
        const handleOpen = () => {
            reconnectDelay = RECONNECT_MIN_MS
            if (replacing) {
                replacing = false
                // Whatever changed while no stream was open went unreported.
                latestOnChange.current("unknown")
            }
        }
        const handleError = () => {
            // While the browser retries, readyState is CONNECTING; CLOSED means it gave up.
            if (stopped || source.readyState !== EventSource.CLOSED) {
                return
            }
            replacing = true
            reconnectTimer = setTimeout(connect, reconnectDelay)
            reconnectDelay = Math.min(reconnectDelay * 2, RECONNECT_MAX_MS)
        }
        const handleUnsupported = () => {
            stopped = true
            source.close()
        }
        function connect() {
            source = new EventSource(flagEventsUrl())
            source.addEventListener(FLAGS_CHANGED_EVENT, handleChange)
            source.addEventListener(FLAGS_UNSUPPORTED_EVENT, handleUnsupported)
            source.addEventListener("open", handleOpen)
            source.addEventListener("error", handleError)
        }

        connect()
        return () => {
            stopped = true
            clearTimeout(reconnectTimer)
            source.close()
        }
    }, [flagKey])
}
