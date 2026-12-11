import { useState } from 'react'
import { usePayerAddWishes, usePayerHome, usePayerHousehold, usePayerRemoveWish, usePayerSubscribe } from '../../api/payer'
import type { Amount, HowOften, Money, PayerHousehold, ProductHit, Wish } from '../../api/types'
import { ProductPicker } from '../../components/Combobox'
import { ProductTile } from '../../components/drawings'
import { AmountField, Checkbox, fieldError, MoneyField, Segmented } from '../../components/forms'
import { ShopPriceHint } from '../../components/member/parts'
import { FarWindow } from '../../components/group'
import { ActionError, Actions, Button, ButtonLink, Due, EmptyState, Loaded, Notice, Page, Section, StatusText } from '../../components/ui'
import { amount } from '../../lib/format'
import { howOftenName } from '../../lib/labels'
import { MonthLine, NoRecoveryNotice, useHouseholdId } from './parts'

/** /payer/h/:householdId: PRODUCT.md M-12.3, M-12.4. The home's list and what to pay; never its address, phone or members. */
export default function PayerHouseholdPage() {
  const id = useHouseholdId()
  const household = usePayerHousehold(id)
  return (
    <Page title={household.data ? `${household.data.name}’s home` : 'Home'} narrow>
      <Loaded query={household}>{(data) => <Content household={data} />}</Loaded>
    </Page>
  )
}

function Content({ household }: { household: PayerHousehold }) {
  const home = usePayerHome().data
  // 8.9: after the link ended the payer still reads the orders on its card (their refunds come back to it), and nothing else.
  if (household.ended)
    return (
      <div className="space-y-8 lg:space-y-10">
        <div className="overflow-hidden rounded-xl border border-line bg-surface">
          <FarWindow area={household.areaName} />
          <p className="px-4 py-3 text-[15px] sm:px-5">{household.ended}</p>
        </div>
        <ButtonLink kind="primary" to={`/payer/h/${household.id}/orders`}>
          See the orders on your card
        </ButtonLink>
        {home && <MonthLine month={home.month} />}
      </div>
    )
  const toPay = household.wishes.filter((x) => x.can.pay)
  return (
    <div className="space-y-8 lg:space-y-10">
      <div className="overflow-hidden rounded-xl border border-line bg-surface">
        <FarWindow area={household.areaName} />
        <p className="px-4 py-3 text-[15px] sm:px-5">{household.text}</p>
      </div>
      {toPay.length > 0 && (
        <Due
          title={toPay.length === 1 ? '1 price to pay' : `${toPay.length} prices to pay`}
          action={
            <ButtonLink kind="primary" to={`/payer/h/${household.id}/pay`}>
              Pay for {household.name}
            </ButtonLink>
          }
        >
          No answer means no. Nothing is taken before you pay.
        </Due>
      )}
      <NoRecoveryNotice home={home} />
      {home && !home.card && (
        <Notice title="Save your card" actions={<ButtonLink to="/payer/card">Save a foreign test card</ButtonLink>}>
          Then what {household.name} buys automatically is held on your card within your limit. Until then they are asked for each price.
        </Notice>
      )}
      {home?.record.autosStopped && <Notice tone="warn">{home.record.autosStopped.text}</Notice>}
      {home && <MonthLine month={home.month} />}
      <Section title="Their list">
        {household.wishes.length === 0 ? (
          <EmptyState title="Nothing on their list">Add what you want to send home; they see it as added by you and can remove it.</EmptyState>
        ) : (
          <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
            {household.wishes.map((x) => (
              <WishRow key={x.id} householdId={household.id} wish={x} />
            ))}
          </ul>
        )}
      </Section>
      <AddWish householdId={household.id} householdName={household.name} />
      {household.subscriptions.length > 0 && (
        <Section title="Things that come again">
          <ul className="space-y-2">
            {household.subscriptions.map((x) => (
              <li key={x.id}>
                <p className="font-medium">{x.name}</p>
                <StatusText status={x.status} />
              </li>
            ))}
          </ul>
        </Section>
      )}
    </div>
  )
}

function WishRow({ householdId, wish }: { householdId: number; wish: Wish }) {
  const remove = usePayerRemoveWish()
  return (
    <li className="space-y-1.5 px-4 py-3.5 sm:px-5">
      <div className="flex items-start gap-3">
        {wish.product && <ProductTile product={wish.product} className="size-10" />}
        <div className="min-w-0 flex-1">
          <p className="flex flex-wrap justify-between gap-x-3 font-semibold">
            <span className="wrap-anywhere">{wish.product?.name ?? wish.freeText}</span>
            {wish.amount !== null && wish.product && <span>{amount(wish.amount, wish.product.unit)}</span>}
          </p>
          {wish.addedBy && <p className="text-sm text-muted">{wish.addedBy}</p>}
        </div>
      </div>
      <StatusText status={wish.status} />
      {wish.can.remove && (
        <Button busy={remove.isPending} onClick={() => remove.mutate({ householdId, id: wish.id })}>
          Remove<span className="sr-only"> {wish.product?.name}</span>
        </Button>
      )}
      <ActionError error={remove.error} />
    </li>
  )
}

