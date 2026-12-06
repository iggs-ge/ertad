import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { useSellTerms } from '../../api/account'
import { useChoosePlan, useRemoveCard, useSupplierMoney, useSupplierOrders } from '../../api/supplier'
import type { SupplierMoney } from '../../api/types'
import { useToast } from '../../components/toast'
import {
  ActionError,
  Button,
  cellClass,
  ConfirmDialog,
  EmptyState,
  Facts,
  Loaded,
  Notice,
  numberCellClass,
  Page,
  RowList,
  rowClass,
  Section,
  StatusText,
  Table,
  Tag,
} from '../../components/ui'
import { count, Period, useFilter } from '../../components/work'
import { day, money, time } from '../../lib/format'
import { planName } from '../../lib/labels'

/** /supplier/money: PRODUCT.md S-6. Per order and in total for a chosen time; the plan and its charges. */
export default function MoneyPage() {
  const filter = useFilter()
  const range = {
    from: filter.get('from') || undefined,
    to: filter.get('to') || undefined,
  }
  const query = useSupplierMoney(range)
  return (
    <Page title="Money" lead="Test payment: no real money.">
      <Loaded query={query}>
        {(x) => (
          <div className="space-y-8 lg:space-y-10">
            <Open rows={x.coming} total={x.totals.waiting} />
            <div className="space-y-2">
              <Period from={x.from} to={x.to} onChange={filter.set} />
              <p className="text-[15px] text-muted">An order counts on the day the money was taken from the households, a few days before delivery.</p>
            </div>
            <PaidOut money={x} />
            <Orders money={x} />
            <Plan money={x} />
          </div>
        )}
      </Loaded>
    </Page>
  )
}

/**
 * The payouts still to come, whatever days are chosen below (TECHNICAL.md SupplierMoney.coming), so that the first view of a month does not hide them.
 * One line per supplier order; the server's sentence of a fully handed-over order (its payout and by when) leads, the households open below it.
 * The browser adds no money together: the total is the server's (totals.waiting); an order still delivering shows only its households' payouts.
 */
function Open({ rows, total }: { rows: Row[]; total: number }) {
  const lists = useSupplierOrders().data
  const sentence = (id: number) => lists?.waitingForPayout.find((x) => x.id === id)?.status
  const groups = new Map<number, Row[]>()
  for (const o of rows) groups.set(o.supplierOrderId, [...(groups.get(o.supplierOrderId) ?? []), o])
  return (
    <Section
      title="Waiting for payout"
      hint={rows.length > 0 ? 'Every payout still to come, whatever days you choose below.' : undefined}
      actions={
        rows.length > 0 && (
          <strong className="font-semibold tabular-nums">
            {rows.some((o) => o.state === 'held') && 'at most '}
            {money(total)}
          </strong>
        )
      }
    >
      {rows.length > 0 ? (
        <RowList>
          {[...groups].map(([id, list]) => {
            const status = sentence(id)
            const first = list[0]
            return (
              <li key={id} className={rowClass}>
                <p className="flex flex-wrap items-baseline gap-x-3">
                  <Link to={`/supplier/orders/${id}`} className="font-semibold underline-offset-4 hover:underline">
                    {first.product}
                  </Link>
                  <span className="text-[15px] text-muted">
                    Delivery {day(first.day)}, {count(list.length, 'household')}
                  </span>
                </p>
                {status && (
                  <div className="mt-1">
                    <StatusText status={status} />
                  </div>
                )}
                <details className="mt-1.5">
                  <summary className="cursor-pointer text-[15px] text-accent">Per household</summary>
                  <ul className="mt-2 divide-y divide-line border-t border-line">
                    {list.map((o) => (
                      <li key={o.orderId} className="flex flex-col gap-1 py-2 text-[15px] sm:flex-row sm:items-start sm:justify-between sm:gap-4">
                        <p className="min-w-0 text-muted">
                          Order {o.orderId}.{' '}
                          {o.state === 'failed'
                            ? 'The payout failed.'
                            : o.state === 'held'
                              ? o.held
                              : o.until
                                ? `Waiting until ${time(o.until)}.`
                                : 'Waiting for the household to confirm.'}
                          {o.state === 'failed' && (
                            <>
                              {' '}
                              <Tag tone="bad">Failed</Tag>
                            </>
                          )}
                        </p>
                        <div className="tabular-nums sm:shrink-0 sm:text-right">
                          {o.payout !== null && (
                            <p className="font-medium">
                              {o.state === 'held' && 'at most '}
                              {money(o.payout)} to you
                            </p>
                          )}
                          <p className="text-muted">
                            {money(o.taken)} taken
                            {o.refunds > 0 && `, ${money(o.refunds)} refunded`}
                            {o.commission !== null && `, ${money(o.commission)} commission`}
                          </p>
                        </div>
                      </li>
                    ))}
                  </ul>
                </details>
              </li>
            )
          })}
        </RowList>
      ) : (
        <p className="text-muted">Nothing waits for a payout.</p>
      )}
    </Section>
  )
}

