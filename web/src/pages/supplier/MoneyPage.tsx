import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { useConnectPayout, useEarlyPayout, usePayDebt, useSupplierMoney } from '../../api/supplier'
import type { MoneyOrder, SupplierMoney } from '../../api/types'
import { Switch } from '../../components/forms'
import { RangeChoice, useRange } from '../../components/supplier/RangeChoice'
import { useToast } from '../../components/toast'
import { ActionError, Button, cellClass, ConfirmDialog, Due, EmptyState, Facts, linkClass, Loaded, Notice, numberCellClass, Page, RowList, rowClass, Section, Table, Tag } from '../../components/ui'
import { count } from '../../components/work'
import { useMe } from '../../layouts/AppShell'
import { day, money, time } from '../../lib/format'
import { chargeKind, paymentState, planName } from '../../lib/labels'
import { v5Live } from '../../lib/v5'

/**
 * /supplier/money: PRODUCT.md S-6. Opens with one number, the next payout; then early payout, what is coming, what is owed,
 * and the chosen days by payout day. Every amount is the server's; the browser adds nothing up.
 */
export default function MoneyPage() {
  const { today } = useMe()
  const range = useRange()
  const query = useSupplierMoney({ from: range.from, to: range.to })
  return (
    <Page title="Money" lead="Test payment: no real money.">
      <Loaded query={query}>
        {(x) => (
          // Inside Loaded the spacing of Page does not reach the sections (DESIGN.md 2).
          <div className="space-y-8 lg:space-y-10">
            {x.debt ? <Debt debt={x.debt} /> : <Next money={x} />}
            {x.payoutFailed && <PayoutFailed text={x.payoutFailed} />}
            {x.proCharging && <Notice title="Charging Pro">The test provider is charging the Pro fee. This page updates by itself.</Notice>}
            {/* v5: early payout, left out while the server does not send or answer it yet. */}
            {v5Live && x.early && <Early early={x.early} />}
            <Coming money={x} />
            <Owed money={x} />
            <section aria-label="Chosen days" className="space-y-8">
              <RangeChoice
                from={x.from}
                to={x.to}
                today={today}
                onChange={range.set}
              />
              {/* `paidDays` is v5 (G-14); today's server sends the v3 `paidOut` list, drawn as one fold until then. */}
              {x.paidDays ? <PaidDays money={x} days={x.paidDays} /> : <PaidOut money={x} orders={x.paidOut ?? []} />}
              <Together money={x} />
              <AllOrders money={x} />
            </section>
            {/* S-6: the plan lives on Profile now; one line here. */}
            <p className="text-[15px] text-muted">
              Plan: {x.plansOn ? planName[x.plan] : 'plans are off'}.{' '}
              <Link to="/supplier/profile#plan" className={linkClass}>
                {x.plan === 'free' && x.plansOn ? 'Compare with Pro' : 'Your plan'}
              </Link>
              {x.plan === 'free' && x.proCompare && <span className="block">{x.proCompare}</span>}
            </p>
          </div>
        )}
      </Loaded>
    </Page>
  )
}

/** S-6: one number first, the next payout at 40 px, then what still waits on a handover or a problem. */
function Next({ money: x }: { money: SupplierMoney }) {
  const later = x.coming.find((c) => c.at === null)
  // `next` is v5 and today's server does not send it: the first dated coming payout is the same thing (`coming` is nearest first).
  const next = x.next ?? x.coming.find((c) => c.at !== null)
  return (
    <section aria-label="Next payout" className="space-y-1">
      {next?.at ? (
        <>
          <p className="text-sm text-muted">Next payout</p>
          <p className="text-[2.5rem] leading-none font-semibold tracking-[-0.02em] tabular-nums">{money(next.amount)}</p>
          <p className="text-lg">on {time(next.at)}</p>
        </>
      ) : (
        <p className="text-lg font-semibold">No payout is coming yet.</p>
      )}
      {later && <p className="pt-1 text-[15px] text-muted">Waiting on a handover or a problem: {money(later.amount)}</p>}
    </section>
  )
}

/**
 * P-22, 8.15: early payout. Before switching on, the server's example from the supplier's own last order says the fee
 * ("Paid tonight at 20:00 instead of …"). Not allowed: what is missing, and the switch rests.
 */
