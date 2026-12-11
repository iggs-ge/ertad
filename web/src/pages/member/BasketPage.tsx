import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { ApiError } from '../../api/client'
import { useBasket, useFirstDays, useStartSubscription } from '../../api/member'
import type { Basket, ExistingWish, LimitFrom, Rhythm } from '../../api/types'
import { fieldError, Segmented, TextField } from '../../components/forms'
import { aboutText } from '../../components/member/BasketRows'
import { itemInputs, ItemsEditor, type Item } from '../../components/member/ItemsEditor'
import { YesNo } from '../../components/YesNo'
import { Actions, Button, ButtonLink, linkClass, Loaded, Notice, Page, Section } from '../../components/ui'
import { amount, day } from '../../lib/format'
import { useMe } from '../../layouts/AppShell'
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
  const hasPayer = useMe().household?.hasPayer
  const [name, setName] = useState(basket.name)
  const [rhythm, setRhythm] = useState<Rhythm>(basket.rhythm)
  // M-7, decision 8 (b): asked once, nothing chosen before the person answers.
  const [auto, setAuto] = useState<'yes' | 'no' | null>(null)
  const [elsewhere, setElsewhere] = useState(basket.alreadyIn)
  const [items, setItems] = useState<Item[]>(() =>
    basket.items.filter((x) => !basket.alreadyIn.some((y) => y.productId === x.product.id)).map((x) => ({ product: x.product, amount: x.amount, shopPrice: x.shopPrice, maxPrice: null, autoBuy: false, limitFrom: 'typed' as LimitFrom })),
  )

  const autoPrice = (item: Item) => basket.items.find((x) => x.product.id === item.product.id)?.autoPrice ?? null

  /** "Yes" ticks the offer on every row with a recent shop price (`autoPrice`); the others, and "No", stay asking. */
  function choose(answer: 'yes' | 'no') {
    setAuto(answer)
    setItems((all) =>
      all.map((x) => {
        const price = answer === 'yes' ? autoPrice(x) : null
        return price === null ? { ...x, autoBuy: false, maxPrice: null, limitFrom: 'typed' } : { ...x, autoBuy: true, maxPrice: price, limitFrom: 'shopPrice' }
      }),
    )
  }

  const asking = auto === 'yes' ? items.filter((x) => !x.autoBuy) : []
  const buy = items.some((x) => x.autoBuy) ? 'automatic' : 'askMe'
  return (
    <form
      className="space-y-8"
      onSubmit={(e) => {
        e.preventDefault()
        if (!auto) return
        start.mutate(
          { name: name.trim(), basketId: basket.id, rhythm, buy, items: itemInputs(items) },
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
        <ItemsEditor items={items} onChange={setItems} limits={auto === 'yes' ? 'choice' : 'none'} error={(i, field) => fieldError(start.error, `items[${i}].${field}`)} />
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
      <fieldset className="space-y-3">
        <legend className="text-lg font-semibold">Buy each item automatically up to its shop price?</legend>
        <p className="text-[15px] text-muted">
          Yes: when the final price is at or below the item’s shop price, we hold the money on {hasPayer ? 'your payer’s card while it is within their limit (above it we ask you)' : 'your test card'} and tell you; you can say no until the pay deadline. No: we
          ask you each time, and without your answer we buy nothing.
        </p>
        <div className="max-w-md">
          <YesNo label="Your answer" value={auto} onAnswer={choose} yes="Yes" no="No, ask me each time" />
        </div>
        {fieldError(start.error, 'buy') && <p className="text-sm text-bad">{fieldError(start.error, 'buy')}</p>}
        {auto === 'yes' && (
          <p>
            {asking.length === items.length
              ? 'No item has a recent shop price, so we ask you each time.'
              : asking.length > 0
                ? `${asking.map((x) => x.product.name).join(', ')}: no recent shop price, so we ask you for ${asking.length === 1 ? 'it' : 'them'}. You can set a highest price above.`
                : 'Each product above has its shop price as its highest price now. You can change them.'}
          </p>
        )}
        {auto === null && <p className="text-[15px] text-muted">Answer this to start.</p>}
      </fieldset>
      <Actions error={start.error}>
        <Button type="submit" kind="primary" busy={start.isPending} disabled={items.length === 0 || auto === null}>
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
