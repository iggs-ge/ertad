import { useParams } from 'react-router'
import type { OrderState } from '../../api/types'
import { usePayerOrder } from '../../api/payer'
import { ProductTile } from '../../components/drawings'
import { Facts, Loaded, Page, Section, StatusText, Tag } from '../../components/ui'
import { amount, money, time, unitName } from '../../lib/format'
import { orderLabel } from '../../lib/labels'
import { useHouseholdId } from './parts'

/** An order seen by the payer (14.5 payer nulls): state, amount, price, supplier, day, way, "Confirmed by code at 18:10", refunds. No code, no address. */
export default function PayerOrderPage() {
  const id = useHouseholdId()
  const orderId = Number(useParams().orderId)
  const order = usePayerOrder(id, orderId)
  return (
    <Page title={order.data?.product.name ?? 'Order'} narrow back={{ to: `/payer/h/${id}/orders`, label: 'Orders' }}>
      <Loaded query={order}>
        {(x) => (
          <div className="space-y-8">
            <div className="flex items-start gap-3">
              <ProductTile product={x.product} className="size-14" />
              <div className="min-w-0 flex-1 space-y-1.5">
                <OrderTag order={x} />
                <StatusText status={x.status} />
                {x.confirmedText && <p className="font-medium">{x.confirmedText}</p>}
                {/* M-12.3, payer voice (14.5): "Paid by you" on an order on this payer's card. */}
                {x.paidBy && <p className="font-medium">{x.paidBy}</p>}
              </div>
            </div>
            <Facts
              items={[
                { label: 'Amount', value: `${amount(x.amount, x.product.unit)} at ${money(x.price)} per ${unitName(1, x.product.unit)}` },
                { label: x.state === 'held' ? 'Held on your card, not taken' : x.state === 'released' ? 'Let go' : 'Paid', value: money(x.total) },
                ...(x.refunded > 0 ? [{ label: 'Refunded to your card', value: money(x.refunded) }] : []),
                ...(x.takenBack > 0 ? [{ label: 'Taken back by your bank', value: money(x.takenBack) }] : []),
                { label: 'Supplier', value: x.supplierName ?? 'Not known yet' },
                ...(x.delivery && !x.visit ? [{ label: 'Delivery', value: x.delivery.text }] : []),
                ...(x.visit ? [{ label: 'Visit', value: x.visit.window.text }] : []),
              ]}
            />
            {x.refunds.length > 0 && (
              <Section title="Refunds">
                <ul className="space-y-2">
                  {x.refunds.map((r, i) => (
                    <li key={i}>
                      <p>{r.text}</p>
                      <p className="text-sm text-muted">{time(r.at)}</p>
                    </li>
                  ))}
                </ul>
              </Section>
            )}
          </div>
        )}
      </Loaded>
    </Page>
  )
}

function OrderTag({ order }: { order: { state: OrderState; product: { kind: string } } }) {
  const label = orderLabel(order.state, order.product.kind === 'service')
  return <Tag tone={label.tone}>{label.label}</Tag>
}
