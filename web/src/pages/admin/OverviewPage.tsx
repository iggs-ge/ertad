import { useOverview } from '../../api/admin'
import { useCases } from '../../api/admin'
import { ButtonLink, Due, EmptyState, Loaded, Page, Section, Sum } from '../../components/ui'
import { Period, useFilter } from '../../components/work'
import { money, number } from '../../lib/format'
import { stopReason } from '../../lib/labels'

/** /admin: PRODUCT.md A-1. Each number says how it is counted. */
export default function OverviewPage() {
  const filter = useFilter()
  const query = useOverview({
    from: filter.get('from') || undefined,
    to: filter.get('to') || undefined,
  })
  const cases = useCases().data?.length ?? 0
  return (
    <Page title="Overview">
      {cases > 0 && (
        <Due
          title={cases === 1 ? '1 case needs you' : `${cases} cases need you`}
          action={
            <ButtonLink kind="primary" to="/admin/cases">
              See the cases
            </ButtonLink>
          }
        >
          Only what the rules cannot decide comes here.
        </Due>
      )}
      <Loaded query={query}>
        {(x) => (
          <div className="space-y-8 lg:space-y-10">
            <Period from={x.from} to={x.to} onChange={filter.set} />
            <Section title="Numbers">
              {/* Facts on the canvas, not cards: nothing here opens (DESIGN 4). */}
              <dl className="grid gap-x-10 border-t border-line lg:grid-cols-2">
                {x.numbers.map((n) => (
                  <div key={n.key} className="flex items-baseline justify-between gap-4 border-b border-line py-3">
                    <dt className="min-w-0">
                      <span className="block font-medium">{n.label}</span>
                      <span className="block text-sm text-muted">{n.how}</span>
                    </dt>
                    <dd className="shrink-0 text-xl font-semibold tabular-nums">{n.unit === 'money' ? money(n.value) : number(n.value, 1)}</dd>
                  </div>
                ))}
              </dl>
            </Section>
            <div className="grid grid-cols-[minmax(0,1fr)] gap-8 lg:grid-cols-2 lg:gap-10">
              <Section title="Ertad's revenue" hint={x.revenue.how}>
                <Sum
                  lines={[
                    { label: 'Commission', value: money(x.revenue.commission) },
                    { label: 'Supplier plans', value: money(x.revenue.plans) },
                    { label: 'Plus fees', value: money(x.revenue.plusFees) },
                    {
                      label: 'Plus returns',
                      value: money(x.revenue.plusReturns),
                    },
                  ]}
                  total={{ label: 'Together', value: money(x.revenue.total) }}
                />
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
            </div>
          </div>
        )}
      </Loaded>
    </Page>
  )
}
