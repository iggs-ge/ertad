import { useHousehold } from '../../api/member'
import type { AutoOffer, DeliveryChoice, LimitFrom, Money, Unit, Way } from '../../api/types'
import { addressInputOf, AddressFields, noAddress, type AddressDraft, Checkbox, ChoiceCards, MoneyField, TextField } from '../forms'

// M-3.9 and M-5.7: the offer to buy automatically on each row of "Check your list" and in the Join dialog, and the delivery way it needs.

/** The one line under the rows: what a tick binds. Fixed help, written by the web (TECHNICAL.md 14.1); with an Active payer the hold is on its card (M-12.3).
 * A business is not told it can say no: its amount that counted binds once held (P-10, M-14), and `GroupPage.joinText` says when. */
export const binding = (hasPayer?: boolean, business = false) => {
  const end = business ? 'Nothing is taken before the pay deadline.' : 'You can say no until the pay deadline; nothing is taken before.'
  return hasPayer
    ? `When the price is at or below your limit, we hold the money on your payer’s card while it is within their limit, and tell you; above it we ask you. ${end}`
    : `When the price is at or below your limit, we hold the money on your test card and tell you. ${end}`
}

export interface Limits {
  maxPrice: Money | null
  autoBuy: boolean
  limitFrom: LimitFrom
}

/** Ticking takes the shop price of the offer, or the number typed for it; unticking lets go of a number that came from the shop price. */
export const ticked = (offer: AutoOffer, limits: Limits, on: boolean): Limits =>
  on
    ? offer.shopPrice !== null
      ? { maxPrice: offer.shopPrice, autoBuy: true, limitFrom: 'shopPrice' }
      : { maxPrice: limits.maxPrice, autoBuy: true, limitFrom: 'typed' }
    : { maxPrice: limits.limitFrom === 'shopPrice' ? null : limits.maxPrice, autoBuy: false, limitFrom: 'typed' }

/** "Buy automatically up to 1.80 (shop price, 10 Dec)", not ticked until the person ticks it; without a recent shop price a field for the limit. */
export function AutoOfferField({ offer, unit, limits, onChange, error }: { offer: AutoOffer; unit: Unit; limits: Limits; onChange: (limits: Limits) => void; error?: string }) {
  const typed = offer.shopPrice === null
  return (
    <div className="space-y-1">
      <Checkbox checked={limits.autoBuy} onChange={(on) => onChange(ticked(offer, limits, on))} hint={offer.note ?? undefined}>
        {offer.text}
      </Checkbox>
      {typed && limits.autoBuy && (
        <div className="max-w-60 pl-8">
          <MoneyField
            label="Up to"
            unit={unit}
            required
            value={limits.maxPrice}
            onChange={(maxPrice) => onChange({ maxPrice, autoBuy: true, limitFrom: 'typed' })}
            error={error}
            hint="No recent shop price. Write what you want to pay at most."
          />
        </div>
      )}
    </div>
  )
}

export interface DeliveryDraft {
  prefers: Way | null /* null: not chosen yet; nothing is chosen in advance (DESIGN.md 1) */
  address: AddressDraft
  phone: string
}

export const noDelivery: DeliveryDraft = { prefers: null, address: noAddress, phone: '' }

/** Which of address and phone the household still needs for the door. Both while the household is loading. */
export function useMissing() {
  const household = useHousehold().data
  return { address: !household?.address, phone: !household?.phone }
}

export const deliveryReady = (draft: DeliveryDraft, missing: { address: boolean; phone: boolean }) =>
  draft.prefers === 'pickup' || (draft.prefers === 'door' && (!missing.address || addressInputOf(draft.address) !== null) && (!missing.phone || draft.phone.trim() !== ''))

/** What the delivery question still needs, in words, while it is not ready. */
export function deliveryNeed(draft: DeliveryDraft, missing: { address: boolean; phone: boolean }) {
  if (draft.prefers === null) return 'choose door delivery or pickup'
  const lacking = [missing.address && addressInputOf(draft.address) === null && 'street and number', missing.phone && !draft.phone.trim() && 'phone'].filter(Boolean)
  return `door delivery needs your ${lacking.join(' and ')}`
}

/** P /household/delivery. Null keeps what is stored. */
export const deliveryChoice = (draft: DeliveryDraft): DeliveryChoice =>
  draft.prefers === 'pickup' ? { prefers: 'pickup', address: null, phone: null } : { prefers: 'door', address: addressInputOf(draft.address), phone: draft.phone.trim() || null }

/**
 * Asked in place when the household prefers the door and its address or phone is missing (`session.household.askDelivery`).
 * `pickup` false on the pay page: there the item itself offers pickup, and only the address and phone are asked (M-6.6).
 */
export function DeliveryAsk({ value, onChange, pickup = true, error }: { value: DeliveryDraft; onChange: (value: DeliveryDraft) => void; pickup?: boolean; error?: (field: string) => string | undefined }) {
  const missing = useMissing()
  const fields = (
    <div className="space-y-4">
      {missing.address && <AddressFields required value={value.address} onChange={(address) => onChange({ ...value, address })} error={error} />}
      {missing.phone && (
        <div className="max-w-xs">
          <TextField label="Phone" required type="tel" autoComplete="tel" maxLength={30} value={value.phone} onChange={(phone) => onChange({ ...value, phone })} error={error?.('phone')} />
        </div>
      )}
    </div>
  )
  if (!pickup) return fields
  return (
    <div className="space-y-3">
      <ChoiceCards<Way>
        label={`Door delivery needs your ${missing.address && missing.phone ? 'address and phone' : missing.address ? 'address' : 'phone'}`}
        value={value.prefers}
        required
        onChange={(prefers) => onChange({ ...value, prefers })}
        options={[
          { value: 'door', label: 'To my door' },
          {
            value: 'pickup',
            label: 'I collect, if the winner has a pickup point',
            text: 'The place is known after the auction; you can still say no then.',
          },
        ]}
      />
      {value.prefers === 'door' && fields}
      <p className="text-[15px] text-muted">We save this as your household’s way. You can change it in Household.</p>
    </div>
  )
}
