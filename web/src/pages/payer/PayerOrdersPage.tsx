import { usePayerOrders } from '../../api/payer'
import { DropRow } from '../../components/member/DropCard'
import { EmptyState, LinkRow, Loaded, Page, RowList, Section, StatusText } from '../../components/ui'
import { Head, PastMonths } from '../member/OrdersPage'
import { useHouseholdId } from './parts'

/** /payer/h/:householdId/orders: PRODUCT.md M-12.2. Coming deliveries and past orders by month; never a code or the address. */
export default function PayerOrdersPage() {
  const id = useHouseholdId()
  const orders = usePayerOrders(id)
  const link = (orderId: number) => `/payer/h/${id}/orders/${orderId}`
  return (
    <Page title="Orders" narrow>
      <Loaded query={orders}>
        {({ coming, waiting, months }) =>
          coming.length + waiting.length + months.length === 0 ? (
            <EmptyState title="No order yet">When a price you or they paid is ordered, it shows here with its delivery.</EmptyState>
          ) : (
            <div className="space-y-8 lg:space-y-10">
              <Section title="Coming">
                {coming.length + waiting.length > 0 ? (
                  <RowList>
                    {coming.map((x) => (
                      <DropRow key={x.id} drop={x} label={x.delivery.text} link={link} />
                    ))}
                    {waiting.map((x) => (
                      <LinkRow key={x.id} to={link(x.id)}>
                        <Head order={x} withStatus />
                        {x.delivery && <span className="mb-1 block">{x.delivery.text}</span>}
                        <StatusText status={x.status} />
                      </LinkRow>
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
