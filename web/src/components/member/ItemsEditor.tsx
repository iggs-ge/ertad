import { useState } from 'react'
import type { Amount, Money, Product, ProductHit, ShopPrice } from '../../api/types'
import { ProductPicker } from '../Combobox'
import { CategoryTile } from '../drawings'
import { AmountField, ChoiceCards, MoneyField } from '../forms'
import { IconButton, RowList, rowClass } from '../ui'
import { LimitFields, ShopPriceHint } from './parts'

export interface Item {
  product: Product
  amount: Amount | null
  maxPrice: Money | null
  autoBuy: boolean
  shopPrice: ShopPrice | null
}

export const itemInputs = (items: Item[]) =>
  items.flatMap((x) => (x.amount === null ? [] : [{ productId: x.product.id, amount: x.amount, maxPrice: x.maxPrice, autoBuy: x.autoBuy }]))

/**
 * The products of a subscription, to change, take out and add. `limits`:
 * none = amounts only, choice = automatic or "ask me" for each product (M-7.5), all = as in the form of a wish.
 */
export function ItemsEditor({ items, onChange, limits, error }: { items: Item[]; onChange: (items: Item[]) => void; limits: 'none' | 'choice' | 'all'; error: (index: number, field: string) => string | undefined }) {
  const [problem, setProblem] = useState('')

  function add({ product, shopPrice, lastAmount }: ProductHit) {
    if (product.category === 'homeElectronics') return setProblem(`${product.name} cannot repeat. Say it in “I want”, for one time.`)
    if (items.some((x) => x.product.id === product.id)) return setProblem(`${product.name} is on this list already.`)
    setProblem('')
    // Where the products buy automatically, a new one waits for its own choice: no price is filled in without the person seeing it.
    onChange([...items, { product, shopPrice, amount: lastAmount ?? product.smallest, maxPrice: limits === 'choice' ? (shopPrice?.price ?? null) : null, autoBuy: limits === 'choice' }])
  }

  return (
    <div className="space-y-4">
      {items.length > 0 && (
        <RowList>
          {items.map((x, i) => {
            const set = (values: Partial<Item>) => onChange(items.map((y, j) => (j === i ? { ...y, ...values } : y)))
            return (
              <li key={x.product.id} className={rowClass}>
                <div role="group" aria-label={x.product.name} className="space-y-3">
                  <div className="flex items-center gap-3">
                    <CategoryTile category={x.product.category} className="size-11" />
                    <p className="min-w-0 flex-1 text-lg leading-snug font-semibold break-words">{x.product.name}</p>
                    <IconButton icon="remove" label={`Take out ${x.product.name}`} className="-mr-2.5" onClick={() => onChange(items.filter((_, j) => j !== i))} />
                  </div>
                  <div className={limits === 'none' ? '' : 'grid gap-4 sm:grid-cols-2'}>
                    <AmountField
                      label={limits === 'none' ? `Amount of ${x.product.name}` : 'Amount'}
                      hideLabel={limits === 'none'}
                      unit={x.product.unit}
                      smallest={x.product.smallest}
                      most={x.product.most}
                      value={x.amount}
                      onChange={(amount) => set({ amount })}
                      error={error(i, 'amount')}
                    />
                    {limits === 'all' && (
                      <LimitFields unit={x.product.unit} shopPrice={x.shopPrice} maxPrice={x.maxPrice} autoBuy={x.autoBuy} onChange={set} error={error(i, 'maxPrice')} />
                    )}
                    {limits === 'choice' && (
                      <div className="space-y-2">
                        {x.autoBuy ? (
                          <>
                            <MoneyField
                            label="Highest price"
                            unit={x.product.unit}
                            required
                            value={x.maxPrice}
                            onChange={(maxPrice) => set({ maxPrice })}
                            error={error(i, 'maxPrice')}
                              hint={!x.shopPrice ? 'No recent shop price. Write what you want to pay at most.' : x.maxPrice === x.shopPrice.price ? 'This is the normal shop price.' : undefined}
                            />
                            <ShopPriceHint shopPrice={x.shopPrice} value={x.maxPrice} onUse={(maxPrice) => set({ maxPrice })} />
                          </>
                        ) : (
                          <p className="pt-1">We ask you each time.</p>
                        )}
                        <button
                          type="button"
                          className="min-h-9 text-[15px] font-medium text-accent underline underline-offset-4"
                          onClick={() => set(x.autoBuy ? { autoBuy: false, maxPrice: null } : { autoBuy: true, maxPrice: x.shopPrice?.price ?? null })}
                        >
                          {x.autoBuy ? 'Ask me for this one' : 'Buy this one automatically'}
                          <span className="sr-only"> ({x.product.name})</span>
                        </button>
                      </div>
                    )}
                  </div>
                </div>
              </li>
            )
          })}
        </RowList>
      )}
      <ProductPicker label="Add a product" onPick={add} error={problem || undefined} />
    </div>
  )
}

/** The one choice without a default (M-7.4). */
export function BuyChoice({ value, onChange, error }: { value: 'automatic' | 'askMe' | null; onChange: (value: 'automatic' | 'askMe') => void; error?: string }) {
  return (
    <ChoiceCards
      label="How do you want to buy?"
      required
      value={value}
      onChange={onChange}
      error={error}
      options={[
        {
          value: 'automatic',
          label: 'Buy automatically at or below my highest price',
          text: 'We say yes for you at your highest price or less. You then have 24 hours to change it. Above it we ask you.',
        },
        {
          value: 'askMe',
          label: 'Ask me each time',
          text: 'For each delivery you have 24 hours to say yes, normally from 20:00 six days before it. Without your answer we buy nothing. We ask here in the app, not by email or SMS.',
        },
      ]}
    />
  )
}
