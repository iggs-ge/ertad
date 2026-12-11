import { useState } from 'react'
import { Link } from 'react-router'
import { useSavings, useSavingsLines } from '../../api/member'
import type { Category, SavingsLine, SavingsPage as Savings } from '../../api/types'
import { MonthBars, NameBars } from '../../components/charts'
import { Checkbox, SelectField } from '../../components/forms'
import { savedMonth, sinceFirst } from '../../components/member/parts'
import { Icon } from '../../components/icons'
import { ButtonLink, EmptyState, linkClass, Loaded, Page, rowClass, Section, useShowMore } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { amount, dayWithYear, money, month, unitName } from '../../lib/format'
import { categoryName } from '../../lib/labels'

/** /savings: PRODUCT.md M-9 */
export default function SavingsPage() {
  const savings = useSavings()
  return (
    <Page title="Savings" lead="Compared with dated shop prices. It counts when an order is paid out to the supplier." narrow>
      <Loaded query={savings}>{(data) => <Content savings={data} />}</Loaded>
    </Page>
  )
}

function Content({ savings }: { savings: Savings }) {
  const nothing = savings.categories.length === 0 && savings.notCompared === 0 && savings.plusReturns === 0 && savings.plusFees === 0
  return (
    <div className="space-y-8 lg:space-y-10">
      {nothing ? (
        <EmptyState
          title="Nothing saved yet"
          action={
            <ButtonLink kind="primary" to="/groups">
              See the groups
            </ButtonLink>
          }
        >
          After your first delivered order you see here what you paid less, or more, than in a shop.
        </EmptyState>
      ) : (
        <Numbers savings={savings} />
      )}
      {/* G-13: the method is there for who asks; it opens in place. */}
      <details className="group max-w-[65ch]">
        <summary className="flex min-h-11 cursor-pointer list-none items-center gap-1 text-accent [&::-webkit-details-marker]:hidden">
          How we calculate this
          <Icon name="down" className="size-4 transition-transform duration-150 group-open:rotate-180" />
        </summary>
        <div className="space-y-2 pt-1">
          {savings.method.map((x) => (
            <p key={x}>{x}</p>
          ))}
        </div>
      </details>
    </div>
  )
}

function Numbers({ savings }: { savings: Savings }) {
  const current = useMe().today.slice(0, 7)
  const lead = savedMonth(savings.thisMonth, savings.months, current)
  const [chosen, setChosen] = useState(lead.month)
  const [category, setCategory] = useState<Category | ''>('')
  const [all, setAll] = useState(false)
  const lines = useSavingsLines({
    ...(all ? {} : { month: chosen }),
    ...(category ? { category } : {}),
  })
  return (
    <>
      <dl className="flex flex-wrap gap-x-12 gap-y-3">
        {[
          [lead.month === current ? 'This month' : `In ${month(lead.month, true)}`, lead.saved],
          ['In total', savings.total],
        ].map(([label, value]) => (
          <div key={label}>
            <dt className="text-muted">{label}</dt>
            <dd className="text-[1.75rem] leading-tight font-semibold">{money(Number(value))}</dd>
            {/* The same total and words as Home's "Saved" row: one number, one meaning. */}
            {label === 'In total' && savings.plusFees < 0 && <dd className="text-[15px] text-muted">After Plus fees of {money(savings.plusFees)}</dd>}
          </div>
        ))}
      </dl>

      <MonthBars
        label="Saved each month"
        months={sinceFirst(savings.months).map((x) => ({
          month: x.month,
          value: x.saved,
        }))}
        chosen={chosen}
        onChoose={(x) => {
          setChosen(x)
          setAll(false)
        }}
      />
      <PlusFeeRow fees={savings.months.find((x) => x.month === chosen)?.plusFees ?? 0} chosen={chosen} />

      <Section title="Where it comes from" hint="Since the beginning.">
        <NameBars
          items={[
            ...savings.categories.map((x) => ({
              name: categoryName[x.category],
              value: x.saved,
              text: money(x.saved),
            })),
            ...(savings.plusReturns > 0
              ? [
                  {
                    name: 'Plus returns',
                    value: savings.plusReturns,
                    text: money(savings.plusReturns),
                  },
                ]
              : []),
            ...(savings.plusFees < 0
              ? [
                  {
                    name: 'Plus fees paid',
                    value: savings.plusFees,
                    text: money(savings.plusFees),
                  },
                ]
              : []),
          ]}
        />
        <div className="mt-4 space-y-1 text-[15px] text-muted">
          {savings.costMore < 0 && <p>Products that cost more than in the shop are part of these numbers: {money(savings.costMore)}.</p>}
          {savings.notCollected > 0 && (
            <p>{savings.notCollected === 1 ? '1 order was not collected. It counts no saving.' : `${savings.notCollected} orders were not collected. They count no saving.`}</p>
          )}
          {savings.notCompared > 0 && (
            <p>
              {savings.notCompared === 1 ? '1 product had no recent shop price, so it is' : `${savings.notCompared} products had no recent shop price, so they are`} not compared
              and not counted.
            </p>
          )}
        </div>
      </Section>

      <Section title="Line by line" hint={all ? 'Everything since the beginning.' : `Paid out in ${month(chosen, true)}. Choose another month in the bars above.`}>
        <div className="mb-4 flex flex-wrap items-end gap-x-6 gap-y-2">
          <div className="w-64 max-w-full">
            <SelectField<Category | ''>
              label="Category"
              value={category}
              onChange={setCategory}
              options={[
                { value: '', label: 'All, with Plus' },
                ...savings.categories.map((x) => ({
                  value: x.category,
                  label: categoryName[x.category],
                })),
              ]}
            />
          </div>
          <Checkbox checked={all} onChange={setAll}>
            All months
          </Checkbox>
        </div>
        <Loaded query={lines} rows={1}>
          {(list) =>
            list.length > 0 ? (
              <Lines lines={list} />
            ) : (
              <p className="text-muted">Nothing here{all ? '' : ` in ${month(chosen, true)}`}.</p>
            )
          }
        </Loaded>
      </Section>
    </>
  )
}

