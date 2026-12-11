import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { useAnswerPart, useCancelOrder, useGotIt, useKeepOrder, useOrder, useOwnDoor } from '../../api/member'
import type { OrderPage as Order } from '../../api/types'
import { ComparisonText } from '../../components/group'
import { AddressFields, addressInputOf, noAddress, TextField, fieldError } from '../../components/forms'
import { ProblemDialog, RateDialog, Star } from '../../components/member/OrderDialogs'
import { useMissing } from '../../components/member/autoBuy'
import { CalendarButton, TestPaymentMark } from '../../components/member/parts'
import { CollectCode } from '../../components/share'
import { StatementPart } from '../../components/supplier/Deliveries'
import { ActionError, Actions, Button, ButtonLink, buttonClass, Card, ConfirmDialog, Facts, linkClass, Loaded, Notice, Page, Section, StatusText, Tag } from '../../components/ui'
import { Icon } from '../../components/icons'
import { amount, money, time, unitName } from '../../lib/format'
import { disputeState, problemKind, problemState, refundReason, refundState } from '../../lib/labels'

/** /orders/:id: PRODUCT.md M-8.2 to M-8.7 */
export default function OrderPage() {
  const order = useOrder(Number(useParams().id))
  return (
    <Page title={order.data ? order.data.product.name : 'Order'} back={{ to: '/orders', label: 'Orders' }} narrow>
      <Loaded query={order}>{(data) => <Content order={data} />}</Loaded>
    </Page>
  )
}

/** The code is needed until the goods are handed over. */
const codeNeeded = (order: Order) => order.code !== null && (order.state === 'ordered' || order.state === 'readyForPickup' || order.state === 'nobodyHome')

const ended = (order: Order) =>
  order.state === 'paidOut' || order.state === 'refunded' || order.state === 'released' || order.state === 'notCollected' || order.state === 'confirmed'

