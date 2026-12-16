import "@testing-library/jest-dom/vitest"
import { act, render, screen, waitFor } from "@testing-library/react"
import {
    focusManager,
    onlineManager,
    QueryClient,
    QueryClientProvider,
} from "@tanstack/react-query"
import { MemoryRouter } from "react-router"
import { FormatterWrapper, UserContextWrapper } from "../providers"
import InstrumentsPage from "../../pages/protected/Instruments"
import { Instrument } from "../../api/instrument"
import { getTradingSignals, TradingSignal } from "../../api/signal"
import { instrumentKeys, userKeys } from "../../utils/queryKeys"
import { FakeEventSource } from "../fakeEventSource"

vi.mock("../../api/signal", () => ({ getTradingSignals: vi.fn() }))

const TEST_USER_ID = "1"

const instrument: Instrument = {
    id: "a",
    code: "AAA",
    name: "AAA Inc",
    description: "AAA Incorporated",
    productId: 1,
    productName: "Share",
    amount: 0,
    price: {
        timestamp: "2026-12-03T10:00:00Z",
        open: 10,
        high: 11,
        low: 9,
        close: 10.5,
    },
}

function renderPage() {
    const client = new QueryClient()
    client.setQueryData(userKeys.byId(TEST_USER_ID), {
        id: TEST_USER_ID,
        firstName: "First",
        lastName: "Last",
        email: "test@email.com",
        packageType: "1",
        address: "test address 123",
    })
    client.setQueryData(instrumentKeys.byUser(TEST_USER_ID), [instrument])
    return render(
        <QueryClientProvider client={client}>
            <UserContextWrapper>
                <MemoryRouter>
                    <FormatterWrapper>
                        <InstrumentsPage />
                    </FormatterWrapper>
                </MemoryRouter>
            </UserContextWrapper>
        </QueryClientProvider>
    )
}

describe("InstrumentsPage", () => {
    afterEach(() => {
        vi.mocked(getTradingSignals).mockReset()
    })

    test("waits for the trading signals before showing the instruments", () => {
        vi.mocked(getTradingSignals).mockReturnValue(new Promise(() => {}))

        const { container } = renderPage()

        expect(container.querySelector(".page-spinner")).toBeInTheDocument()
        expect(screen.queryByText("AAA")).not.toBeInTheDocument()
    })

    test("shows the instruments with their signals once loaded", async () => {
        const signal: TradingSignal = {
            instrumentId: "a",
            signal: "buy",
            hitRate: 0.47,
        }
        vi.mocked(getTradingSignals).mockResolvedValue([signal])

        renderPage()

        expect(await screen.findByText("Buy")).toBeInTheDocument()
    })

    test("shows the instruments without signals when the signals fail", async () => {
        vi.spyOn(console, "error").mockImplementation(() => {})
        vi.mocked(getTradingSignals).mockRejectedValue(new Error("boom"))

        renderPage()

        expect(await screen.findByText("Instruments")).toBeInTheDocument()
        expect(screen.queryByText("Buy")).not.toBeInTheDocument()
    })

    describe("when the browser comes back", () => {
        afterEach(() => {
            focusManager.setFocused(undefined)
            onlineManager.setOnline(true)
        })

        test("doesn't reload the signals when the window regains focus", async () => {
            vi.mocked(getTradingSignals).mockResolvedValue([])
            renderPage()
            await screen.findByText("Instruments")

            act(() => {
                focusManager.setFocused(false)
                focusManager.setFocused(true)
            })
            await act(() => Promise.resolve())

            expect(getTradingSignals).toHaveBeenCalledTimes(1)
        })

        test("doesn't reload the signals when the network reconnects", async () => {
            vi.mocked(getTradingSignals).mockResolvedValue([])
            renderPage()
            await screen.findByText("Instruments")

            act(() => {
                onlineManager.setOnline(false)
                onlineManager.setOnline(true)
            })
            await act(() => Promise.resolve())

            expect(getTradingSignals).toHaveBeenCalledTimes(1)
        })
    })

    describe("when a flag changes in Feature Management", () => {
        beforeEach(() => {
            FakeEventSource.reset()
            vi.stubGlobal("EventSource", FakeEventSource)
        })

        afterEach(() => {
            vi.unstubAllGlobals()
        })

        test("reloads the signals when trading_signals changes", async () => {
            vi.mocked(getTradingSignals)
                .mockResolvedValueOnce([])
                .mockResolvedValueOnce([buySignal])
            renderPage()
            await screen.findByText("Instruments")

            act(() => flagsChanged(["trading_signals"]))

            expect(await screen.findByText("Buy")).toBeInTheDocument()
        })

        test("shows the spinner while the signals reload", async () => {
            vi.mocked(getTradingSignals)
                .mockResolvedValueOnce([])
                .mockReturnValueOnce(new Promise(() => {}))
            const { container } = renderPage()
            await screen.findByText("Instruments")

            act(() => flagsChanged(["trading_signals"]))

            await waitFor(() =>
                expect(
                    container.querySelector(".page-spinner")
                ).toBeInTheDocument()
            )
        })

        test("refreshes the signals when it's unclear which flag changed", async () => {
            vi.mocked(getTradingSignals)
                .mockResolvedValueOnce([])
                .mockResolvedValueOnce([buySignal])
            renderPage()
            await screen.findByText("Instruments")

            act(() => flagsChanged([]))

            expect(await screen.findByText("Buy")).toBeInTheDocument()
        })

        test("keeps showing the instruments while refreshing after an unclear change", async () => {
            vi.mocked(getTradingSignals)
                .mockResolvedValueOnce([])
                .mockReturnValueOnce(new Promise(() => {}))
            const { container } = renderPage()
            await screen.findByText("Instruments")

            act(() => flagsChanged([]))
            await waitFor(() =>
                expect(getTradingSignals).toHaveBeenCalledTimes(2)
            )

            expect(
                container.querySelector(".page-spinner")
            ).not.toBeInTheDocument()
        })

        test("ignores changes to other flags", async () => {
            vi.mocked(getTradingSignals).mockResolvedValue([])
            renderPage()
            await screen.findByText("Instruments")

            act(() => flagsChanged(["high_cpu_usage"]))

            expect(getTradingSignals).toHaveBeenCalledTimes(1)
        })

        test("closes the stream when leaving the page", async () => {
            vi.mocked(getTradingSignals).mockResolvedValue([])
            const { unmount } = renderPage()
            await screen.findByText("Instruments")

            unmount()

            expect(FakeEventSource.instances[0].closed).toBe(true)
        })
    })
})

const buySignal: TradingSignal = {
    instrumentId: "a",
    signal: "buy",
    hitRate: 0.47,
}

function flagsChanged(flags: string[]) {
    FakeEventSource.instances[0].emit(
        "flags-changed",
        JSON.stringify({ flags })
    )
}