/** G-13: the first 6 lines of the month, then "Show more". */
function Lines({ lines }: { lines: SavingsLine[] }) {
  const { shown, more, list } = useShowMore(lines, 6)
  return (
    <div className="space-y-3">
      <ul ref={list} className="divide-y divide-line rounded-xl border border-line bg-surface">
        {shown.map((x, i) => (
          <li key={i} className={rowClass}>
            <LineRow line={x} />
          </li>
        ))}
      </ul>
      {more}
    </div>
  )
}

/** The bars count orders only; the Plus fee of the month is its own row, so a month is never below zero because of it. */
function PlusFeeRow({ fees, chosen }: { fees: number; chosen: string }) {
  if (fees === 0) return null
  return (
    <p className="flex justify-between gap-4 border-t border-line pt-2 text-[15px]">
      <span className="text-muted">Plus fee paid in {month(chosen, true)}, not in the bar</span>
      <span className="shrink-0 font-medium whitespace-nowrap tabular-nums">{money(fees)}</span>
    </p>
  )
}

function LineRow({ line }: { line: SavingsLine }) {
  const product = line.kind === 'order'
  return (
    <div className="flex justify-between gap-4">
      <div className="min-w-0">
        <p className="font-medium wrap-anywhere">
          {line.orderId !== null ? (
            <Link to={`/orders/${line.orderId}`} className={linkClass}>
              {line.name}
            </Link>
          ) : (
            line.name
          )}
        </p>
        <p className="text-[15px] text-muted">
          {dayWithYear(line.date)}
          {product && line.amount !== null && line.unit && line.price !== null && `, ${amount(line.amount, line.unit)} at ${money(line.price)} per ${unitName(1, line.unit)}`}
        </p>
        {product && (
          <p className="text-[15px] text-muted">
            {line.shopPrice ? `Shop ${money(line.shopPrice.price)}, ${line.shopPrice.source}, ${dayWithYear(line.shopPrice.seenOn)}` : 'No recent shop price'}
          </p>
        )}
      </div>
      <p className="shrink-0 text-right font-semibold tabular-nums">
        {line.notCollected ? (
          <span className="font-normal text-muted">Not collected</span>
        ) : line.saved === null ? (
          <span className="font-normal text-muted">Not compared</span>
        ) : product && line.saved < 0 ? (
          <span className="text-warn">costs {money(-line.saved)} more</span>
        ) : (
          money(line.saved)
        )}
      </p>
    </div>
  )
}