function Content({ order }: { order: Order }) {
  const [open, setOpen] = useState<'problem' | 'rate' | 'cancel' | null>(null)
  const [problemFirst, setProblemFirst] = useState(false)
  const gotIt = useGotIt()
  const { product, delivery } = order
  const { unit } = product
  // S-9: a service order is a visit in one window; its "I did not get it" is "No one came" (S-9.4).
  const visit = order.visit ?? null
  const notGot = visit ? 'noOneCame' : 'didNotGet'
  const visitComing = order.state === 'ordered' || order.state === 'nobodyHome'
  const visitDone = visit !== null && !visitComing && visit.text.includes(visit.window.text)
  return (
    <div className="space-y-8 lg:space-y-10">
      <div className="space-y-4">
        {/* M-13.3: a captain-way order shows the neighbour's own code for the captain until it is handed on. */}
        {/* M-13.5, P-14: after the captain's role ended the order waits for "Keep it"; the captain code would send the neighbour to the wrong door. */}
        {order.captain?.handOnCode && !order.keep ? (
          <CollectCode code={order.captain.handOnCode} captainLabel={`Give it to ${order.captain.name} when you collect your order.`} />
        ) : (
          !order.captain &&
          codeNeeded(order) && (
            <div className="space-y-1">
              <CollectCode code={order.code!} visit={visit !== null} />
              {/* Decision 9: one code per drop. */}
              {order.supplierName && delivery && visit === null && <p className="text-[15px] text-muted">One code for all your {order.supplierName} orders of this delivery.</p>}
            </div>
          )
        )}
        <StatusText status={order.status} />
        {order.confirmedText && (
          <Notice tone="good" icon="check">
            {order.confirmedText}
          </Notice>
        )}
        {order.leftCode && <LeftCode left={order.leftCode} />}
        {order.dispute && (
          <Notice tone={disputeState[order.dispute.state].tone} title={disputeState[order.dispute.state].label}>
            {order.dispute.text}
          </Notice>
        )}
        {order.canGotIt && (
          <div className="space-y-2">
            {/* The second button only while the server still offers that kind (after "No one came" is reported it is not offered again). */}
            <div className={`grid gap-2 ${order.reportKinds.includes(notGot) ? 'grid-cols-2' : 'grid-cols-1 sm:max-w-xs'}`}>
              <Button kind="primary" className="min-h-12" busy={gotIt.isPending} onClick={() => gotIt.mutate(order.id)}>
                {visit ? 'Yes, the worker came' : 'Yes, I got it'}
              </Button>
              {order.reportKinds.includes(notGot) && (
                <Button
                  className="min-h-12"
                  onClick={() => {
                    setProblemFirst(true)
                    setOpen('problem')
                  }}
                >
                  {visit ? 'No one came' : 'I did not get it'}
                </Button>
              )}
            </div>
            <ActionError error={gotIt.error} />
          </div>
        )}
        {order.keep && <KeepIt order={order} keep={order.keep} />}
        {order.captain?.canOwnDoor && <OwnDoor order={order} />}
        {order.canCancel && order.cancelRefund !== null && (
          <Notice tone="warn" title="Your delivery changed" actions={<Button onClick={() => setOpen('cancel')}>Cancel and get {money(order.cancelRefund)} back</Button>}>
            {order.cancelUntil && <p>Does the new day, time or place not suit you? You can cancel until {time(order.cancelUntil)}.</p>}
          </Notice>
        )}
      </div>

      {delivery && (
        <Section title={visit ? 'Visit' : 'Delivery'}>
          <div className="space-y-3">
            {/* An ended order keeps where it was planned as history, without hours or a day to come: nobody should go there for it. */}
            {/* A visit leads with its window ("Fri 25 Dec, 10:00–14:00"): the server's delivery text of a visit is worded for the middle of a sentence. */}
            {/* After the worker came (or did not) the server's visit text is history that names the window and the worker: "Visit on Sat 19 Dec,
                10:00–14:00. Worker: Giorgi." (8.11). It stands in place of the window, so the worker's name stays and the window is said once. */}
            {visitDone ? (
              <p className={ended(order) ? 'text-muted' : 'text-lg font-semibold'}>{visit!.text}</p>
            ) : ended(order) ? (
              <p className="text-muted">Planned: {visit ? visit.window.text : delivery.text}</p>
            ) : (
              <p className="text-lg font-semibold">{visit ? visit.window.text : delivery.text}</p>
            )}
            {delivery.point && (
              <Facts
                items={[
                  { label: 'Pickup point', value: delivery.point.name },
                  { label: 'Address', value: delivery.point.address },
                  ...(ended(order)
                    ? []
                    : [{ label: 'Opening hours', value: delivery.point.hours }, ...(delivery.collectBy ? [{ label: 'Collect by', value: delivery.collectBy }] : [])]),
                ]}
              />
            )}
            {order.captain && <CaptainLine captain={order.captain} status={order.status.text} />}
            {visit && !visitDone && !ended(order) && <VisitLines visit={visit} coming={visitComing} />}
            {order.supplierName && (
              <p>
                From{' '}
                {order.supplierId !== null ? (
                  <Link to={`/suppliers/${order.supplierId}`} className={linkClass}>
                    {order.supplierName}
                  </Link>
                ) : (
                  order.supplierName
                )}
              </p>
            )}
            <div className="flex flex-wrap gap-2">
              {order.supplierPhone && (
                <a href={`tel:${order.supplierPhone.replaceAll(' ', '')}`} className={buttonClass()}>
                  <Icon name="phone" />
                  Call {order.supplierPhone}
                </a>
              )}
              {order.calendar && <CalendarButton event={order.calendar} />}
            </div>
          </div>
        </Section>
      )}

      <Section title="Money">
        <Card>
          <div className="space-y-4">
            <TestPaymentMark />
            {/* M-12.3: paid by the household's payer abroad; the household never sees that card. */}
            {order.paidBy && <p className="font-medium">{order.paidBy}</p>}
            <Facts
              items={[
                {
                  label: 'Amount',
                  value: `${amount(order.amount, unit)} at ${money(order.price)} per ${unitName(1, unit)}, everything included`,
                },
                {
                  label: order.state === 'held' ? 'Held, not taken' : order.state === 'released' ? 'Let go' : 'Paid',
                  value: <span className="font-semibold tabular-nums whitespace-nowrap">{money(order.total)}</span>,
                },
                ...(order.refunded > 0
                  ? [
                      {
                        label: order.paidBy ? 'Back to the payer’s card' : 'Back to your card',
                        value: <span className="tabular-nums whitespace-nowrap">{money(order.refunded)}</span>,
                      },
                    ]
                  : []),
                ...(order.takenBack > 0
                  ? [
                      {
                        label: order.paidBy ? 'Taken back by the payer’s bank' : 'Taken back by your bank',
                        value: <span className="tabular-nums whitespace-nowrap">{money(order.takenBack)}</span>,
                      },
                    ]
                  : []),
              ]}
            />
            {order.refunds.length > 0 && (
              <ul className="space-y-1 text-[15px]">
                {order.refunds.map((x) => (
                  <li key={x.at + x.reason} className="space-y-0.5">
                    <p>
                      <span className="font-medium">{visit && x.reason === 'notDelivered' ? 'The visit was not done' : refundReason[x.reason]}</span>, {time(x.at)}: {x.text}
                    </p>
                    {/* R-8: "refunded to your card" only after the provider did it. */}
                    {x.state !== 'done' && <Tag tone={refundState[x.state].tone}>{refundState[x.state].label}</Tag>}
                  </li>
                ))}
              </ul>
            )}
            {/* P-17: the household got nothing (Not collected) or kept nothing (Refunded, e.g. "No one came"), so it is never compared as a saving. */}
            {order.state !== 'notCollected' && order.state !== 'refunded' && (
              <p className="text-[15px]">
                <ComparisonText comparison={order.comparison} />
              </p>
            )}
            {/* M-14: a business prints the statement of its order; the supplier issues the invoice. */}
            {order.statement && <StatementPart statement={order.statement} />}
          </div>
        </Card>
      </Section>

      {order.problems.length > 0 && (
        <Section title="Problems">
          <div className="space-y-3">
            {order.problems.map((x) => (
              <Notice
                key={x.id}
                tone={x.state === 'accepted' || (x.state === 'decided' && x.refund) ? 'good' : x.state === 'disputed' || x.state === 'partOffered' ? 'warn' : 'neutral'}
                title={`${problemKind[x.kind]}, ${amount(x.quantity, unit)}: ${x.byTime ? 'no answer from the supplier in time' : problemState[x.state].label.toLowerCase()}`}
              >
                {x.text && <p>You wrote: {x.text}</p>}
                <ol className="mt-1 list-decimal space-y-0.5 pl-5">
                  {x.steps.map((step) => (
                    <li key={step}>{step}</li>
                  ))}
                </ol>
                {x.part && <PartOffer problemId={x.id} part={x.part} claimed={amount(x.quantity, unit)} />}
                {/* The server may write the decision as the last step too: it is said once. */}
                {x.decision && !x.steps.some((step) => step.includes(x.decision!)) && <p className="mt-1">{x.decision}</p>}
                {x.state === 'disputed' && <p className="mt-1 text-muted">{order.claimRule}</p>}
                {/* A captain claim is decided with refund 0 (R-10): no "0.00 back" line. */}
                {/* 7.1 (M-12.3): on a payer's order the refund goes to the payer's card, never the household's. */}
                {/* Said once: a step that already says the money went back ("57.00 refunded to your card.") is not repeated. */}
                {x.refund !== null && x.refund > 0 && !x.steps.some((step) => step.includes('refunded to')) && (
                  <p className="mt-1 font-medium">
                    {money(x.refund)} back to {order.paidBy ? 'the payer’s test card' : 'your test card'}. Test payment: shown at once.
                  </p>
                )}
              </Notice>
            ))}
          </div>
        </Section>
      )}

      {order.stars !== null && (
        <Section title="Your rating">
          <p className="sr-only">You gave {order.stars} of 5</p>
          <p aria-hidden="true" className="flex gap-0.5">
            {[1, 2, 3, 4, 5].map((x) => (
              <Star key={x} on={x <= (order.stars ?? 0)} className="size-5" />
            ))}
          </p>
          {order.ratingText && <p className="text-[15px] text-muted">{order.ratingText}</p>}
        </Section>
      )}

      {(order.canReport || order.canRate || ended(order)) && (
        <div className="space-y-2">
          <div className="flex flex-wrap gap-2">
            {order.canReport && (
              <Button
                onClick={() => {
                  setProblemFirst(false)
                  setOpen('problem')
                }}
              >
                Report a problem
              </Button>
            )}
            {order.canRate && (
              <Button icon="star" onClick={() => setOpen('rate')}>
                Rate {order.supplierName}
              </Button>
            )}
            {ended(order) && (
              <ButtonLink icon="repeat" to={`/want?order=${order.id}`}>
                Order again
              </ButtonLink>
            )}
          </div>
          <p className="text-[15px] text-muted">
            {[
              order.canReport && order.reportUntil && `Report a problem until ${time(order.reportUntil)}.`,
              order.canRate && order.rateUntil && `Rate until ${time(order.rateUntil)}.`,
            ]
              .filter(Boolean)
              .join(' ')}
          </p>
        </div>
      )}

      {open === 'problem' && (
        <ProblemDialog
          order={
            problemFirst
              ? {
                  ...order,
                  reportKinds: order.reportKinds.filter((x) => x === notGot),
                }
              : order
          }
          onClose={() => setOpen(null)}
        />
      )}
      {open === 'rate' && <RateDialog order={order} onClose={() => setOpen(null)} />}
      {open === 'cancel' && <CancelDialog order={order} onClose={() => setOpen(null)} />}
    </div>
  )
}

