import { answersItself, useCases, useOverview } from '../../api/admin'
import { useSession } from '../../api/account'
import { RangeChoice, useRange } from '../../components/supplier/RangeChoice'
import { ButtonLink, cellClass, Due, EmptyState, Loaded, Notice, numberCellClass, Page, Section, Sum, Table } from '../../components/ui'
import type { Overview } from '../../api/types'
import { day, money, number } from '../../lib/format'
import { periodText } from '../../components/work'
import { stopReason } from '../../lib/labels'

/** First row: what the owner's marketing is about. The rest of the numbers follow under "Numbers". */
const firstKeys: Overview['numbers'][number]['key'][] = ['saved', 'householdsWithOrder']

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
              <Section title="Ertad's revenue" hint={x.revenue.how}>
                <Sum
                  lines={[
                    { label: 'Commission', value: money(x.revenue.commission) },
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
                    { label: 'Supplier plans', value: money(x.revenue.plans) },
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
                            label: 'Refunds for captains not at home',
                            value: money(x.revenue.captainRefunds),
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
            <Section title="Numbers">
              <Numbers numbers={x.numbers.filter((n) => !firstKeys.includes(n.key))} columns />
            </Section>
            <Section title="Why groups stopped">
              {x.stops.length > 0 ? (
                <ul className="divide-y divide-line border-y border-line">
                  {x.stops.map((s) => (
                    <li key={s.reason} className="flex justify-between gap-4 py-2.5">
                      <span>{stopReason[s.reason]}</span>
                      <span className="tabular-nums">{s.count}</span>
                    </li>
                  ))}
                </ul>
              ) : (
                <EmptyState title="No group stopped in this time" />
              )}
            </Section>
            {/* Decision 5: which week stops groups, and why. */}
            {x.stopsByWeek.length > 0 && (
              <Section title="Stops by week" hint="Groups stopped per week (from Monday), by reason.">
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
              </Section>
            )}
          </div>
        )}
      </Loaded>
    </Page>
  )
}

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
