import { Link } from 'react-router'
import { useFreshRecoveryCode } from '../../api/account'
import { useAuctions, useSupplierOrders } from '../../api/supplier'
import type { AuctionRow, AuctionsPage as Auctions, SupplierOrderRow } from '../../api/types'
import { RecoveryCodeNotice } from '../../components/RecoveryCode'
import { AuctionList } from '../../components/supplier/AuctionList'
import { PayoutDue } from '../../components/supplier/PayoutDue'
import { ButtonLink, Due, EmptyState, linkClass, Loaded, Notice, Page, Section } from '../../components/ui'
import { time } from '../../lib/format'
import { useMe } from '../../layouts/AppShell'

/** The debt line of the server, and "Pay now" on Money, which has the debt's charge. */
function Debt({ text }: { text: string }) {
  return (
    <Notice tone="bad" title="You cannot bid until you pay what you owe" actions={<ButtonLink kind="primary" to="/supplier/money">Pay now</ButtonLink>}>
      {text}
    </Notice>
  )
}

const soonest = (rows: AuctionRow[], at: (x: AuctionRow) => string | null) => rows.toSorted((a, b) => (at(a) ?? '').localeCompare(at(b) ?? ''))[0]

/** S-2.1: one Due, the most pressing of an order to accept, a live auction to bid in, or the next opening. */
function NextDue({ page, toAccept }: { page: Auctions; toAccept: SupplierOrderRow[] }) {
  const order = toAccept[0]
  if (order)
    return (
      <Due
        title={`${order.takeover ? 'Take over' : 'Accept'}: ${order.product.name}, ${order.areaName}`}
        deadline={order.acceptUntil ? `By ${time(order.acceptUntil)}` : undefined}
        action={
          <ButtonLink kind="primary" to={`/supplier/orders/${order.id}`}>
            Open the order
          </ButtonLink>
        }
      >
        {toAccept.length > 1 && <p>{toAccept.length === 2 ? '1 more order waits' : `${toAccept.length - 1} more orders wait`} for you.</p>}
      </Due>
    )
  const live = soonest(page.live, (x) => x.endsAt)
  if (live)
    return (
      <Due
        title={live.myBid === null ? `Bid on ${live.product.name}, ${live.place ?? live.areaName}` : `${live.product.name}: ${live.leading ? 'you lead' : 'you were outbid'}`}
        deadline={live.endsAt ? `Ends ${time(live.endsAt)}` : undefined}
        action={
          <ButtonLink kind="primary" to={`/supplier/auctions/${live.groupId}`}>
            {live.myBid === null ? 'Bid' : 'Open the auction'}
          </ButtonLink>
        }
      >
        {page.live.length > 1 && <p>{page.live.length - 1} more live below.</p>}
      </Due>
    )
  const coming = soonest(
    page.coming.filter((x) => x.waiting === null),
    (x) => x.opensAt,
  )
  if (coming)
    return (
      <Due
        title={`Next: ${coming.product.name}, ${coming.place ?? coming.areaName}`}
        deadline={`Bidding opens ${time(coming.opensAt)}`}
        action={<ButtonLink to="/supplier/price-list">Bid by price list</ButtonLink>}
      >
        <p>A price list bids for you when it opens, never below your limit.</p>
      </Due>
    )
  return null
}

/** /supplier: PRODUCT.md S-2. One Due, then live, coming and the last 7 days. */
export default function AuctionsPage() {
  const query = useAuctions()
  const orders = useSupplierOrders()
  const { supplier } = useMe()
  const [code, saved] = useFreshRecoveryCode()
  return (
    <Page title="Auctions" lead={query.data?.text}>
      {/* M-1: the recovery code of a new supplier account, once, before anything else. */}
      {code && <RecoveryCodeNotice code={code} onSaved={saved} />}
      {supplier && !supplier.payoutConnected && <PayoutDue />}
      {supplier?.state === 'suspended' && (
        <Notice tone="bad" title="You are suspended" actions={<ButtonLink to="/supplier/profile">Why, and what lifts it</ButtonLink>}>
          You cannot bid or take new orders now. Deliver your accepted orders; you are still paid for them.
        </Notice>
      )}
      <Loaded query={query}>
        {(page) => (
          <div className="space-y-8 lg:space-y-10">
            {/* 6.6: a debt older than 30 days stops new bids until it is paid. */}
            {page.debt ? <Debt text={page.debt} /> : <NextDue page={page} toAccept={orders.data?.toAccept ?? []} />}
            {/* S-2.2, P-15: Free counts wins and the areas of the month; no lockout, a fee per extra win. The sentence is the server's. */}
            {page.usage && (
              <p className="text-[15px] text-muted">
                {page.usage.text}
                {page.usage.areas.length > 0 && ` Areas this month: ${page.usage.areas.join(', ')}.`}{' '}
                {page.usage.counted >= page.usage.free && (
                  <Link to="/supplier/profile#plan" className={linkClass}>
                    Pro has no fee
                  </Link>
                )}
              </p>
            )}
            {/* P-4a: until a few real deliveries, what a new supplier may hold per category. */}
            {page.newSupplier.length > 0 && (
              <Notice title="Order limit">
                <ul className="space-y-1">
                  {page.newSupplier.map((x) => (
                    <li key={x.category}>{x.text}</li>
                  ))}
                </ul>
              </Notice>
            )}
            <Section title="Live now" hint="Updates by itself every few seconds.">
              {page.live.length > 0 ? (
                <AuctionList rows={page.live} />
              ) : (
                <EmptyState title="No live auction in your categories and areas" action={<ButtonLink to="/supplier/price-list">Set your price list</ButtonLink>}>
                  Auctions open by themselves before a group closes; coming ones are below. A price list bids for you when they open. More areas or categories:{' '}
                  <Link to="/supplier/profile" className={linkClass}>
                    your profile
                  </Link>
                  .
                </EmptyState>
              )}
            </Section>
            {page.coming.length > 0 && (
              <Section title="Coming" hint="Households are still joining, so the quantity can grow. The ceiling is fixed when bidding opens.">
                <AuctionList rows={page.coming} openingSaid />
              </Section>
            )}
            {page.ended.length > 0 && (
              <Section title="Ended in the last 7 days">
                <AuctionList rows={page.ended} />
              </Section>
            )}
          </div>
        )}
      </Loaded>
    </Page>
  )
}
