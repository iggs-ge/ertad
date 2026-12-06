import type { Money } from '../api/types'
import { money, month, number } from '../lib/format'

/**
 * Money for each month, as columns from one line. Each column is a button: it shows its value, and the page can open its lines.
 * A month can be below zero. Each column has its value above it in whole lari (DESIGN.md 5); the chosen month has the exact one beside the label.
 */
export function MonthBars({ label, months, chosen, onChoose }: { label: string; months: { month: string; value: Money }[]; chosen: string; onChoose: (month: string) => void }) {
  const highest = Math.max(0, ...months.map((x) => x.value))
  const lowest = Math.min(0, ...months.map((x) => x.value))
  const range = highest - lowest || 1
  const zero = (highest / range) * 100
  const value = months.find((x) => x.month === chosen)?.value
  return (
    <figure>
      <figcaption className="mb-4 flex flex-wrap items-baseline justify-between gap-x-4">
        <span className="font-medium">{label}</span>
        <span aria-live="polite" className="text-muted">
          {month(chosen, true)} <strong className="font-semibold text-ink">{value === undefined ? '' : money(value)}</strong>
        </span>
      </figcaption>
      <ul className="flex gap-0.5">
        {months.map((x) => (
          <li key={x.month} className="min-w-0 flex-1">
            <button
              type="button"
              aria-pressed={x.month === chosen}
              aria-label={`${month(x.month, true)}: ${money(x.value)}`}
              title={`${month(x.month, true)}: ${money(x.value)}`}
              onClick={() => onChoose(x.month)}
              className="group block w-full rounded-lg px-0.5 pt-1 pb-1.5 hover:bg-well aria-pressed:bg-accent-soft"
            >
              {/* The exact value is in the name of the button. */}
              <span aria-hidden="true" className={`mb-1 block text-center text-xs whitespace-nowrap tabular-nums max-sm:text-[10px] ${x.month === chosen ? 'font-semibold' : 'text-muted'}`}>
                {number(Math.round(x.value) || 0)}
              </span>
              <span className="relative mx-auto block h-32 max-w-6">
                <span className="absolute inset-x-0 h-px bg-edge" style={{ top: `${zero}%` }} />
                <span
                  className={`absolute inset-x-0 ${x.value < 0 ? 'rounded-b bg-warn' : 'rounded-t bg-accent'}`}
                  style={{ top: `${((highest - Math.max(0, x.value)) / range) * 100}%`, height: `${(Math.abs(x.value) / range) * 100}%` }}
                />
              </span>
              <span className={`mt-1.5 block text-center text-xs max-sm:text-[11px] ${x.month === chosen ? 'font-semibold' : 'text-muted'}`}>{month(x.month)}</span>
            </button>
          </li>
        ))}
      </ul>
    </figure>
  )
}

/** Parts of a sum, the name above its bar. Below zero the bar has the colour of a warning and the number its minus. */
export function NameBars({ items }: { items: { name: string; value: number; text: string }[] }) {
  const longest = Math.max(...items.map((x) => Math.abs(x.value)), 0) || 1
  return (
    <ul className="space-y-3.5">
      {items.map((x) => (
        <li key={x.name}>
          <p className="flex justify-between gap-4">
            <span className="min-w-0">{x.name}</span>
            <span className="font-medium tabular-nums">{x.text}</span>
          </p>
          <span aria-hidden="true" className={`mt-1 block h-2 rounded-r ${x.value < 0 ? 'bg-warn' : 'bg-accent'}`} style={{ width: `${(Math.abs(x.value) / longest) * 100}%` }} />
        </li>
      ))}
    </ul>
  )
}
