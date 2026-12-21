import "@testing-library/jest-dom/vitest"
import { render, screen } from "@testing-library/react"
import { MemoryRouter } from "react-router"
import { FormatterWrapper } from "../providers"
import InstrumentsGrid from "../../components/instrument/InstrumentsGrid"
import { Instrument } from "../../api/instrument"
import { TradingSignal } from "../../api/signal"

function instrument(id: string, code: string): Instrument {
    return {
        id,
        code,
        name: `${code} Inc`,
        description: `${code} Incorporated`,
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
}

const instruments = [
    instrument("a", "AAA"),
    instrument("b", "BBB"),
    instrument("c", "CCC"),
    instrument("d", "DDD"),
]

const SIGNAL_TEXT = /^(Buy|Hold|Sell)$/

function renderGrid(signals?: ReadonlyMap<string, TradingSignal>) {
    render(
        <MemoryRouter>
            <FormatterWrapper>
                <InstrumentsGrid instruments={instruments} signals={signals} />
            </FormatterWrapper>
        </MemoryRouter>
    )
}

function signalsFor(...signals: TradingSignal[]) {
    return new Map(signals.map((signal) => [signal.instrumentId, signal]))
}

describe("InstrumentsGrid trading signals", () => {
    test("shows each instrument's signal as a badge", () => {
        renderGrid(
            signalsFor(
                { instrumentId: "a", signal: "buy", hitRate: 0.47 },
                { instrumentId: "b", signal: "hold", hitRate: 0.5 },
                { instrumentId: "c", signal: "sell", hitRate: 0.555 }
            )
        )

        expect(
            screen.getAllByText(SIGNAL_TEXT).map((badge) => badge.textContent)
        ).toEqual(["Buy", "Hold", "Sell"])
    })

    test("puts the hit rate in the tooltip, not on the card", () => {
        renderGrid(
            signalsFor({ instrumentId: "a", signal: "buy", hitRate: 0.47 })
        )

        expect(screen.getByText("Buy").parentElement).toHaveAttribute(
            "title",
            expect.stringContaining("Hit rate 47%")
        )
        expect(screen.queryByText(/47%/)).not.toBeInTheDocument()
    })

    test("explains in the tooltip when there were no calls to score", () => {
        renderGrid(
            signalsFor({ instrumentId: "a", signal: "hold", hitRate: null })
        )

        expect(screen.getByText("Hold").parentElement).toHaveAttribute(
            "title",
            expect.stringContaining("No recent Buy or Sell calls")
        )
    })

    test("shows no badges when there are no signals", () => {
        renderGrid()

        expect(screen.queryAllByText(SIGNAL_TEXT)).toHaveLength(0)
    })
})
