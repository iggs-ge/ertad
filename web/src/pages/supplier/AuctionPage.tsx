import { useEffect, useState } from 'react'
import { useParams } from 'react-router'
import { useAuction } from '../../api/supplier'
import type { AuctionPage as Auction, GroupState } from '../../api/types'
import { automaticText } from '../../components/supplier/AuctionList'
import { BidForm } from '../../components/supplier/BidForm'
import { PayoutDue } from '../../components/supplier/PayoutDue'
import { ButtonLink, Facts, Loaded, Notice, Page, Section, Tag } from '../../components/ui'
import { count, rate } from '../../components/work'
import { useMe } from '../../layouts/AppShell'
import { amount, day, money, slot, time } from '../../lib/format'
import { bidState } from '../../lib/labels'

/** /supplier/auctions/:groupId: PRODUCT.md S-3. Asks again every 3 s while live, so the lowest price and the end follow without reload. */
export default function AuctionPage() {
  const groupId = Number(useParams().groupId)
  const query = useAuction(groupId)
  useReloadAtOpening(query.data, () => void query.refetch())
  const title = query.data ? `${query.data.product.name}, ${query.data.areaName}` : 'Auction'
  return (
    <Page title={title} back={{ to: '/supplier', label: 'Auctions' }}>
      <Loaded query={query}>{(x) => <Content auction={x} />}</Loaded>
    </Page>
  )
}

/** An auction that is not open yet: the server says "Bidding opens ...". The page asks again at that moment of the server's clock. */
function useReloadAtOpening(auction: Auction | undefined, reload: () => void) {
  const { now } = useMe()
  const opensAt = auction?.state === 'open' ? auction.opensAt : null
  useEffect(() => {
    if (!opensAt) return
    const wait = Date.parse(opensAt) - Date.parse(now)
    if (wait < 0 || wait > 2 ** 31 - 1) return
    const timer = setTimeout(reload, wait + 1000)
    return () => clearTimeout(timer)
  }, [opensAt, now, reload])
}

/** After the end the quantity is the one at the end, and once ordered the ordered one (TECHNICAL.md AuctionPage). */
const quantityLabel: Record<GroupState, string> = { open: 'Now', auction: 'Now', answering: 'At the end', ordered: 'Ordered', done: 'Ordered', stopped: 'At the end' }

function Content({ auction }: { auction: Auction }) {
  const { supplier } = useMe()
  const unit = auction.product.unit
  const live = auction.state === 'auction'
  const ended = auction.state !== 'open' && !live
  return (
    <div className="grid grid-cols-[minmax(0,1fr)] gap-8 lg:grid-cols-[minmax(0,1fr)_22rem] lg:gap-10">
      <div className="min-w-0 space-y-8">
        <Live auction={auction} />
        {auction.result && <Notice tone={auction.myBid?.state === 'won' ? 'good' : 'neutral'}>{auction.result}</Notice>}
        {auction.myBid && <OwnBid auction={auction} />}
        {auction.form ? (
          <Section title={auction.myBid ? 'Lower your bid' : 'Your bid'}>
            {/* A new form after the own bid changed, so it starts from what is true now. */}
            <BidForm key={auction.myBid?.placedAt ?? 'new'} auction={auction} form={auction.form} />
          </Section>
        ) : (
          // The state sentence above may already say it ("Bidding opens …").
          auction.cannotBid && auction.cannotBid !== auction.stateText && <CannotBid text={auction.cannotBid} />
        )}
        {live && !auction.form && supplier && !supplier.payoutConnected && <PayoutDue />}
      </div>

      <aside className="space-y-8">
        <Section title="The group">
          <Facts
            items={[
              { label: 'What we accept', value: auction.product.accept },
              { label: 'Area', value: auction.areaName },
              { label: 'Delivery by', value: day(auction.day) },
              {
                label: quantityLabel[auction.state],
                value: `${amount(auction.quantity, unit)}, ${count(auction.households, 'household')}`,
              },
              // After the end nothing more buys automatically (the server sends 0).
              ...(ended
                ? []
                : [
                    {
                      label: 'Automatic',
                      value: automaticText(auction),
                    },
                  ]),
              {
                label: 'Ceiling',
                value: auction.ceiling === null ? 'Fixed when the auction opens' : `${money(auction.ceiling)} per ${unit}`,
              },
            ]}
          />
          {!ended && <p className="mt-3 text-sm text-muted">Interested households are not yet bound. You are paid for what households pay for.</p>}
        </Section>
        <History auction={auction} />
        <Section title="Rules">
          <ul className="list-disc space-y-1.5 pl-5 text-[15px]">
            {auction.rules.map((x) => (
              <li key={x}>{x}</li>
            ))}
          </ul>
        </Section>
      </aside>
    </div>
  )
}

