import { useState, type FormEvent } from 'react'
import { useDecideDispute, usePayments, useRetryPayment, useSimulateDispute } from '../../api/admin'
import type { PaymentRow, PaymentState, PaymentsPage as Payments } from '../../api/types'
import { useSession } from '../../api/account'
import type { Day, DisputeKind } from '../../api/types'
import { ChoiceCards, MoneyField, Segmented } from '../../components/forms'
import { useToast } from '../../components/toast'
import { ActionError, Actions, Button, cellClass, Dialog, EmptyState, Loaded, Notice, numberCellClass, Page, Section, Table, Tag, useShowMore } from '../../components/ui'
import { count, useFilter } from '../../components/work'
import { day, money, time } from '../../lib/format'
import { paymentKind, paymentState } from '../../lib/labels'

/**
 * /admin/payments: PRODUCT.md A-6. Every operation of the provider, newest first. Only the test provider exists.
 * Every operation is Pending first and then called outside the write lock (6.4). A failed release, move, refund, payout or answer is tried
 * again by itself (R-8); it becomes a case only after the last try. Each supplier's held account, in Ertad's books and in the provider's.
 */
export default function PaymentsPage() {
  const filter = useFilter()
  const state = (filter.get('state') || undefined) as PaymentState | undefined
  const today = useSession().data?.today
  // A-6: one day at a time, today first; Failed and Pending lead the day.
  const shown = (filter.get('day') || today) as Day | undefined
  const query = usePayments({ state, day: shown })
  return (
    <Page title="Payments" lead="Test provider: no real money, no card numbers. A failed operation is tried again by itself three times before it becomes a case.">
      <Segmented
        label="Show"
        value={state ?? 'all'}
        onChange={(x) => filter.set('state', x === 'all' ? '' : x)}
        options={[
          { value: 'all', label: 'All' },
          { value: 'pending', label: 'Pending' },
          { value: 'failed', label: 'Failed' },
          { value: 'succeeded', label: 'Succeeded' },
        ]}
      />
      <Loaded query={query}>
        {(x) => (
          <div className="space-y-6">
            {/* A-6: the server answers by day (`day`) when asked for one; without a day it sends the newest operations of every day. */}
            {x.day !== undefined && shown ? (
              <DayPicker day={shown} today={today ?? shown} onChange={(d) => filter.set('day', d === today ? '' : d)} />
            ) : (
              <p className="text-[15px] text-muted">The newest operations of every day, Failed and Pending first.</p>
            )}
            <Content page={x} filtered={state !== undefined} byDay={x.day !== undefined} />
          </div>
        )}
      </Loaded>
    </Page>
  )
}

const iso = (d: Date) => d.toISOString().slice(0, 10)
const shift = (d: Day, by: number) => iso(new Date(new Date(`${d}T12:00:00Z`).getTime() + by * 86_400_000))

/** G-16: the day of the page, one step back or forward, never after today. */
function DayPicker({ day: d, today, onChange }: { day: Day; today: Day; onChange: (day: Day) => void }) {
  return (
    <div className="grid grid-cols-2 items-center gap-2 sm:flex sm:flex-wrap" role="group" aria-label="Day">
      <Button icon="back" onClick={() => onChange(shift(d, -1))}>
        Day before
      </Button>
      {/* At 390 px the day stands above its two buttons, so neither button wraps onto a line of its own. */}
      <p className="order-first col-span-2 text-lg font-semibold sm:order-none sm:min-w-36 sm:text-center" aria-live="polite">
        {d === today ? `Today, ${day(d)}` : day(d)}
      </p>
      <Button icon="next" disabled={d >= today} onClick={() => onChange(shift(d, 1))}>
        Day after
      </Button>
      {d !== today && (
        <Button kind="plain" className="col-span-2 justify-self-start" onClick={() => onChange(today)}>
          Today
        </Button>
      )}
    </div>
  )
}

const stateOrder: Record<PaymentState, number> = { failed: 0, pending: 1, succeeded: 2 }

