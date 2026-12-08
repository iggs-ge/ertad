import { useEffect, useState } from 'react'
import { useAddWishes, useCheckReceipt, useSaveReceipt } from '../../api/member'
import type { Amount, Money, Product, ReceiptCheck, ReceiptInput } from '../../api/types'
import { ProductPicker } from '../../components/Combobox'
import { ProductTile } from '../../components/drawings'
import { AmountField, fieldError, MoneyField, TextField } from '../../components/forms'
import { Icon } from '../../components/icons'
import { ActionError, Actions, Button, IconButton, Notice, Page, Section } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { money } from '../../lib/format'

/**
 * /receipt: PRODUCT.md M-17, decision 10. The photo is only shown in this browser through an object URL, revoked when it changes or the page
 * closes; it is never uploaded or stored. The household types each line; only those lines (JSON) are sent. The app does not read the photo.
 */
export default function ReceiptPage() {
  const { today } = useMe()
  const [photo, setPhoto] = useState<string | null>(null)
  const [shop, setShop] = useState('')
  const [seenOn, setSeenOn] = useState(today)
  const [lines, setLines] = useState<Line[]>([])
  // DESIGN 6: the button is never greyed out; a check without a line says so at the first line.
  const [noLines, setNoLines] = useState(false)
  const check = useCheckReceipt()
  const save = useSaveReceipt()
  const result: ReceiptCheck | undefined = save.data ?? check.data

  // The object URL lives only while it is shown.
  useEffect(() => (photo ? () => URL.revokeObjectURL(photo) : undefined), [photo])

  const input = (): ReceiptInput | null => {
    const ready = lines.filter((x): x is Line & { amount: Amount; paid: Money } => x.amount !== null && x.paid !== null)
    if (!shop.trim() || ready.length === 0 || ready.length !== lines.length) return null
    return { shop: shop.trim(), seenOn, lines: ready.map((x) => ({ productId: x.product.id, amount: x.amount, paid: x.paid })) }
  }

  return (
    <Page title="Check a receipt" lead="See what your neighbours paid here for the same things." narrow back={{ to: '/', label: 'Home' }}>
      <div className="grid gap-x-8 gap-y-6 lg:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
        <div className="space-y-3">
          <label className="flex min-h-12 w-full cursor-pointer items-center justify-center gap-2 rounded-lg border border-edge bg-surface px-4 font-medium hover:bg-well has-focus-visible:outline-3 has-focus-visible:outline-offset-2 has-focus-visible:outline-accent">
            <Icon name="camera" />
            {photo ? 'Another photo' : 'Choose a photo of the receipt'}
            <input
              type="file"
              accept="image/*"
              capture="environment"
              className="sr-only"
              onChange={(e) => {
                const file = e.target.files?.[0]
                setPhoto(file ? URL.createObjectURL(file) : null)
              }}
            />
          </label>
          {photo ? (
            <img src={photo} alt="Your receipt, only on this computer" className="max-h-[70vh] w-full rounded-xl border border-line object-contain" />
          ) : (
            <p className="text-[15px] text-muted">The photo stays on this computer, beside the form, so you can type from it. Ertad does not read it and never sends it.</p>
          )}
        </div>
        <form
          className="space-y-5"
          onSubmit={(e) => {
            e.preventDefault()
            if (lines.length === 0) {
              setNoLines(true)
              return
            }
            const body = input()
            if (body) check.mutate(body)
          }}
        >
          <div className="grid gap-3 sm:grid-cols-[minmax(0,1fr)_11rem]">
            <TextField label="Shop" required maxLength={80} value={shop} onChange={setShop} error={fieldError(check.error, 'shop')} />
            <TextField label="Day on the receipt" type="date" required max={today} value={seenOn} onChange={setSeenOn} error={fieldError(check.error, 'seenOn')} />
          </div>
          <Section title="Lines" hint="Only things in our catalogue. Type the amount and what the line cost.">
            <div className="space-y-3">
              {lines.map((line, i) => (
                <LineRow
                  key={line.key}
                  line={line}
                  index={i}
                  error={check.error}
                  onChange={(next) => setLines(lines.map((x) => (x.key === line.key ? next : x)))}
                  onRemove={() => setLines(lines.filter((x) => x.key !== line.key))}
                />
              ))}
              {lines.length < 30 && (
                <ProductPicker
                  label={lines.length === 0 ? 'First line: what did you buy?' : 'Add a line'}
                  error={lines.length === 0 && noLines ? 'Add at least one line.' : undefined}
                  onPick={(hit) => {
                    setNoLines(false)
                    setLines([...lines, { key: crypto.randomUUID(), product: hit.product, amount: null, paid: null }])
                  }}
                />
              )}
            </div>
          </Section>
          <Actions error={check.error}>
            <Button type="submit" kind="primary" busy={check.isPending}>
              See what it costs here
            </Button>
          </Actions>
        </form>
      </div>
      {result && <Result check={result} saving={save} onSave={() => { const body = input(); if (body) save.mutate(body) }} />}
    </Page>
  )
}