type Row = SupplierMoney['orders'][number]

/** Payouts made in the chosen days, whatever day the money was taken (TECHNICAL.md SupplierMoney.paidOut), so a month shows what arrived in it. */
function PaidOut({ money: x }: { money: SupplierMoney }) {
  return (
    <Section title="Paid out in these days" actions={<strong className="font-semibold tabular-nums">{money(x.paidOutTotal)}</strong>}>
      {x.paidOut.length > 0 ? (
        <RowList>
          {x.paidOut.map((o) => (
            <li key={o.orderId} className={`flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 ${rowClass}`}>
              <p className="min-w-0">
                <span className="font-medium">{o.product}</span>
                <span className="text-muted">
                  {' '}
                  order {o.orderId}, paid {o.paidAt ? time(o.paidAt) : ''}
                </span>
              </p>
              <span className="font-medium tabular-nums">{o.payout === null ? '–' : money(o.payout)}</span>
            </li>
          ))}
        </RowList>
      ) : (
        <p className="text-muted">Nothing was paid out to you in these days.</p>
      )}
    </Section>
  )
}

const OrderCell = ({ row: o }: { row: Row }) => (
  <th scope="row" className={`min-w-36 font-normal ${cellClass}`}>
    <span className="font-medium">{o.product}</span>
    <span className="block text-muted">
      {day(o.day)}, order {o.orderId}
    </span>
  </th>
)

const StateCell = ({ row: o }: { row: Row }) => (
  <td className={`min-w-40 ${cellClass}`}>
    <Tag tone={payoutState[o.state].tone}>{payoutState[o.state].label}</Tag>
    {(o.state === 'waiting' || o.state === 'held') && o.until && <span className="mt-1 block text-muted">until {time(o.until)}</span>}
    {o.state === 'paid' && o.paidAt && <span className="mt-1 block text-muted">on {time(o.paidAt)}</span>}
  </td>
)

const payoutState = {
  waiting: { label: 'Waiting', tone: 'neutral' },
  held: { label: 'Held by a problem', tone: 'warn' },
  paid: { label: 'Paid', tone: 'good' },
  refunded: { label: 'Refunded', tone: 'neutral' },
  failed: { label: 'Failed', tone: 'bad' },
} as const

function Orders({ money: x }: { money: SupplierMoney }) {
  return (
    <div className="grid grid-cols-[minmax(0,1fr)] gap-8 lg:grid-cols-[20rem_minmax(0,1fr)] lg:gap-10">
      {/* Not a sum: commission and payout are known only for orders paid out, taken and refunds for all (TECHNICAL.md SupplierMoney). */}
      <Section title="Together">
        <div className="space-y-3">
          <Facts
            items={[
              { label: 'Taken from households', value: money(x.totals.taken) },
              { label: 'Refunds', value: money(x.totals.refunds) },
              {
                label: 'Commission on orders paid out',
                value: money(x.totals.commission),
              },
              {
                label: 'Paid out for these orders',
                value: <strong className="font-semibold">{money(x.totals.payout)}</strong>,
              },
            ]}
          />
          <p className="text-[15px] text-muted">An order’s commission and payout count here once it is paid out. Until then its row shows “–”.</p>
        </div>
      </Section>
      <Section title="Per order">
        {x.orders.length > 0 ? (
          <Table
            label="Payouts per order"
            head={[
              { text: 'Order' },
              { text: 'Taken', right: true },
              { text: 'Refunds', right: true },
              { text: 'Commission', right: true },
              { text: 'Payout', right: true },
              { text: 'State' },
            ]}
          >
            {x.orders.map((o) => (
              <tr key={o.orderId}>
                <OrderCell row={o} />
                <td className={numberCellClass}>{money(o.taken)}</td>
                <td className={numberCellClass}>{o.refunds > 0 ? money(o.refunds) : '–'}</td>
                <td className={numberCellClass}>{o.commission === null ? '–' : money(o.commission)}</td>
                <td className={numberCellClass}>{o.payout === null ? '–' : money(o.payout)}</td>
                <StateCell row={o} />
              </tr>
            ))}
          </Table>
        ) : (
          <EmptyState title="No money taken in this time">Choose other days above. Orders delivered early in a month were often paid for in the month before.</EmptyState>
        )}
      </Section>
    </div>
  )
}

