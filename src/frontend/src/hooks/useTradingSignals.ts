import { queryOptions, useQuery } from "@tanstack/react-query"
import { getTradingSignals } from "../api/signal"
import { signalKeys } from "../utils/queryKeys"

/** The Feature Management flag that releases Trading Signals. */
export const TRADING_SIGNALS_FLAG = "trading_signals"

// Not cached: every visit to the Instruments page asks the broker again, so the page
// shows the cost of the trading_signals variant each time (the app's default caches
// queries for a minute). Only a visit or a flag change (useFlagChanges) asks again,
// not switching back to the tab or the network coming back. No retries: on an error
// the page shows the instruments without signals instead of waiting for retries.
export function tradingSignalsQuery(accountId: string) {
    return queryOptions({
        queryKey: signalKeys.byUser(accountId),
        queryFn: () => getTradingSignals(accountId),
        staleTime: 0,
        gcTime: 0,
        refetchOnWindowFocus: false,
        refetchOnReconnect: false,
        retry: false,
    })
}

export function useTradingSignalsQuery(accountId: string) {
    return useQuery(tradingSignalsQuery(accountId))
}
