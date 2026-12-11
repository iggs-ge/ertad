import { answersItself, useCases, useOverview } from '../../api/admin'
import { useSession } from '../../api/account'
import { RangeChoice, useRange } from '../../components/supplier/RangeChoice'
import { ButtonLink, cellClass, Due, EmptyState, Loaded, Notice, numberCellClass, Page, Section, Sum, Table } from '../../components/ui'
import type { Overview } from '../../api/types'
import { day, money, number, percent } from '../../lib/format'
import { NameBars, WeekBars } from '../../components/charts'
import { periodText } from '../../components/work'
import { stopReason } from '../../lib/labels'

/** First row: what the owner's marketing is about. The rest of the numbers follow under "Numbers". */
const firstKeys: Overview['numbers'][number]['key'][] = ['saved', 'householdsWithOrder']
/** The bids explain most stops (no valid bid), so they stand beside "Why groups stopped", not among the other numbers. */
const causeKeys: Overview['numbers'][number]['key'][] = ['bidsPerAuction', 'priceListBidsPerAuction']
/** Said in the hint of "Why groups stopped", so not again under "Numbers". */
const saidAbove: Overview['numbers'][number]['key'][] = [...causeKeys, 'groupsStopped']

/** /admin: PRODUCT.md A-1. Each number says how it is counted. */
export default function OverviewPage() {
  const range = useRange()
  const query = useOverview({ from: range.from, to: range.to })
  const today = useSession().data?.today
  const all = useCases().data ?? []
  // Only what waits for the admin leads; what the rules answer by themselves is counted apart, so "need you" is not more work than there is.
  const itself = all.filter(answersItself).length
  const cases = all.length - itself
  const selfText = (more: string) =>
    itself === 1 ? `1 ${more}case answers itself on its date if you do nothing.` : `${itself} ${more}cases answer themselves on their dates if you do nothing.`
  return (
    <Page title="Overview">
      {cases > 0 ? (
        <Due
          title={cases === 1 ? '1 case needs you' : `${cases} cases need you`}
          action={
            <ButtonLink kind="primary" to="/admin/cases">
              See the cases
            </ButtonLink>
          }
        >
          {itself > 0 ? selfText('more ') : 'Only what the rules cannot decide comes here.'}
        </Due>
      ) : (
        itself > 0 && (
          <p className="flex flex-wrap items-center gap-x-3 gap-y-1">
            <span>{selfText('')}</span>
            <ButtonLink kind="plain" to="/admin/cases">
              See the cases
            </ButtonLink>
          </p>
        )
      )}
      <Loaded query={query}>
        {(x) => (
          <div className="space-y-8 lg:space-y-10">
            {/* P-21: the headline is revenue after the provider's fees, and it says it is a guess. It names its days beside it; the range choice follows. */}
            {/* `providerFees`, `earlyFees` and `captainRefunds` are v5: an older server sends none, then the headline is the revenue. */}
            <div className="space-y-4">
              {x.providerFees ? (
                <div>
                  <p className="text-sm font-medium text-muted">After provider fees, a guess · {periodText(x.from, x.to)}</p>
                  <p className="text-[40px] leading-tight font-semibold tabular-nums">{money(x.providerFees.afterFees)}</p>
                  <p className="max-w-[65ch] text-[15px] text-muted">
                    {money(x.revenue.total)} revenue less about {money(x.providerFees.guess)} in fees. {x.providerFees.how}
                  </p>
                  <p className="mt-2 max-w-[65ch] text-[15px]">
                    Per order paid out: <span className="font-semibold tabular-nums whitespace-nowrap">{money(x.providerFees.perOrder)}</span>
                    <span className="text-muted"> after its commission, Plus return and guessed fees, on average.</span>
                  </p>
                </div>
              ) : (
                <div>
                  <p className="text-sm font-medium text-muted">Revenue · {periodText(x.from, x.to)}</p>
                  <p className="text-[40px] leading-tight font-semibold tabular-nums">{money(x.revenue.total)}</p>
                </div>
              )}
              {today && <RangeChoice from={x.from} to={x.to} today={today} onChange={range.set} period={false} />}
            </div>
            {x.ertadOwes !== undefined && x.ertadOwes > 0 && (
              <Notice tone="warn" title={`Owed by Ertad: ${money(x.ertadOwes)}`}>
                Ertad&rsquo;s balance at the test provider is below 0. See Payments.
              </Notice>
            )}
            <div className="grid grid-cols-[minmax(0,1fr)] gap-8 lg:grid-cols-2 lg:gap-10">
              <div className="space-y-8 lg:space-y-10">
                <Section title="Ertad's revenue" hint={x.revenue.how}>
                  <Sum
                    lines={[
                      {
                        label: 'Commission',
                        value: money(x.revenue.commission),
                      },
                      {
                        label: 'Extra-win fees',
                        value: money(x.revenue.extraWinFees),
                      },
                      ...(x.revenue.earlyFees != null
                        ? [
                            {
                              label: 'Early payout fees',
                              value: money(x.revenue.earlyFees),
                            },
                          ]
                        : []),
                      {
                        label: 'Supplier plans',
                        value: money(x.revenue.plans),
                      },
                      { label: 'Plus fees', value: money(x.revenue.plusFees) },
                      {
                        label: 'Plus returns',
                        value: money(x.revenue.plusReturns),
                      },
                      {
                        label: 'Commission reversed by card disputes',
                        value: money(x.revenue.disputesReversed),
                      },
                      ...(x.revenue.captainRefunds != null
                        ? [
                            {
                              label: 'Paid by Ertad for captain misses and disputes',
                              value: money(x.revenue.captainRefunds),
                            },
                          ]
                        : []),
                      ...(x.revenue.captainPlus != null
                        ? [
                            {
                              label: 'Free Plus for captains',
                              value: money(x.revenue.captainPlus),
                            },
                          ]
                        : []),
                    ]}
                    // The headline is this total without provider fees; with them it stands here, and after fees only in the headline.
                    total={x.providerFees ? { label: 'Together', value: money(x.revenue.total) } : undefined}
                  />
                </Section>
                <Section title="Households">
                  <Numbers numbers={x.numbers.filter((n) => firstKeys.includes(n.key))} />
                </Section>
              </div>
              <Stops overview={x} />
            </div>
            {/* P-21: revenue after fees per category, the server's numbers, largest commission first. After fees leads, so it shows at 390 px before the table scrolls. */}
            {x.providerFees && (
              <Section title="After provider fees, by category" hint="Commission of the orders paid out in this time, less their Plus returns and guessed fees.">
                {x.providerFees.byCategory.length > 0 ? (
                  <Table
                    label="Revenue after provider fees per category"
                    head={[
                      { text: 'Category' },
                      { text: 'After fees', right: true },
                      { text: 'Commission', right: true },
                      { text: 'Guessed fees', right: true },
                      { text: 'Orders', right: true },
                    ]}
                  >
                    {x.providerFees.byCategory.map((c) => (
                      <tr key={c.category}>
                        <th scope="row" className={`font-normal ${cellClass}`}>
                          {c.name}
                        </th>
                        <td className={`${numberCellClass} font-semibold`}>{money(c.afterFees)}</td>
                        <td className={numberCellClass}>{money(c.commission)}</td>
                        <td className={numberCellClass}>{money(c.guess)}</td>
                        <td className={numberCellClass}>{c.orders}</td>
                      </tr>
                    ))}
                  </Table>
                ) : (
                  <EmptyState title="No order paid out in this time" />
                )}
              </Section>
            )}
            <Section title="Numbers">
              <Numbers numbers={x.numbers.filter((n) => !firstKeys.includes(n.key) && !saidAbove.includes(n.key))} columns />
            </Section>
          </div>
        )}
      </Loaded>
    </Page>
  )
}

