import type { ForecastWeek, Unit } from '../../api/types'
import { amount, day } from '../../lib/format'

/** Demand that is there in a week: a subscription due or wishes already in a coming group (5.1 findings round 3). Without either the week is a guess from past rounds. */
export const isDue = (w: ForecastWeek) => w.subscriptions > 0 || w.inGroup

const grid = 'grid grid-cols-[7rem_minmax(0,1fr)] items-center gap-x-3 sm:grid-cols-[7.5rem_minmax(0,1fr)_minmax(0,16rem)]'

/**
 * S-10, dataviz: the next weeks of one product as ranges on one scale from 0, low to high, each with the server's sentence beside it
 * ("40–55 kg, from 9 subscriptions"). One series, so no legend; the sentence is the label and the screen reader's text, and the
 * whole row is the hover target. A recessive scale under the bars names its ends. A week with too few households has no numbers
 * (G-18) and shows only its sentence, without a track; a row without any number has no scale. A week known only from past rounds
 * (no subscription due, nothing wished in a coming group) is drawn light: a guess, not demand that is due, so a range from 0 does not read as "full". `scale`: the
 * highest of every product of the page in this unit, so products of one unit share one scale and stay comparable.
 */
export function ForecastRanges({ weeks, unit, scale = 0 }: { weeks: ForecastWeek[]; unit: Unit; scale?: number }) {
  const highest = Math.max(scale, ...weeks.map((w) => w.high ?? 0))
  const top = Math.max(1, highest)
  return (
    <div className="space-y-1">
      <ol className="space-y-3" aria-label={`Weeks ahead, in ${unit}`}>
        {weeks.map((w) => (
          <li key={w.week} title={`From ${day(w.week)}: ${w.text}`} className={`${grid} gap-y-1`}>
            <span className="text-sm whitespace-nowrap text-muted">From {day(w.week)}</span>
            {w.high !== null && (
              <span aria-hidden="true" className="relative block h-3 rounded-full bg-well">
                <span
                  data-past={!isDue(w) || undefined}
                  className={`absolute inset-y-0 rounded-full ${isDue(w) ? 'bg-accent' : 'bg-accent/30'}`}
                  style={{ left: `min(${((w.low ?? 0) / top) * 100}%, calc(100% - 0.5rem))`, width: `max(0.5rem, ${((w.high - (w.low ?? 0)) / top) * 100}%)` }}
                />
              </span>
            )}
            <span className="col-start-2 text-[15px] tabular-nums sm:col-start-3">{w.text}</span>
          </li>
        ))}
      </ol>
      {highest > 0 && (
        <p aria-hidden="true" className={`${grid} text-sm text-muted tabular-nums`}>
          <span className="col-start-2 flex justify-between">
            <span>0</span>
            <span>{amount(top, unit)}</span>
          </span>
        </p>
      )}
    </div>
  )
}
