import { useState } from 'react'
import { Link } from 'react-router'
import { useGroupPage } from '../../api/account'
import { ApiError } from '../../api/client'
import { useJoinGroup } from '../../api/member'
import type { GroupPage, Saved } from '../../api/types'
import { amount, day, money } from '../../lib/format'
import { AmountField, fieldError } from '../forms'
import { Actions, Button, ButtonLink, Dialog, linkClass, Loaded } from '../ui'
import { LimitFields } from './parts'
import { wantProduct } from './wantLink'

/** The second of the two taps of "Join" (M-4.4). */
export function JoinDialog({ code, name, onJoined, onClose }: { code: string; name: string; onJoined: (saved: Saved) => void; onClose: () => void }) {
  const group = useGroupPage(code)
  return (
    <Dialog title={`Join for ${name}`} onClose={onClose}>
      <Loaded query={group} rows={1}>
        {(data) => <JoinForm group={data} onJoined={onJoined} onClose={onClose} />}
      </Loaded>
    </Dialog>
  )
}

/** What it costs, at the moment of joining: on a phone the dialog covers the price of the page. */
function priceText({ price, product: { unit }, shopPrice }: GroupPage) {
  if (price.kind === 'none') return `No price yet.${shopPrice ? ` Shop price ${money(shopPrice.price)} per ${unit}.` : ''}`
  if (price.kind === 'final') return `Final price ${money(price.price)} per ${unit}, everything included.`
  if (price.price === null) return `Live auction, waiting for the first bid. Never above ${money(price.ceiling)} per ${unit}.`
  return `Live price ${money(price.price)} per ${unit}, everything included. It can still fall.`
}

function JoinForm({ group, onJoined, onClose }: { group: GroupPage; onJoined: (saved: Saved) => void; onClose: () => void }) {
  const { product } = group
  const join = useJoinGroup()
  const [value, setValue] = useState<number | null>(group.suggestedAmount)
  const [limits, setLimits] = useState<{ maxPrice: number | null; autoBuy: boolean }>({ maxPrice: null, autoBuy: false })
  const elsewhere = join.error instanceof ApiError && join.error.code === 'inOtherGroup' ? join.error.problem?.wish : null

  function send(move: boolean) {
    if (value !== null) join.mutate({ code: group.code, amount: value, ...limits, ...(move ? { move } : {}) }, { onSuccess: onJoined })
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
      <p className="font-medium">{priceText(group)}</p>
      <AmountField
        label="Amount"
        unit={product.unit}
        smallest={product.smallest}
        most={product.most}
        value={value}
        onChange={setValue}
        error={fieldError(join.error, 'amount')}
      />
      <LimitFields unit={product.unit} shopPrice={group.shopPrice} {...limits} onChange={setLimits} error={fieldError(join.error, 'maxPrice')} />
      <p className="text-[15px] text-muted">Joining does not bind you. {group.deliveryText}</p>
      <Actions error={join.error}>
        {group.canJoin ? (
          <Button type="submit" kind="primary" busy={join.isPending}>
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
