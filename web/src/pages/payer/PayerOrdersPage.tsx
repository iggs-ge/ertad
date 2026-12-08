import { usePayerOrders } from '../../api/payer'
import { DropRow } from '../../components/member/DropCard'
import { EmptyState, Loaded, Page, RowList, Section } from '../../components/ui'
import { PastMonths } from '../member/OrdersPage'
import { useHouseholdId } from './parts'

/** /payer/h/:householdId/orders: PRODUCT.md M-12.2. Coming deliveries and past orders by month; never a code or the address. */
export default function PayerOrdersPage() {
  const id = useHouseholdId()
  const orders = usePayerOrders(id)
  const link = (orderId: number) => `/payer/h/${id}/orders/${orderId}`
  return (
    <Page title="Orders" narrow>
      <Loaded query={orders}>
        {({ coming, months }) =>
          coming.length + months.length === 0 ? (
            <EmptyState title="No order yet">When a price you or they paid is ordered, it shows here with its delivery.</EmptyState>
          ) : (
            <div className="space-y-8 lg:space-y-10">
              <Section title="Coming">
                {coming.length > 0 ? (
                  <RowList>
                    {coming.map((x) => (
                      <DropRow key={x.id} drop={x} label={x.delivery.text} link={link} />
                    ))}
                  </RowList>
                ) : (
                  <p className="text-muted">Nothing is on its way.</p>
                )}
              </Section>
              {months.length > 0 && (
                <Section title="Past">
                  <PastMonths months={months} link={link} />
                </Section>
              )}
            </div>
          )
        }
      </Loaded>
    </Page>
  )
}
