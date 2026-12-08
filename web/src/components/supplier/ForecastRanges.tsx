import type { ForecastWeek, Unit } from '../../api/types'
import { day } from '../../lib/format'

/**
 * S-10, dataviz: the next weeks of one product as ranges on one scale, low to high, each with the server's sentence beside it
 * ("40–55 kg, from 9 subscriptions"). One series, so no legend; the sentence is the label and the screen reader's text.
 * A week with too few households has no numbers (G-18) and shows only its sentence.
 */
export function ForecastRanges({ weeks, unit }: { weeks: ForecastWeek[]; unit: Unit }) {
  const top = Math.max(1, ...weeks.map((w) => w.high ?? 0))
  return (
    <ol className="space-y-3" aria-label={`Weeks ahead, in ${unit}`}>
      {weeks.map((w) => (
        <li key={w.week} className="grid grid-cols-[5.5rem_minmax(0,1fr)] items-center gap-x-3 gap-y-1 sm:grid-cols-[6.5rem_minmax(0,1fr)_minmax(0,16rem)]">
          <span className="text-sm text-muted">From {day(w.week)}</span>
          <span aria-hidden="true" className="relative block h-3 rounded-full bg-well">
            {w.high !== null && (
              <span
                title={w.text}
                className="absolute inset-y-0 rounded-full bg-accent"
                style={{ left: `${((w.low ?? 0) / top) * 100}%`, width: `max(0.5rem, ${((w.high - (w.low ?? 0)) / top) * 100}%)` }}
              />
            )}
          </span>
          <span className="col-start-2 text-[15px] tabular-nums sm:col-start-3">{w.text}</span>
        </li>
      ))}
    </ol>
  )
}