/** The lowest price, never who bid it, and the end. A moved end is said in words (anti-sniping). */
function Live({ auction }: { auction: Auction }) {
  const unit = auction.product.unit
  const [firstEnd] = useState(auction.endsAt)
  const moved = Boolean(firstEnd && auction.endsAt && auction.endsAt > firstEnd)
  const leading = auction.myBid?.state === 'active' && auction.leading
  return (
    <section aria-label="Live price" className="rounded-xl border border-line bg-surface p-4 sm:p-5">
      <div className="flex flex-wrap items-end justify-between gap-x-8 gap-y-3">
        <div aria-live="polite" aria-atomic="true">
          <p className="text-sm text-muted">Lowest price {auction.bids > 0 && `of ${count(auction.bids, 'bid')}`}</p>
          <p className="text-[2.5rem] leading-none font-semibold tabular-nums">{auction.lowest === null ? '–' : money(auction.lowest)}</p>
          <p className="mt-1 text-[15px] text-muted">{auction.lowest === null ? 'No bid yet' : `per ${unit}, at ${amount(auction.quantity, unit)}`}</p>
        </div>
        {auction.myBid?.state === 'active' && (
          <div className="text-[15px]" aria-live="polite">
            {leading ? <Tag tone="good">You lead</Tag> : <Tag tone="warn">Outbid</Tag>}
            <p className="mt-1">Your price now {money(auction.myBid.priceNow)}</p>
          </div>
        )}
      </div>
      <p className="mt-4 border-t border-line pt-3 text-[15px]">{auction.stateText}</p>
      {auction.state === 'auction' && auction.endsAt && (
        <p className="mt-1 text-[15px]" aria-live="polite">
          Ends <strong className="font-semibold tabular-nums">{time(auction.endsAt)}</strong>
          {moved && ` (moved by a bid near the end)`}
        </p>
      )}
    </section>
  )
}

function OwnBid({ auction }: { auction: Auction }) {
  const bid = auction.myBid!
  const unit = auction.product.unit
  const state = bidState[bid.state]
  return (
    <Section title="Your bid" actions={<Tag tone={state.tone}>{state.label}</Tag>}>
      <Facts
        items={[
          { label: 'Price', value: `${money(bid.price)} per ${unit}` },
          ...(bid.steps.length > 0
            ? [
                {
                  label: 'For more',
                  value: bid.steps.map((x) => `from ${amount(x.from, unit)}: ${money(x.price)}`).join(', '),
                },
              ]
            : []),
          ...(bid.minimum !== null ? [{ label: 'Minimum', value: amount(bid.minimum, unit) }] : []),
          { label: 'Delivery', value: day(bid.deliveryDay) },
          {
            label: 'Ways',
            value: [bid.door && `To the door, ${slot(bid.door)}`, bid.pickupPoint && `Pickup at ${bid.pickupPoint.name}, ${bid.pickupPoint.address}`].filter(Boolean).join('; '),
          },
          {
            label: 'Commission',
            value: `${rate(bid.commissionPercent)}, fixed for this auction`,
          },
          { label: 'Placed', value: time(bid.placedAt) },
        ]}
      />
    </Section>
  )
}

function CannotBid({ text }: { text: string }) {
  const { supplier } = useMe()
  const action =
    supplier?.state === 'suspended' ? <ButtonLink to="/supplier/profile">Why, and what lifts it</ButtonLink> : /\bPro\b/.test(text) ? <ButtonLink to="/supplier/money">See Pro</ButtonLink> : null
  return (
    <Notice title="You cannot bid here now" actions={action}>
      {text}
    </Notice>
  )
}

/** S-3.1: prices and times, never names. */
function History({ auction }: { auction: Auction }) {
  return (
    <Section title="Bids" hint="Prices at the present quantity. Who bid is never shown.">
      {auction.history.length > 0 ? (
        <ol className="divide-y divide-line rounded-xl border border-line bg-surface">
          {auction.history.map((x, i) => (
            <li key={i} className="flex items-baseline justify-between gap-3 px-4 py-2.5 tabular-nums">
              <span className="font-medium">
                {money(x.price)}
                {x.mine && <span className="ml-2 text-sm font-normal text-accent">you</span>}
              </span>
              <span className="text-sm text-muted">{time(x.at)}</span>
            </li>
          ))}
        </ol>
      ) : (
        <p className="text-muted">No bid yet.</p>
      )}
    </Section>
  )
}