/** P-15: Free or Pro. Pro is charged now on the test provider's page; back to Free counts from the next period. */
function Plan({ money: x }: { money: SupplierMoney }) {
  const choose = useChoosePlan()
  const removeCard = useRemoveCard()
  const navigate = useNavigate()
  const toast = useToast()
  const [ask, setAsk] = useState<'free' | 'card' | null>(null)
  const plans = useSellTerms().data?.plans?.map((t) => t.text) ?? []
  if (!x.plansOn) {
    return (
      <Section title="Plan">
        <p>Plans are switched off: you have no limits and the normal commission, free of charge.</p>
      </Section>
    )
  }
  return (
    <Section title="Plan" actions={<Tag tone={x.plan === 'pro' ? 'good' : 'neutral'}>{planName[x.plan]}</Tag>}>
      <div className="grid grid-cols-[minmax(0,1fr)] gap-6 lg:grid-cols-2">
        <div className="space-y-3">
          {x.plan === 'free' ? (
            <>
              <ul className="max-w-[65ch] space-y-1">
                {plans.map((t) => (
                  <li key={t}>{t}</li>
                ))}
              </ul>
              <Button
                kind="primary"
                busy={choose.isPending}
                onClick={() =>
                  choose.mutate('pro', {
                    onSuccess: (answer) => answer.checkout && void navigate(answer.checkout.checkoutPath),
                  })
                }
              >
                Switch to Pro for {money(x.proFee)}
              </Button>
              <p className="text-sm text-muted">Opens the test provider. Nothing is charged before you approve there.</p>
            </>
          ) : (
            x.pro && (
              <>
                <Facts
                  items={[
                    { label: 'Fee', value: `${money(x.pro.fee)} per 30 days` },
                    { label: 'Paid until', value: time(x.pro.paidUntil) },
                    {
                      label: 'Next period',
                      value: x.pro.renews ? 'Charged at the start' : 'Free from then on',
                    },
                  ]}
                />
                {x.pro.renews && <Button onClick={() => setAsk('free')}>Back to Free from the next period</Button>}
              </>
            )
          )}
          {!ask && <ActionError error={choose.error} />}
        </div>
        <div className="space-y-3">
          <h3 className="text-lg font-semibold">Saved test payment method</h3>
          {x.card ? (
            <>
              <p>Test card, saved {day(x.card.savedAt.slice(0, 10))}. Used for the next Pro charge.</p>
              <Button onClick={() => setAsk('card')}>Remove</Button>
            </>
          ) : (
            <p className="text-muted">None. It is saved when you approve Pro.</p>
          )}
          {x.charges.length > 0 && (
            <>
              <h3 className="pt-2 text-lg font-semibold">Charges</h3>
              <ul className="divide-y divide-line border-y border-line">
                {x.charges.map((c, i) => (
                  <li key={i} className="flex justify-between gap-3 py-2 tabular-nums">
                    <span>{time(c.at)}</span>
                    <span>
                      {money(c.amount)} {c.state === 'failed' && <Tag tone="bad">Failed</Tag>}
                    </span>
                  </li>
                ))}
              </ul>
            </>
          )}
        </div>
      </div>
      {ask === 'free' && (
        <ConfirmDialog
          title="Back to Free?"
          confirm="Back to Free"
          busy={choose.isPending}
          error={choose.error}
          onClose={() => setAsk(null)}
          onConfirm={() =>
            choose.mutate('free', {
              onSuccess: () => (
                toast({
                  text: 'You go back to Free at the end of this period',
                }),
                setAsk(null)
              ),
            })
          }
        >
          <p>Pro runs until the end of the paid period. Then the limits of Free count: {plans[0] ?? 'fewer auctions and areas'}</p>
          <p>Before your next bid in a new auction you keep only the areas Free allows.</p>
        </ConfirmDialog>
      )}
      {ask === 'card' && (
        <ConfirmDialog
          title="Remove the saved test payment method?"
          confirm="Remove"
          danger
          busy={removeCard.isPending}
          error={removeCard.error}
          onClose={() => setAsk(null)}
          onConfirm={() => removeCard.mutate({}, { onSuccess: () => setAsk(null) })}
        >
          <p>The next Pro charge then fails, and you are on Free from then on.</p>
        </ConfirmDialog>
      )}
      {x.plan === 'pro' && <Notice>Your commission is 1 point lower in auctions where you first bid while on Pro.</Notice>}
    </Section>
  )
}
