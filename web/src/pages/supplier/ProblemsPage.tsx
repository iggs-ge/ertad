import { useState, type FormEvent } from 'react'
import { useSession } from '../../api/account'
import { useAnswerProblem, useSupplierProblems } from '../../api/supplier'
import type { SupplierProblem } from '../../api/types'
import { NumberField } from '../../components/forms'
import { useToast } from '../../components/toast'
import { ActionError, Actions, Button, Card, ConfirmDialog, Dialog, EmptyState, Facts, Loaded, Notice, Page, Section } from '../../components/ui'
import { ReasonDialog, StateTag } from '../../components/work'
import { amount, day, money, time } from '../../lib/format'
import { problemKind, problemState } from '../../lib/labels'

/**
 * /supplier/problems: PRODUCT.md S-5. Accept, offer a part, or dispute until the deadline; without an answer the household gets the refund.
 * How a dispute is decided is the server's sentence (R-6). A household's claim count is never shown here, only the result.
 */
export default function ProblemsPage() {
  const query = useSupplierProblems()
  return (
    <Page title="Problems" lead="What households reported after a delivery. Without your answer in time, the household gets the refund by itself.">
      <Loaded query={query}>
        {(page) => {
          const open = page.rows.filter((x) => x.canAnswer)
          const rest = page.rows.filter((x) => !x.canAnswer)
          return (
            <div className="space-y-8 lg:space-y-10">
              <Notice title="How a dispute is decided">
                <p>{page.rule}</p>
                <p className="mt-1">{page.lostText}</p>
              </Notice>
              {page.rows.length === 0 ? (
                <EmptyState title="No problems">When a household reports one, it is here and in your notifications.</EmptyState>
              ) : (
                <>
                  <Section title="To answer">
                    {open.length > 0 ? (
                      <ul className="grid gap-3 lg:grid-cols-2">
                        {open.map((x) => (
                          <li key={x.id}>
                            <ProblemCard problem={x} />
                          </li>
                        ))}
                      </ul>
                    ) : (
                      <p className="text-muted">Nothing to answer.</p>
                    )}
                  </Section>
                  {rest.length > 0 && (
                    <Section title="Answered">
                      <ul className="grid gap-3 lg:grid-cols-2">
                        {rest.map((x) => (
                          <li key={x.id}>
                            <ProblemCard problem={x} />
                          </li>
                        ))}
                      </ul>
                    </Section>
                  )}
                </>
              )}
            </div>
          )
        }}
      </Loaded>
    </Page>
  )
}