/**
 * S-9.2, S-9.3: who comes and what to have ready. The worker's first name is shown to this household only, once the supplier named it;
 * `visit.text` carries it (and before that, when it will be shown);
 * the window itself stands in the delivery text above, so it is not said again. `visit.text` is the server's sentence of what happens next.
 */
function VisitLines({ visit, coming }: { visit: NonNullable<Order['visit']>; coming: boolean }) {
  return (
    <div className="space-y-1">
      {/* The server's sentence names the worker once named ("Giorgi from Warm Home Service comes …"), and says when it will be before: nothing is said twice. */}
      {coming && visit.worker && !visit.text.includes(visit.worker) && <p className="font-medium">{visit.worker} comes for the work.</p>}
      {visit.text && <p className="text-[15px]">{visit.text}</p>}
    </div>
  )
}

/** M-8.2: orders of the drop that were not handed over got a new code. */
function LeftCode({ left }: { left: NonNullable<Order['leftCode']> }) {
  return (
    <Notice title="The rest has a new code">
      <p>
        Not handed over: {left.products.join(', ')}. Their new delivery code is{' '}
        <span className="text-lg font-semibold tracking-wide whitespace-nowrap tabular-nums">
          {left.code.slice(0, 3)} {left.code.slice(3)}
        </span>
        .
      </p>
    </Notice>
  )
}