function Early({ early: e }: { early: NonNullable<SupplierMoney['early']> }) {
  const save = useEarlyPayout()
  const toast = useToast()
  const [asking, setAsking] = useState(false)
  return (
    <Section title="Early payout" hint={`Most of an order’s payout at 20:00 on the day of the household’s code, the rest at the normal time. Fee ${e.feePercent} % of that order’s payout.`}>
      <div className="space-y-3">
        <Switch
          checked={e.on}
          disabled={(!e.allowed && !e.on) || save.isPending}
          onChange={(on) => (on ? setAsking(true) : save.mutate(false, { onSuccess: () => toast({ text: 'Early payout is off. Orders are paid at the normal time.' }) }))}
        >
          Pay me early
        </Switch>
        {/* The fee is shown before it is switched on, not after. */}
        {!e.on && e.allowed && <p className="text-[15px]">{e.text}</p>}
        {!e.allowed && e.why && (
          <p className="text-[15px] text-muted">
            Not available yet: {e.why}.
          </p>
        )}
        {e.on && <p className="text-[15px] text-muted">Only goods confirmed by a household’s or captain’s code. Each order below says when it is not paid early.</p>}
        {!asking && <ActionError error={save.error} />}
      </div>
      {asking && (
        <ConfirmDialog
          title="Switch on early payout?"
          confirm="Switch it on"
          busy={save.isPending}
          error={save.error}
          onClose={() => setAsking(false)}
          onConfirm={() =>
            save.mutate(true, {
              onSuccess: () => {
                setAsking(false)
                toast({ text: 'Early payout is on' })
              },
            })
          }
        >
          <p>{e.text}</p>
          <p>The fee comes off the rest. If a household is refunded after an early payout, the refund comes from your held money and you owe the rest from your next payouts.</p>
        </ConfirmDialog>
      )}
    </Section>
  )
}

/** Coming payouts (S-6, P-13): one payout per day at 20:00, nearest first. Its orders are collapsed under it. */
function Coming({ money: x }: { money: SupplierMoney }) {
  return (
    <Section title="Coming payouts" hint="Paid at the first 20:00 after the report time ends." actions={x.coming.length > 0 && <strong className="font-semibold tabular-nums">{money(x.totals.waiting)}</strong>}>
      {x.coming.length > 0 ? (
        <RowList>
          {x.coming.map((c, i) => (
            <li key={c.at ?? `later-${i}`} className={rowClass}>
              <DayLine title={c.text} amount={c.amount} orders={c.orders} />
            </li>
          ))}
        </RowList>
      ) : (
        <p className="text-muted">Nothing waits for a payout. Orders appear here once households paid.</p>
      )}
    </Section>
  )
}

/** A payout day: its date, its amount, and its orders behind one tap. */
function DayLine({ title, amount, orders }: { title: string; amount: number; orders: MoneyOrder[] }) {
  return (
    <details className="group">
      <summary className="flex min-h-11 cursor-pointer list-none flex-wrap items-center justify-between gap-x-4 [&::-webkit-details-marker]:hidden">
        <span>
          <span className="font-semibold">{title}</span>
          <span className="block text-sm text-accent group-open:hidden">{count(orders.length, 'order')}: show</span>
          <span className="hidden text-sm text-accent group-open:block">{count(orders.length, 'order')}: hide</span>
        </span>
        <span className="font-semibold tabular-nums">{money(amount)}</span>
      </summary>
      <ul className="mt-2 divide-y divide-line border-t border-line">
        {orders.map((o) => (
          <OrderLine key={o.orderId} row={o} />
        ))}
      </ul>
    </details>
  )
}

/** One household order: why it waits, its early part, and its own taken, refund, card dispute and commission lines. */
function OrderLine({ row: o }: { row: MoneyOrder }) {
  return (
    <li className="flex flex-col gap-1 py-2.5 text-[15px] sm:flex-row sm:items-start sm:justify-between sm:gap-4">
      <div className="min-w-0">
        <p>
          <Link to={`/supplier/orders/${o.supplierOrderId}`} className="font-medium underline-offset-4 hover:underline">
            {o.product}
          </Link>
          <span className="text-muted">
            {' '}
            {day(o.day)}, order {o.orderId}. {waitText(o)}
          </span>
          {o.state === 'failed' && (
            <>
              {' '}
              <Tag tone="bad">Failed</Tag>
            </>
          )}
        </p>
        {o.early && <p className="text-muted">{o.early.text}</p>}
        {/* 8.15: why this order is not paid early (the cover rule, a code missing). */}
        {o.earlyText && <p className="text-muted">{o.earlyText}</p>}
      </div>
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
          {o.disputes > 0 && `, ${money(o.disputes)} card disputes`}
          {o.commission !== null && `, ${money(o.commission)} commission`}
        </p>
      </div>
    </li>
  )
}

