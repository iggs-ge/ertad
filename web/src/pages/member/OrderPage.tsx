import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { useAnswerPart, useCancelOrder, useGotIt, useKeepOrder, useOrder } from '../../api/member'
import type { OrderPage as Order } from '../../api/types'
import { ComparisonText } from '../../components/group'
import { TextField, fieldError } from '../../components/forms'
import { ProblemDialog, RateDialog, Star } from '../../components/member/OrderDialogs'
import { CalendarButton, TestPaymentMark } from '../../components/member/parts'
import { CollectCode } from '../../components/share'
import { ActionError, Actions, Button, ButtonLink, buttonClass, Card, ConfirmDialog, Facts, linkClass, Loaded, Notice, Page, Section, StatusText, Tag } from '../../components/ui'
import { Icon } from '../../components/icons'
import { amount, money, time } from '../../lib/format'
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

const ended = (order: Order) => order.state === 'paidOut' || order.state === 'refunded' || order.state === 'released' || order.state === 'notCollected' || order.state === 'confirmed'

function Content({ order }: { order: Order }) {
  const [open, setOpen] = useState<'problem' | 'rate' | 'cancel' | null>(null)
  const [problemFirst, setProblemFirst] = useState(false)
  const gotIt = useGotIt()
  const { product, delivery } = order
  const { unit } = product
  return (
    <div className="space-y-8 lg:space-y-10">
      <div className="space-y-4">
        {codeNeeded(order) && (
          <div className="space-y-1">
            <CollectCode code={order.code!} />
            {/* Decision 9: one code per drop. */}
            {order.supplierName && delivery && (
              <p className="text-[15px] text-muted">
                One code for all your {order.supplierName} orders of {delivery.text}.
              </p>
            )}
          </div>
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
            <div className="grid grid-cols-2 gap-2">
              <Button kind="primary" className="min-h-12" busy={gotIt.isPending} onClick={() => gotIt.mutate(order.id)}>
                Yes, I got it
              </Button>
              <Button
                className="min-h-12"
                onClick={() => {
                  setProblemFirst(true)
                  setOpen('problem')
                }}
              >
                I did not get it
              </Button>
            </div>
            <ActionError error={gotIt.error} />
          </div>
        )}
        {order.keep && <KeepIt order={order} keep={order.keep} />}
        {order.canCancel && order.cancelRefund !== null && (
          <Notice tone="warn" title="Your supplier changed" actions={<Button onClick={() => setOpen('cancel')}>Cancel and get {money(order.cancelRefund)} back</Button>}>
            {order.cancelUntil && <p>Does the new day, time or place not suit you? You can cancel until {time(order.cancelUntil)}.</p>}
          </Notice>
        )}
      </div>

      {delivery && (
        <Section title="Delivery">
          <div className="space-y-3">
            {/* An ended order keeps where it was planned as history, without hours or a day to come: nobody should go there for it. */}
            {ended(order) ? <p className="text-muted">Planned: {delivery.text}</p> : <p className="text-lg font-semibold">{delivery.text}</p>}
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
            <Facts
              items={[
                {
                  label: 'Amount',
                  value: `${amount(order.amount, unit)} at ${money(order.price)} per ${unit}, everything included`,
                },
                {
                  label: order.state === 'held' ? 'Held, not taken' : order.state === 'released' ? 'Let go' : 'Paid',
                  value: <span className="font-semibold tabular-nums">{money(order.total)}</span>,
                },
                ...(order.refunded > 0
                  ? [
                      {
                        label: 'Back to your card',
                        value: <span className="tabular-nums">{money(order.refunded)}</span>,
                      },
                    ]
                  : []),
                ...(order.takenBack > 0
                  ? [
                      {
                        label: 'Taken back by your bank',
                        value: <span className="tabular-nums">{money(order.takenBack)}</span>,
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
                      <span className="font-medium">{refundReason[x.reason]}</span>, {time(x.at)}: {x.text}
                    </p>
                    {/* R-8: "refunded to your card" only after the provider did it. */}
                    {x.state !== 'done' && <Tag tone={refundState[x.state].tone}>{refundState[x.state].label}</Tag>}
                  </li>
                ))}
              </ul>
            )}
            {/* P-17: the household got nothing, so a Not collected order is never compared as a saving. */}
            {order.state !== 'notCollected' && (
              <p className="text-[15px]">
                <ComparisonText comparison={order.comparison} />
              </p>
            )}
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
                {x.decision && <p className="mt-1">{x.decision}</p>}
                {x.state === 'disputed' && <p className="mt-1 text-muted">{order.claimRule}</p>}
                {x.refund !== null && <p className="mt-1 font-medium">{money(x.refund)} back to your test card. Test payment: shown at once.</p>}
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
            {[order.canReport && order.reportUntil && `Report a problem until ${time(order.reportUntil)}.`, order.canRate && order.rateUntil && `Rate until ${time(order.rateUntil)}.`]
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
                  reportKinds: order.reportKinds.filter((x) => x === 'didNotGet'),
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

/** P-14: the supplier that took over delivers another way. "Keep it" changes the way; without it the order is refunded in full at its deadline (wayNotKept). */
function KeepIt({ order, keep }: { order: Order; keep: NonNullable<Order['keep']> }) {
  const save = useKeepOrder()
  const [address, setAddress] = useState('')
  const [phone, setPhone] = useState('')
  const needs = (x: 'address' | 'phone') => keep.needs.includes(x)
  return (
    <Notice tone="warn" title="Your supplier changed, and with it the delivery way">
      <form
        className="mt-1 space-y-3"
        onSubmit={(e) => {
          e.preventDefault()
          save.mutate({
            id: order.id,
            address: needs('address') ? address.trim() : null,
            phone: needs('phone') ? phone.trim() : null,
          })
        }}
      >
        <p>
          Keep the order this way until {time(keep.until)}. Without it, {money(keep.refund)} comes back to your card.
        </p>
        {keep.needs.length > 0 && (
          <div className="grid gap-4 sm:grid-cols-2">
            {needs('address') && (
              <TextField label="Address" required autoComplete="street-address" maxLength={300} value={address} onChange={setAddress} error={fieldError(save.error, 'address')} />
            )}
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
