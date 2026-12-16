import { useQueryClient } from "@tanstack/react-query"
import { useCallback, useEffect, useMemo } from "react"
import InstrumentsGrid from "../../components/instrument/InstrumentsGrid"
import { PageSpinner } from "../../components/PageSpinner"
import { useAuthUser } from "../../contexts/UserContext/context"
import { FlagChange, useFlagChanges } from "../../hooks/useFlagChanges"
import { useInstrumentsQuery } from "../../hooks/useInstruments"
import {
    TRADING_SIGNALS_FLAG,
    useTradingSignalsQuery,
} from "../../hooks/useTradingSignals"
import { signalKeys } from "../../utils/queryKeys"

export default function InstrumentsPage() {
    const { userId } = useAuthUser()
    const queryClient = useQueryClient()
    const { data: instruments } = useInstrumentsQuery(userId)
    // The page waits for the trading signals, so a slow trading_signals release slows
    // down the whole page. With the flag off the broker answers immediately.
    const {
        data: tradingSignals,
        isPending: signalsPending,
        error: signalsError,
    } = useTradingSignalsQuery(userId)

    // When trading_signals changes in Feature Management, reload the signals as if the
    // page had just been opened: the spinner shows for as long as the new variant takes.
    // When it's unclear which flag changed, refresh them in the background instead and
    // keep showing the current ones: it's most likely another flag.
    const reloadSignals = useCallback(
        (change: FlagChange) => {
            const queryKey = signalKeys.byUser(userId)
            void (change === "flag"
                ? queryClient.resetQueries({ queryKey })
                : queryClient.invalidateQueries({ queryKey }))
        },
        [queryClient, userId]
    )
    useFlagChanges(TRADING_SIGNALS_FLAG, reloadSignals)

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
