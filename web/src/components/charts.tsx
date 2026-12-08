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

/**
 * M-16: paid against the shop, per product. One hue: the track is the shop price, the fill is what neighbours paid, so a shorter fill is the
 * saving. Values are written in ink beside the name, never in the bar's colour; a row without a shop price shows only what was paid.
 */
export function PriceBars({ rows }: { rows: { product: { id: number; name: string; unit: string }; paid: Money; shopPrice: { price: Money } | null; percentLess: number | null; households: number }[] }) {
  return (
    <figure>
      <figcaption className="mb-4 flex flex-wrap gap-x-5 gap-y-1 text-[15px] text-muted">
        <span className="flex items-center gap-2">
          <span aria-hidden="true" className="inline-block h-2.5 w-5 rounded-sm bg-accent" />
          Paid together
        </span>
        <span className="flex items-center gap-2">
          <span aria-hidden="true" className="inline-block h-2.5 w-5 rounded-sm bg-well outline outline-edge" />
          Shop price, same day
        </span>
      </figcaption>
      <ul className="space-y-4">
        {rows.map((x) => {
          const shop = x.shopPrice?.price ?? null
          const share = shop ? Math.min(1, x.paid / shop) : 1
          const label = `${x.product.name}: paid ${money(x.paid)} per ${x.product.unit}${shop ? `, shop ${money(shop)}` : ''}${x.percentLess !== null ? `, ${number(x.percentLess)} % less` : ''}, ${x.households} households`
          return (
            <li key={x.product.id} title={label}>
              <p className="flex flex-wrap items-baseline justify-between gap-x-4">
                <span className="font-medium">{x.product.name}</span>
                <span className="tabular-nums">
                  <strong className="font-semibold">{money(x.paid)}</strong>
                  {shop !== null && <span className="text-muted"> / shop {money(shop)}</span>}
                  <span className="text-muted"> per {x.product.unit}</span>
                </span>
              </p>
              <span aria-hidden="true" className="mt-1.5 block h-3 overflow-hidden rounded bg-well outline outline-edge">
                <span className="block h-full rounded-r bg-accent" style={{ width: `${share * 100}%` }} />
              </span>
              <p className="mt-1 text-sm text-muted">
                {x.percentLess !== null ? `${number(x.percentLess)} % less, ` : ''}
                {x.households} households
              </p>
              <span className="sr-only">{label}</span>
            </li>
          )
        })}
      </ul>
    </figure>
  )
}
