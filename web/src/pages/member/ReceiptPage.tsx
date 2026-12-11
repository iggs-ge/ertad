import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { ApiError } from '../../api/client'
import { useAddWishes, useCheckReceipt, useSaveReceipt } from '../../api/member'
import type { Amount, HowOften, Money, Product, ReceiptCheck, ReceiptInput, Rhythm, Saved } from '../../api/types'
import { ProductPicker } from '../../components/Combobox'
import { ProductTile } from '../../components/drawings'
import { AmountField, fieldError, MoneyField, Segmented, TextField } from '../../components/forms'
import { Icon } from '../../components/icons'
import { ownListName } from '../../components/member/drafts'
import { ActionError, Actions, Button, Dialog, IconButton, linkClass, Notice, Page, Section } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { amount, day, money } from '../../lib/format'
import { howOftenName } from '../../lib/labels'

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
  // A field's mistake comes from the check or from saving (the day of the receipt is checked on saving, TECHNICAL 8.14).
  const fieldErrors = save.error ?? check.error
  // A result belongs to what was typed: any change takes it away, so the prices shared are the ones shown.
  const changed = () => {
    check.reset()
    save.reset()
  }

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
            <TextField label="Shop" required maxLength={80} value={shop} onChange={(x) => (setShop(x), changed())} error={fieldError(fieldErrors, 'shop')} />
            <TextField
              label="Day on the receipt"
              type="date"
              required
              max={today}
              value={seenOn}
              onChange={(x) => (setSeenOn(x), changed())}
              error={fieldError(fieldErrors, 'seenOn')}
            />
          </div>
          <Section title="Lines" hint="Only things in our catalogue. Type the amount and what the line cost.">
            <div className="space-y-3">
              {lines.map((line, i) => (
                <LineRow
                  key={line.key}
                  line={line}
                  index={i}
                  error={fieldErrors}
                  onChange={(next) => (setLines(lines.map((x) => (x.key === line.key ? next : x))), changed())}
                  onRemove={() => (setLines(lines.filter((x) => x.key !== line.key)), changed())}
                />
              ))}
              {lines.length < 30 && (
                <ProductPicker
                  label={lines.length === 0 ? 'First line: what did you buy?' : 'Add a line'}
                  error={lines.length === 0 && noLines ? 'Add at least one line.' : fieldError(fieldErrors, 'lines')}
                  onPick={(hit) => {
                    setNoLines(false)
                    setLines([...lines, { key: crypto.randomUUID(), product: hit.product, amount: null, paid: null }])
                    changed()
                  }}
                />
              )}
            </div>
          </Section>
          <Actions error={shownAtFields(check.error, lines.length) ? null : check.error}>
            {/* DESIGN 4: one main action in view; once there is a result, sharing the prices is it. */}
            <Button type="submit" kind={result ? 'secondary' : 'primary'} busy={check.isPending}>
              See what it costs here
            </Button>
          </Actions>
        </form>
      </div>
      {result && <Result check={result} saving={save} onSave={() => { const body = input(); if (body) save.mutate(body) }} />}
    </Page>
  )
}

/** A check refused only for mistakes the form shows at their fields, right above the button, is not said a second time there. */
function shownAtFields(error: unknown, lines: number) {
  const keys = error instanceof ApiError ? Object.keys(error.problem?.errors ?? {}) : []
  const atField = (key: string) => {
    if (key === 'shop' || key === 'seenOn' || (key === 'lines' && lines < 30)) return true
    const line = /^lines\[(\d+)\]\.(productId|amount|paid)$/.exec(key)
    return line !== null && Number(line[1]) < lines
  }
  return keys.length > 0 && keys.every(atField)
}

interface Line {
  key: string
  product: Product
  amount: Amount | null
  paid: Money | null
}

function LineRow({ line, index, error, onChange, onRemove }: { line: Line; index: number; error: unknown; onChange: (line: Line) => void; onRemove: () => void }) {
  const { product } = line
  const productError = fieldError(error, `lines[${index}].productId`)
  return (
    <div className="rounded-xl border border-line bg-surface p-3 sm:p-4">
      <div className="mb-2 flex items-center gap-3">
        <ProductTile product={product} className="size-10" />
        <p className="min-w-0 flex-1 font-medium wrap-anywhere">{product.name}</p>
        <IconButton icon="remove" label={`Remove ${product.name}`} onClick={onRemove} />
      </div>
      {/* A product the server does not take on a receipt (a service): its sentence stands at the line. */}
      {productError && (
        <p role="alert" className="mb-2 flex gap-2 text-[15px] text-bad">
          <Icon name="warning" className="mt-0.5 size-4.5 shrink-0" />
          <span className="min-w-0">{productError}</span>
        </p>
      )}
      <div className="grid grid-cols-2 gap-3">
        <AmountField
          label="Amount"
          unit={product.unit}
          smallest={product.smallest}
          most={product.most}
          value={line.amount}
          onChange={(value) => onChange({ ...line, amount: value })}
          error={fieldError(error, `lines[${index}].amount`)}
        />
        <MoneyField label="Line cost" required value={line.paid} onChange={(paid) => onChange({ ...line, paid })} error={fieldError(error, `lines[${index}].paid`)} />
      </div>
    </div>
  )
}

