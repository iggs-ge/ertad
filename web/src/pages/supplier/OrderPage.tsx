import { useState } from 'react'
import { useParams } from 'react-router'
import { useAcceptOrder, useCannotDeliver, useDeclineOrder, useSupplierOrder } from '../../api/supplier'
import type { SupplierOrderPage } from '../../api/types'
import { Deliveries } from '../../components/supplier/Deliveries'
import { useToast } from '../../components/toast'
import { ActionError, Button, ConfirmDialog, Due, Facts, Loaded, Notice, Page, Section, StatusText, Sum } from '../../components/ui'
import { count, ReasonDialog, StateTag } from '../../components/work'
import { amount, day, money, slot, time } from '../../lib/format'
import { deliveredState, passOnReason, supplierOrderState } from '../../lib/labels'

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
      {order.can.accept || order.can.decline ? <AcceptDue order={order} /> : <StatusText status={order.status} />}
      {order.passedOn && (
        <Notice tone="warn" title="Passed on">
          {passOnReason[order.passedOn.reason]} on {time(order.passedOn.at)}. The order went to the next bid. You see no households of it.
        </Notice>
      )}

      <div className="grid grid-cols-[minmax(0,1fr)] gap-8 lg:grid-cols-2 lg:gap-10">
        <Section title="The order" actions={<StateTag state={order.waitingForPayout ? deliveredState : supplierOrderState[order.state]} />}>
          <Facts
            items={[
              {
                label: 'Quantity',
                value: `${amount(order.quantity, unit)} for ${count(order.households, 'household')}`,
              },
              { label: 'Price', value: `${money(order.price)} per ${unit}` },
              { label: 'Delivery', value: day(order.deliveryDay) },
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
          <Sum
            lines={[
              { label: 'Households paid', value: money(order.total) },
              { label: 'Commission', value: `− ${money(order.commission)}` },
            ]}
            total={{ label: 'You get', value: money(order.payout) }}
          />
          <p className="mt-2 text-sm text-muted">Paid per household order, 48 hours after it is confirmed, if no problem of it is open. Refunds come off first.</p>
        </Section>
      </div>

      {order.deliveries.length > 0 && (
        <Section
          title="Delivery list"
          hint="Ask each household for its 6-digit code at the handover."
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
          <p className="mb-3 max-w-[65ch]">Possible until the delivery day starts. All households get their money back, and it counts as a missed order.</p>
          <Button kind="danger" onClick={() => setCannot(true)}>
            I cannot deliver
          </Button>
        </Section>
      )}
      {cannot && (
        <ReasonDialog
          title="I cannot deliver"
          confirm="Cancel the order"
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
                    text: 'The order is cancelled. Every household gets its money back.',
                  })
                  setCannot(false)
                },
              },
            )
          }
        >
          <p>All {count(order.households, 'household')} get their money back. It counts as a missed order for you, and 2 missed orders in 90 days suspend you.</p>
        </ReasonDialog>
      )}
    </div>
  )
}

/** S-4.1: accept or decline, with what each means. A takeover is "Take this order" and "No, thanks". */
function AcceptDue({ order }: { order: SupplierOrderPage }) {
  const accept = useAcceptOrder(order.id)
  const decline = useDeclineOrder(order.id)
  const [declining, setDeclining] = useState(false)
  const toast = useToast()
  const takeover = order.takeover
  return (
    <>
      <Due
        title={takeover ? 'Take this order at the winning price?' : 'Accept this order'}
        deadline={order.acceptUntil ? `Until ${time(order.acceptUntil)}` : undefined}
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
