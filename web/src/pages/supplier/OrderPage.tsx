import { useState } from 'react'
import { useParams } from 'react-router'
import { useAcceptOrder, useCannotDeliver, useDeclineOrder, useOwnProfile, useSupplierOrder } from '../../api/supplier'
import type { SupplierOrderPage } from '../../api/types'
import { Deliveries } from '../../components/supplier/Deliveries'
import { useToast } from '../../components/toast'
import { ActionError, Button, ConfirmDialog, Due, Facts, Loaded, Notice, Page, Section, StatusText, Sum } from '../../components/ui'
import { count, ReasonDialog, StateTag } from '../../components/work'
import { useMe } from '../../layouts/AppShell'
import { amount, day, money, slot, timeFrom, unitName } from '../../lib/format'
import { deliveredState, passedOnState, supplierOrderState } from '../../lib/labels'

/** /supplier/orders/:id: PRODUCT.md S-4.1 to S-4.4. */
export default function OrderPage() {
  const id = Number(useParams().id)
  const query = useSupplierOrder(id)
  return (
    <Page title={query.data ? `${query.data.product.name}, ${query.data.areaName}` : 'Order'} back={{ to: '/supplier/orders', label: 'Orders' }}>
      <Loaded query={query}>{(x) => <Content order={x} />}</Loaded>
    </Page>
  )
}

function Content({ order }: { order: SupplierOrderPage }) {
  const unit = order.product.unit
  const [cannot, setCannot] = useState(false)
  const cannotDeliver = useCannotDeliver(order.id)
  const toast = useToast()
  return (
    <div className="space-y-8 lg:space-y-10">
      {order.can.accept || order.can.decline ? (
        <AcceptDue order={order} />
      ) : order.passedOn ? (
        // S-4.4: what really happened, in the server's words; never the name of who took over.
        <Notice tone="warn" title="You passed this order on">
          <p>{order.passedOn.text}</p>
          <p className="mt-1">You see no households of it any more.</p>
        </Notice>
      ) : (
        <StatusText status={order.status} />
      )}

      <div className="grid grid-cols-[minmax(0,1fr)] gap-8 lg:grid-cols-2 lg:gap-10">
        <Section title="The order" actions={<StateTag state={order.passedOn ? passedOnState : order.waitingForPayout ? deliveredState : supplierOrderState[order.state]} />}>
          <Facts
            items={[
              {
                label: 'Quantity',
                value: `${amount(order.quantity, unit)} for ${count(order.households, 'household')}`,
              },
              { label: 'Price', value: `${money(order.price)} per ${unitName(1, unit)}` },
              { label: order.product.kind === 'service' ? 'First visit day' : 'Delivery', value: day(order.deliveryDay) },
              ...(order.window && order.ways.includes('door') ? [{ label: 'To the door', value: slot(order.window) }] : []),
              ...(order.point && order.ways.includes('pickup')
                ? [
                    {
                      label: 'Pickup',
                      value: `${order.point.name}, ${order.point.address}, ${order.point.hours}`,
                    },
                  ]
                : []),
            ]}
          />
        </Section>
        <Section title="Money">
          {order.total === null || order.commission === null || order.payout === null ? (
            <p>You get nothing for this order; it was passed on.</p>
          ) : (
            <>
              <Sum
                lines={[
                  { label: 'Households paid', value: money(order.total) },
                  { label: 'Commission', value: `− ${money(order.commission)}` },
                ]}
                total={{ label: 'You get', value: money(order.payout) }}
              />
              <p className="mt-2 text-sm text-muted">Each household order is paid with your daily payout at the first 20:00 after its report time ends; one with an open problem waits until it ends. Refunds come off first. Money shows when.</p>
            </>
          )}
        </Section>
      </div>

      {order.deliveries.length > 0 && (
        <Section
          title={order.product.kind === 'service' ? 'Visits' : 'Delivery list'}
          hint={
            order.product.kind === 'service'
              ? 'The worker asks each household for its 6-digit code before starting the work.'
              : 'Ask each household for its 6-digit code at the handover. One code covers all its orders of one day and way.'
          }
          actions={
            <Button icon="print" className="print:hidden" onClick={() => window.print()}>
              Print
            </Button>
          }
        >
          <Deliveries order={order} />
        </Section>
      )}

      {order.can.cannotDeliver && (
        <Section title="Cannot deliver?">
          <p className="mb-3 max-w-[65ch]">
            Possible until the delivery day starts. It counts as a missed order. The order is offered to the next bids at the same price; if no other supplier takes it, the households get their money back.
          </p>
          <Button kind="danger" onClick={() => setCannot(true)}>
            I cannot deliver
          </Button>
        </Section>
      )}
      {cannot && (
        <ReasonDialog
          title="I cannot deliver"
          confirm="Pass the order on"
          danger
          busy={cannotDeliver.isPending}
          error={cannotDeliver.error}
          onClose={() => setCannot(false)}
          onConfirm={(reason) =>
            cannotDeliver.mutate(
              { reason },
              {
                onSuccess: () => {
                  toast({
                    text: 'The order is passed on to the next bids.',
                  })
                  setCannot(false)
                },
              },
            )
          }
        >
          <p>
            It counts as a missed order for you. <MissedLine /> The order of {count(order.households, 'household')} is offered to the next bids at the same price; if none takes it, the households get their money back.
          </p>
        </ReasonDialog>
      )}
    </div>
  )
}

