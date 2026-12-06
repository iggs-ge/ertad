import type { ReactNode } from 'react'
import { Link } from 'react-router'
import type { Comparison, GroupCard as GroupCardData, GroupPage, GroupPrice, Money, ShopPrice, Unit } from '../api/types'
import { amount, day, dayWithYear, money, time } from '../lib/format'
import { CategoryTile } from './drawings'
import { Icon } from './icons'

// ---- households as lit windows ----

const MOST_WINDOWS = 60

/**
 * The sign of Ertad: a wall with one lit window for each household, never more and never an empty one, so it invents nothing.
 * `mine` gives the own window a white frame; `justJoined` lights it up once, after a join.
 */
export function Windows({ households, mine = false, justJoined = false, children }: { households: number; mine?: boolean; justJoined?: boolean; children?: ReactNode }) {
  const shown = Math.min(households, MOST_WINDOWS)
  return (
    <div className="bg-wall px-4 py-3 text-on-wall sm:px-5">
      {shown > 0 && (
        <div aria-hidden="true" className="mb-2.5 flex flex-wrap gap-x-1.5 gap-y-2">
          {Array.from({ length: shown }, (_, i) => {
            const own = mine && i === shown - 1
            return (
              <span
                key={i}
                className={`relative h-5.5 w-4 rounded-t-full bg-lamp ${own ? 'mx-1 outline-2 outline-offset-2 outline-on-wall' : ''} ${own && justJoined ? 'animate-light' : ''}`}
              >
                <span className="absolute inset-x-0 top-2 h-px bg-wall/80" />
                <span className="absolute inset-y-0 left-1/2 w-px -translate-x-1/2 bg-wall/80" />
              </span>
            )
          })}
          {households > shown && <span className="text-sm">and {households - shown} more</span>}
        </div>
      )}
      <div className="flex flex-wrap items-baseline justify-between gap-x-4 text-[15px]">
        <span className="font-medium">
          {households === 1 ? '1 household' : `${households} households`}
          {mine && (households === 1 ? ', yours' : ', with yours')}
        </span>
        {children}
      </div>
    </div>
  )
}

// ---- prices ----

/** The price a member pays, everything included (G-2). The unit always stands beside it. */
export function Price({ price, unit, size = 'normal' }: { price: Money; unit: Unit; size?: 'normal' | 'large' }) {
  return (
    <span className="whitespace-nowrap">
      <span className={`font-semibold tracking-[-0.015em] ${size === 'large' ? 'text-[2.5rem] leading-none' : 'text-[1.75rem] leading-none'}`}>{money(price)}</span>{' '}
      <span className="text-muted">per {unit}</span>
    </span>
  )
}

/** One line for cards and lists. No recent shop price, no claim. */
export function ComparisonText({ comparison }: { comparison: Comparison | null }) {
  if (!comparison) return <span className="text-muted">No recent shop price to compare with</span>
  if (comparison.percentBelow !== null) {
    return <span className="font-medium text-good">{comparison.percentBelow}% below the shop price</span>
  }
  if (comparison.difference < 0) return <span className="font-medium text-warn">{money(-comparison.difference)} more than the shop price</span>
  return <span className="text-muted">About the shop price</span>
}

/** Where the shop price comes from. Always beside a comparison on a page of its own (M-5.3). */
export const shopSource = (shop: ShopPrice) => `${shop.source}, ${dayWithYear(shop.seenOn)}`

/** Says that a price is live without moving: the auction runs, the number can still fall. */
export function LiveMark() {
  return (
    <p className="flex items-center gap-1.5 text-sm font-medium text-accent">
      <span aria-hidden="true" className="size-2 rounded-full bg-accent" />
      Live auction
    </p>
  )
}