/** R-4, M-8.5: the supplier offers a part. One tap to accept it; no answer by the deadline accepts it too. */
function PartOffer({ problemId, part, claimed }: { problemId: number; part: NonNullable<Order['problems'][number]['part']>; claimed: string }) {
  const answer = useAnswerPart()
  const busy = answer.isPending ? (answer.variables?.accept ? 'accept' : 'decline') : null
  return (
    <div className="mt-2 space-y-2">
      <p className="font-medium">{part.text}</p>
      {part.canAnswer && (
        <Actions error={answer.error}>
          <Button kind="primary" busy={busy === 'accept'} disabled={busy !== null} onClick={() => answer.mutate({ problemId, accept: true })}>
            Accept {money(part.refund)} back
          </Button>
          <Button busy={busy === 'decline'} disabled={busy !== null} onClick={() => answer.mutate({ problemId, accept: false })}>
            No, I claim {claimed}
          </Button>
        </Actions>
      )}
    </div>
  )
}

function CancelDialog({ order, onClose }: { order: Order; onClose: () => void }) {
  const cancel = useCancelOrder()
  return (
    <ConfirmDialog
      danger
      title={`Cancel ${order.product.name}?`}
      confirm={`Cancel and get ${money(order.cancelRefund ?? 0)} back`}
      busy={cancel.isPending}
      error={cancel.error}
      onConfirm={() => cancel.mutate(order.id, { onSuccess: onClose })}
      onClose={onClose}
    >
      <p>The whole amount goes back to your test card. This cannot be undone.</p>
    </ConfirmDialog>
  )
}

