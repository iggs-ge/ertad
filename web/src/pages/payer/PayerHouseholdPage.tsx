import { useState } from 'react'
import { usePayerAddWishes, usePayerHome, usePayerHousehold, usePayerRemoveWish } from '../../api/payer'
import type { Amount, PayerHousehold, Product, Wish } from '../../api/types'
import { ProductPicker } from '../../components/Combobox'
import { ProductTile } from '../../components/drawings'
import { AmountField, fieldError } from '../../components/forms'
import { FarWindow } from '../../components/group'
import { ActionError, Actions, Button, ButtonLink, Due, EmptyState, Loaded, Page, Section, StatusText } from '../../components/ui'
import { amount } from '../../lib/format'
import { MonthLine, useHouseholdId } from './parts'

/** /payer/h/:householdId: PRODUCT.md M-12.3, M-12.4. The home's list and what to pay; never its address, phone or members. */
export default function PayerHouseholdPage() {
  const id = useHouseholdId()
  const household = usePayerHousehold(id)
  return (
    <Page title={household.data?.name ?? 'Home'} narrow>
      <Loaded query={household}>{(data) => <Content household={data} />}</Loaded>
    </Page>
  )
}

function Content({ household }: { household: PayerHousehold }) {
  const home = usePayerHome().data
  const toPay = household.wishes.filter((x) => x.can.pay)
  return (
    <div className="space-y-8 lg:space-y-10">
      <div className="overflow-hidden rounded-xl border border-line bg-surface">
        <FarWindow name={household.name} area={household.areaName} />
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
      <AddWish householdId={household.id} />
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
            <span className="break-words">{wish.product?.name ?? wish.freeText}</span>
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

/** M-12.4: what the payer adds shows to the household as "Added by …" with Remove. One time; the household's automatic yes is theirs. */
function AddWish({ householdId }: { householdId: number }) {
  const add = usePayerAddWishes()
  const [product, setProduct] = useState<Product | null>(null)
  const [value, setValue] = useState<Amount | null>(null)
  return (
    <Section title="Add to their list">
      {product ? (
        <form
          className="space-y-4"
          onSubmit={(e) => {
            e.preventDefault()
            if (value === null) return
            add.mutate(
              { householdId, rows: [{ productId: product.id, freeText: null, freeAmount: null, amount: value, howOften: 'once', maxPrice: null, autoBuy: false, limitFrom: 'typed', neededBy: null }] },
              { onSuccess: () => setProduct(null) },
            )
          }}
        >
          <div className="flex items-center gap-3">
            <ProductTile product={product} className="size-10" />
            <p className="font-medium">{product.name}</p>
          </div>
          <div className="max-w-60">
            <AmountField label="Amount" unit={product.unit} smallest={product.smallest} most={product.most} value={value} onChange={setValue} error={fieldError(add.error, 'rows[0].amount')} />
          </div>
          <Actions error={add.error}>
            <Button type="submit" kind="secondary" busy={add.isPending}>
              Add {product.name}
            </Button>
            <Button kind="plain" onClick={() => setProduct(null)}>
              Back
            </Button>
          </Actions>
        </form>
      ) : (
        <div className="max-w-md">
          <ProductPicker
            label="What should they get?"
            onPick={(hit) => {
              setProduct(hit.product)
              setValue(hit.product.smallest)
            }}
          />
        </div>
      )}
    </Section>
  )
}
