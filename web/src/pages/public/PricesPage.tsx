import { useState } from 'react'
import { usePrices } from '../../api/account'
import type { PricesPage as Prices } from '../../api/types'
import { PriceBars } from '../../components/charts'
import { SelectField } from '../../components/forms'
import { ButtonLink, EmptyState, Loaded, Page } from '../../components/ui'
import { day } from '../../lib/format'

/** /prices: PRODUCT.md M-16. What neighbours paid last week against dated shop prices, per area. Public, no names. */
export default function PricesPage() {
  const [areaId, setAreaId] = useState<number | undefined>(undefined)
  const prices = usePrices(areaId)
  return (
    <Page title="Last week’s prices" lead="What households paid together, beside the shop price of the same day." narrow>
      <Loaded query={prices}>{(x) => <Content page={x} onArea={setAreaId} />}</Loaded>
    </Page>
  )
}

function Content({ page, onArea }: { page: Prices; onArea: (id: number) => void }) {
  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        {page.areas.length > 1 && (
          <div className="w-60">
            <SelectField label="Area" value={String(page.areaId)} onChange={(x) => onArea(Number(x))} options={page.areas.map((a) => ({ value: String(a.id), label: a.name }))} />
          </div>
        )}
        <p className="text-[15px] text-muted">
          {day(page.week.from)} to {day(page.week.to)}
        </p>
      </div>
      {page.rows.length === 0 ? (
        <EmptyState
          title="No prices to show for last week"
          action={
            <ButtonLink kind="primary" to="/start">
              Start buying together
            </ButtonLink>
          }
        >
          {page.empty ?? 'A product shows once 3 or more households bought it.'}
        </EmptyState>
      ) : (
        <PriceBars rows={page.rows} />
      )}
    </div>
  )
}