/** P-14: the supplier that took over delivers another way, or the captain's role ended (M-13.5). "Keep it" changes the way; without it the order is refunded in full at its deadline (wayNotKept). */
function KeepIt({ order, keep }: { order: Order; keep: NonNullable<Order['keep']> }) {
  const save = useKeepOrder()
  const [address, setAddress] = useState(noAddress)
  const [phone, setPhone] = useState('')
  const needs = (x: 'address' | 'phone') => keep.needs.includes(x)
  return (
    <Notice tone="warn" title="Your delivery way changed">
      <form
        className="mt-1 space-y-3"
        onSubmit={(e) => {
          e.preventDefault()
          save.mutate({
            id: order.id,
            address: needs('address') ? addressInputOf(address) : null,
            phone: needs('phone') ? phone.trim() : null,
          })
        }}
      >
        <p>
          Keep the order this way until {time(keep.until)}. Without it, {money(keep.refund)} comes back to your card.
        </p>
        {keep.needs.length > 0 && (
          <div className="max-w-md space-y-4">
            {needs('address') && <AddressFields required value={address} onChange={setAddress} error={(field) => fieldError(save.error, field)} />}
            {needs('phone') && (
              <TextField label="Phone" required type="tel" autoComplete="tel" maxLength={30} value={phone} onChange={setPhone} error={fieldError(save.error, 'phone')} />
            )}
          </div>
        )}
        <Actions error={save.error}>
          <Button type="submit" kind="primary" busy={save.isPending}>
            {keep.text}
          </Button>
        </Actions>
      </form>
    </Notice>
  )
}

/** The captain's name and the server's sentence, each once: the sentence often names the captain ("With your captain Eka, flat 3. …"), and the status above may say it already. */
function CaptainLine({ captain, status }: { captain: NonNullable<Order['captain']>; status: string }) {
  const named = captain.text.includes(captain.name)
  const text = captain.text === status ? null : captain.text
  if (named && !text) return null
  return (
    <p>
      {!named && <span className="font-medium">Collect from {captain.name}.</span>}
      {!named && text && ' '}
      {text}
    </p>
  )
}

/**
 * M-13.6: the supplier found the captain not at home. Before the second try the neighbour can take this order to its own door in the same window
 * (8.10 `OwnDoor`, a new code). A missing address or phone is asked here, as `Keep` does.
 */
function OwnDoor({ order }: { order: Order }) {
  const move = useOwnDoor()
  const missing = useMissing()
  const [address, setAddress] = useState(noAddress)
  const [phone, setPhone] = useState('')
  return (
    <Notice tone="warn" title="Want it at your own door instead?">
      <form
        className="mt-1 space-y-3"
        onSubmit={(e) => {
          e.preventDefault()
          move.mutate({
            id: order.id,
            address: missing.address ? addressInputOf(address) : null,
            phone: missing.phone ? phone.trim() : null,
          })
        }}
      >
        <p>The supplier tries again at your captain’s door. You can have this order brought to your own door instead, in the same window, with a new code.</p>
        {(missing.address || missing.phone) && (
          <div className="max-w-md space-y-4">
            {missing.address && <AddressFields required value={address} onChange={setAddress} error={(field) => fieldError(move.error, field)} />}
            {missing.phone && (
              <TextField label="Phone" required type="tel" autoComplete="tel" maxLength={30} value={phone} onChange={setPhone} error={fieldError(move.error, 'phone')} />
            )}
          </div>
        )}
        <Actions error={move.error}>
          <Button type="submit" kind="primary" busy={move.isPending}>
            Bring it to my door
          </Button>
        </Actions>
      </form>
    </Notice>
  )
}