/** The thresholds are settings: the server's own line of the record says them ("Missed: 1 in 90 days; 2 suspend you."). Asked only when the dialog opens. */
function MissedLine() {
  const line = useOwnProfile().data?.record.thresholds.find((x) => x.startsWith('Missed:'))
  return <>{line ?? 'Your record is in your profile.'}</>
}

/** S-4.1: accept or decline, with what each means. A takeover is "Take this order" and "No, thanks". */
function AcceptDue({ order }: { order: SupplierOrderPage }) {
  const accept = useAcceptOrder(order.id)
  const decline = useDeclineOrder(order.id)
  const [declining, setDeclining] = useState(false)
  const toast = useToast()
  const takeover = order.takeover
  const { today } = useMe()
  return (
    <>
      <Due
        title={takeover ? 'Take this order at the winning price?' : 'Accept this order'}
        deadline={order.acceptUntil ? `Until ${timeFrom(order.acceptUntil, today)}` : undefined}
        action={
          <>
            {order.can.accept && (
              <Button
                kind="primary"
                busy={accept.isPending}
                onClick={() =>
                  accept.mutate(
                    {},
                    {
                      onSuccess: () =>
                        toast({
                          text: takeover ? 'The order is yours' : 'Order accepted',
                        }),
                    },
                  )
                }
              >
                {takeover ? 'Take this order' : 'Accept'}
              </Button>
            )}
            {order.can.decline && <Button onClick={() => setDeclining(true)}>{takeover ? 'No, thanks' : 'Decline'}</Button>}
          </>
        }
      >
        <p>{order.status.text}</p>
        {/* S-4.1, P-14: which orders keep their way and which stay only if the households keep the new one. */}
        {order.offerText && <p className="mt-1">{order.offerText}</p>}
        <div className="mt-1">
          <ActionError error={accept.error} />
        </div>
      </Due>
      {declining && (
        <ConfirmDialog
          title={takeover ? 'Say no to this order?' : 'Decline the order?'}
          confirm={takeover ? 'No, thanks' : 'Decline the order'}
          danger={!takeover}
          busy={decline.isPending}
          error={decline.error}
          onClose={() => setDeclining(false)}
          onConfirm={() => decline.mutate({}, { onSuccess: () => setDeclining(false) })}
        >
          <p>{order.declineText}</p>
        </ConfirmDialog>
      )}
    </>
  )
}
