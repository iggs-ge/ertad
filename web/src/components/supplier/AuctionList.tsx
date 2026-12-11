import { Link } from 'react-router'
import type { AuctionRow, TripMate } from '../../api/types'
import { amount, day, money, time, unitName } from '../../lib/format'
import { bidState } from '../../lib/labels'
import { count } from '../work'
import { Icon } from '../icons'
import { Tag } from '../ui'

const listClass = 'grid gap-3 md:grid-cols-2 xl:grid-cols-3'

/** The auctions of one kind as cards: what, how much, where and until when, then the prices (S-2.1).
 *  Cards of one trip (7.2) stand together under one line, so a supplier sees that a small group can come along with a big one.
 *  The line is a heading over the cards, not a box around them: a card never lies in a card. */
/** `openingSaid`: the section above says once that the ceiling is fixed when bidding opens, so the cards do not repeat it (DESIGN 8). */
export function AuctionList({ rows, openingSaid = false }: { rows: AuctionRow[]; openingSaid?: boolean }) {
  const single = trips(rows).filter((x) => x.length === 1)
  const together = trips(rows).filter((x) => x.length > 1)
  return (
    <div className="space-y-6">
      {together.map((trip) => (
        <section key={trip[0].groupId} aria-label={`One trip: ${trip[0].areaName}`} className="space-y-3">
          <p className="flex items-start gap-2 text-[15px]">
            <Icon name="deliveries" className="mt-0.5 size-4.5 shrink-0 text-accent" />
            <span>
              <span className="font-semibold">One trip:</span> {trip[0].areaName}, delivery by {day(trip[0].day)}. Win them together and bring them in one delivery.
            </span>
          </p>
          <ul className={listClass}>
            {trip.map((x) => (
              <li key={x.groupId}>
                <AuctionCard row={x} openingSaid={openingSaid} />
              </li>
            ))}
          </ul>
        </section>
      ))}
      {single.length > 0 && (
        <ul className={listClass}>
          {single.map(([x]) => (
            <li key={x.groupId}>
              <AuctionCard row={x} openingSaid={openingSaid} />
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

/** The rows in their order, those of one trip together at the place of the first. A trip is the same for each of its groups, so its smallest id names it. */
export function trips(rows: AuctionRow[]) {
  const byTrip = new Map<number, AuctionRow[]>()
  for (const row of rows) {
    const key = Math.min(row.groupId, ...row.trip.map((x) => x.groupId))
    byTrip.set(key, [...(byTrip.get(key) ?? []), row])
  }
  return [...byTrip.values()]
}

/** "Potatoes 110 kg, Cucumbers 4 kg" */
export function tripText(trip: TripMate[]) {
  return trip.map((x) => `${x.product.name} ${amount(x.quantity, x.product.unit)}`).join(', ')
}

/** What buys automatically, at the price the server counted it at: the lowest bid, else the ceiling, which before the start is not fixed yet (S-2.1). One sentence for the card and the auction page. */
/** `openingSaid`: the auction page or the Coming section says once, above, that the ceiling is fixed at the opening (DESIGN 8), so the row does not repeat it. */
export function automaticText(row: Pick<AuctionRow, 'automaticAtLowest' | 'ceiling' | 'lowest' | 'product'>, openingSaid = false) {
  const what = amount(row.automaticAtLowest, row.product.unit)
  if (row.ceiling === null) return `${what} would buy automatically at the ceiling${openingSaid ? '' : ', which is fixed when the auction opens'}`
  return `${what} buy automatically at ${row.lowest === null ? 'the ceiling' : 'the lowest price'}`
}

/**
 * M-14, P-10: the business amount that does not count for the price, as an addition to the quantity ("+ 15 l maybe from businesses, not
 * counted for the price"). `sure` and `maybe` split every interested amount, and `quantity` leaves the uncounted business amounts out, so
 * they are sure + maybe − quantity (TECHNICAL 5). Only while the group takes wishes; null when there are none.
 */
export function notCounted(row: Pick<AuctionRow, 'state' | 'quantity' | 'sure' | 'maybe'>) {
  if (row.state !== 'open' && row.state !== 'auction') return 0
  return Math.max(0, Math.round((row.sure + row.maybe - row.quantity) * 1000) / 1000)
}

export function notCountedText(row: Pick<AuctionRow, 'state' | 'quantity' | 'sure' | 'maybe' | 'product'>) {
  const rest = notCounted(row)
  return rest > 0 ? `+ ${amount(rest, row.product.unit)} maybe from businesses, not counted for the price` : null
}

function AuctionCard({ row, openingSaid }: { row: AuctionRow; openingSaid: boolean }) {
  const unit = row.product.unit
  const live = row.state === 'auction'
  return (
    <Link
      to={`/supplier/auctions/${row.groupId}`}
      className="flex h-full flex-col gap-3 rounded-xl border border-line bg-surface p-4 transition-colors duration-150 hover:border-edge hover:bg-well/40 sm:p-5"
    >
      <div className="flex items-start justify-between gap-3">
        <div className="min-w-0">
          <p className="text-lg leading-snug font-semibold wrap-anywhere">{row.product.name}</p>
          <p className="text-sm text-muted">
            {row.place ?? row.areaName}, {row.product.kind === 'service' ? 'visits by' : 'delivery by'} {day(row.day)}
          </p>
        </div>
        <OwnTag row={row} />
      </div>

      <p className="text-[15px]">
        {amount(row.quantity, unit)} for {count(row.households, 'household')}
        {/* M-14: a business amount counts for the price only when it is sure; the rest is said as an addition, never beside the total. */}
        {notCountedText(row) && <span className="block text-muted">{notCountedText(row)}</span>}
        {row.automaticAtLowest > 0 && <span className="block text-muted">{automaticText(row, openingSaid)}</span>}
      </p>
      {row.due && <p className="text-sm text-muted">{row.due}</p>}
      {row.trip.length > 0 && <p className="text-sm text-muted">Same trip: {tripText(row.trip)}</p>}
      {row.record && <p className="text-sm text-muted">{row.record}</p>}
      {/* P-4a: a new supplier's limit, said on the card it concerns. */}
      {row.overLimit && <p className="text-sm font-medium text-warn">{row.overLimit}</p>}

      {/* Before the opening there is no lowest price and no ceiling yet: the card says when bidding opens in their place. */}
      {row.state === 'open' ? (
        <p className="mt-auto border-t border-line pt-3 text-[15px] font-medium">{row.waiting ?? `Bidding opens ${time(row.opensAt)}`}</p>
      ) : (
        <>
          <dl className="mt-auto grid grid-cols-2 gap-x-4 gap-y-1 border-t border-line pt-3 text-[15px] tabular-nums">
            <div>
              <dt className="text-sm text-muted">Lowest price</dt>
              <dd className="text-xl font-semibold">{row.lowest === null ? <span className="text-base font-normal text-muted">No bid yet</span> : money(row.lowest)}</dd>
            </div>
            <div>
              <dt className="text-sm text-muted">Ceiling</dt>
              <dd className="text-xl">{row.ceiling === null ? <span className="text-base text-muted">Not fixed</span> : money(row.ceiling)}</dd>
            </div>
            {row.myPrice !== null && (
              <div className="col-span-2 flex flex-wrap gap-x-1">
                <dt>Your price</dt>
                <dd>
                  {money(row.myPrice)} per {unitName(1, unit)}
                </dd>
              </div>
            )}
          </dl>
          {/* S-3.1: an ended auction still counts the bids placed, won and lost. */}
          <p className="text-sm text-muted">
            {live && row.endsAt ? `Ends ${time(row.endsAt)}` : row.endsAt ? `Ended ${time(row.endsAt)}` : null}
            {row.endsAt && ' · '}
            {count(row.bids, live ? 'bid' : 'bid placed', live ? 'bids' : 'bids placed')}
          </p>
        </>
      )}
    </Link>
  )
}

/** Own bid in words: leading or not while live, the state after the end. Never by colour alone. */
function OwnTag({ row }: { row: AuctionRow }) {
  if (row.myBid === null) return row.state === 'auction' ? <Tag icon="info">You have not bid</Tag> : null
  const label = bidState[row.myBid]
  const tag =
    row.myBid === 'active' ? row.leading ? <Tag tone="good">You lead</Tag> : <Tag tone="warn">Outbid</Tag> : <Tag tone={label.tone}>{label.label}</Tag>
  // S-8.3: a bid placed by a row of the price list.
  return row.byPriceList ? (
    <span className="flex flex-col items-end gap-1">
      {tag}
      <Tag icon="info">Price list</Tag>
    </span>
  ) : (
    tag
  )
}
