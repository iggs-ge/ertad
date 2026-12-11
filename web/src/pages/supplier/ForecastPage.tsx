import { useForecast } from '../../api/supplier'
import type { Forecast } from '../../api/types'
import { ForecastRanges, isDue } from '../../components/supplier/ForecastRanges'
import { ButtonLink, EmptyState, Loaded, Notice, Page, RowList, rowClass, Section } from '../../components/ui'
import { day } from '../../lib/format'

type Row = Forecast['rows'][number]

const where = (r: Row) => (r.place ? `${r.place}, ${r.areaName}` : r.areaName)
const rowKey = (r: Row) => `${r.product.id}-${r.areaName}-${r.place ?? ''}`
/** A row with a week of demand that is there (`isDue`) is drawn in full; a row known only from past rounds folds into the short list. */
const hasDemand = (r: Row) => r.weeks.some(isDue)

/** Every week the same numbers and sentence: drawn alone on its own scale, each bar would fill its track and read as the most demand. */
const sameEachWeek = (r: Row) =>
  r.weeks.length > 1 && r.weeks[0].high !== null && r.weeks.every((w) => w.low === r.weeks[0].low && w.high === r.weeks[0].high && w.text === r.weeks[0].text)

/**
 * One range for a past-rounds row under its own heading (5.1 review: joined week texts read as "Nothing due; A few households"): the week with the
 * highest number, without the repeated ", from past rounds"; with no number, the server's sentence of a week below the household minimum, else the first.
 */
function pastText(r: Row) {
  const top = r.weeks.filter((w) => w.high !== null && w.high > 0).toSorted((x, y) => (y.high ?? 0) - (x.high ?? 0))[0]
  const week = top ?? r.weeks.find((w) => w.high === null) ?? r.weeks[0]
  return week?.text.replace(/, from past rounds$/, '') ?? ''
}

/**
 * /supplier/forecast: PRODUCT.md S-10, TECHNICAL 15.2. Pro: the next 4 weeks per product and area as ranges. Free: next week's high
 * with "Pro shows 4 weeks with a range". From subscriptions and the last rounds only; never a household. Products with subscriptions
 * due come first, in full; those known only from past rounds fold into one short list under them.
 */
export default function ForecastPage() {
  const query = useForecast()
  return (
    <Page title="Demand ahead" lead={query.data?.note} back={{ to: '/supplier', label: 'Auctions' }}>
      <Loaded query={query}>
        {(f) => {
          const due = f.rows.filter(hasDemand)
          const past = f.rows.filter((r) => !hasDemand(r))
          // One scale per unit over the drawn products (dataviz: comparable bars), so a small product does not fill its track.
          const scale = (unit: Row['product']['unit']) => Math.max(0, ...due.filter((r) => r.product.unit === unit).flatMap((r) => r.weeks.map((w) => w.high ?? 0)))
          // A product alone in its unit with the same weeks has nothing to compare: one line instead of full bars (5.1 findings).
          const flat = (r: Row) => sameEachWeek(r) && due.filter((x) => x.product.unit === r.product.unit).length === 1
          return (
            <div className="space-y-8">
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
                <>
                  {due.length > 0 && (
                    <RowList>
                      {due.map((r) => (
                        <li key={rowKey(r)} className={`space-y-3 ${rowClass}`}>
                          <p>
                            <span className="text-lg font-semibold wrap-anywhere">{r.product.name}</span>
                            <span className="block text-sm text-muted">{where(r)}</span>
                          </p>
                          {f.pro && flat(r) ? (
                            <p className="text-[15px] tabular-nums">
                              Each of the next {r.weeks.length} weeks from {day(r.weeks[0].week)}: {r.weeks[0].text}
                            </p>
                          ) : f.pro ? (
                            <ForecastRanges weeks={r.weeks} unit={r.product.unit} scale={scale(r.product.unit)} />
                          ) : (
                            <p className="text-xl font-semibold tabular-nums">{r.weeks[0]?.text}</p>
                          )}
                        </li>
                      ))}
                    </RowList>
                  )}
                  {past.length > 0 && (
                    <Section
                      title={due.length > 0 ? 'Also seen in past rounds' : 'Seen in past rounds'}
                      hint="No subscription is due for these. The range is what households bought in the last rounds."
                    >
                      <ul aria-label="Seen in past rounds" className="divide-y divide-line rounded-xl border border-line bg-surface text-[15px]">
                        {past.map((r) => (
                          <li key={rowKey(r)} className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-0.5 px-4 py-2.5 sm:px-5">
                            <span className="min-w-0 wrap-anywhere">
                              <span className="font-medium">{r.product.name}</span> <span className="text-muted">{where(r)}</span>
                            </span>
                            <span className="tabular-nums">{pastText(r)}</span>
                          </li>
                        ))}
                      </ul>
                    </Section>
                  )}
                </>
              )}
              <p className="text-sm text-muted">A forecast, not an order: only an auction binds.</p>
            </div>
          )
        }}
      </Loaded>
    </Page>
  )
}
