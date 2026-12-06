import { useOrders } from '../../api/member'
import type { OrderCard } from '../../api/types'
import { CategoryTile } from '../../components/drawings'
import { ButtonLink, EmptyState, LinkRow, Loaded, Page, RowList, Section, StatusText, Tag } from '../../components/ui'
import { money } from '../../lib/format'
import { orderState, repeats } from '../../lib/labels'

/** /orders: PRODUCT.md M-8.1 */
export default function OrdersPage() {
  const orders = useOrders()
  return (
    <Page title="Orders" narrow>
      <Loaded query={orders}>
        {({ coming, past }) =>
          coming.length + past.length === 0 ? (
            <EmptyState
              title="No order yet"
              action={
                <>
                  <ButtonLink kind="primary" to="/groups">
                    See the groups
                  </ButtonLink>
                  <ButtonLink to="/want">Write your list</ButtonLink>
                </>
              }
            >
              When you paid for a final price and the money was taken, your order is here: one for each product, with its supplier and delivery code.
            </EmptyState>
          ) : (
            <div className="space-y-8 lg:space-y-10">
              <Section title="Coming">
                {coming.length > 0 ? (
                  <RowList>
                    {coming.map((x) => (
                      <LinkRow key={x.id} to={`/orders/${x.id}`}>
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
              {past.length > 0 && (
                <Section title="Past">
                  <RowList>
                    {past.map((x) => (
                      <LinkRow key={x.id} to={`/orders/${x.id}`}>
                        <Head order={x} />
                        {x.delivery && <span className="block text-[15px] text-muted">{x.delivery.text}</span>}
                      </LinkRow>
                    ))}
                  </RowList>
                </Section>
              )}
            </div>
          )
        }
      </Loaded>
    </Page>
  )
}

/** Product, supplier, state, amount paid, refunds (M-8.1). Price and state stay top right; with `withStatus` (the status shows below) the state tag is left out when that status starts with it. */
function Head({ order, withStatus = false }: { order: OrderCard; withStatus?: boolean }) {
  const label = orderState[order.state]
  return (
    <span className="mb-1 flex items-start gap-3">
      <CategoryTile category={order.product.category} className="size-11 shrink-0" />
      <span className="flex min-w-0 flex-1 items-start justify-between gap-4">
        <span className="min-w-0">
          <span className="block text-lg leading-snug font-semibold break-words">{order.product.name}</span>
          <span className="text-muted">{order.supplierName ?? 'Supplier not known yet'}</span>
        </span>
        <span className="flex shrink-0 flex-col items-end gap-1">
          <span className="text-lg leading-snug font-semibold tabular-nums">{money(order.total)}</span>
          {order.refunded > 0 && <span className="text-sm text-muted tabular-nums">{money(order.refunded)} back</span>}
          {!(withStatus && repeats(label, order.status.text)) && <Tag tone={label.tone}>{label.label}</Tag>}
        </span>
      </span>
    </span>
  )
}
