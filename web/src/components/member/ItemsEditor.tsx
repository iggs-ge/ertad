import { useState } from 'react'
import type { Amount, LimitFrom, Money, Product, ProductHit, ShopPrice } from '../../api/types'
import { ProductPicker } from '../Combobox'
import { ProductTile } from '../drawings'
import { AmountField, MoneyField } from '../forms'
import { useMe } from '../../layouts/AppShell'
import { IconButton, ProductSeason, RowList, rowClass } from '../ui'
import { LimitFields, ShopPriceHint } from './parts'

export interface Item {
  product: Product
  amount: Amount | null
  maxPrice: Money | null
  autoBuy: boolean
  /** Kept as it came while the limit is not changed; a number typed or chosen here is never from the shop price (P-3). */
  limitFrom: LimitFrom
  shopPrice: ShopPrice | null
}

export const itemInputs = (items: Item[]) =>
  items.flatMap((x) =>
    x.amount === null
      ? []
      : [
          {
            productId: x.product.id,
            amount: x.amount,
            maxPrice: x.maxPrice,
            autoBuy: x.autoBuy,
            limitFrom: x.autoBuy ? x.limitFrom : 'typed',
          },
        ],
  )

/**
 * The products of a subscription, to change, take out and add. `limits`:
 * none = amounts only, choice = automatic or "ask me" for each product (M-7.5), all = as in the form of a wish.
 */
export function ItemsEditor({
  items,
  onChange,
  limits,
  error,
}: {
  items: Item[]
  onChange: (items: Item[]) => void
  limits: 'none' | 'choice' | 'all'
  error: (index: number, field: string) => string | undefined
}) {
  const [problem, setProblem] = useState('')
  const { today } = useMe()

  function add({ product, shopPrice, lastAmount }: ProductHit) {
    if (product.category === 'homeElectronics') return setProblem(`${product.name} cannot repeat. Say it in “I want”, for one time.`)
    if (items.some((x) => x.product.id === product.id)) return setProblem(`${product.name} is on this list already.`)
    setProblem('')
    // Where the products buy automatically, a new one waits for its own choice: no price is filled in without the person seeing it.
    onChange([
      ...items,
      {
        product,
        shopPrice,
        amount: lastAmount ?? product.smallest,
        maxPrice: limits === 'choice' ? (shopPrice?.price ?? null) : null,
        autoBuy: limits === 'choice',
        limitFrom: 'typed',
      },
    ])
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
                    <ProductTile product={x.product} className="size-11" />
                    <div className="min-w-0 flex-1">
                      <p className="text-lg leading-snug font-semibold wrap-anywhere">{x.product.name}</p>
                      <ProductSeason product={x.product} today={today} />
                    </div>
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
                      <LimitFields
                        unit={x.product.unit}
                        shopPrice={x.shopPrice}
                        maxPrice={x.maxPrice}
                        autoBuy={x.autoBuy}
                        limitFrom={x.limitFrom}
                        onChange={set}
                        error={error(i, 'maxPrice')}
                      />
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
                              onChange={(maxPrice) => set({ maxPrice, limitFrom: 'typed' })}
                              error={error(i, 'maxPrice')}
                              hint={
                                !x.shopPrice
                                  ? 'No recent shop price. Write what you want to pay at most.'
                                  : x.maxPrice === x.shopPrice.price
                                    ? 'This is the normal shop price.'
                                    : undefined
                              }
                            />
                            <ShopPriceHint shopPrice={x.shopPrice} value={x.maxPrice} onUse={(maxPrice) => set({ maxPrice, limitFrom: 'typed' })} />
                          </>
                        ) : (
                          <p className="pt-1">We ask you each time.</p>
                        )}
                        <button
                          type="button"
                          className="min-h-11 text-[15px] font-medium text-accent underline underline-offset-4"
                          onClick={() =>
                            set(
                              x.autoBuy
                                ? {
                                    autoBuy: false,
                                    maxPrice: null,
                                    limitFrom: 'typed',
                                  }
                                : {
                                    autoBuy: true,
                                    maxPrice: x.shopPrice?.price ?? null,
                                    limitFrom: 'typed',
                                  },
                            )
                          }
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
