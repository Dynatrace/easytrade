import { getJson, services } from "../http"
import { TradingSignal } from "./types"
export * from "./types"

type TradingSignalsDto = {
    results: TradingSignal[]
}

/** Buy/Hold/Sell signals per instrument; empty while the feature is off. */
export async function getTradingSignals(
    accountId: string
): Promise<TradingSignal[]> {
    const { results } = await getJson<TradingSignalsDto>(
        `${services.broker()}/instrument/signals?accountId=${accountId}`
    )
    return results
}
