import { useParams } from 'react-router'
import type { PayerHome } from '../../api/types'
import { money } from '../../lib/format'

/** The household of a /payer/h/:householdId page. */
export const useHouseholdId = () => Number(useParams().householdId)

/** M-12.2: the month's line "sent and saved", as two numbers the server gives and its sentence. A stat pair, not a chart. */
export function MonthLine({ month }: { month: PayerHome['month'] }) {
  return (
    <section aria-label="This month" className="space-y-2">
      <dl className="flex flex-wrap gap-x-10 gap-y-2">
        <div>
          <dt className="text-sm text-muted">Sent this month</dt>
          <dd className="text-[1.75rem] leading-tight font-semibold tabular-nums">{money(month.sent)}</dd>
        </div>
        <div>
          <dt className="text-sm text-muted">Saved against shop prices</dt>
          <dd className="text-[1.75rem] leading-tight font-semibold tabular-nums text-good">{money(month.saved)}</dd>
        </div>
      </dl>
      <p className="text-[15px] text-muted">{month.text}</p>
    </section>
  )
}
