export type Signal = "buy" | "hold" | "sell"

export type TradingSignal = {
    instrumentId: string
    signal: Signal
    /** Share (0 to 1) of recent Buy/Sell calls that were right; null if there were none. */
    hitRate: number | null
}