interface Line {
  key: string
  product: Product
  amount: Amount | null
  paid: Money | null
}

function LineRow({ line, index, error, onChange, onRemove }: { line: Line; index: number; error: unknown; onChange: (line: Line) => void; onRemove: () => void }) {
  const { product } = line
  return (
    <div className="rounded-xl border border-line bg-surface p-3 sm:p-4">
      <div className="mb-2 flex items-center gap-3">
        <ProductTile product={product} className="size-10" />
        <p className="min-w-0 flex-1 font-medium break-words">{product.name}</p>
        <IconButton icon="remove" label={`Remove ${product.name}`} onClick={onRemove} />
      </div>
      <div className="grid grid-cols-2 gap-3">
        <AmountField
          label="Amount"
          unit={product.unit}
          smallest={product.smallest}
          most={product.most}
          value={line.amount}
          onChange={(amount) => onChange({ ...line, amount })}
          error={fieldError(error, `lines[${index}].amount`)}
        />
        <MoneyField label="Line cost" required value={line.paid} onChange={(paid) => onChange({ ...line, paid })} error={fieldError(error, `lines[${index}].paid`)} />
      </div>
    </div>
  )
}

function Result({ check, saving, onSave }: { check: ReceiptCheck; saving: ReturnType<typeof useSaveReceipt>; onSave: () => void }) {
  const add = useAddWishes()
  const [added, setAdded] = useState<number[]>([])
  return (
    <Section title="Here instead">
      <div className="space-y-4">
        <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
          {check.lines.map((x) => (
            <li key={x.product.id} className="flex flex-wrap items-start gap-3 px-4 py-3.5 sm:px-5">
              <ProductTile product={x.product} className="size-10" />
              <div className="min-w-0 flex-1">
                <p className="flex flex-wrap justify-between gap-x-3 font-medium">
                  <span>{x.product.name}</span>
                  <span className="tabular-nums">{money(x.paid)}</span>
                </p>
                <p className="text-[15px]">{x.text}</p>
              </div>
              {x.row.product && !added.includes(x.product.id) && (
                <Button
                  busy={add.isPending}
                  onClick={() =>
                    add.mutate(
                      [{ productId: x.product.id, freeText: null, freeAmount: null, amount: x.amount, howOften: x.row.howOften, maxPrice: null, autoBuy: false, limitFrom: 'typed', neededBy: null }],
                      { onSuccess: () => setAdded([...added, x.product.id]) },
                    )
                  }
                >
                  Wish for it
                </Button>
              )}
              {added.includes(x.product.id) && <span className="text-[15px] font-medium text-good">On your list</span>}
            </li>
          ))}
        </ul>
        <ActionError error={add.error} />
        {check.total !== null && (
          <p className="flex justify-between gap-4 text-lg font-semibold tabular-nums">
            <span>You would have saved</span>
            <span>{money(check.total)}</span>
          </p>
        )}
        <p className="text-[15px] text-muted">{check.note}</p>
        {check.saved ? (
          <Notice tone="good">Thank you. Your prices help your neighbours see what the shops ask.</Notice>
        ) : (
          <Actions error={saving.error}>
            <Button busy={saving.isPending} onClick={onSave}>
              Share these prices, without my name
            </Button>
          </Actions>
        )}
      </div>
    </Section>
  )
}
