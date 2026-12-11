import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { useGroupPage } from '../../api/account'
import { ApiError } from '../../api/client'
import { useHousehold, useJoinGroup, useSaveCard, useSaveDelivery } from '../../api/member'
import type { GroupPage, Saved } from '../../api/types'
import { useMe } from '../../layouts/AppShell'
import { amount, day, money, unitName } from '../../lib/format'
import { AmountField, fieldError } from '../forms'
import { ActionError, Actions, Button, ButtonLink, Dialog, linkClass, Loaded, Notice } from '../ui'
import { AddressNeeded, isAddressNeeded } from './AddressNeeded'
import { AutoOfferField, binding, DeliveryAsk, deliveryChoice, deliveryReady, noDelivery, useMissing, type DeliveryDraft, type Limits } from './autoBuy'
import { LimitFields } from './parts'
import { wantProduct } from './wantLink'

/** Amount, limit and tick wait in this tab while the test card is saved; the provider comes back to the group, which opens the dialog again (TECHNICAL.md 14.1). */
interface Kept {
  amount: number | null
  limits: Limits
  delivery: DeliveryDraft
}
const keptKey = (code: string) => `ertad.join.${code}`
export const hasKeptJoin = (code: string) => sessionStorage.getItem(keptKey(code)) !== null
function keptJoin(code: string): Kept | null {
  const text = sessionStorage.getItem(keptKey(code))
  return text ? JSON.parse(text) : null
}

/** The second of the two taps of "Join" (M-4.4). */
export function JoinDialog({ code, name, onJoined, onClose }: { code: string; name: string; onJoined: (saved: Saved) => void; onClose: () => void }) {
  const group = useGroupPage(code)
  const [kept] = useState(() => keptJoin(code))
  useEffect(() => sessionStorage.removeItem(keptKey(code)), [code])
  return (
    <Dialog title={`Join for ${name}`} onClose={onClose}>
      <Loaded query={group} rows={1}>
        {(data) => <JoinForm group={data} kept={kept} onJoined={onJoined} onClose={onClose} />}
      </Loaded>
    </Dialog>
  )
}

/** What it costs, at the moment of joining: on a phone the dialog covers the price of the page. */
function priceText({ price, product: { unit }, shopPrice }: GroupPage) {
  if (price.kind === 'none') return `No price yet.${price.lastRound ? ` ${price.lastRound}.` : ''}${shopPrice ? ` Shop price ${money(shopPrice.price)} per ${unitName(1, unit)}.` : ''}`
  if (price.kind === 'final') return `Final price ${money(price.price)} per ${unitName(1, unit)}, everything included.`
  if (price.price === null) return `Live auction, waiting for the first bid. ${price.ceilingText}.`
  return `Live price ${money(price.price)} per ${unitName(1, unit)}, everything included. It can still fall.`
}

