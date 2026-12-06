import { Link } from 'react-router'
import type { AuctionRow } from '../../api/types'
import { amount, day, money, time } from '../../lib/format'
import { bidState } from '../../lib/labels'
import { count } from '../work'
import { Tag } from '../ui'

/** The auctions of one kind as cards: what, how much, where and until when, then the prices (S-2.1). */
export function AuctionList({ rows }: { rows: AuctionRow[] }) {
  return (
    <ul className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
      {rows.map((x) => (
        <li key={x.groupId}>
          <AuctionCard row={x} />
        </li>
      ))}
    </ul>
  )
}

/** What buys automatically, at the price the server counted it at: the lowest bid, else the ceiling, which before the start is not fixed yet (S-2.1). One sentence for the card and the auction page. */
export function automaticText(row: Pick<AuctionRow, 'automaticAtLowest' | 'ceiling' | 'lowest' | 'product'>) {
  const what = amount(row.automaticAtLowest, row.product.unit)
  if (row.ceiling === null) return `${what} would buy automatically at the ceiling, which is fixed when the auction opens`
  return `${what} buy automatically at ${row.lowest === null ? 'the ceiling' : 'the lowest price'}`
}

function AuctionCard({ row }: { row: AuctionRow }) {
  const unit = row.product.unit
  const live = row.state === 'auction'
  return (
    <Link
      to={`/supplier/auctions/${row.groupId}`}
      className="flex h-full flex-col gap-3 rounded-xl border border-line bg-surface p-4 transition-colors duration-150 hover:border-edge hover:bg-well/40 sm:p-5"
    >
      <div className="flex items-start justify-between gap-3">
        <div className="min-w-0">
          <p className="text-lg leading-snug font-semibold break-words">{row.product.name}</p>
          <p className="text-sm text-muted">
            {row.areaName}, delivery by {day(row.day)}
          </p>
        </div>
        <OwnTag row={row} />
      </div>

      <p className="text-[15px]">
        {amount(row.quantity, unit)} for {count(row.households, 'household')}
        {row.automaticAtLowest > 0 && (
          <span className="block text-muted">
            {automaticText(row)}
          </span>
        )}
      </p>

      <dl className="mt-auto grid grid-cols-2 gap-x-4 gap-y-1 border-t border-line pt-3 text-[15px] tabular-nums">
        <div>
          <dt className="text-sm text-muted">Lowest price</dt>
          <dd className="text-xl font-semibold">{row.lowest === null ? '–' : money(row.lowest)}</dd>
        </div>
        <div>
          <dt className="text-sm text-muted">Ceiling</dt>
          <dd className="text-xl">{row.ceiling === null ? '–' : money(row.ceiling)}</dd>
        </div>
        {row.myPrice !== null && (
          <div className="col-span-2">
            <dt className="sr-only">Your price</dt>
            <dd>
              Your price {money(row.myPrice)} per {unit}
            </dd>
          </div>
        )}
      </dl>

      <p className="flex items-center gap-1.5 text-sm text-muted">
        {row.state === 'open' ? `Bidding opens ${time(row.opensAt)}` : live && row.endsAt ? `Ends ${time(row.endsAt)}` : row.endsAt ? `Ended ${time(row.endsAt)}` : null}
        {live && <span className="text-muted">· {count(row.bids, 'bid')}</span>}
      </p>
    </Link>
  )
}

/** Own bid in words: leading or not while live, the state after the end. Never by colour alone. */
function OwnTag({ row }: { row: AuctionRow }) {
  if (row.myBid === null) return row.state === 'auction' ? <Tag icon="info">No bid yet</Tag> : null
  if (row.myBid === 'active') return row.leading ? <Tag tone="good">You lead</Tag> : <Tag tone="warn">Outbid</Tag>
  const label = bidState[row.myBid]
  return <Tag tone={label.tone}>{label.label}</Tag>
}
