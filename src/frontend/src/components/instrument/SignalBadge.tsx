import { Signal, TradingSignal } from "../../api/signal"

const BADGES: Record<Signal, { label: string; className: string }> = {
    buy: { label: "Buy", className: "badge-success" },
    hold: { label: "Hold", className: "badge-neutral" },
    sell: { label: "Sell", className: "badge-danger" },
}

function tooltip(signal: TradingSignal) {
    if (signal.hitRate === null) {
        return "No recent Buy or Sell calls to score yet"
    }
    return `Hit rate ${Math.round(signal.hitRate * 100)}%: how often recent Buy and Sell calls were right 15 minutes later`
}

export function SignalBadge({ signal }: { signal: TradingSignal }) {
    const badge = BADGES[signal.signal]
    if (badge === undefined) {
        return null
    }
    return (
        <span
            className="signal"
            data-dt-name="Trading signal"
            title={tooltip(signal)}
        >
            <span className={`badge ${badge.className}`}>{badge.label}</span>
        </span>
    )
}