function waitText(o: MoneyOrder) {
  if (o.state === 'failed') return o.until ? `The payout failed. Tried again by itself on ${time(o.until)}.` : 'The payout failed. Ertad looks at it.'
  if (o.state === 'held') return o.held ?? ''
  if (o.state === 'paid') return o.paidAt ? `Paid on ${time(o.paidAt)}.` : ''
  if (o.state === 'refunded') return 'Refunded to the household.'
  return o.until ? `Report time ends ${time(o.until)}.` : 'Waiting for the household’s code.'
}

/** S-6, R-8: a payout failed. The sentence is the server's; connecting again makes the next try at once. */
function PayoutFailed({ text }: { text: string }) {
  const connect = useConnectPayout()
  const navigate = useNavigate()
  return (
    <Notice
      tone="bad"
      title="A payout failed"
      actions={
        <Button kind="primary" busy={connect.isPending} onClick={() => connect.mutate({}, { onSuccess: (x) => void navigate(x.checkoutPath) })}>
          Connect payout account again
        </Button>
      }
    >
      <p>{text}</p>
      <p className="mt-1">Test payout account, no real money.</p>
      <ActionError error={connect.error} />
    </Notice>
  )
}

/** G-14: what was paid out in the chosen days, one line per payout day, its orders collapsed under it. */
function PaidDays({ money: x, days }: { money: SupplierMoney; days: NonNullable<SupplierMoney['paidDays']> }) {
  return (
    <Section title="Paid out" hint="One payout per day at 20:00. What you owed is covered from it first." actions={<strong className="font-semibold tabular-nums">{money(x.paidOutTotal)}</strong>}>
      {days.length > 0 ? (
        <RowList>
          {days.map((d) => {
            const payout = x.payouts.find((p) => p.at.slice(0, 10) === d.day)
            return (
              <li key={d.day} className={rowClass}>
                <DayLine title={day(d.day)} amount={d.total} orders={d.orders} />
                {payout && payout.covered > 0 && <p className="text-[15px] text-muted">Of it {money(payout.covered)} covered what you owed.</p>}
                {payout && payout.state !== 'succeeded' && <Tag tone={paymentState[payout.state].tone}>{paymentState[payout.state].label}</Tag>}
              </li>
            )
          })}
        </RowList>
      ) : (
        <p className="text-muted">Nothing was paid out to you in these days.</p>
      )}
    </Section>
  )
}

/** v3 shape of "Paid out" (the server sends `paidOut`, not `paidDays` yet): the orders paid out in the chosen days, one fold. */
function PaidOut({ money: x, orders }: { money: SupplierMoney; orders: MoneyOrder[] }) {
  return (
    <Section title="Paid out" hint="One payout per day at 20:00. What you owed is covered from it first." actions={<strong className="font-semibold tabular-nums">{money(x.paidOutTotal)}</strong>}>
      {orders.length > 0 ? (
        <RowList>
          <li className={rowClass}>
            <DayLine title={`${day(x.from)} to ${day(x.to)}`} amount={x.paidOutTotal} orders={orders} />
          </li>
        </RowList>
      ) : (
        <p className="text-muted">Nothing was paid out to you in these days.</p>
      )}
    </Section>
  )
}

/** R-9, P-15, P-22: extra-win fees, card disputes and early-payout settlements, covered from the next payouts. */
function Owed({ money: x }: { money: SupplierMoney }) {
  if (x.owed.length === 0) return null
  return (
    <Section title="What you owe" hint="Covered from your next payouts, card disputes first.">
      <RowList>
        {x.owed.map((o, i) => (
          <li key={`${o.at}-${i}`} className={`flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 ${rowClass}`}>
            <p className="min-w-0">
              <span className="font-medium">{o.text}</span>
              <span className="block text-sm text-muted">
                {chargeKind[o.kind]}, {time(o.at)}
                {o.covered > 0 && `. Covered so far: ${money(o.covered)}`}
              </span>
            </p>
            <span className="font-medium tabular-nums">{money(o.amount)}</span>
          </li>
        ))}
      </RowList>
    </Section>
  )
}

