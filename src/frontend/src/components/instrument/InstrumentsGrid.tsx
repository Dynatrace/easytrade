import { Instrument } from "../../api/instrument"
import { TradingSignal } from "../../api/signal"
import InstrumentCard from "./InstrumentCard"

type Props = {
    instruments: Instrument[]
    /** Trading signal per instrument ID; instruments without one show no badge. */
    signals?: ReadonlyMap<string, TradingSignal>
}

export default function InstrumentsGrid({ instruments, signals }: Props) {
    return (
        <div className="instruments-grid" data-dt-features="instruments">
            {instruments.map((instrument) => (
                <InstrumentCard
                    key={instrument.id}
                    id={instrument.id}
                    code={instrument.code}
                    price={instrument.price}
                    name={instrument.name}
                    amount={instrument.amount}
                    signal={signals?.get(instrument.id)}
                />
            ))}
        </div>
    )
}
