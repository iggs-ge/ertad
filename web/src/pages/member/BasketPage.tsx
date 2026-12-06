import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { ApiError } from '../../api/client'
import { useBasket, useFirstDays, useStartSubscription } from '../../api/member'
import type { Basket, ExistingWish, Rhythm } from '../../api/types'
import { fieldError, Segmented, TextField } from '../../components/forms'
import { aboutText } from '../../components/member/BasketRows'
import { BuyChoice, itemInputs, ItemsEditor, type Item } from '../../components/member/ItemsEditor'
import { Actions, Button, ButtonLink, linkClass, Loaded, Notice, Page, Section } from '../../components/ui'
import { amount, day } from '../../lib/format'
import { howOftenName } from '../../lib/labels'

const rhythms: Rhythm[] = ['weekly', 'every2Weeks', 'every4Weeks']

/** /baskets/:id: start a subscription from a basket, PRODUCT.md M-7.4 to M-7.6 */
export default function BasketPage() {
  const id = Number(useParams().id)
  const basket = useBasket(id)
  return (
    <Page
      title={basket.data ? `Start ${basket.data.name}` : 'Basket'}
      lead={basket.data && `Amounts ${basket.data.forText}. ${aboutText(basket.data)}`}
      back={{ to: '/list/subscriptions', label: 'Subscriptions' }}
      narrow
    >
      <Loaded query={basket}>{(data) => <StartForm basket={data} />}</Loaded>
    </Page>
  )
}

function StartForm({ basket }: { basket: Basket }) {
  const start = useStartSubscription()
  const navigate = useNavigate()
  const firstDays = useFirstDays()
  const [name, setName] = useState(basket.name)
  const [rhythm, setRhythm] = useState<Rhythm>(basket.rhythm)
  const [buy, setBuy] = useState<'automatic' | 'askMe' | null>(null)
  const [elsewhere, setElsewhere] = useState(basket.alreadyIn)
  const [items, setItems] = useState<Item[]>(() =>
    basket.items.filter((x) => !basket.alreadyIn.some((y) => y.productId === x.product.id)).map((x) => ({ ...x, maxPrice: null, autoBuy: false })),
  )

  function choose(next: 'automatic' | 'askMe') {
    setBuy(next)
    setItems((all) => all.map((x) => (next === 'automatic' ? { ...x, autoBuy: true, maxPrice: x.maxPrice ?? x.shopPrice?.price ?? null } : { ...x, autoBuy: false, maxPrice: null })))
  }

  const noneAutomatic = buy === 'automatic' && !items.some((x) => x.autoBuy)
  return (
    <form
      className="space-y-8"
      onSubmit={(e) => {
        e.preventDefault()
        if (!buy) return
        start.mutate(
          { name: name.trim(), basketId: basket.id, rhythm, buy: noneAutomatic ? 'askMe' : buy, items: itemInputs(items) },
          {
            onSuccess: (page) => void navigate(`/subscriptions/${page.id}`, { replace: true, state: { started: true } }),
            onError: (error) => {
              const wish = error instanceof ApiError && error.problem?.wish
              if (!wish) return
              setElsewhere((all) => [...all, wish])
              setItems((all) => all.filter((x) => x.product.id !== wish.productId))
            },
          },
        )
      }}
    >
      {elsewhere.length > 0 && <AlreadyIn list={elsewhere} />}
      <Section title="What and how much">
        <ItemsEditor items={items} onChange={setItems} limits={buy === 'automatic' ? 'choice' : 'none'} error={(i, field) => fieldError(start.error, `items[${i}].${field}`)} />
      </Section>
      <Section title="How often">
        <div className="space-y-4">
          <Segmented label="How often" value={rhythm} onChange={setRhythm} options={rhythms.map((x) => ({ value: x, label: howOftenName[x] }))} />
          {firstDays.data && (
            <p>
              First delivery <strong className="font-semibold">{day(firstDays.data[rhythm])}</strong>, then {howOftenName[rhythm].toLowerCase()}. You can skip, pause or cancel at any time.
            </p>
          )}
          <div className="max-w-sm">
            <TextField label="Name" required maxLength={80} value={name} onChange={setName} error={fieldError(start.error, 'name')} />
          </div>
        </div>
      </Section>
      <BuyChoice value={buy} onChange={choose} error={fieldError(start.error, 'buy')} />
      {buy === 'automatic' && (
        <p>{noneAutomatic ? 'No product buys automatically now, so we ask you each time.' : 'Each product above has its highest price now. Please check them.'}</p>
      )}
      <Actions error={start.error}>
        <Button type="submit" kind="primary" busy={start.isPending} disabled={items.length === 0}>
          Start this subscription
        </Button>
        <ButtonLink to="/list/subscriptions">Back</ButtonLink>
      </Actions>
      {items.length === 0 && <p className="text-muted">Add at least one product to start.</p>}
    </form>
  )
}

function AlreadyIn({ list }: { list: ExistingWish[] }) {
  return (
    <Notice title="Left out, because you get it already">
      <ul className="space-y-1">
        {list.map((x) => (
          <li key={x.productId}>
            {x.productName}, {amount(x.amount, x.unit)}, in{' '}
            <Link to={`/subscriptions/${x.subscriptionId}`} className={linkClass}>
              {x.subscriptionName}
            </Link>
          </li>
        ))}
      </ul>
    </Notice>
  )
}
