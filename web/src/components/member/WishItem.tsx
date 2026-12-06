import { useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { useChangeWish, useKeepWish, useLeaveWish } from '../../api/member'
import type { Wish } from '../../api/types'
import { amount as inUnit, day, money } from '../../lib/format'
import { useMe } from '../../layouts/AppShell'
import { CategoryTile } from '../drawings'
import { AmountField, fieldError, TextField } from '../forms'
import { useToast } from '../toast'
import { ActionError, Actions, Button, ButtonLink, ConfirmDialog, Dialog, linkClass, StatusText } from '../ui'
import { LimitFields } from './parts'
import { wantAgain } from './wantLink'
import { highestPrice, wishAmount, wishName } from './SavedThings'

/** One wish with the sentence that says if the household is bound, and everything that can be done with it now. `saidAbove`: several wishes share the sentence, and it stands once above them. */
export function WishItem({ wish, inSubscription = false, saidAbove = false }: { wish: Wish; inSubscription?: boolean; saidAbove?: boolean }) {
  const name = wishName(wish)
  const { product, group } = wish
  return (
    <div className="space-y-2">
      <div className="flex items-start gap-3">
        {product && <CategoryTile category={product.category} className="size-11" />}
        <div className="min-w-0 flex-1">
          <p className="flex flex-wrap items-baseline justify-between gap-x-3 text-lg leading-snug font-semibold">
            <span className="min-w-0 break-words">{group ? <Link to={`/g/${group.code}`} className="hover:underline">{name}</Link> : name}</span>
            <span className="whitespace-nowrap">{wishAmount(wish)}</span>
          </p>
          <WishDetails wish={wish} inSubscription={inSubscription} />
        </div>
      </div>
      {!saidAbove && <StatusText status={wish.status} />}
      <WishActions wish={wish} />
    </div>
  )
}

function WishDetails({ wish, inSubscription }: { wish: Wish; inSubscription: boolean }) {
  const { product, group } = wish
  const ended = wish.state === 'ended' || wish.state === 'received'
  const parts: ReactNode[] = []
  if (wish.matchedFrom) parts.push(`You wrote “${wish.matchedFrom}”`)
  if (product && group && !ended && group.price.kind !== 'none' && group.price.price !== null) {
    parts.push(`${group.price.kind === 'final' ? 'Final price' : 'Live price'} ${money(group.price.price)} per ${product.unit}`)
  }
  if (highestPrice(wish) && !ended) parts.push(highestPrice(wish))
  if (wish.neededBy && !ended) parts.push(`Needed by ${day(wish.neededBy)}`)
  if (wish.subscription && !inSubscription) {
    parts.push(
      <Link to={`/subscriptions/${wish.subscription.id}`} className={linkClass}>
        {wish.subscription.name}
      </Link>,
    )
  }
  if (parts.length === 0) return null
  return (
    <ul className="text-[15px] text-muted">
      {parts.map((x, i) => (
        <li key={i}>{x}</li>
      ))}
    </ul>
  )
}

/** The buttons of a wish, by what the server allows. `main` gives the first one the weight of the page. */
export function WishActions({ wish, main = false }: { wish: Wish; main?: boolean }) {
  const [open, setOpen] = useState<'change' | 'leave' | null>(null)
  const keep = useKeepWish()
  const { can, group } = wish
  const name = wishName(wish)
  // Each button names its thing for a screen reader, because a list has many of them.
  const of = <span className="sr-only"> ({name})</span>

  const buttons = (
    <>
      {(can.pay || can.sayNo) && (
        <ButtonLink kind={wish.state === 'asked' ? 'primary' : 'secondary'} to="/pay">
          {wish.state === 'asked' ? 'Pay or say no' : 'Change my answer'}
          {of}
        </ButtonLink>
      )}
      {wish.orderId !== null && (
        <ButtonLink to={`/orders/${wish.orderId}`}>
          See the order{of}
        </ButtonLink>
      )}
      {can.keep && (
        <Button kind={main ? 'primary' : 'secondary'} busy={keep.isPending} onClick={() => keep.mutate(wish.id)}>
          Keep for 60 more days{of}
        </Button>
      )}
      {(can.change || can.lower || can.limits) && (
        <Button kind={main && can.change ? 'primary' : 'secondary'} onClick={() => setOpen('change')}>
          {can.change ? 'Change' : can.lower ? 'Buy less' : 'Change highest price'}
          {of}
        </Button>
      )}
      {can.leave && (
        <Button onClick={() => setOpen('leave')}>
          {group ? 'Leave the group' : 'Cancel this wish'}
          {of}
        </Button>
      )}
      {can.wishAgain && (
        <ButtonLink to={wantAgain(wish)}>
          Wish again{of}
        </ButtonLink>
      )}
    </>
  )
  const none = !(can.pay || can.sayNo || wish.orderId !== null || can.keep || can.change || can.lower || can.limits || can.leave || can.wishAgain)
  return (
    <>
      <ActionError error={keep.error} />
      {!none && <div className="flex flex-wrap gap-2 pt-1">{buttons}</div>}
      {open === 'change' && <ChangeWishDialog wish={wish} onClose={() => setOpen(null)} />}
      {open === 'leave' && <LeaveDialog wish={wish} onClose={() => setOpen(null)} />}
    </>
  )
}

function LeaveDialog({ wish, onClose }: { wish: Wish; onClose: () => void }) {
  const leave = useLeaveWish()
  const toast = useToast()
  const name = wishName(wish)
  const { group } = wish
  return (
    <ConfirmDialog
      danger
      title={group ? `Leave the group for ${name}?` : `Cancel your wish for ${name}?`}
      confirm={group ? 'Leave the group' : 'Cancel this wish'}
      busy={leave.isPending}
      error={leave.error}
      onConfirm={() =>
        leave.mutate(wish.id, {
          onSuccess: () => {
            toast({ text: group ? `You left the group for ${name}.` : `Your wish for ${name} is cancelled.` })
            onClose()
          },
        })
      }
      onClose={onClose}
    >
      <p>You owe nothing.{group?.state === 'open' && ' You can join again while the group is open.'}</p>
      {wish.subscription && <p>Only this delivery. {wish.subscription.name} goes on.</p>}
    </ConfirmDialog>
  )
}

/** "Only this time" for a wish of a subscription; the subscription keeps its amount. */
export function ChangeWishDialog({ wish, onClose }: { wish: Wish; onClose: () => void }) {
  const change = useChangeWish()
  const toast = useToast()
  const { today } = useMe()
  const { product, can } = wish
  const [amount, setAmount] = useState(wish.amount)
  const [limits, setLimits] = useState({ maxPrice: wish.maxPrice, autoBuy: wish.autoBuy })
  const [neededBy, setNeededBy] = useState(wish.neededBy ?? '')
  if (!product || wish.amount === null) return null
  const answered = wish.state === 'asked' || wish.state === 'yes' || wish.state === 'no'
  return (
    <Dialog title={`Change ${product.name}`} onClose={onClose}>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          if (amount === null) return
          change.mutate(
            { id: wish.id, amount, ...limits, neededBy: neededBy || null },
            {
              onSuccess: () => {
                toast({ text: `${product.name} is changed.` })
                onClose()
              },
            },
          )
        }}
        className="space-y-5"
      >
        {wish.subscription && (
          <p>
            Only this time. For each delivery, change it in{' '}
            <Link to={`/subscriptions/${wish.subscription.id}`} className={linkClass}>
              {wish.subscription.name}
            </Link>
            .
          </p>
        )}
        {(can.change || can.lower) && (
          <AmountField
            label="Amount"
            unit={product.unit}
            smallest={product.smallest}
            most={can.change ? product.most : wish.amount}
            aboveMost={can.change ? undefined : `You can only lower it. You have ${inUnit(wish.amount, product.unit)} now.`}
            value={amount}
            onChange={setAmount}
            error={fieldError(change.error, 'amount')}
            hint={can.change ? `Up to ${product.most} ${product.unit} for one household.` : 'You can only lower it, because the price was won for this quantity.'}
          />
        )}
        {can.limits && (
          <LimitFields
            unit={product.unit}
            shopPrice={null}
            {...limits}
            onChange={setLimits}
            error={fieldError(change.error, 'maxPrice')}
          >
            {answered && <p className="text-[15px]">This does not change your answer to this price.</p>}
          </LimitFields>
        )}
        {can.change && !wish.subscription && (
          <TextField
            label="Needed by (optional)"
            type="date"
            min={today}
            value={neededBy}
            onChange={setNeededBy}
            error={fieldError(change.error, 'neededBy')}
            hint="We only bring it on this day or before."
          />
        )}
        <Actions error={change.error}>
          <Button type="submit" kind="primary" busy={change.isPending}>
            Save
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}
