import { renderHook } from "@testing-library/react"
import {
    RECONNECT_MIN_MS,
    RECONNECT_MAX_MS,
    useFlagChanges,
} from "../../hooks/useFlagChanges"
import { FakeEventSource } from "../fakeEventSource"

const FLAG = "trading_signals"

function listen() {
    const onChange = vi.fn()
    const hook = renderHook(() => useFlagChanges(FLAG, onChange))
    return { onChange, ...hook }
}

function flagsChanged(source: FakeEventSource, flags: string[]) {
    source.emit("flags-changed", JSON.stringify({ flags }))
}

describe("useFlagChanges", () => {
    beforeEach(() => {
        vi.useFakeTimers()
        FakeEventSource.reset()
        vi.stubGlobal("EventSource", FakeEventSource)
    })

    afterEach(() => {
        vi.unstubAllGlobals()
        vi.useRealTimers()
    })

    describe("reports", () => {
        test("a change to the flag as 'flag'", () => {
            const { onChange } = listen()

            flagsChanged(FakeEventSource.latest(), [FLAG])

            expect(onChange).toHaveBeenCalledWith("flag")
        })

        test("a change to unknown flags as 'unknown'", () => {
            const { onChange } = listen()

            flagsChanged(FakeEventSource.latest(), [])

            expect(onChange).toHaveBeenCalledWith("unknown")
        })

        test("an unreadable event as 'unknown'", () => {
            vi.spyOn(console, "error").mockImplementation(() => {})
            const { onChange } = listen()

            FakeEventSource.latest().emit("flags-changed", "not json")

            expect(onChange).toHaveBeenCalledWith("unknown")
        })

        test("nothing for a change to other flags", () => {
            const { onChange } = listen()

            flagsChanged(FakeEventSource.latest(), ["high_cpu_usage"])

            expect(onChange).not.toHaveBeenCalled()
        })
    })

    describe("when the browser gives up on the stream", () => {
        test("opens a new stream after a delay", () => {
            listen()

            FakeEventSource.latest().fail()
            vi.advanceTimersByTime(RECONNECT_MIN_MS)

            expect(FakeEventSource.instances).toHaveLength(2)
        })

        test("reports an unknown change once the new stream is open", () => {
            const { onChange } = listen()

            FakeEventSource.latest().fail()
            vi.advanceTimersByTime(RECONNECT_MIN_MS)
            FakeEventSource.latest().open()

            expect(onChange).toHaveBeenCalledWith("unknown")
        })

        test("waits twice as long after a second failure in a row", () => {
            listen()

            FakeEventSource.latest().fail()
            vi.advanceTimersByTime(RECONNECT_MIN_MS)
            FakeEventSource.latest().fail()
            vi.advanceTimersByTime(2 * RECONNECT_MIN_MS - 1)

            expect(FakeEventSource.instances).toHaveLength(2)
        })

        test("waits no longer than the maximum delay", () => {
            listen()

            for (let attempt = 0; attempt < 10; attempt++) {
                FakeEventSource.latest().fail()
                vi.advanceTimersByTime(RECONNECT_MAX_MS)
            }

            expect(FakeEventSource.instances).toHaveLength(11)
        })

        test("stops trying when the component unmounts", () => {
            const { unmount } = listen()

            FakeEventSource.latest().fail()
            unmount()
            vi.advanceTimersByTime(RECONNECT_MAX_MS)

            expect(FakeEventSource.instances).toHaveLength(1)
        })
    })

    test("leaves reconnecting to the browser while it retries", () => {
        const { onChange } = listen()

        FakeEventSource.latest().drop()
        vi.advanceTimersByTime(RECONNECT_MAX_MS)
        FakeEventSource.latest().open()

        expect([FakeEventSource.instances.length, onChange.mock.calls]).toEqual(
            [1, []]
        )
    })

    describe("without Feature Management", () => {
        test("closes the stream", () => {
            listen()

            FakeEventSource.latest().emit("flags-unsupported", "{}")

            expect(FakeEventSource.latest().closed).toBe(true)
        })

        test("doesn't open a new stream", () => {
            listen()

            FakeEventSource.latest().emit("flags-unsupported", "{}")
            FakeEventSource.latest().fail()
            vi.advanceTimersByTime(RECONNECT_MAX_MS)

            expect(FakeEventSource.instances).toHaveLength(1)
        })
    })

    test("closes the stream on unmount", () => {
        const { unmount } = listen()

        unmount()

        expect(FakeEventSource.latest().closed).toBe(true)
    })
})
