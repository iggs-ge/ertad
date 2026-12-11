import { useState, type FormEvent } from 'react'
import { useAddShopPrice, useDeleteShopPrice, useProducts, useShopPrices } from '../../api/admin'
import type { Category, ProductRow } from '../../api/types'
import { useMe } from '../../layouts/AppShell'
import { amount, dayWithYear, money, unitName } from '../../lib/format'
import { useCategoryInfo } from '../supplier/categories'
import { Checkbox, fieldError, MoneyField, SelectField, TextField } from '../forms'
import { useToast } from '../toast'
import { ActionError, Actions, Button, cellClass, Dialog, EmptyState, IconButton, linkClass, Loaded, numberCellClass, Table, Tag } from '../ui'
import { useFilter } from '../work'
import { ProductDialog } from './ProductForm'

export function Products() {
  const query = useProducts()
  const categories = useCategoryInfo()
  const filter = useFilter()
  const toast = useToast()
  const [q, category, old] = ['q', 'category', 'old'].map(filter.get)
  const [open, setOpen] = useState<{
    kind: 'edit' | 'prices'
    id: number
  } | null>(null)
  const product = query.data?.find((x) => x.id === open?.id)
  const wanted = q.trim().toLowerCase()
  const fits = (x: ProductRow) =>
    (!wanted || `${x.name} ${x.searchWords}`.toLowerCase().includes(wanted)) && (!category || x.category === category) && (!old || x.shopPrice === null || x.shopPriceIsOld)
  return (
    <>
      <div className="grid gap-x-3 gap-y-2 sm:grid-cols-2 lg:grid-cols-[minmax(0,1fr)_16rem_auto] lg:items-end">
        <TextField label="Search" type="search" value={q} onChange={(x) => filter.set('q', x)} placeholder="Potatoes, კარტოფილი…" />
        <SelectField<Category | ''>
          label="Category"
          value={categories.list.find((x) => x.key === category)?.key ?? ''}
          onChange={(x) => filter.set('category', x)}
          options={[{ value: '', label: 'All categories' }, ...categories.list.map((x) => ({ value: x.key, label: x.name }))]}
        />
        <Checkbox checked={old !== ''} onChange={(on) => filter.set('old', on ? '1' : '')}>
          Without a recent shop price
        </Checkbox>
      </div>
      <Loaded query={query}>
        {(all) => {
          const products = all.filter(fits)
          if (products.length === 0) {
            return (
              <EmptyState title={all.length > 0 ? 'No product fits' : 'No products yet'}>
                {all.length > 0 ? 'Change what you look for.' : 'Households can only join groups for products of the catalogue.'}
              </EmptyState>
            )
          }
          return (
            <Table
              label="Products"
              head={[{ text: 'Product' }, { text: 'Category' }, { text: 'Smallest', right: true }, { text: 'Most', right: true }, { text: 'Shop or reference price' }, { text: 'Open groups', right: true }]}
            >
              {products.map((x) => (
                <tr key={x.id}>
                  <th scope="row" className={`min-w-52 font-normal ${cellClass}`}>
                    <button type="button" className={`inline-flex min-h-11 items-center text-left text-[15px] font-medium ${linkClass}`} onClick={() => setOpen({ kind: 'edit', id: x.id })}>
                      {x.name}
                    </button>
                    {x.accept && <span className="block text-muted">{x.accept}</span>}
                    {!x.active && (
                      <span className="mt-1 block">
                        <Tag icon="pause">Not active</Tag>
                      </span>
                    )}
                  </th>
                  <td className={`min-w-36 ${cellClass}`}>{categories.name(x.category)}</td>
                  <td className={numberCellClass}>{amount(x.smallest, x.unit)}</td>
                  <td className={numberCellClass}>{amount(x.most, x.unit)}</td>
                  <td className={`min-w-44 ${cellClass}`}>
                    <button type="button" aria-label={`Shop price of ${x.name}`} className={`inline-flex min-h-11 items-center text-left ${linkClass}`} onClick={() => setOpen({ kind: 'prices', id: x.id })}>
                      {x.shopPrice ? `${money(x.shopPrice.price)} per ${unitName(1, x.unit)}` : x.unit === 'visit' ? 'Add a reference price' : 'Add a price'}
                    </button>
                    {x.shopPrice && (
                      <span className={`block ${x.shopPriceIsOld ? 'text-warn' : 'text-muted'}`}>
                        {x.shopPriceIsOld && 'Too old: '}
                        {dayWithYear(x.shopPrice.seenOn)}, {x.shopPrice.source}
                      </span>
                    )}
                  </td>
                  <td className={numberCellClass}>{x.openGroups}</td>
                </tr>
              ))}
            </Table>
          )
        }}
      </Loaded>
      {product && open?.kind === 'edit' && (
        <ProductDialog
          product={product}
          onClose={() => setOpen(null)}
          onSaved={() => {
            toast({ text: 'Product saved' })
            setOpen(null)
          }}
        />
      )}
      {product && open?.kind === 'prices' && <ShopPricesDialog product={product} onClose={() => setOpen(null)} />}
    </>
  )
}