function Content({ page, filtered, byDay }: { page: Payments; filtered: boolean; byDay: boolean }) {
  const retry = useRetryPayment()
  const decide = useDecideDispute()
  const toast = useToast()
  const [disputing, setDisputing] = useState<PaymentRow | null>(null)
  // Failed and Pending first, then newest first as the server sends them.
  const sorted = page.rows.map((x, i) => ({ x, i })).toSorted((a, b) => stateOrder[a.x.state] - stateOrder[b.x.state] || a.i - b.i).map(({ x }) => x)
  // G-13: the newest of many days is a long table; the first 30, then "Show more". One day is short enough to show whole.
  const { shown: rows, more } = useShowMore(sorted, byDay ? sorted.length : 30)
  return (
    <div className="space-y-8 lg:space-y-10">
      <ActionError error={retry.error ?? decide.error} />
      {page.ertadOwes !== undefined && page.ertadOwes > 0 && (
        <Notice tone="warn" title={`Owed by Ertad: ${money(page.ertadOwes)}`}>
          Ertad's balance at the test provider is below 0, after early payouts and card disputes paid from it. It is covered from the next commissions.
        </Notice>
      )}
      {page.day && page.day.payouts.length > 0 && (
        <Section title={`Payouts of ${day(page.day.day)}`} hint="What each supplier got, Ertad's line (below 0 when an early payout settles), the Plus returns and early payouts.">
          <Table label="Payouts of the day" head={[{ text: 'Supplier' }, { text: 'To the supplier', right: true }, { text: 'Ertad', right: true }, { text: 'Plus returns', right: true }, { text: 'Early', right: true }]}>
            {page.day.payouts.map((p) => (
              <tr key={p.supplierName}>
                <th scope="row" className={`font-normal ${cellClass}`}>
                  {p.supplierName}
                </th>
                <td className={numberCellClass}>{money(p.supplier)}</td>
                <td className={numberCellClass}>{money(p.ertad)}</td>
                <td className={numberCellClass}>{money(p.returns)}</td>
                <td className={numberCellClass}>{money(p.early)}</td>
              </tr>
            ))}
          </Table>
        </Section>
      )}
      {rows.length > 0 ? (
        <Table label="Payments" head={[{ text: 'Operation' }, { text: 'For' }, { text: 'Amount', right: true }, { text: 'State' }, { text: 'Reference' }, { text: 'Time' }]}>
          {rows.map((x) => (
            <tr key={x.id}>
              <th scope="row" className={`min-w-32 font-normal ${cellClass}`}>
                <span className="font-medium">{paymentKind[x.kind]}</span>
                <span className="block text-muted">{x.provider}</span>
                {x.payoutDay && <span className="block text-muted">Payout of {day(x.payoutDay)}</span>}
              </th>
              <td className={`min-w-44 ${cellClass}`}>
                {x.household && <span className="block">{x.household}</span>}
                {x.supplierName && <span className="block">{x.supplierName}</span>}
                {x.orderId !== null && <span className="block text-muted">Order {x.orderId}</span>}
              </td>
              <td className={numberCellClass}>{money(x.amount)}</td>
              <td className={`min-w-48 ${cellClass}`}>
                <Tag tone={paymentState[x.state].tone}>{paymentState[x.state].label}</Tag>
                {x.error && <span className="mt-1 block text-bad">{x.error}</span>}
                {x.state === 'pending' && <span className="mt-1 block text-muted">Waiting for the provider's answer; it is asked again by itself.</span>}
                {x.state === 'failed' && <Tries tries={x.tries} next={x.nextTryAt} />}
                <div className="mt-1 flex flex-col items-start">
                  {x.canRetry && (
                    <Button
                      kind="plain"
                      className="-ml-2"
                      busy={retry.isPending && retry.variables === x.id}
                      onClick={() => retry.mutate(x.id, { onSuccess: (p) => toast({ text: p.state === 'succeeded' ? 'Done on this try' : p.state === 'pending' ? 'Sent again' : 'Failed again' }) })}
                    >
                      Try again now
                    </Button>
                  )}
                  {/* R-9, test provider only. */}
                  {x.canDispute && x.orderId !== null && (
                    <Button kind="plain" className="-ml-2" onClick={() => setDisputing(x)}>
                      Simulate a card dispute (test)
                    </Button>
                  )}
                  {x.disputeId !== null && (
                    <>
                      {/* R-10: a captain-drop dispute was decided for the supplier at once; the bank may still decide for the neighbour, paid by Ertad. */}
                      {x.disputeCaptain ? (
                        <span className="mt-1 block text-muted">Card dispute on a captain drop: decided for the supplier. If the bank decides for the household, Ertad pays it.</span>
                      ) : (
                        <>
                          <Tag tone="warn">Card dispute open</Tag>
                          <Button
                            kind="plain"
                            className="-ml-2"
                            busy={decide.isPending && decide.variables?.id === x.disputeId && decide.variables.forSupplier}
                            onClick={() => decide.mutate({ id: x.disputeId!, forSupplier: true }, { onSuccess: () => toast({ text: 'Decided for the supplier (test)' }) })}
                          >
                            Decide for the supplier (test)
                          </Button>
                        </>
                      )}
                      <Button
                        kind="plain"
                        className="-ml-2"
                        busy={decide.isPending && decide.variables?.id === x.disputeId && !decide.variables.forSupplier}
                        onClick={() =>
                          decide.mutate(
                            { id: x.disputeId!, forSupplier: false },
                            { onSuccess: () => toast({ text: x.disputeCaptain ? 'Decided for the household (test). Ertad pays it.' : 'Decided for the household (test)' }) },
                          )
                        }
                      >
                        Decide for the household (test)
                      </Button>
                    </>
                  )}
                </div>
              </td>
              <td className={`font-mono text-sm break-all ${cellClass}`}>{x.reference ?? '–'}</td>
              <td className={`whitespace-nowrap ${cellClass}`}>{time(x.at)}</td>
            </tr>
          ))}
        </Table>
      ) : byDay ? (
        <EmptyState title={filtered ? 'Nothing in this state on this day' : 'No payments on this day'}>Holds, takes, refunds and payouts appear here as they happen. Try the day before.</EmptyState>
      ) : (
        <EmptyState title={filtered ? 'Nothing in this state' : 'No payments yet'}>Holds, takes, refunds and payouts appear here as they happen.</EmptyState>
      )}
      {more}
      <Section title="Held accounts" hint="Taken money waits in each supplier's held account at the provider until its payout. Ertad's books and the provider's book should agree.">
        {page.held.length > 0 ? (
          <Table label="Held accounts" head={[{ text: 'Supplier' }, { text: "Ertad's books", right: true }, { text: 'Test provider', right: true }]}>
            {page.held.map((h) => (
              <tr key={h.supplierId}>
                <th scope="row" className={`font-normal ${cellClass}`}>
                  {h.supplierName}
                  {h.ours !== h.provider && (
                    <span className="ml-2">
                      <Tag tone="warn">Differs</Tag>
                    </span>
                  )}
                </th>
                <td className={numberCellClass}>{money(h.ours)}</td>
                <td className={numberCellClass}>{money(h.provider)}</td>
              </tr>
            ))}
          </Table>
        ) : (
          <p className="text-muted">No supplier holds money now.</p>
        )}
        <p className="mt-3 text-[15px]">
          Ertad's balance at the test provider: <strong className="font-semibold tabular-nums">{money(page.ertad)}</strong>. Commissions and covered fees, never an order's money before its payout.
        </p>
      </Section>
      {disputing && <DisputeDialog row={disputing} onClose={() => setDisputing(null)} />}
    </div>
  )
}

/** "Simulate a card dispute (test)": the test provider opens one on this taken order, for at most what it kept. */
function DisputeDialog({ row, onClose }: { row: PaymentRow; onClose: () => void }) {
  const simulate = useSimulateDispute()
  const toast = useToast()
  const [amount, setAmount] = useState<number | null>(row.amount)
  const [kind, setKind] = useState<DisputeKind | null>(null)
  function submit(e: FormEvent) {
    e.preventDefault()
    if (amount === null || kind === null || row.orderId === null) return
    simulate.mutate({ orderId: row.orderId, amount, kind }, { onSuccess: () => (toast({ text: 'Card dispute opened (test)' }), onClose()) })
  }
  return (
    <Dialog title={`Card dispute on order ${row.orderId} (test)`} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        <p>The test provider acts as the household's bank. Before payout it comes out of the order's held money; after payout the supplier owes its share.</p>
        <ChoiceCards<DisputeKind>
          label="The bank's reason"
          required
          value={kind}
          onChange={setKind}
          options={[
            { value: 'fraud', label: 'Fraud', text: 'The card holder says they did not pay. Counts against a payer.' },
            { value: 'notReceived', label: 'Not received', text: 'The household says the goods or the visit never came.' },
          ]}
        />
        <MoneyField label="Disputed amount" required value={amount} onChange={setAmount} hint={`The take was ${money(row.amount)}. The server counts at most what the order kept.`} />
        <Actions error={simulate.error}>
          <Button type="submit" kind="primary" busy={simulate.isPending} disabled={amount === null || kind === null}>
            Open the card dispute
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}

/** R-8: how often the chain was tried, and when the worker tries next. Without a next try it is a case under Cases. */
function Tries({ tries, next }: { tries: number; next: string | null }) {
  return (
    <span className="mt-1 block text-muted">
      {count(tries, 'try', 'tries')}. {next ? `Next try by itself ${time(next)}.` : 'No more tries by itself: it is under Cases.'}
    </span>
  )
}
