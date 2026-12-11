import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { useHousehold, useSaveCard, type CardReturn } from '../../api/member'
import type { CalendarEvent, LimitFrom, Money, PickupPoint, SavingsPage, ShopPrice, SupplierBrief, Unit, Way, Window } from '../../api/types'
import { saveIcs } from '../../lib/calendar'
import { hours, slot } from '../../lib/format'
import { useMe } from '../../layouts/AppShell'
import { Checkbox, MoneyField, SuggestPrice } from '../forms'
import { ActionError, Button, buttonClass, linkClass } from '../ui'
import { Icon } from '../icons'

/** The phone number for help (admin contact from Settings), to tap on. */
export function Phone({ button = false }: { button?: boolean }) {
  const { phone } = useMe().help
  return (
    <a href={`tel:${phone.replaceAll(' ', '')}`} className={button ? buttonClass() : `${linkClass} whitespace-nowrap`}>
      {button && <Icon name="phone" />}
      {button ? `Call ${phone}` : phone}
    </a>
  )
}

/** On every screen with a payment (G-10). */
export function TestPaymentMark() {
  return (
    <p className="flex items-center gap-2 text-[15px] font-medium text-warn">
      <Icon name="info" className="size-4.5" />
      Test payment: no real money
    </p>
  )
}

/** Below the field and not its hint: a mistake takes the place of a hint, and then this is needed most. */
export const ShopPriceHint = ({ shopPrice, value, onUse }: { shopPrice: ShopPrice | null; value: Money | null; onUse: (price: Money) => void }) =>
  shopPrice && value !== shopPrice.price ? (
    <p className="text-sm text-muted">
      <SuggestPrice price={shopPrice.price} text="The shop price is" onUse={onUse} />
    </p>
  ) : null

/** Goes to the hosted page of the test provider, which comes back to `returnPath`. */
export function SaveCardButton({ returnPath, kind = 'secondary', children = 'Save a test card' }: { returnPath: CardReturn; kind?: 'primary' | 'secondary'; children?: ReactNode }) {
  const save = useSaveCard()
  return (
    <>
      <Button kind={kind} icon="money" busy={save.isPending} onClick={() => save.mutate(returnPath, { onSuccess: (x) => window.location.assign(x.checkoutPath) })}>
        {children}
      </Button>
      <ActionError error={save.error} />
    </>
  )
}

/** M-7.4: buying automatically needs a saved test card. Without one, the price is asked. */
function CardNeeded({ returnPath }: { returnPath: CardReturn }) {
  const household = useHousehold().data
  // M-12.3: with a payer abroad the automatic yes is held on the payer's card, so the household needs none of its own.
  if (!household || household.card || household.hasPayer) return null
  return (
    <div className="space-y-2 rounded-lg bg-well p-3 text-[15px]">
      <p>This needs a saved test card. Without one we ask you when the price is known.</p>
      <SaveCardButton returnPath={returnPath} />
    </div>
  )
}

/** Highest price and buying automatically: in "Join", "I want", and for each product of a subscription. */
export function LimitFields({
  unit,
  shopPrice,
  maxPrice,
  autoBuy,
  limitFrom = 'typed',
  onChange,
  error,
  cardReturn = '/list',
  children,
}: {
  unit: Unit
  shopPrice: ShopPrice | null
  maxPrice: Money | null
  autoBuy: boolean
  /** Where the present number came from; kept while only the tick changes, so a number from the shop price or the last price stays marked so. */
  limitFrom?: LimitFrom
  /** A number typed or chosen here is never marked as taken from the shop price: only the offer of `AutoOfferField` is (P-3). */
  onChange: (limits: { maxPrice: Money | null; autoBuy: boolean; limitFrom: LimitFrom }) => void
  error?: string
  cardReturn?: CardReturn
  children?: ReactNode
}) {
  const { terms, household } = useMe()
  return (
    <div className="space-y-2">
      <MoneyField
        label={autoBuy ? 'Highest price' : 'Highest price (optional)'}
        unit={unit}
        value={maxPrice}
        required={autoBuy}
        error={error}
        onChange={(price) => onChange({ maxPrice: price, autoBuy, limitFrom: 'typed' })}
      />
      <ShopPriceHint shopPrice={shopPrice} value={maxPrice} onUse={(price) => onChange({ maxPrice: price, autoBuy, limitFrom: 'typed' })} />
      <Checkbox
        checked={autoBuy}
        onChange={(on) => onChange({ maxPrice, autoBuy: on, limitFrom })}
        hint={
          autoBuy
            ? household?.hasPayer
              ? `When the auction ends at this price or less, we hold the amount on your payer’s card while it is within their limit; above it we ask you. You then have ${hours(terms.answerHours)} to change it.`
              : `When the auction ends at this price or less, we hold the amount on your saved test card. You then have ${hours(terms.answerHours)} to change it.`
            : 'Off: we ask you when the final price is known. No answer means no.'
        }
      >
        Buy automatically at or below my highest price
      </Checkbox>
      {autoBuy && <CardNeeded returnPath={cardReturn} />}
      {children}
    </div>
  )
}

/**
 * The month that savings lead with: this one, or early in a month that has no saving yet, the last one with savings (M-9).
 * Below 0 counts as none yet: before its first payout a month holds only the Plus fee.
 */
export function savedMonth(thisMonth: Money, months: SavingsPage['months'] | undefined, current: string) {
  const last = thisMonth <= 0 ? months?.findLast((x) => x.month !== current && x.saved !== 0) : undefined
  return last ? { month: last.month, saved: last.saved } : { month: current, saved: thisMonth }
}

/** The months from the first one with something in it: the months before are before Ertad, not months without savings. */
export const sinceFirst = (months: SavingsPage['months']) => {
  const first = months.findIndex((x) => x.saved !== 0 || x.plusFees !== 0)
  return months.slice(first === -1 ? -1 : first)
}

/** A supplier with its record, linked to its public profile (S-7.2). */
export function SupplierLink({ supplier }: { supplier: SupplierBrief }) {
  return (
    <span>
      <Link to={`/suppliers/${supplier.id}`} className={linkClass}>
        {supplier.name}
      </Link>
      <span className="text-muted">
        {', '}
        {supplier.isNew || supplier.rating === null ? 'new supplier' : `${supplier.rating.toFixed(1)} of 5 stars from ${supplier.ratings} ${supplier.ratings === 1 ? 'rating' : 'ratings'}`}
      </span>
    </span>
  )
}

/** "To the door, 17–20" and "Pickup at Kartli Fields shop, 5 Market Street (Mon to Sat 9–19)". */
export function wayText(way: Way, window: Window | null, point: PickupPoint | null) {
  if (way === 'door') return `To your door${window ? `, ${slot(window)}` : ''}`
  if (way === 'captain') return `From your building’s captain${window ? `, ${slot(window)}` : ''}`
  // S-9: a service has no delivery; its worker visits in one of the winner's windows.
  if (way === 'visit') return `A visit at your home${window ? `, ${slot(window)}` : ''}`
  return point ? `Pickup at ${point.name}, ${point.address} (${point.hours})` : 'Pickup'
}

/** M-11: an .ics file of the deadline, the door window or the collect days, made in the browser (lib/calendar.ts). */
export function CalendarButton({ event, kind = 'secondary' }: { event: CalendarEvent; kind?: 'primary' | 'secondary' | 'plain' }) {
  return (
    <Button kind={kind} icon="calendar" onClick={() => saveIcs(event)}>
      Add to my calendar
    </Button>
  )
}
