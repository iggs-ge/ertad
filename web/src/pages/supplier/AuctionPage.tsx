import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { useAuction } from '../../api/supplier'
import type { AuctionPage as Auction, GroupState } from '../../api/types'
import { automaticText, notCounted } from '../../components/supplier/AuctionList'
import { BidForm, RefusalLink } from '../../components/supplier/BidForm'
import { PayoutDue } from '../../components/supplier/PayoutDue'
import { ButtonLink, Facts, linkClass, Loaded, Notice, Page, Section, Tag } from '../../components/ui'
import { count, rate } from '../../components/work'
import { useMe } from '../../layouts/AppShell'
import { amount, day, money, slot, time, unitName } from '../../lib/format'
import { bidState } from '../../lib/labels'

/** /supplier/auctions/:groupId: PRODUCT.md S-3. Asks again every 3 s while live, so the lowest price and the end follow without reload. */
export default function AuctionPage() {
  const groupId = Number(useParams().groupId)
  const query = useAuction(groupId)
  useReloadAtOpening(query.data, () => void query.refetch())
  const title = query.data ? `${query.data.product.name}, ${query.data.place ?? query.data.areaName}` : 'Auction'
  return (
    <Page title={title} back={{ to: '/supplier', label: 'Auctions' }}>
      <Loaded query={query}>{(x) => <Content key={x.groupId} auction={x} />}</Loaded>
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
const quantityLabel: Record<GroupState, string> = {
  open: 'Now',
  auction: 'Now',
  answering: 'At the end',
  ordered: 'Ordered',
  done: 'Ordered',
  stopped: 'At the end',
}

function Content({ auction }: { auction: Auction }) {
  const { supplier } = useMe()
  const unit = auction.product.unit
  const live = auction.state === 'auction'
  const ended = auction.state !== 'open' && !live
  // The second tap of a double tap would land on the new, empty form and say "Please fill this in." under a placed bid: its button rests a moment.
  const [justPlaced, setJustPlaced] = useState(false)
  useEffect(() => {
    if (!justPlaced) return
    const timer = setTimeout(() => setJustPlaced(false), 1500)
    return () => clearTimeout(timer)
  }, [justPlaced])
  return (
    <div className="grid grid-cols-[minmax(0,1fr)] gap-8 lg:grid-cols-[minmax(0,1fr)_22rem] lg:gap-10">
      <div className="min-w-0 space-y-8">
        <Live auction={auction} />
        {auction.result && <Notice tone={auction.myBid?.state === 'won' ? 'good' : 'neutral'}>{auction.result}</Notice>}
        {auction.overLimit && <Notice tone="warn" title="Order limit">{auction.overLimit}</Notice>}
        {auction.myBid && <OwnBid auction={auction} />}
        {auction.form ? (
          <Section title={auction.myBid ? 'Lower your bid' : 'Your bid'}>
            {/* A new form after the own bid changed, so it starts from what is true now. */}
            <BidForm key={auction.myBid?.placedAt ?? 'new'} auction={auction} form={auction.form} justPlaced={justPlaced} onPlaced={() => setJustPlaced(true)} />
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
              { label: auction.place ? 'Building or street' : 'Area', value: auction.place ? `${auction.place}, ${auction.areaName}` : auction.areaName },
              { label: auction.product.kind === 'service' ? 'Visits by' : 'Delivery by', value: auction.due ?? day(auction.day) },
              {
                label: quantityLabel[auction.state],
                value: `${amount(auction.quantity, unit)}, ${count(auction.households, 'household')}`,
              },
              // M-14: a business amount counts for the price only while it is sure; the rest is an addition, not part of the quantity above.
              ...(notCounted(auction) > 0
                ? [{ label: 'Maybe from businesses', value: `+ ${amount(notCounted(auction), unit)}, not counted for the price` }]
                : []),
              // After the end nothing more buys automatically (the server sends 0).
              ...(ended
                ? []
                : [
                    {
                      label: 'Automatic',
                      value: automaticText(auction, auction.state === 'open'),
                    },
                  ]),
              // Before the opening there is no ceiling yet; the box above says when it is fixed, once (DESIGN 8).
              ...(auction.ceiling === null && auction.ceilingText === null
                ? []
                : [
                    {
                      label: 'Ceiling',
                      value: auction.ceilingText ?? `${money(auction.ceiling!)} per ${unitName(1, unit)}`,
                    },
                  ]),
            ]}
          />
          {!ended && <p className="mt-3 text-sm text-muted">Interested households are not yet bound. You are paid for what households pay for.</p>}
        </Section>
        {auction.record && <p className="text-[15px] text-muted">{auction.record}</p>}
        {auction.trip.length > 0 && <Trip auction={auction} />}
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
  // S-3.1: before it opens the largest text says when, never a dash.
  if (auction.state === 'open')
    return (
      <section aria-label="When bidding opens" className="rounded-xl border border-line bg-surface p-4 sm:p-5">
        <p className="text-2xl leading-snug font-semibold sm:text-[2rem]">{auction.stateText}</p>
        <p className="mt-2 text-[15px] text-muted">The ceiling is fixed then. A price list bids for you at that moment.</p>
        {/* S-8: the one thing to do before the opening. */}
        <ButtonLink to="/supplier/price-list" className="mt-4 max-sm:w-full">
          Bid by price list
        </ButtonLink>
      </section>
    )
  return (
    <section aria-label="Live price" className="rounded-xl border border-line bg-surface p-4 sm:p-5">
      <div className="flex flex-wrap items-end justify-between gap-x-8 gap-y-3">
        <div aria-live="polite" aria-atomic="true">
          <p className="text-sm text-muted">
            {auction.state === 'auction' ? 'Lowest price' : 'Final lowest price'} {auction.bids > 0 && `of ${count(auction.bids, 'bid')}${auction.state === 'auction' ? '' : ' placed'}`}
          </p>
          <p className="text-[2.5rem] leading-none font-semibold tabular-nums">{auction.lowest === null ? <span className="text-2xl">No bid yet</span> : money(auction.lowest)}</p>
          {auction.lowest !== null && <p className="mt-1 text-[15px] text-muted">{`per ${unitName(1, unit)}, at ${amount(auction.quantity, unit)}`}</p>}
        </div>
        {auction.myBid?.state === 'active' && (
          <div className="text-[15px]" aria-live="polite">
            {leading ? <Tag tone="good">You lead</Tag> : <Tag tone="warn">Outbid</Tag>}
            <p className="mt-1">Your price now {money(auction.myBid.priceNow)}</p>
          </div>
        )}
      </div>
      {/* While it runs, the server's sentence repeats the lowest price and the end: the card says them once. */}
      {auction.state === 'auction' && auction.endsAt ? (
        <p className="mt-4 border-t border-line pt-3 text-[15px]" aria-live="polite">
          Ends <strong className="font-semibold tabular-nums">{time(auction.endsAt)}</strong>
          {moved ? ' (moved by a bid near the end)' : ', later if bids come at the end'}
        </p>
      ) : (
        <p className="mt-4 border-t border-line pt-3 text-[15px]">{auction.stateText}</p>
      )}
    </section>
  )
}

function OwnBid({ auction }: { auction: Auction }) {
  const bid = auction.myBid!
  const unit = auction.product.unit
  const state = bidState[bid.state]
  return (
    <Section title="Your bid" hint={auction.byPriceList ? 'Placed by your price list. A bid of your own here replaces it, and the row bids no more in this auction.' : undefined} actions={<Tag tone={state.tone}>{state.label}</Tag>}>
      <Facts
        items={[
          { label: 'Price', value: `${money(bid.price)} per ${unitName(1, unit)}` },
          ...(bid.steps.length > 0
            ? [
                {
                  label: 'For more',
                  value: bid.steps.map((x) => `from ${amount(x.from, unit)}: ${money(x.price)}`).join(', '),
                },
              ]
            : []),
          ...(bid.minimum !== null ? [{ label: 'Minimum', value: amount(bid.minimum, unit) }] : []),
          { label: auction.product.kind === 'service' ? 'First visit day' : 'Delivery', value: day(bid.deliveryDay) },
          // A service bid has visit windows, not ways.
          ...(auction.product.kind === 'service'
            ? bid.windows && bid.windows.length > 0
              ? [
                  {
                    label: bid.windows.length > 1 ? 'Visit windows' : 'Visit window',
                    value: bid.windows.map((x) => `${day(x.day)}, ${slot(x)}, up to ${count(x.visits, 'visit')}`).join('; '),
                  },
                ]
              : []
            : [
                {
                  label: 'Ways',
                  value: [bid.door && `To the door, ${slot(bid.door)}`, bid.pickupPoint && `Pickup at ${bid.pickupPoint.name}, ${bid.pickupPoint.address}`].filter(Boolean).join('; '),
                },
              ]),
          {
            label: 'Commission',
            value: `${rate(bid.commissionPercent)}, at least the minimum, fixed for this auction`,
          },
          ...(bid.totals ? [{ label: 'Money', value: bid.totals }] : []),
          { label: 'Placed', value: time(bid.placedAt) },
        ]}
      />
    </Section>
  )
}

function CannotBid({ text }: { text: string }) {
  const { supplier } = useMe()
  const action = supplier?.state === 'suspended' ? <ButtonLink to="/supplier/profile">Why, and what lifts it</ButtonLink> : <RefusalLink text={text} />

  return (
    <Notice title="You cannot bid here now" actions={action}>
      {text}
    </Notice>
  )
}

/** 7.2: the other groups of the same area, category and delivery day. One supplier can win them all and bring them in one trip. */
function Trip({ auction }: { auction: Auction }) {
  return (
    <Section title="Same trip" hint={`${auction.areaName}, delivery by ${day(auction.day)}. Win them together and bring them in one delivery.`}>
      <ul className="space-y-1.5 text-[15px]">
        {auction.trip.map((x) => (
          <li key={x.groupId}>
            <Link to={`/supplier/auctions/${x.groupId}`} className={`inline-flex min-h-11 items-center ${linkClass}`}>
              {x.product.name}, {amount(x.quantity, x.product.unit)}
            </Link>
            <span className="text-muted"> · {x.state === 'auction' ? 'live' : 'bidding not open yet'}</span>
          </li>
        ))}
      </ul>
    </Section>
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