/**
 * Decision 5 and A-1: why groups stopped leads the second column, largest reason first with its share at the bar (one hue, no key).
 * The bids that explain it stand under it, then the weeks: the largest reason against all others, and the full table folded away.
 */
function Stops({ overview: x }: { overview: Overview }) {
  const stops = x.stops.toSorted((a, b) => b.count - a.count)
  const total = stops.reduce((sum, s) => sum + s.count, 0)
  const main = stops[0]?.reason
  return (
    <div className="space-y-8 lg:space-y-10">
      <Section title="Why groups stopped" hint={total > 0 ? `${number(total)} groups stopped in this time.` : undefined}>
        {total > 0 ? (
          <NameBars
            items={stops.map((s) => ({
              name: stopReason[s.reason],
              value: s.count,
              text: `${number(s.count)} · ${percent(s.count / total)}`,
            }))}
          />
        ) : (
          <EmptyState title="No group stopped in this time" />
        )}
        <div className="mt-6">
          <Numbers numbers={x.numbers.filter((n) => causeKeys.includes(n.key))} />
        </div>
      </Section>
      {x.stopsByWeek.length > 0 && main && (
        <Section title="Stops by week" hint="Groups stopped per week, from Monday.">
          <WeekBars label="Groups stopped per week" part={stopReason[main]} rest="Other reasons" weeks={byWeek(x.stopsByWeek, main)} />
          <details className="mt-4">
            <summary className="inline-flex min-h-11 cursor-pointer items-center font-medium text-accent">Each week by reason</summary>
            <Table label="Stops by week" head={[{ text: 'Week from' }, { text: 'Reason' }, { text: 'Groups', right: true }]}>
              {x.stopsByWeek.map((s) => (
                <tr key={`${s.week}-${s.reason}`}>
                  <th scope="row" className={`font-normal whitespace-nowrap ${cellClass}`}>
                    {day(s.week)}
                  </th>
                  <td className={cellClass}>{stopReason[s.reason]}</td>
                  <td className={numberCellClass}>{s.count}</td>
                </tr>
              ))}
            </Table>
          </details>
        </Section>
      )}
    </div>
  )
}