function Result({ check, saving, onSave }: { check: ReceiptCheck; saving: ReturnType<typeof useSaveReceipt>; onSave: () => void }) {
  return (
    <Section title="Here instead">
      <div className="space-y-4">
        <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
          {check.lines.map((x, i) => (
            <CheckedLine key={`${x.product.id}-${i}`} line={x} />
          ))}
        </ul>
        {check.total !== null && (
          <p className="flex justify-between gap-4 text-lg font-semibold tabular-nums">
            <span>{check.total < 0 ? 'Here it would have cost more' : 'You would have saved'}</span>
            <span className="whitespace-nowrap">{money(Math.abs(check.total))}</span>
          </p>
        )}
        <p className="text-[15px] text-muted">{check.note}</p>
        {check.saved ? (
          <Notice tone="good">Thank you. Your prices help your neighbours see what the shops ask.</Notice>
        ) : (
          <Actions error={saving.error}>
            <Button kind="primary" busy={saving.isPending} onClick={onSave}>
              Share these prices, without my name
            </Button>
          </Actions>
        )}
      </div>
    </Section>
  )
}

type CheckLine = ReceiptCheck['lines'][number]
const rhythms: Rhythm[] = ['weekly', 'every2Weeks', 'every4Weeks']

/** One checked line with "Wish for it" and "Add to my subscription" (M-17). Both are P /wishes; a rhythm adds the product to its own list. */
function CheckedLine({ line }: { line: CheckLine }) {
  const add = useAddWishes()
  const [asking, setAsking] = useState(false)
  const [done, setDone] = useState<Saved['things'][number] | null>(null)
  const { product } = line
  // A one-time wish for this product is already there (the server's row says so): no second one, a link to it.
  const wanted = line.row.existing?.wishId != null ? line.row.existing : null
  const send = (howOften: HowOften) =>
    add.mutate(
      [{ productId: product.id, freeText: null, freeAmount: null, amount: line.amount, howOften, maxPrice: null, autoBuy: false, limitFrom: 'typed', neededBy: null }],
      { onSuccess: (saved) => (setDone(saved.things[0] ?? null), setAsking(false)) },
    )
  return (
    <li className="flex flex-wrap items-start gap-3 px-4 py-3.5 sm:px-5">
      <ProductTile product={product} className="size-10" />
      <div className="min-w-0 flex-1 basis-52">
        <p className="flex flex-wrap justify-between gap-x-3 font-medium">
          <span>{product.name}</span>
          <span className="tabular-nums whitespace-nowrap">{money(line.paid)}</span>
        </p>
        <p className="text-[15px]">{line.text}</p>
        {done && (
          <p className="mt-1 flex gap-2 text-[15px]">
            <Icon name="check" className="mt-0.5 size-4.5 shrink-0 text-good" />
            <span className="min-w-0">
              {done.text}
              {done.subscriptionId !== null && (
                <>
                  {' '}
                  <Link to={`/subscriptions/${done.subscriptionId}`} className={linkClass}>
                    Open {done.addedTo ?? 'the subscription'}
                  </Link>
                </>
              )}
            </span>
          </p>
        )}
        {wanted && !done && (
          <p className="mt-1 text-[15px] text-muted">
            You already want {amount(wanted.amount, wanted.unit)}
            {wanted.day && ` for ${day(wanted.day)}`}.{' '}
            <Link to="/list" className={linkClass}>
              See my list
            </Link>
          </p>
        )}
        {!asking && <ActionError error={add.error} />}
      </div>
      {line.row.product && !done && (
        <span className="flex w-full flex-wrap gap-2 sm:w-auto">
          {!wanted && (
            <Button busy={add.isPending && !asking} onClick={() => send('once')}>
              Wish for it
            </Button>
          )}
          <Button onClick={() => setAsking(true)}>Add to my subscription</Button>
        </span>
      )}
      {asking && <SubscriptionDialog line={line} add={add} onAdd={send} onClose={() => setAsking(false)} />}
    </li>
  )
}

function SubscriptionDialog({ line, add, onAdd, onClose }: { line: CheckLine; add: ReturnType<typeof useAddWishes>; onAdd: (howOften: Rhythm) => void; onClose: () => void }) {
  const [howOften, setHowOften] = useState<Rhythm>('weekly')
  const { product } = line
  // inSubscription: a product is in one subscription only; the server names it, and the change is made there.
  const there = add.error instanceof ApiError ? add.error.problem?.wish : null
  return (
    <Dialog title={`Add ${product.name} to a subscription`} onClose={onClose}>
      <div className="space-y-4">
        <Segmented label="How often" showLabel value={howOften} onChange={setHowOften} options={rhythms.map((x) => ({ value: x, label: howOftenName[x] }))} />
        <p className="text-[15px] text-muted">
          {amount(line.amount, product.unit)} goes to “{ownListName[howOften]}”, {howOftenName[howOften].toLowerCase()}.
        </p>
      </div>
      {there?.subscriptionId != null && (
        <p className="mt-4 text-[15px]">
          <Link to={`/subscriptions/${there.subscriptionId}`} className={linkClass}>
            Change it in {there.subscriptionName ?? 'the subscription'}
          </Link>
        </p>
      )}
      <Actions error={add.error}>
        <Button kind="primary" busy={add.isPending} onClick={() => onAdd(howOften)}>
          Add {howOftenName[howOften].toLowerCase()}
        </Button>
        <Button onClick={onClose}>Cancel</Button>
      </Actions>
    </Dialog>
  )
}
