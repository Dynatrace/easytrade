import { useEffect, useMemo } from "react"
import InstrumentsGrid from "../../components/instrument/InstrumentsGrid"
import { PageSpinner } from "../../components/PageSpinner"
import { useAuthUser } from "../../contexts/UserContext/context"
import { useInstrumentsQuery } from "../../hooks/useInstruments"
import { useTradingSignalsQuery } from "../../hooks/useTradingSignals"

export default function InstrumentsPage() {
    const { userId } = useAuthUser()
    const { data: instruments } = useInstrumentsQuery(userId)
    // The page waits for the trading signals, so a slow trading_signals release slows
    // down the whole page. With the flag off the broker answers immediately.
    const {
        data: tradingSignals,
        isPending: signalsPending,
        error: signalsError,
    } = useTradingSignalsQuery(userId)

    useEffect(() => {
        if (signalsError) {
            console.error("[tradingSignals] failed", signalsError)
        }
    }, [signalsError])

    const signals = useMemo(
        () =>
            new Map(
                (tradingSignals ?? []).map((signal) => [
                    signal.instrumentId,
                    signal,
                ])
            ),
        [tradingSignals]
    )

    if (instruments === undefined || signalsPending) {
        return <PageSpinner />
    }

    return (
        <div>
            <div className="page-header">
                <h2>Instruments</h2>
            </div>
            <InstrumentsGrid instruments={instruments} signals={signals} />
        </div>
    )
}