/** O-11.2: what the same thing costs in a shop. Each comparison that members see comes from here. */
function ShopPricesDialog({ product, onClose }: { product: ProductRow; onClose: () => void }) {
  const { today } = useMe()
  const history = useShopPrices(product.id)
  const add = useAddShopPrice()
  const remove = useDeleteShopPrice()
  const toast = useToast()
  const [price, setPrice] = useState<number | null>(null)
  const [source, setSource] = useState('')
  const [seenOn, setSeenOn] = useState(today)
  function submit(e: FormEvent) {
    e.preventDefault()
    if (price === null) return
    add.mutate(
      { productId: product.id, price, source: source.trim(), seenOn },
      {
        onSuccess: () => {
          toast({ text: `Shop price of ${product.name} added` })
          onClose()
        },
      },
    )
  }
  return (
    <Dialog title={`Shop price of ${product.name}`} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        <div className="grid gap-4 sm:grid-cols-2">
          <MoneyField label="Normal price in a shop" unit={product.unit} required value={price} onChange={setPrice} error={fieldError(add.error, 'price')} />
          <TextField
            label="Seen on"
            type="date"
            required
            max={today}
            value={seenOn}
            check={(x) => (x > today ? 'Not in the future.' : '')}
            onChange={setSeenOn}
            error={fieldError(add.error, 'seenOn')}
          />
        </div>
        <TextField
          label="Where"
          required
          value={source}
          onChange={setSource}
          placeholder="Name of the shop"
          hint="Members read it beside the comparison. Not a special offer."
          error={fieldError(add.error, 'source')}
        />
        <Actions error={add.error}>
          <Button type="submit" kind="primary" busy={add.isPending}>
            Add the price
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
      <h3 className="mt-6 mb-1 text-lg font-semibold">Prices until now</h3>
      {product.shopPrice && (
        <p className={`mb-2 ${product.shopPriceIsOld ? 'text-warn' : ''}`}>
          Counts now: {money(product.shopPrice.price)} per {unitName(1, product.unit)}, {product.shopPrice.source}, {dayWithYear(product.shopPrice.seenOn)}
          {product.shopPriceIsOld && ' (too old)'}
        </p>
      )}
      <p className="mb-2 text-sm text-muted">The newest of these counts for 45 days, unless the households' receipts give a newer price close to it. One that a group uses cannot be removed.</p>
      <ActionError error={remove.error} />
      <Loaded query={history} rows={1}>
        {(prices) =>
          prices.length > 0 ? (
            <ul className="divide-y divide-line border-y border-line">
              {prices.map((x) => (
                <li key={x.id} className="flex min-h-12 items-center justify-between gap-3 py-1.5">
                  <span className="min-w-0 wrap-anywhere">
                    <strong className="font-semibold tabular-nums">{money(x.price)}</strong>, {x.source}, {dayWithYear(x.seenOn)}
                  </span>
                  {x.canRemove && (
                    <IconButton icon="remove" label={`Remove ${money(x.price)} of ${dayWithYear(x.seenOn)}`} disabled={remove.isPending} onClick={() => remove.mutate(x.id)} />
                  )}
                </li>
              ))}
            </ul>
          ) : (
            <p>None yet. Without one, members see no comparison.</p>
          )
        }
      </Loaded>
    </Dialog>
  )
}