const howOftens: HowOften[] = ['once', 'weekly', 'every2Weeks', 'every4Weeks']

/**
 * M-12.4: what the payer adds shows to the household as "Added by …" with Remove: once as a wish, again and again as a subscription
 * (TECHNICAL 14.5). The payer gives the highest price, so suppliers can bid for the row (a row without one waits for someone else's), and may
 * let the final price be held on its own card automatically, within its room for the household (8.9); else they or the payer are asked.
 */
function AddWish({ householdId, householdName }: { householdId: number; householdName: string }) {
  const addOnce = usePayerAddWishes()
  const subscribe = usePayerSubscribe()
  const [hit, setHit] = useState<ProductHit | null>(null)
  const product = hit?.product ?? null
  const [value, setValue] = useState<Amount | null>(null)
  const [maxPrice, setMaxPrice] = useState<Money | null>(null)
  const [autoBuy, setAutoBuy] = useState(true)
  const [often, setOften] = useState<HowOften>('once')
  const add = often === 'once' ? addOnce : subscribe
  const done = { onSuccess: () => setHit(null) }
  return (
    <Section title="Add to their list">
      {product ? (
        <form
          className="space-y-4"
          onSubmit={(e) => {
            e.preventDefault()
            if (value === null || maxPrice === null) return
            if (often === 'once')
              addOnce.mutate(
                {
                  householdId,
                  rows: [
                    {
                      productId: product.id,
                      freeText: null,
                      freeAmount: null,
                      amount: value,
                      howOften: 'once',
                      maxPrice,
                      autoBuy,
                      limitFrom: 'typed',
                      neededBy: null,
                    },
                  ],
                },
                done,
              )
            else
              subscribe.mutate(
                {
                  householdId,
                  name: product.name,
                  basketId: null,
                  rhythm: often,
                  buy: autoBuy ? 'automatic' : 'askMe',
                  items: [
                    {
                      productId: product.id,
                      amount: value,
                      maxPrice,
                      autoBuy,
                      limitFrom: 'typed',
                    },
                  ],
                },
                done,
              )
          }}
        >
          <div className="flex items-center gap-3">
            <ProductTile product={product} className="size-10" />
            <p className="font-medium">{product.name}</p>
          </div>
          <div className="max-w-60">
            <AmountField
              label="Amount"
              unit={product.unit}
              smallest={product.smallest}
              most={product.most}
              value={value}
              onChange={setValue}
              error={fieldError(add.error, often === 'once' ? 'rows[0].amount' : 'items[0].amount')}
            />
          </div>
          <div className="max-w-60 space-y-2">
            <MoneyField
              label="Highest price"
              unit={product.unit}
              required
              value={maxPrice}
              onChange={setMaxPrice}
              hint="Suppliers bid at or below it."
              error={fieldError(add.error, often === 'once' ? 'rows[0].maxPrice' : 'items[0].maxPrice')}
            />
          </div>
          <ShopPriceHint shopPrice={hit?.shopPrice ?? null} value={maxPrice} onUse={setMaxPrice} />
          <Checkbox
            checked={autoBuy}
            onChange={setAutoBuy}
            hint={
              autoBuy
                ? `When the auction ends at this price or less, it is held on your card while it fits your limit for ${householdName}. Above it, you or ${householdName} are asked.`
                : `Off: when the price is known, you or ${householdName} pay it. No answer means no.`
            }
          >
            Hold it on my card automatically at or below this price
          </Checkbox>
          <Segmented
            label="How often"
            showLabel
            value={often}
            onChange={setOften}
            options={howOftens.map((x) => ({
              value: x,
              label: howOftenName[x],
            }))}
          />
          <Actions error={add.error}>
            <Button type="submit" kind="secondary" busy={add.isPending}>
              Add {product.name}
            </Button>
            <Button kind="plain" onClick={() => setHit(null)}>
              Back
            </Button>
          </Actions>
        </form>
      ) : (
        <div className="max-w-md">
          <ProductPicker
            label="What should they get?"
            onPick={(picked) => {
              setHit(picked)
              setValue(picked.product.smallest)
              setMaxPrice(picked.shopPrice?.price ?? null)
              setAutoBuy(true)
              setOften('once')
            }}
          />
        </div>
      )}
    </Section>
  )
}
