import type { ReactNode } from 'react'
import { Link } from 'react-router'
import type { Comparison, GroupCard as GroupCardData, GroupPage, GroupPrice, Money, ShopPrice, Unit } from '../api/types'
import { amount, day, dayWithYear, money, time, unitName } from '../lib/format'
import { ProductTile } from './drawings'
import { Icon } from './icons'
import { ButtonLink, SeasonChip, WindowChip } from './ui'

// ---- households as lit windows ----

const MOST_WINDOWS = 60

/**
 * The sign of Ertad: a wall with one lit window for each household, never more and never an empty one, so it invents nothing.
 * `mine` gives the own window a white frame; `justJoined` lights it up once, after a join. `far`: the own window is lit from abroad
 * (a payer's home, v5), in moonlight blue. `households` null: below the privacy minimum (G-18), no windows and "a few neighbours".
 * `noun` names one window: "household", or "flat" on a captain's building.
 */
export function Windows({
  households,
  mine = false,
  far = false,
  justJoined = false,
  noun = 'household',
  children,
}: {
  households: number | null
  mine?: boolean
  far?: boolean
  justJoined?: boolean
  noun?: string
  children?: ReactNode
}) {
  if (households === null)
    return (
      <div className="flex flex-wrap items-baseline justify-between gap-x-4 bg-wall px-4 py-3 text-[15px] text-on-wall sm:px-5">
        <span className="font-medium">A few neighbours{mine ? ', with you' : ''}</span>
        {children}
      </div>
    )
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
                className={`relative h-5.5 w-4 rounded-t-full ${own && far ? 'bg-far' : 'bg-lamp'} ${own ? 'mx-1 outline-2 outline-offset-2 outline-on-wall' : ''} ${own && justJoined ? 'animate-light' : ''}`}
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
          {households === 1 ? `1 ${noun}` : `${households} ${noun}s`}
          {mine && (households === 1 ? ', yours' : ', with yours')}
          {far && ' · yours paid from abroad'}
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
      <span className="text-muted">per {unitName(1, unit)}</span>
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

/**
 * The price of a group in its three forms (GroupPrice), for cards (M-4). Member screens never say "step".
 * `waiting`: the group waits (GroupCard.waitingFor), and the server's sentence says for what, so no one joins a group that looks as if it will run.
 */
export function GroupPriceBlock({
  price,
  unit,
  shopPrice,
  comparison,
  waiting = false,
}: {
  price: GroupPrice
  unit: Unit
  shopPrice: ShopPrice | null
  comparison: Comparison | null
  waiting?: boolean
}) {
  if (price.kind === 'none') {
    // v5: before the auction the card leads with what the person knows, the shop price, and when bidding opens.
    return (
      <div>
        {/* M-4 a: the shop price, then when bidding opens on a line of its own (a separator would hang at the end of a wrapped line). */}
        <p>
          {shopPrice ? (
            <>
              <span className="text-xl leading-8 font-semibold">{money(shopPrice.price)}</span> <span className="text-muted">per {unitName(1, unit)} in the shop</span>
            </>
          ) : (
            <span className="text-xl leading-8 font-semibold">No price yet</span>
          )}
        </p>
        <p className="text-[15px]">{waiting ? price.text : `Bidding opens ${time(price.opensAt)}`}</p>
        {price.lastRound && <p className="text-sm text-muted">{price.lastRound}</p>}
      </div>
    )
  }
  if (price.kind === 'live' && price.price === null) {
    return (
      <div>
        <LiveMark />
        <p className="text-xl leading-8 font-semibold">Waiting for the first bid</p>
        <p className="text-[15px] text-muted">{shopPrice ? `Shop price ${money(shopPrice.price)} per ${unitName(1, unit)}` : 'No recent shop price to compare with'}</p>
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

/**
 * A group in a list (M-4). The name is the link; `action` is the one button, "Join" or "Change". `showArea` when the list has groups of more than one area.
 * A weak group (v5, M-5.6) says so, and Share becomes the main button; the page's action steps back.
 */
export function GroupCard({ group, action, showArea = false }: { group: GroupCardData; action?: ReactNode; showArea?: boolean }) {
  const { product } = group
  const until = group.state === 'auction' && group.endsAt ? group.endsAt : group.closesAt
  const marks = [group.season && <SeasonChip key="s">{group.season}</SeasonChip>, group.windows && <WindowChip key="w">{group.windows}</WindowChip>].filter(Boolean)
  return (
    <article className="relative flex h-full flex-col overflow-hidden rounded-xl border border-line bg-surface">
      <div className="flex flex-1 flex-col gap-3 p-4 sm:p-5">
        <div className="flex items-start gap-3">
          <ProductTile product={product} />
          <div className="min-w-0 flex-1">
            <h3 className="text-lg leading-snug font-semibold wrap-anywhere">
              {/* Stretched over the card (DESIGN 4: 44 px targets): the name alone is 22 px high, the whole card is the way to the group page. */}
              <Link to={`/g/${group.code}`} className="hover:underline after:absolute after:inset-0 after:rounded-xl">
                {product.name}
              </Link>
            </h3>
            {/* M-4: the delivery day stands only on the group page; the card names the building or street, and the area when the list mixes areas. */}
            {(group.place || showArea) && <p className="text-[15px] text-muted">{[group.place, showArea && group.areaName].filter(Boolean).join(' · ')}</p>}
            <HouseholdsLine group={group} />
          </div>
        </div>
        {marks.length > 0 && <div className="-mt-1 flex flex-wrap gap-2">{marks}</div>}
        <GroupPriceBlock price={group.price} unit={product.unit} shopPrice={group.shopPrice} comparison={group.comparison} waiting={group.waitingFor !== null} />
        {group.state !== 'open' && group.state !== 'auction' && <p className="text-[15px]">{group.stateText}</p>}
        {/* M-4: no round history on household cards; the join dialog says it only when it matters (M-5.7). */}
        {group.weak && <p className="text-[15px]">{group.weak}</p>}
        <div className="mt-auto flex items-center justify-between gap-3">
          {group.state === 'open' || group.state === 'auction' ? (
            <p className="min-w-0 text-[15px] text-muted">
              {group.mine === null ? (
                <>
                  {group.state === 'auction' ? 'Auction ends' : 'Join until'} <span className="text-ink">{time(until)}</span>
                </>
              ) : (
                <>
                  <strong className="font-semibold text-ink">You want {amount(group.mine, product.unit)}</strong>, until {time(until)}
                </>
              )}
            </p>
          ) : (
            group.mine !== null && <p className="text-[15px] font-semibold">You want {amount(group.mine, product.unit)}</p>
          )}
          {/* The text wraps, never the button (5.1 findings round 3: "See" broke into "Se" over "e" at 390 px). `relative` keeps the buttons above the card's stretched link. */}
          {group.weak ? (
            <span className="relative flex flex-wrap justify-end gap-2 whitespace-nowrap">
              <ButtonLink kind="primary" icon="share" to={`/s/${group.code}`}>
                Share
              </ButtonLink>
              {action}
            </span>
          ) : (
            action && <span className="relative shrink-0 whitespace-nowrap">{action}</span>
          )}
        </div>
      </div>
    </article>
  )
}

/**
 * M-4, G-18 on a card: households and quantity in one line under the name, behind one small lit window. The full wall with a window per
 * household stands on the group page; on a card it would outweigh the price and the button.
 */
function HouseholdsLine({ group }: { group: GroupCardData }) {
  const mine = group.mine !== null
  const households = group.few ? null : group.households
  const who =
    households === null
      ? `A few neighbours${mine ? ', with you' : ''}`
      : `${households === 1 ? '1 household' : `${households} households`}${mine ? (households === 1 ? ', yours' : ', with yours') : ''}`
  return (
    <p className="mt-0.5 flex items-center gap-2 text-[15px]">
      <span aria-hidden="true" className="flex size-5 shrink-0 items-end justify-center rounded bg-wall pb-0.5">
        <span className="h-3 w-2 rounded-t-full bg-lamp" />
      </span>
      <span className="min-w-0">
        {who}
        {households !== null && group.quantity !== null && <span className="text-muted"> · {amount(group.quantity, group.product.unit)} together</span>}
      </span>
    </p>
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
            {(x.at || x.day) && (
              <span className="block text-[15px] font-normal text-muted">{x.at ? time(x.at) : `${beforeEnd && x.key === 'delivery' ? 'by ' : ''}${day(x.day!)}`}</span>
            )}
          </span>
        </li>
      ))}
    </ol>
  )
}

/**
 * A payer's home (v5, M-12): the household's window lit from abroad, in moonlight blue, on the wall of the house, with the words "paid from abroad" (DESIGN.md).
 * Without `name` when the heading above already names the home (the payer's household page), so the name is not said twice in a row.
 */
export function FarWindow({ name, area, children }: { name?: string; area: string; children?: ReactNode }) {
  return (
    <div className="flex flex-wrap items-center gap-x-4 gap-y-2 bg-wall px-4 py-3 text-on-wall sm:px-5">
      <span aria-hidden="true" className="relative h-5.5 w-4 shrink-0 rounded-t-full bg-far outline-2 outline-offset-2 outline-on-wall">
        <span className="absolute inset-x-0 top-2 h-px bg-wall/80" />
        <span className="absolute inset-y-0 left-1/2 w-px -translate-x-1/2 bg-wall/80" />
      </span>
      <span className="min-w-0 flex-1">
        {name ? (
          <>
            <span className="font-medium">{name}</span>
            <span className="text-on-wall-soft">, {area} · paid from abroad</span>
          </>
        ) : (
          <span className="text-on-wall-soft">
            <span className="font-medium text-on-wall">{area}</span> · paid from abroad
          </span>
        )}
      </span>
      {children}
    </div>
  )
}
