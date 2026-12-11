import { useOrders } from '../../api/member'
import type { OrderCard, Way } from '../../api/types'
import { ProductTile } from '../../components/drawings'
import { DropRow } from '../../components/member/DropCard'
import { ButtonLink, EmptyState, Folds, LinkRow, Loaded, Page, RowList, Section, StatusText, Tag, useShowMore } from '../../components/ui'
import { count } from '../../components/work'
import { money } from '../../lib/format'
import { orderLabel, repeats } from '../../lib/labels'

/** What kind of drop a coming card is: a service (S-9) is a visit at home, not something brought to the door. */
const dropLabel: Record<Way, string> = { pickup: 'Pickup', captain: 'From your building’s captain', door: 'To your door', visit: 'Visit at your home' }

/** /orders: PRODUCT.md M-8.1. Coming: one card per drop; waiting: taken orders in no drop (passed on, or waiting for "Keep it"). */
export default function OrdersPage() {
  const orders = useOrders()
  return (
    <Page title="Orders" narrow>
      <Loaded query={orders}>
        {({ coming, waiting, months }) => {
          return coming.length + waiting.length + months.length === 0 ? (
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
                {coming.length + waiting.length > 0 ? (
                  <RowList>
                    {coming.map((x) => (
                      <DropRow key={x.id} drop={x} label={dropLabel[x.delivery.way]} />
                    ))}
                    {waiting.map((x) => (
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
              {months.length > 0 && (
                <Section title="Past">
                  {/* G-14: by month, newest first; only the newest is open. */}
                  <PastMonths months={months} />
                </Section>
              )}
            </div>
          )
        }}
      </Loaded>
    </Page>
  )
}

/**
 * Past orders by month (G-14), folded; the newest month open. Also used by the payer's orders. The month's count and total are
 * the server's (M-8.1: "December 2026 · 12 orders, 96.40 ₾").
 */
export function PastMonths({
  months,
  link = (id) => `/orders/${id}`,
}: {
  months: { month: string; orders: OrderCard[]; count?: number; total?: number }[]
  link?: (id: number) => string
}) {
  return (
    <Folds
      groups={months.map((x) => ({
        title: x.month,
        items: x.orders,
        note: x.count !== undefined && x.total !== undefined ? `${count(x.count, 'order')}, ${money(x.total)}` : undefined,
      }))}
      open={(i) => i === 0}
    >
      {(orders) => <MonthOrders orders={orders} link={link} />}
    </Folds>
  )
}

const notable = (order: OrderCard) => order.status.tone === 'warn' || order.status.tone === 'bad'

/** G-13: a month with many orders shows the first 8, then "Show more". */
function MonthOrders({ orders, link }: { orders: OrderCard[]; link: (id: number) => string }) {
  const { shown, more, list } = useShowMore(orders, 8)
  return (
    <>
      <ul ref={list} className="divide-y divide-line">
        {shown.map((x) => (
          <LinkRow key={x.id} to={link(x.id)}>
            {/* A past order with something to know (a claim, "I did not get it" from the captain) shows the server's status; "Received." does not repeat. */}
            <Head order={x} withStatus={notable(x)} />
            {x.delivery && <span className="block text-[15px] text-muted">{x.delivery.text}</span>}
            {notable(x) && <StatusText status={x.status} />}
          </LinkRow>
        ))}
      </ul>
      {more && <div className="border-t border-line px-4 py-3 sm:px-5">{more}</div>}
    </>
  )
}

/** Product, supplier, state, amount paid, refunds (M-8.1). Price and state stay top right; with `withStatus` (the status shows below) the state tag is left out when that status starts with it. */
export function Head({ order, withStatus = false }: { order: OrderCard; withStatus?: boolean }) {
  const label = orderLabel(order.state, order.product.kind === 'service')
  return (
    <span className="mb-1 flex items-start gap-3">
      <ProductTile product={order.product} className="size-11 shrink-0" />
      <span className="flex min-w-0 flex-1 items-start justify-between gap-4">
        <span className="min-w-0">
          <span className="block text-lg leading-snug font-semibold wrap-anywhere">{order.product.name}</span>
          <span className="text-muted">{order.supplierName ?? 'Supplier not known yet'}</span>
        </span>
        <span className="flex shrink-0 flex-col items-end gap-1">
          <span className="text-lg leading-snug font-semibold tabular-nums whitespace-nowrap">{money(order.total)}</span>
          {order.refunded > 0 && <span className="text-sm text-muted tabular-nums whitespace-nowrap">{money(order.refunded)} back</span>}
          {!(withStatus && repeats(label, order.status.text)) && <Tag tone={label.tone}>{label.label}</Tag>}
        </span>
      </span>
    </span>
  )
}
