import { useForecast } from '../../api/supplier'
import { ForecastRanges } from '../../components/supplier/ForecastRanges'
import { ButtonLink, EmptyState, Loaded, Notice, Page, RowList, rowClass } from '../../components/ui'

/**
 * /supplier/forecast: PRODUCT.md S-10, TECHNICAL 15.2. Pro: the next 4 weeks per product and area as ranges. Free: next week's high
 * with "Pro shows 4 weeks with a range". From subscriptions and the last rounds only; never a household.
 */
export default function ForecastPage() {
  const query = useForecast()
  return (
    <Page title="Demand ahead" lead={query.data?.note} back={{ to: '/supplier', label: 'Auctions' }}>
      <Loaded query={query}>
        {(f) => (
          <div className="space-y-6">
            {f.upsell && (
              <Notice title={f.upsell} actions={<ButtonLink to="/supplier/profile#plan">See Pro</ButtonLink>}>
                Plan your stock and your team a month ahead, from the subscriptions households keep.
              </Notice>
            )}
            {f.rows.length === 0 ? (
              <EmptyState title="Nothing to forecast yet">
                No subscriptions or past rounds in your categories and areas yet. As households subscribe, their weeks show here.
              </EmptyState>
            ) : (
              <RowList>
                {f.rows.map((r) => (
                  <li key={`${r.product.id}-${r.areaName}-${r.place ?? ''}`} className={`space-y-3 ${rowClass}`}>
                    <p>
                      <span className="text-lg font-semibold">{r.product.name}</span>
                      <span className="block text-sm text-muted">{r.place ? `${r.place}, ${r.areaName}` : r.areaName}</span>
                    </p>
                    {f.pro ? <ForecastRanges weeks={r.weeks} unit={r.product.unit} /> : <p className="text-xl font-semibold tabular-nums">{r.weeks[0]?.text}</p>}
                  </li>
                ))}
              </RowList>
            )}
            <p className="text-sm text-muted">A forecast, not an order: households can still change their subscriptions, and only an auction binds.</p>
          </div>
        )}
      </Loaded>
    </Page>
  )
}
