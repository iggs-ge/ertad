import { useSupplierOrders } from '../../api/supplier'
import type { SupplierOrderRow } from '../../api/types'
import { ButtonLink, EmptyState, LinkRow, Loaded, Page, RowList, Section, StatusText, Tag } from '../../components/ui'
import { count, StateTag } from '../../components/work'
import { amount, day, money } from '../../lib/format'
import { deliveredState, supplierOrderState, wayName } from '../../lib/labels'

/** /supplier/orders: PRODUCT.md S-4. What waits for an answer first, with its deadline. */
export default function OrdersPage() {
  const query = useSupplierOrders()
  return (
    <Page
      title="Orders"
      actions={
        <ButtonLink to="/supplier/handover" icon="deliveries">
          Hand over with a code
        </ButtonLink>
      }
    >
      <Loaded query={query}>
        {(x) =>
          x.toAccept.length + x.active.length + x.waitingForPayout.length + x.past.length === 0 ? (
            <EmptyState title="No orders yet" action={<ButtonLink to="/supplier">See the auctions</ButtonLink>}>
              An order comes when you win an auction and households have paid, or when you are offered an order that the winner could not take.
            </EmptyState>
          ) : (
            <div className="space-y-8 lg:space-y-10">
              {x.toAccept.length > 0 && (
                <Section title="To accept" hint="Paid by the households. Accept before the time given, or the order goes to the next bid.">
                  <Rows rows={x.toAccept} />
                </Section>
              )}
              <Section title="To deliver">{x.active.length > 0 ? <Rows rows={x.active} /> : <p className="text-muted">Nothing to deliver now.</p>}</Section>
              {x.waitingForPayout.length > 0 && (
                <Section title="Waiting for payout" hint="Everything is handed over. Each row says when the money comes.">
                  <Rows rows={x.waitingForPayout} handedOver />
                </Section>
              )}
              {x.past.length > 0 && (
                <Section title="Past">
                  <Rows rows={x.past} />
                </Section>
              )}
            </div>
          )
        }
      </Loaded>
    </Page>
  )
}

/** `handedOver`: the "Waiting for payout" list, whose orders are still Delivering to the server but have nothing left to deliver. */
function Rows({ rows, handedOver = false }: { rows: SupplierOrderRow[]; handedOver?: boolean }) {
  return (
    <RowList>
      {rows.map((x) => (
        <LinkRow key={x.id} to={`/supplier/orders/${x.id}`}>
          <span className="flex flex-wrap items-center gap-x-3 gap-y-1">
            <span className="text-[17px] font-semibold">{x.product.name}</span>
            {x.takeover && x.state === 'waitingToAccept' ? (
              <Tag tone="warn" icon="info">
                Offered to you
              </Tag>
            ) : (
              <StateTag state={handedOver ? deliveredState : supplierOrderState[x.state]} status={x.status} />
            )}
          </span>
          <span className="mt-0.5 block text-[15px]">
            {x.areaName}, {day(x.deliveryDay)}, {x.ways.map((w) => wayName[w].toLowerCase()).join(' and ')}
          </span>
          <span className="block text-[15px] text-muted tabular-nums">
            {amount(x.quantity, x.product.unit)} for {count(x.households, 'household')} at {money(x.price)}. You get {money(x.payout)}.
          </span>
          <span className="mt-1.5 block">
            <StatusText status={x.status} />
          </span>
        </LinkRow>
      ))}
    </RowList>
  )
}
