import { useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { ApiError } from '../../api/client'
import { useAddWishes, useChangeWish, useFirstDays, usePossibleDay } from '../../api/member'
import type { ExistingWish, HowOften, Saved } from '../../api/types'
import { useMe } from '../../layouts/AppShell'
import { amount, day, money } from '../../lib/format'
import { howOftenName } from '../../lib/labels'
import { ProductPicker } from '../Combobox'
import { CategoryTile } from '../drawings'
import { AmountField, fieldError, Segmented, TextField } from '../forms'
import { Actions, ActionError, Button, IconButton, linkClass, Notice, RowList, rowClass } from '../ui'
import { boughtOnce, conflictOf, draftOfProduct, inputOf, isReady, ownListName, possibleRhythm, type Draft } from './drafts'
import { LimitFields } from './parts'

const often: HowOften[] = ['once', 'weekly', 'every2Weeks', 'every4Weeks']

/** Everything is checked here before anything is saved (M-3.4): a written list, one product, or an old order again. */
export function CheckList({ start, onSaved, onBack }: { start: Draft[]; onSaved: (saved: Saved) => void; onBack?: () => void }) {
  const [drafts, setDrafts] = useState(start)
  const [changed, setChanged] = useState<Saved['things']>([])
  const add = useAddWishes()
  const ready = drafts.length > 0 && drafts.every((x) => isReady(x))
  const open = drafts.filter((x) => !isReady(x)).length

  const update = (key: number, values: Partial<Draft>) => setDrafts((all) => all.map((x) => (x.key === key ? { ...x, ...values } : x)))

  function save() {
    add.mutate(drafts.map(inputOf), {
      onSuccess: (saved) => onSaved({ ...saved, things: [...changed, ...saved.things] }),
      onError: (error) => {
        if (!(error instanceof ApiError)) return
        // Somebody of the household was faster: the row says where the thing is now.
        const existing = error.problem?.wish
        if (existing) setDrafts((all) => all.map((x) => (x.product?.id === existing.productId ? { ...x, existing } : x)))
        const wrong = Object.keys(error.problem?.errors ?? {})
        setDrafts((all) => all.map((x, i) => (wrong.some((field) => field.startsWith(`rows[${i}]`)) ? { ...x, open: true } : x)))
      },
    })
  }

  return (
    <form
      className="space-y-5"
      onSubmit={(e) => {
        e.preventDefault()
        if (ready) save()
      }}
    >
      {changed.length > 0 && (
        <Notice tone="good" title="Already changed">
          {changed.map((x) => x.text).join(' ')}
        </Notice>
      )}
      {drafts.length > 0 ? (
        <RowList>
          {drafts.map((x, i) => (
            <li key={x.key} className={rowClass}>
              <DraftRow
                draft={x}
                error={(field) => fieldError(add.error, `rows[${i}].${field}`)}
                onChange={(values) => update(x.key, values)}
                onRemove={() => setDrafts((all) => all.filter((y) => y.key !== x.key))}
                onChanged={(text, wish) => {
                  setChanged((all) => [...all, { text, wish, subscriptionId: null, addedTo: null }])
                  setDrafts((all) => all.filter((y) => y.key !== x.key))
                }}
              />
            </li>
          ))}
        </RowList>
      ) : (
        <p className="text-muted">Nothing is left on the list.</p>
      )}
      <ProductPicker
        label="Add another thing"
        onPick={(hit) => setDrafts((all) => (all.some((x) => x.product?.id === hit.product.id) ? all : [...all.map((x) => ({ ...x, open: false })), draftOfProduct(hit)]))}
      />
      <div>
        {open > 0 && <p className="text-[15px] text-muted">{open === 1 ? 'One thing needs' : `${open} things need`} a decision first.</p>}
        <Actions error={add.error}>
          {drafts.length > 0 ? (
            <Button type="submit" kind="primary" busy={add.isPending} disabled={!ready}>
              {drafts.length === 1 ? 'Save this wish' : `Save ${drafts.length} things`}
            </Button>
          ) : (
            changed.length > 0 && (
              <Button kind="primary" onClick={() => onSaved({ things: changed, note: 'We tell you here in the app. We send no email or SMS.' })}>
                Done
              </Button>
            )
          )}
          {onBack && <Button onClick={onBack}>Back</Button>}
        </Actions>
        <p className="mt-3 text-sm text-muted">Saving does not buy anything.</p>
      </div>
    </form>
  )
}

interface RowProps {
  draft: Draft
  error: (field: string) => string | undefined
  onChange: (values: Partial<Draft>) => void
  onRemove: () => void
  onChanged: (text: string, wish: Saved['things'][number]['wish']) => void
}

function DraftRow({ draft, error, onChange, onRemove, onChanged }: RowProps) {
  const { product } = draft
  const name = product?.name ?? (draft.freeText || draft.written)
  const conflict = conflictOf(draft)
  return (
    <div role="group" aria-label={name} className="space-y-3">
      <div className="flex items-start gap-3">
        {product && <CategoryTile category={product.category} className="size-11" />}
        <div className="min-w-0 flex-1">
          <p className="text-lg leading-snug font-semibold break-words">{name}</p>
          {product && !draft.open && <p>{summary(draft)}</p>}
          {draft.written && product && draft.written !== product.name && <p className="text-sm text-muted">You wrote “{draft.written}”</p>}
          {draft.notes.map((x) => (
            <p key={x} className="text-sm text-muted">
              {x}
            </p>
          ))}
        </div>
        <IconButton icon="remove" label={`Take ${name} off the list`} className="-mt-1.5 -mr-2.5" onClick={onRemove} />
      </div>
      {!product && <FreeText draft={draft} error={error} onChange={onChange} />}
      {product && draft.open && <Fields draft={draft} error={error} onChange={onChange} />}
      {product &&
        (conflict ? (
          <Conflict draft={draft} conflict={conflict} onRemove={onRemove} onChanged={onChanged} />
        ) : (
          <WhenText draft={draft} onChange={onChange} />
        ))}
      {product && !draft.open && (
        <Button onClick={() => onChange({ open: true })}>
          Change<span className="sr-only"> {name}</span>
        </Button>
      )}
    </div>
  )
}

const summary = ({ product, amount: value, howOften, maxPrice, autoBuy, neededBy }: Draft) =>
  [
    value !== null && product && amount(value, product.unit),
    howOftenName[howOften].toLowerCase(),
    maxPrice !== null && product && `at most ${money(maxPrice)} per ${product.unit}${autoBuy ? ', automatic' : ''}`,
    neededBy && howOften === 'once' && `needed by ${day(neededBy)}`,
  ]
    .filter(Boolean)
    .join(', ')

function Fields({ draft, error, onChange }: Pick<RowProps, 'draft' | 'error' | 'onChange'>) {
  const { today } = useMe()
  const { product } = draft
  if (!product) return null
  return (
    <div className="space-y-4">
      <AmountField
        label="Amount"
        unit={product.unit}
        smallest={product.smallest}
        most={product.most}
        value={draft.amount}
        onChange={(value) => onChange({ amount: value })}
        error={error('amount')}
        hint={`Up to ${amount(product.most, product.unit)} for one household.`}
      />
      {product.category === 'homeElectronics' ? (
        !draft.notes.includes(boughtOnce) && <p className="text-[15px] text-muted">{boughtOnce}</p>
      ) : (
        <Segmented
          label="How often"
          showLabel
          value={draft.howOften}
          onChange={(howOften) => onChange({ howOften })}
          options={often.map((x) => ({ value: x, label: howOftenName[x] }))}
        />
      )}
      <LimitFields
        unit={product.unit}
        shopPrice={draft.shopPrice}
        maxPrice={draft.maxPrice}
        autoBuy={draft.autoBuy}
        onChange={onChange}
        error={error('maxPrice')}
      />
      {draft.howOften === 'once' && (
        <div className="max-w-60">
          <TextField label="Needed by (optional)" type="date" min={today} value={draft.neededBy} onChange={(neededBy) => onChange({ neededBy })} error={error('neededBy')} />
        </div>
      )}
    </div>
  )
}

/** Says before saving which day it would be, or that the date is too early (W-4), and to which list a thing goes that repeats (M-3.6). */
function WhenText({ draft, onChange }: Pick<RowProps, 'draft' | 'onChange'>) {
  const { product, howOften, neededBy } = draft
  const once = howOften === 'once'
  // What came with the list is enough until the person opens the row.
  const ask = once && product !== null && (draft.open || neededBy !== '' || !draft.possible)
  const asked = usePossibleDay(ask ? product.id : null, neededBy || null)
  const firstDays = useFirstDays()
  let content: ReactNode
  if (once) {
    const possible = ask ? asked.data : draft.possible
    if (!possible) return null
    if (possible.day === null) {
      return (
        <Notice tone="warn" actions={<Button onClick={() => onChange({ neededBy: possible.firstDay })}>Change it to {day(possible.firstDay)}</Button>}>
          {possible.text}
        </Notice>
      )
    }
    content = possible.text
  } else {
    content = (
      <>
        Goes to “{ownListName[howOften]}”, {howOftenName[howOften].toLowerCase()}.{firstDays.data && ` First possible delivery ${day(firstDays.data[howOften])}.`}
      </>
    )
  }
  return <p className="text-[15px] text-muted">{content}</p>
}

/** M-7.6 and "You already want 10 kg. Change it to ...?" */
function Conflict({ draft, conflict, onRemove, onChanged }: Pick<RowProps, 'draft' | 'onRemove' | 'onChanged'> & { conflict: ExistingWish }) {
  const change = useChangeWish()
  const has = amount(conflict.amount, conflict.unit)
  if (conflict.wishId === null) {
    return (
      <Notice title={`Already in ${conflict.subscriptionName}, ${has}`} actions={<Button onClick={onRemove}>Take it off this list</Button>}>
        A product can be in one subscription.{' '}
        <Link to={`/subscriptions/${conflict.subscriptionId}`} className={linkClass}>
          Change it there
        </Link>
      </Notice>
    )
  }
  const { wishId } = conflict
  const wanted = draft.amount === null ? null : amount(draft.amount, conflict.unit)
  return (
    <div className="space-y-2">
      <Notice
        title={`You already want ${has}${conflict.day ? ` for ${day(conflict.day)}` : ''}`}
        actions={
          <>
            {draft.amount !== null && draft.amount !== conflict.amount && (
              <Button
                busy={change.isPending}
                onClick={() =>
                  change.mutate(
                    { id: wishId, amount: draft.amount!, maxPrice: draft.maxPrice, autoBuy: draft.autoBuy, neededBy: draft.neededBy || null },
                    { onSuccess: (wish) => onChanged(`${conflict.productName}: ${has} changed to ${wanted}.`, wish) },
                  )
                }
              >
                Change it to {wanted}
              </Button>
            )}
            <Button onClick={onRemove}>Leave it at {has}</Button>
          </>
        }
      />
      <ActionError error={change.error} />
    </div>
  )
}

/** Nothing in the catalogue has this name: near products, or the words as they are (M-3.5). */
function FreeText({ draft, error, onChange }: Pick<RowProps, 'draft' | 'error' | 'onChange'>) {
  if (draft.asWritten) {
    return (
      <div className="space-y-4">
        <div className="grid gap-4 sm:grid-cols-2">
          <TextField label="What" required maxLength={200} value={draft.freeText} onChange={(freeText) => onChange({ freeText })} error={error('freeText')} />
          <TextField label="How much (optional)" maxLength={80} value={draft.freeAmount} onChange={(freeAmount) => onChange({ freeAmount })} error={error('freeAmount')} />
        </div>
        <p className="text-[15px] text-muted">We look for it, once, and tell you here what we found. It cannot buy automatically.</p>
        {draft.near.length > 0 && <Button onClick={() => onChange({ asWritten: false })}>Show near products</Button>}
      </div>
    )
  }
  return (
    <div className="space-y-2">
      <p>{draft.near.length > 0 ? 'Not in the catalogue by this name. Do you mean one of these?' : 'Not in the catalogue yet. We can look for it.'}</p>
      <div className="flex flex-wrap gap-2">
        {draft.near.map((x) => (
          <Button
            key={x.product.id}
            onClick={() =>
              onChange({
                product: x.product,
                amount: x.amount,
                shopPrice: x.shopPrice,
                ...possibleRhythm(x.product, draft.howOften, x.notes),
              })
            }
          >
            {x.product.name}, {amount(x.amount, x.product.unit)}
          </Button>
        ))}
        <Button onClick={() => onChange({ asWritten: true })}>Keep as I wrote it</Button>
      </div>
    </div>
  )
}