function JoinForm({ group, kept, onJoined, onClose }: { group: GroupPage; kept: Kept | null; onJoined: (saved: Saved) => void; onClose: () => void }) {
  const { product } = group
  const join = useJoinGroup()
  const saveDelivery = useSaveDelivery()
  const saveCard = useSaveCard()
  const missing = useMissing()
  const card = useHousehold().data?.card
  const [value, setValue] = useState<number | null>(kept?.amount ?? group.suggestedAmount)
  const [limits, setLimits] = useState<Limits>(kept?.limits ?? { maxPrice: null, autoBuy: false, limitFrom: 'typed' })
  const [delivery, setDelivery] = useState<DeliveryDraft>(kept?.delivery ?? noDelivery)
  // M-5.7: a tick while the household prefers the door without address or phone asks for them here, as "Check your list" does (M-3.9); they are saved first.
  // Without a tick the first join stays one tap: it binds nothing, and /pay asks in place (M-6.6).
  const me = useMe().household
  const asking = Boolean(me?.askDelivery) && limits.autoBuy
  const elsewhere = join.error instanceof ApiError && join.error.code === 'inOtherGroup' ? join.error.problem?.wish : null
  const error = join.error ?? saveDelivery.error
  // S-9: a service groups by building or street; without the address fields the server refuses and the form asks for them in place.
  const addressNeeded = isAddressNeeded(join.error)

  function send(move: boolean) {
    if (value === null || (limits.autoBuy && limits.maxPrice === null) || (asking && !deliveryReady(delivery, missing))) return
    const joinNow = () => join.mutate({ code: group.code, amount: value, ...limits, ...(move ? { move } : {}) }, { onSuccess: onJoined })
    if (asking) saveDelivery.mutate(deliveryChoice(delivery), { onSuccess: joinNow })
    else joinNow()
  }

  function toCard() {
    sessionStorage.setItem(keptKey(group.code), JSON.stringify({ amount: value, limits, delivery } satisfies Kept))
    saveCard.mutate(`/g/${group.code}`, { onSuccess: (x) => window.location.assign(x.checkoutPath) })
  }

  if (elsewhere) {
    return (
      <div role="alert">
        <p>
          You already want {amount(elsewhere.amount, elsewhere.unit)}
          {elsewhere.day && ` for ${day(elsewhere.day)}`}. Move it to {day(group.day)}?
        </p>
        <Actions>
          <Button kind="primary" busy={join.isPending} onClick={() => send(true)}>
            Move it
          </Button>
          <Button onClick={onClose}>Leave it there</Button>
        </Actions>
      </div>
    )
  }
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        send(false)
      }}
      className="space-y-5"
    >
      <div>
        <p className="font-medium">{priceText(group)}</p>
        {group.record && <p className="text-[15px] text-muted">{group.record}</p>}
      </div>
      <AmountField
        label="Amount"
        unit={product.unit}
        smallest={product.smallest}
        most={product.most}
        value={value}
        onChange={setValue}
        error={fieldError(join.error, 'amount')}
      />
      {group.auto ? (
        <div className="space-y-2">
          <AutoOfferField offer={group.auto} unit={product.unit} limits={limits} onChange={setLimits} error={fieldError(join.error, 'maxPrice')} />
          <p className="text-[15px]">{binding(me?.hasPayer, me?.kind === 'business')}</p>
        </div>
      ) : (
        <LimitFields unit={product.unit} shopPrice={group.shopPrice} {...limits} onChange={setLimits} cardReturn={`/g/${group.code}`} error={fieldError(join.error, 'maxPrice')} />
      )}
      {group.auto && limits.autoBuy && card === null && !me?.hasPayer && (
        <Notice
          actions={
            <Button icon="money" busy={saveCard.isPending} onClick={toCard}>
              Save a test card
            </Button>
          }
        >
          Buying automatically needs a saved test card. Without one we ask you when the price is known. This form stays as it is.
          <ActionError error={saveCard.error} />
        </Notice>
      )}
      {asking && <DeliveryAsk value={delivery} onChange={setDelivery} error={(field) => fieldError(saveDelivery.error, field)} />}
      {/* A business that buys automatically is bound once its amount counted and is held (P-10), so it is not told that joining does not bind it. */}
      <p className="text-[15px] text-muted">{me?.kind === 'business' ? group.deliveryText : `Joining does not bind you. ${group.deliveryText}`}</p>
      {/* M-14, P-10: a business amount that counts for the price binds once the auction ends; the form says so before the join. */}
      {group.joinText && <p className="text-[15px]">{typedJoinText(group.joinText, value === null || group.mine !== null ? null : amount(value, product.unit))}</p>}
      {addressNeeded && <AddressNeeded error={join.error} busy={join.isPending} onSaved={() => send(false)} />}
      <Actions error={addressNeeded ? null : error}>
        {group.canJoin ? (
          <Button type="submit" kind={addressNeeded ? 'secondary' : 'primary'} busy={join.isPending || saveDelivery.isPending}>
            {value === null ? 'Join' : `Join for ${amount(value, product.unit)}`}
          </Button>
        ) : (
          join.error instanceof ApiError &&
          join.error.code === 'groupClosed' && (
            <ButtonLink kind="primary" to={wantProduct(product, { amount: value, maxPrice: limits.maxPrice })}>
              Wish for this
            </ButtonLink>
          )
        )}
        <Button onClick={onClose}>Back</Button>
      </Actions>
      {join.error instanceof ApiError && join.error.code === 'alreadyWanted' && (
        <p>
          <Link to={`/g/${group.code}`} onClick={onClose} className={linkClass}>
            Change it on the page of the group
          </Link>
        </p>
      )}
    </form>
  )
}

/** M-14: before its first join the server's `joinText` names the amount the form starts with; while the business types another, its first clause names the typed one.
 * Once it is in the group the sentence names its amount already there, and the form adds to it, so the text stays. */
const typedJoinText = (text: string, typed: string | null) =>
  typed === null ? text : text.replace(/^Your .+? counts for the price/, `Your ${typed} counts for the price`)