/** 6.6: a card-dispute or early-settle debt older than 30 days stops new bids. "Pay now" opens the test provider. */
function Debt({ debt }: { debt: NonNullable<SupplierMoney['debt']> }) {
  const pay = usePayDebt()
  const navigate = useNavigate()
  return (
    <Due
      title="Pay what you owe to bid again"
      deadline={`Owed since ${time(debt.since)}`}
      action={
        <Button kind="primary" busy={pay.isPending} onClick={() => pay.mutate(debt.chargeId, { onSuccess: (x) => void navigate(x.checkoutPath) })}>
          Pay now
        </Button>
      }
    >
      <p>
        {debt.text}: {money(debt.amount)}. Test payment: no real money.
      </p>
      <ActionError error={pay.error} />
    </Due>
  )
}

/** Not a sum of the rows: commission and payout are known only for orders paid out (TECHNICAL.md SupplierMoney). */
function Together({ money: x }: { money: SupplierMoney }) {
  return (
    <Section title="Together">
      <div className="max-w-xl [&_dd]:whitespace-nowrap">
        <Facts
          items={[
            { label: 'Taken from households', value: money(x.totals.taken) },
            { label: 'Refunds', value: money(x.totals.refunds) },
            { label: 'Card disputes', value: money(x.totals.disputes) },
            { label: 'Commission on orders paid out', value: money(x.totals.commission) },
            { label: 'Extra-win fees', value: money(x.totals.fees) },
            { label: 'Paid out for orders taken in these days', value: <strong className="font-semibold">{money(x.totals.payout)}</strong> },
          ]}
        />
      </div>
    </Section>
  )
}

const payoutState = {
  waiting: { label: 'Waiting', tone: 'neutral' },
  held: { label: 'Held by a problem', tone: 'warn' },
  paid: { label: 'Paid', tone: 'good' },
  refunded: { label: 'Refunded', tone: 'neutral' },
  failed: { label: 'Failed', tone: 'bad' },
} as const

/** Every order taken in these days, behind one tap: a table at a desk with the card disputes column. */
function AllOrders({ money: x }: { money: SupplierMoney }) {
  if (x.orders.length === 0)
    return <EmptyState title="No money taken in these days">Choose other days above. Orders delivered early in a month were often paid for in the month before.</EmptyState>
  return (
    <details className="group">
      <summary className="flex min-h-11 cursor-pointer items-center text-[15px] font-medium text-accent">Every order of these days ({x.orders.length})</summary>
      <div className="mt-3 lg:hidden">
        <RowList>
          {x.orders.map((o) => (
            <li key={o.orderId} className={rowClass}>
              <ul>
                <OrderLine row={o} />
              </ul>
            </li>
          ))}
        </RowList>
      </div>
      <div className="mt-3 max-lg:hidden">
        <Table
          label="Every order of these days"
          head={[
            { text: 'Order' },
            { text: 'Taken', right: true },
            { text: 'Refunds', right: true },
            { text: 'Card disputes', right: true },
            { text: 'Commission', right: true },
            { text: 'Payout', right: true },
            { text: 'State' },
          ]}
        >
          {x.orders.map((o) => (
            <tr key={o.orderId}>
              <th scope="row" className={`min-w-36 font-normal ${cellClass}`}>
                <span className="font-medium">{o.product}</span>
                <span className="block text-muted">
                  {day(o.day)}, order {o.orderId}
                </span>
              </th>
              <td className={numberCellClass}>{money(o.taken)}</td>
              <td className={numberCellClass}>{o.refunds > 0 ? money(o.refunds) : 'None'}</td>
              <td className={numberCellClass}>{o.disputes > 0 ? money(o.disputes) : 'None'}</td>
              <td className={numberCellClass}>{o.commission === null ? 'Not yet' : money(o.commission)}</td>
              <td className={numberCellClass}>{o.payout === null ? 'Not yet' : money(o.payout)}</td>
              <td className={`min-w-40 ${cellClass}`}>
                <Tag tone={payoutState[o.state].tone}>{payoutState[o.state].label}</Tag>
                <span className="mt-1 block text-muted">{waitText(o)}</span>
              </td>
            </tr>
          ))}
        </Table>
      </div>
    </details>
  )
}