/** The price of a group in its three forms (GroupPrice), for cards (M-4). Member screens never say "step". */
export function GroupPriceBlock({ price, unit, shopPrice, comparison }: { price: GroupPrice; unit: Unit; shopPrice: ShopPrice | null; comparison: Comparison | null }) {
  if (price.kind === 'none' || (price.kind === 'live' && price.price === null)) {
    return (
      <div>
        {price.kind === 'live' && <LiveMark />}
        <p className="text-xl leading-8 font-semibold">{price.kind === 'live' ? 'Waiting for the first bid' : 'No price yet'}</p>
        <p className="text-[15px] text-muted">{shopPrice ? `Shop price ${money(shopPrice.price)} per ${unit}` : 'No recent shop price to compare with'}</p>
      </div>
    )
  }
  return (
    <div className="space-y-1">
      {price.kind === 'live' ? <LiveMark /> : <p className="text-sm font-medium text-muted">Final price</p>}
      <p>
        <Price price={price.price!} unit={unit} />
      </p>
      <p className="text-[15px]">
        <ComparisonText comparison={comparison} />
      </p>
      {price.kind === 'live' && price.next && (
        <p className="text-[15px]">
          From {amount(price.next.from, unit)}: <strong className="font-semibold">{money(price.next.price)}</strong> ({amount(price.next.missing, unit)} more needed)
        </p>
      )}
    </div>
  )
}

/** A group in a list (M-4). The name is the link; `action` is the one button, "Join" or "Change". `showArea` when the list has groups of more than one area. */
export function GroupCard({ group, action, showArea = false }: { group: GroupCardData; action?: ReactNode; showArea?: boolean }) {
  const { product } = group
  const until = group.state === 'auction' && group.endsAt ? group.endsAt : group.closesAt
  return (
    <article className="relative flex h-full flex-col overflow-hidden rounded-xl border border-line bg-surface">
      <div className="flex flex-1 flex-col gap-4 p-4 sm:p-5">
        <div className="flex items-start gap-3">
          <CategoryTile category={product.category} />
          <div className="min-w-0 flex-1">
            <h3 className="text-lg leading-snug font-semibold break-words">
              <Link to={`/g/${group.code}`} className="hover:underline">
                {product.name}
              </Link>
            </h3>
            <p className="text-[15px] text-muted">{showArea ? `${group.areaName}. ${group.deliveryText}` : group.deliveryText}</p>
          </div>
        </div>
        <GroupPriceBlock price={group.price} unit={product.unit} shopPrice={group.shopPrice} comparison={group.comparison} />
        {group.state !== 'open' && group.state !== 'auction' && <p className="text-[15px]">{group.stateText}</p>}
        <div className="mt-auto flex items-center justify-between gap-3">
          {group.state === 'open' || group.state === 'auction' ? (
            <p className="min-w-0 text-[15px] text-muted">
              {group.mine === null ? (group.state === 'auction' ? 'Auction and joining end' : 'Join until') : <strong className="font-semibold text-ink">You want {amount(group.mine, product.unit)}</strong>}
              <br />
              <span className={group.mine === null ? 'text-ink' : ''}>
                {group.mine === null ? '' : 'Until '}
                {time(until)}
              </span>
            </p>
          ) : (
            group.mine !== null && <p className="text-[15px] font-semibold">You want {amount(group.mine, product.unit)}</p>
          )}
          {action}
        </div>
      </div>
      <Windows households={group.households} mine={group.mine !== null}>
        <span className="text-on-wall-soft">{amount(group.quantity, product.unit)} together</span>
      </Windows>
    </article>
  )
}

// ---- timeline (M-5.4) ----

/** `beforeEnd`: until the auction ends the delivery day is the last possible one, so it reads "by Thu 17 Dec" (G-11). */
export function Timeline({ steps, beforeEnd = false }: { steps: GroupPage['timeline']; beforeEnd?: boolean }) {
  const next = steps.findIndex((x) => !x.done)
  return (
    <ol>
      {steps.map((x, i) => (
        <li key={x.key} aria-current={i === next ? 'step' : undefined} className="relative flex gap-3 pb-5 last:pb-0">
          {i < steps.length - 1 && <span aria-hidden="true" className={`absolute top-6 bottom-0 left-[11px] w-0.5 ${x.done ? 'bg-accent' : 'bg-line'}`} />}
          <span
            aria-hidden="true"
            className={`grid size-6 shrink-0 place-items-center rounded-full border-2 ${x.done ? 'border-accent bg-accent text-on-accent' : i === next ? 'border-accent bg-surface' : 'border-line bg-surface'}`}
          >
            {x.done && <Icon name="check" className="size-3.5" />}
          </span>
          <span className={i === next ? 'font-semibold' : x.done ? '' : 'text-muted'}>
            {x.label}
            {(x.at || x.day) && <span className="block text-[15px] font-normal text-muted">{x.at ? time(x.at) : `${beforeEnd && x.key === 'delivery' ? 'by ' : ''}${day(x.day!)}`}</span>}
          </span>
        </li>
      ))}
    </ol>
  )
}
