import { useState } from 'react'
import { useSearchParams } from 'react-router'
import type { Day } from '../../api/types'
import { Segmented } from '../forms'
import { Period, periodText } from '../work'

type Range = 'days30' | 'thisMonth' | 'lastMonth' | 'days90' | 'custom'

const iso = (d: Date) => d.toISOString().slice(0, 10)
const at = (today: Day) => new Date(`${today}T12:00:00Z`)

/** The days of a named range, counted from the server's today (not a money number). */
export function rangeDays(range: Exclude<Range, 'custom'>, today: Day): { from: Day; to: Day } {
  const d = at(today)
  // The server's own default (AdminViews, SupplierViews): the last 30 days with today.
  if (range === 'days30') return { from: iso(new Date(d.getTime() - 29 * 86_400_000)), to: today }
  if (range === 'thisMonth') return { from: `${today.slice(0, 7)}-01`, to: today }
  if (range === 'lastMonth') {
    const first = new Date(Date.UTC(d.getUTCFullYear(), d.getUTCMonth() - 1, 1))
    const last = new Date(Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), 0))
    return { from: iso(first), to: iso(last) }
  }
  return { from: iso(new Date(d.getTime() - 89 * 86_400_000)), to: today }
}

function rangeOf(from: Day, to: Day, today: Day): Range {
  for (const r of ['days30', 'thisMonth', 'lastMonth', 'days90'] as const) {
    const x = rangeDays(r, today)
    if (x.from === from && x.to === to) return r
  }
  return 'custom'
}

/**
 * G-16: a date range as a choice "This month, Last month, 90 days, Custom", never the browser's date field alone.
 * `from` and `to` are the days the server used; Custom opens the two fields. `period` false: the page already names the days beside its number.
 */
export function RangeChoice({
  from,
  to,
  today,
  onChange,
  period = true,
}: {
  from: Day
  to: Day
  today: Day
  onChange: (range: { from: Day; to: Day }) => void
  period?: boolean
}) {
  const shown = rangeOf(from, to, today)
  const [custom, setCustom] = useState(false)
  const value: Range = custom ? 'custom' : shown
  return (
    <div className="space-y-3">
      <Segmented<Range>
        label="Days"
        value={value}
        onChange={(r) => {
          setCustom(r === 'custom')
          if (r !== 'custom') onChange(rangeDays(r, today))
        }}
        options={[
          { value: 'days30', label: '30 days' },
          { value: 'thisMonth', label: 'This month' },
          { value: 'lastMonth', label: 'Last month' },
          { value: 'days90', label: '90 days' },
          { value: 'custom', label: 'Custom' },
        ]}
      />
      {value === 'custom' ? (
        <Period from={from} to={to} onChange={(name, d) => onChange(name === 'from' ? { from: d, to } : { from, to: d })} />
      ) : (
        period && <p className="text-[15px] text-muted">{periodText(from, to)}</p>
      )}
    </div>
  )
}

/** The `from` and `to` of the address, set together in one step (two separate sets would lose the first). */
export function useRange() {
  const [params, setParams] = useSearchParams()
  return {
    from: params.get('from') || undefined,
    to: params.get('to') || undefined,
    set: ({ from, to }: { from: Day; to: Day }) =>
      setParams(
        (old) => {
          const next = new URLSearchParams(old)
          next.set('from', from)
          next.set('to', to)
          return next
        },
        { replace: true },
      ),
  }
}
