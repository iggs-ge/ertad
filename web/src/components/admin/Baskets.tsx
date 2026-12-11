import { useState, type FormEvent } from 'react'
import { useBasketRows, useSaveBasket } from '../../api/admin'
import type { BasketRow, Product, Rhythm } from '../../api/types'
import { amount } from '../../lib/format'
import { howOftenName } from '../../lib/labels'
import { ProductPicker } from '../Combobox'
import { fieldError, NumberField, Segmented, SelectField, TextField } from '../forms'
import { useToast } from '../toast'
import { Actions, Button, Card, Dialog, EmptyState, IconButton, Loaded } from '../ui'

export function Baskets() {
  const query = useBasketRows()
  const [openId, setOpenId] = useState<number | null>(null)
  const open = query.data?.find((x) => x.id === openId)
  return (
    <Loaded query={query}>
      {(baskets) => (
        <>
          {baskets.length === 0 && <EmptyState title="No baskets" />}
          <div className="grid items-start gap-4 sm:grid-cols-2 xl:grid-cols-3">
            {baskets.map((x) => (
              <Card key={x.id}>
                <div className="flex items-start justify-between gap-3">
                  <h2 className="pt-1.5 text-lg leading-snug font-semibold">{x.name}</h2>
                  <Button kind="plain" aria-label={`Change ${x.name}`} onClick={() => setOpenId(x.id)}>
                    Change
                  </Button>
                </div>
                <p className="text-muted">{howOftenName[x.rhythm]}</p>
                <ul className="mt-3 space-y-1">
                  {x.items.map((item) => (
                    <li key={item.product.id} className="flex justify-between gap-4">
                      <span className="min-w-0">{item.product.name}</span>
                      <span className="shrink-0 text-muted tabular-nums">
                        {amount(item.amount, item.product.unit)} per {item.perPerson ? 'person' : 'household'}
                      </span>
                    </li>
                  ))}
                </ul>
              </Card>
            ))}
          </div>
          {open && <BasketDialog basket={open} onClose={() => setOpenId(null)} />}
        </>
      )}
    </Loaded>
  )
}

const RHYTHMS: Rhythm[] = ['weekly', 'every2Weeks', 'every4Weeks']

/** O-11.3. Running subscriptions keep their own list; a basket is only where new ones start. */
function BasketDialog({ basket, onClose }: { basket: BasketRow; onClose: () => void }) {
  const save = useSaveBasket()
  const toast = useToast()
  const [name, setName] = useState(basket.name)
  const [rhythm, setRhythm] = useState(basket.rhythm)
  const [items, setItems] = useState<{ product: Product; amount: number | null; perPerson: boolean }[]>(basket.items)
  const change = (i: number, part: Partial<(typeof items)[number]>) => setItems(items.with(i, { ...items[i], ...part }))

  function submit(e: FormEvent) {
    e.preventDefault()
    save.mutate(
      {
        id: basket.id,
        name: name.trim(),
        rhythm,
        items: items.flatMap((x) =>
          x.amount === null
            ? []
            : [
                {
                  productId: x.product.id,
                  amount: x.amount,
                  perPerson: x.perPerson,
                },
              ],
        ),
      },
      {
        onSuccess: () => {
          toast({ text: 'Basket saved' })
          onClose()
        },
      },
    )
  }

  return (
    <Dialog title={basket.name} wide onClose={onClose}>
      <form onSubmit={submit} className="space-y-5">
        <p className="text-muted">For new subscriptions. The ones that run keep their own list.</p>
        <TextField label="Name" required maxLength={80} value={name} onChange={setName} error={fieldError(save.error, 'name')} />
        <Segmented label="How often" showLabel value={rhythm} onChange={setRhythm} options={RHYTHMS.map((x) => ({ value: x, label: howOftenName[x] }))} />
        <ul className="divide-y divide-line border-y border-line">
          {items.map((x, i) => (
            <li key={x.product.id} className="grid grid-cols-2 items-center gap-x-3 gap-y-1 py-3 sm:grid-cols-[minmax(0,1fr)_9rem_11rem_auto]">
              <span className="min-w-0 font-medium wrap-anywhere">{x.product.name}</span>
              <IconButton icon="remove" label={`Remove ${x.product.name}`} className="justify-self-end sm:order-last" onClick={() => setItems(items.filter((_, n) => n !== i))} />
              <NumberField
                hideLabel
                label={`Amount of ${x.product.name}`}
                unit={x.product.unit}
                decimals={3}
                min={0.001}
                max={x.product.most}
                required
                value={x.amount}
                onChange={(value) => change(i, { amount: value })}
                error={fieldError(save.error, `items[${i}].amount`)}
              />
              <SelectField
                hideLabel
                label={`Counted for ${x.product.name}`}
                value={x.perPerson ? 'person' : 'household'}
                onChange={(value) => change(i, { perPerson: value === 'person' })}
                options={[
                  { value: 'person', label: 'per person' },
                  { value: 'household', label: 'per household' },
                ]}
              />
            </li>
          ))}
        </ul>
        <ProductPicker
          label="Add a product"
          onPick={({ product }) => {
            if (!items.some((x) => x.product.id === product.id)) setItems([...items, { product, amount: product.smallest, perPerson: false }])
          }}
        />
        <p className="text-sm text-muted">Amounts per person are multiplied with the people of the household and rounded up to the smallest amount of the product.</p>
        <Actions error={save.error}>
          <Button type="submit" kind="primary" busy={save.isPending} disabled={items.length === 0}>
            Save the basket
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}