/** Every week from the first to the last the server names, a week without stops as 0, so the columns keep the time honest. */
function byWeek(rows: Overview['stopsByWeek'], main: Overview['stopsByWeek'][number]['reason']) {
  const weeks: { week: string; part: number; rest: number }[] = []
  const sorted = rows.toSorted((a, b) => a.week.localeCompare(b.week))
  if (sorted.length === 0) return weeks
  const last = sorted[sorted.length - 1].week
  for (let week = sorted[0].week; week <= last; week = addDays(week, 7)) {
    const here = rows.filter((r) => r.week === week)
    weeks.push({
      week,
      part: here.filter((r) => r.reason === main).reduce((n, r) => n + r.count, 0),
      rest: here.filter((r) => r.reason !== main).reduce((n, r) => n + r.count, 0),
    })
  }
  return weeks
}

const addDays = (value: string, days: number) => new Date(Date.parse(`${value}T00:00:00Z`) + days * 86_400_000).toISOString().slice(0, 10)

/** Facts on the canvas, not cards: nothing here opens (DESIGN 4). Each number says how it is counted. */
function Numbers({ numbers, columns = false }: { numbers: Overview['numbers']; columns?: boolean }) {
  return (
    <dl className={`grid gap-x-10 border-t border-line ${columns ? 'lg:grid-cols-2' : ''}`}>
      {numbers.map((n) => (
        <div key={n.key} className="flex items-baseline justify-between gap-4 border-b border-line py-3">
          <dt className="min-w-0">
            <span className="block font-medium">{n.label}</span>
            <span className="block text-sm text-muted">{n.how}</span>
          </dt>
          <dd className="shrink-0 text-xl font-semibold tabular-nums">{n.unit === 'money' ? money(n.value) : number(n.value, 1)}</dd>
        </div>
      ))}
    </dl>
  )
}
