import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { useCancelOrder, useGotIt, useOrder } from '../../api/member'
import type { OrderPage as Order } from '../../api/types'
import { ComparisonText } from '../../components/group'
import { ProblemDialog, RateDialog, Star } from '../../components/member/OrderDialogs'
import { TestPaymentMark } from '../../components/member/parts'
import { CollectCode } from '../../components/share'
import { ActionError, Button, ButtonLink, buttonClass, Card, ConfirmDialog, Facts, linkClass, Loaded, Notice, Page, Section, StatusText } from '../../components/ui'
import { Icon } from '../../components/icons'
import { amount, lastDay, money, time } from '../../lib/format'
import { problemKind, problemState, refundReason } from '../../lib/labels'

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
        {codeNeeded(order) && <CollectCode code={order.code!} />}
        <StatusText status={order.status} />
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
        {order.canCancel && order.cancelRefund !== null && (
          <Notice
            tone="warn"
            title="Your supplier changed"
            actions={<Button onClick={() => setOpen('cancel')}>Cancel and get {money(order.cancelRefund)} back</Button>}
          >
            {order.cancelUntil && <p>Does the new day, time or place not suit you? You can cancel until {time(order.cancelUntil)}.</p>}
          </Notice>
        )}
      </div>

      {delivery && (
        <Section title="Delivery">
          <div className="space-y-3">
            <p className="text-lg font-semibold">{delivery.text}</p>
            {delivery.point && (
              <Facts
                items={[
                  { label: 'Pickup point', value: delivery.point.name },
                  { label: 'Address', value: delivery.point.address },
                  { label: 'Opening hours', value: delivery.point.hours },
                  ...(delivery.collectUntil ? [{ label: 'Collect by', value: `${lastDay(delivery.collectUntil)}, in the opening hours` }] : []),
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
            {order.supplierPhone && (
              <a href={`tel:${order.supplierPhone.replaceAll(' ', '')}`} className={buttonClass()}>
                <Icon name="phone" />
                Call {order.supplierPhone}
              </a>
            )}
          </div>
        </Section>
      )}

      <Section title="Money">
        <Card>
          <div className="space-y-4">
            <TestPaymentMark />
            <Facts
              items={[
                { label: 'Amount', value: `${amount(order.amount, unit)} at ${money(order.price)} per ${unit}, everything included` },
                { label: order.state === 'held' ? 'Held, not taken' : order.state === 'released' ? 'Let go' : 'Paid', value: <span className="font-semibold tabular-nums">{money(order.total)}</span> },
                ...(order.refunded > 0 ? [{ label: 'Back to your card', value: <span className="tabular-nums">{money(order.refunded)}</span> }] : []),
              ]}
            />
            {order.refunds.length > 0 && (
              <ul className="space-y-1 text-[15px]">
                {order.refunds.map((x) => (
                  <li key={x.at + x.reason}>
                    <span className="font-medium">{refundReason[x.reason]}</span>, {time(x.at)}: {x.text}
                  </li>
                ))}
              </ul>
            )}
            <p className="text-[15px]">
              <ComparisonText comparison={order.comparison} />
            </p>
          </div>
        </Card>
      </Section>

      {order.problems.length > 0 && (
        <Section title="Problems">
          <div className="space-y-3">
            {order.problems.map((x) => (
              <Notice key={x.id} tone={x.state === 'accepted' || (x.state === 'decided' && x.refund) ? 'good' : x.state === 'disputed' ? 'warn' : 'neutral'} title={`${problemKind[x.kind]}, ${amount(x.quantity, unit)}: ${problemState[x.state].label.toLowerCase()}`}>
                {x.text && <p>You wrote: {x.text}</p>}
                <ol className="mt-1 list-decimal space-y-0.5 pl-5">
                  {x.steps.map((step) => (
                    <li key={step}>{step}</li>
                  ))}
                </ol>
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
            {[order.canReport && order.reportUntil && `Report a problem until ${time(order.reportUntil)}.`, order.canRate && order.rateUntil && `Rate until ${time(order.rateUntil)}.`].filter(Boolean).join(' ')}
          </p>
        </div>
      )}

      {open === 'problem' && (
        <ProblemDialog order={problemFirst ? { ...order, reportKinds: order.reportKinds.filter((x) => x === 'didNotGet') } : order} onClose={() => setOpen(null)} />
      )}
      {open === 'rate' && <RateDialog order={order} onClose={() => setOpen(null)} />}
      {open === 'cancel' && <CancelDialog order={order} onClose={() => setOpen(null)} />}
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