function ProblemCard({ problem: x }: { problem: SupplierProblem }) {
  const answer = useAnswerProblem(x.id)
  const toast = useToast()
  const [open, setOpen] = useState<'accept' | 'part' | 'dispute' | null>(null)
  const unit = x.product.unit
  const drop = x.captainDrop
  return (
    <Card>
      <div className="flex flex-wrap items-start justify-between gap-2">
        <p className="text-lg font-semibold">
          {drop ? `Captain drop of ${day(drop.day)}` : x.product.name}: “{problemKind[x.kind]}”
        </p>
        <StateTag state={x.byTime ? { label: 'Not answered in time: refunded', tone: 'warn' } : problemState[x.state]} />
      </div>
      <p className="mt-1 text-[15px] wrap-anywhere">“{x.text}”</p>
      {/* M-13.6: one row for the drop. The neighbours were refunded by Ertad already; an accepted refund moves from the payout to Ertad. */}
      {drop && (
        <ul className="mt-3 divide-y divide-line border-y border-line text-[15px]" aria-label="Flats of this drop">
          {/* Each flat once, its orders under it (as on the handover screen); the server's order is kept (flat 5 before flat 12). */}
          {byFlat(drop.flats).map(([flat, list]) => (
            <li key={flat} className="py-2">
              {/* The server sends the flat as entered ("7"); other lists say "flat 7". */}
              <p className="font-medium first-letter:uppercase">{/^\d/.test(flat) ? `Flat ${flat}` : flat}</p>
              {list.map((f) => (
                <p key={f.orderId} className="flex flex-wrap justify-between gap-x-4">
                  <span>
                    {f.product}, {amount(f.amount, f.unit)}
                  </span>
                  <span className="text-muted tabular-nums whitespace-nowrap">{money(f.toErtad)} to Ertad</span>
                </p>
              ))}
            </li>
          ))}
        </ul>
      )}
      <div className="mt-3">
        <Facts
          items={[
            { label: 'Household', value: x.household },
            ...(drop ? [] : [{ label: 'Amount', value: amount(x.quantity, unit) }]),
            ...(x.canAnswer || x.state === 'open'
              ? [
                  {
                    label: drop ? 'To Ertad' : 'Refund',
                    value: `${money(x.refundIfAccepted)} if you accept`,
                  },
                ]
              : []),
            ...(x.state === 'accepted'
              ? [
                  {
                    label: drop ? 'To Ertad' : 'Refunded',
                    value: money(x.refundIfAccepted),
                  },
                ]
              : []),
            ...(x.canAnswer ? [{ label: 'Answer by', value: time(x.answerUntil) }] : []),
            ...(x.part
              ? [
                  {
                    label: 'Part offered',
                    value: `${amount(x.part.quantity, unit)}, refund ${money(x.part.refund)}; the household answers by ${time(x.part.until)}`,
                  },
                ]
              : []),
            ...(x.reason ? [{ label: 'Your reason', value: x.reason }] : []),
            ...(x.decision ? [{ label: 'Decision', value: x.decision }] : []),
          ]}
        />
      </div>
      {x.canAnswer && (
        <div className="mt-4 flex flex-wrap gap-2">
          <Button kind="primary" onClick={() => setOpen('accept')}>
            Accept
          </Button>
          {x.canOfferPart && <Button onClick={() => setOpen('part')}>Offer a part</Button>}
          <Button onClick={() => setOpen('dispute')}>Dispute</Button>
        </div>
      )}
      {!open && <ActionError error={answer.error} />}
      {open === 'accept' && (
        <ConfirmDialog
          title="Accept the problem?"
          confirm={drop ? `Accept: ${money(x.refundIfAccepted)} to Ertad` : `Accept and refund ${money(x.refundIfAccepted)}`}
          busy={answer.isPending}
          error={answer.error}
          onClose={() => setOpen(null)}
          onConfirm={() =>
            answer.mutate(
              { answer: 'accept', quantity: null, reason: null },
              {
                onSuccess: () => (
                  toast({
                    text: drop ? 'Accepted. It goes to Ertad from your payout.' : 'Accepted. The household gets the refund.',
                  }),
                  setOpen(null)
                ),
              },
            )
          }
        >
          {drop ? (
            <p>{drop.acceptText}</p>
          ) : (
            <p>
              The household gets {money(x.refundIfAccepted)} back for {amount(x.quantity, unit)}. It comes off your payout of this order.
            </p>
          )}
        </ConfirmDialog>
      )}
      {open === 'part' && <PartDialog problem={x} answer={answer} onClose={() => setOpen(null)} />}
      {open === 'dispute' && (
        <ReasonDialog
          title="Dispute the problem"
          label="Why you do not agree"
          hint={drop ? "The captain reads it. The rule above decides." : "The household reads it. The rule above decides."}
          confirm="Dispute"
          busy={answer.isPending}
          error={answer.error}
          onClose={() => setOpen(null)}
          onConfirm={(reason) =>
            answer.mutate(
              { answer: 'dispute', quantity: null, reason },
              {
                onSuccess: () => (toast({ text: 'Disputed. It is decided by the rule.' }), setOpen(null)),
              },
            )
          }
        />
      )}
    </Card>
  )
}

/** R-4: a smaller quantity than claimed. The household accepts in one tap or by not answering in time (G-15: the hours of the Settings); a declined part is never decided below it. */
function PartDialog({ problem: x, answer, onClose }: { problem: SupplierProblem; answer: ReturnType<typeof useAnswerProblem>; onClose: () => void }) {
  const toast = useToast()
  const unit = x.product.unit
  const [quantity, setQuantity] = useState<number | null>(null)
  const hours = useSession().data?.terms.partAnswerHours
  const within = hours ? `within ${hours} hours` : 'in time'
  function submit(e: FormEvent) {
    e.preventDefault()
    if (quantity === null) return
    answer.mutate(
      { answer: 'part', quantity, reason: null },
      {
        onSuccess: () => (toast({ text: `Part offered. The household answers ${within}.` }), onClose()),
      },
    )
  }
  return (
    <Dialog title="Offer a part" onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        <NumberField
          label="Quantity you refund"
          unit={unit}
          decimals={3}
          min={0.001}
          max={x.quantity}
          tooHigh={`At most the ${amount(x.quantity, unit)} claimed.`}
          required
          value={quantity}
          onChange={setQuantity}
          hint={`Claimed: ${amount(x.quantity, unit)}. Without an answer ${within} the household accepts it; if it declines, the rule never decides below your part.`}
        />
        <Actions error={answer.error}>
          <Button type="submit" kind="primary" busy={answer.isPending} disabled={quantity === null}>
            {quantity === null ? 'Offer the part' : `Offer ${amount(quantity, unit)}`}
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}

type DropFlat = NonNullable<SupplierProblem['captainDrop']>['flats'][number]

/** The drop's orders by flat, in the order the server sends them. */
function byFlat(flats: DropFlat[]) {
  const groups = new Map<string, DropFlat[]>()
  for (const f of flats) groups.set(f.flat, [...(groups.get(f.flat) ?? []), f])
  return [...groups.entries()]
}
