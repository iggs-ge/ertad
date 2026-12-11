import { useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { ApiError } from '../../api/client'
import { useAddWishes, useChangeWish, useFirstDays, useHousehold, usePossibleDay, useSaveCard, useSaveDelivery } from '../../api/member'
import type { ExistingWish, HowOften, Saved } from '../../api/types'
import { useMe } from '../../layouts/AppShell'
import { amount, day, money, unitName } from '../../lib/format'
import { howOftenName } from '../../lib/labels'
import { ProductPicker } from '../Combobox'
import { ProductTile } from '../drawings'
import { AmountField, fieldError, Segmented, TextField } from '../forms'
import { AddressNeeded, isAddressNeeded } from './AddressNeeded'
import { Actions, ActionError, Button, IconButton, linkClass, Notice, RowList, SeasonChip, rowClass } from '../ui'
import { AutoOfferField, binding, DeliveryAsk, deliveryChoice, deliveryNeed, deliveryReady, noDelivery, ticked, useMissing, type DeliveryDraft } from './autoBuy'
import { boughtOnce, conflictOf, draftOfProduct, inputOf, isReady, keepList, needOf, ownListName, possibleRhythm, type Draft } from './drafts'
import { LimitFields } from './parts'

const often: HowOften[] = ['once', 'weekly', 'every2Weeks', 'every4Weeks']

/** Everything is checked here before anything is saved (M-3.4): a written list, one product, or an old order again. */
export function CheckList({
  start,
  startDelivery = null,
  onSaved,
  onBack,
}: {
  start: Draft[]
  startDelivery?: DeliveryDraft | null
  onSaved: (saved: Saved) => void
  onBack?: () => void
}) {
  const [drafts, setDrafts] = useState(start)
  const [changed, setChanged] = useState<Saved['things']>([])
  const [delivery, setDelivery] = useState<DeliveryDraft>(startDelivery ?? noDelivery)
  const add = useAddWishes()
  const saveDelivery = useSaveDelivery()
  const saveCard = useSaveCard()
  const missing = useMissing()
  const card = useHousehold().data?.card
  // M-3.9: a tick while the household prefers the door without address or phone asks for them here; they are saved first.
  const anyTicked = drafts.some((x) => x.autoBuy)
  const me = useMe().household
  const asking = Boolean(me?.askDelivery) && anyTicked
  const offers = drafts.filter((x) => x.product && x.auto)
  const deliveryOk = !asking || deliveryReady(delivery, missing)
  const ready = drafts.length > 0 && drafts.every((x) => isReady(x)) && deliveryOk
  // DESIGN.md 6: Save stays usable; a try shows each mistake at its field, and this line names what is still missing.
  const needs = [...drafts.map(needOf).filter((x) => x !== null), ...(deliveryOk ? [] : [deliveryNeed(delivery, missing)])]

  const update = (key: number, values: Partial<Draft>) => setDrafts((all) => all.map((x) => (x.key === key ? { ...x, ...values } : x)))

  function save() {
    if (asking) saveDelivery.mutate(deliveryChoice(delivery), { onSuccess: addRows })
    else addRows()
  }

  /** The rows and ticks wait in this tab while the test card is saved on the provider's page, which comes back to /list (TECHNICAL.md 14.1). */
  function toCard() {
    keepList({ drafts, delivery: asking ? delivery : null })
    saveCard.mutate('/list', {
      onSuccess: (x) => window.location.assign(x.checkoutPath),
    })
  }

  function addRows() {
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
        // A closed row has no field to show its mistake: it opens.
        else setDrafts((all) => all.map((x) => (isReady(x) || conflictOf(x) || !x.product ? x : { ...x, open: true })))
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
      {offers.length > 0 && <p className="text-[15px]">{binding(me?.hasPayer, me?.kind === 'business')}</p>}
      {/* M-12.3: with an Active payer the automatic yes is held on the payer's card, not the household's. */}
      {anyTicked && card === null && !me?.hasPayer && (
        <Notice
          actions={
            <Button icon="money" busy={saveCard.isPending} onClick={toCard}>
              Save a test card
            </Button>
          }
        >
          Buying automatically needs a saved test card. Without one we ask you when the price is known. Your list and ticks stay as they are.
          <ActionError error={saveCard.error} />
        </Notice>
      )}
      {/* S-9: a service row needs the household's street, number and flat; the server says so for the whole save, and the fields open here. */}
      {isAddressNeeded(add.error) && <AddressNeeded error={add.error} busy={add.isPending} onSaved={addRows} />}
      {asking && <DeliveryAsk value={delivery} onChange={setDelivery} error={(field) => fieldError(saveDelivery.error, field)} />}
      <ProductPicker
        label="Add another thing"
        onPick={(hit) =>
          setDrafts((all) => (all.some((x) => x.product?.id === hit.product.id) ? all : [...all.map((x) => ({ ...x, open: false })), draftOfProduct(hit)]))
        }
      />
      <div>
        {drafts.length > 0 && needs.length > 0 && (
          <p className="text-[15px] text-muted" aria-live="polite">
            Before saving: {needs.join('; ')}.
          </p>
        )}
        <Actions error={isAddressNeeded(add.error) ? saveDelivery.error : (add.error ?? saveDelivery.error)}>
          {drafts.length > 0 ? (
            <>
              {/* While the address is asked, its own button is the one main action (DESIGN 5). */}
              <Button type="submit" kind={isAddressNeeded(add.error) ? 'secondary' : 'primary'} busy={add.isPending || saveDelivery.isPending}>
                {drafts.length === 1 ? 'Save this wish' : `Save ${drafts.length} things`}
              </Button>
              {offers.some((x) => !x.autoBuy) && (
                <Button onClick={() => setDrafts((all) => all.map((x) => (x.product && x.auto && !x.autoBuy ? { ...x, ...ticked(x.auto, x, true) } : x)))}>
                  Tick all
                </Button>
              )}
            </>
          ) : (
            changed.length > 0 && (
              <Button
                kind="primary"
                onClick={() =>
                  onSaved({
                    things: changed,
                    note: 'We tell you here in the app. We send no email or SMS.',
                  })
                }
              >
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
  // The offer stands for the limit while the row is closed; a different number typed in "Change" is said in the summary instead.
  const offer =
    product && draft.auto && !draft.open && !conflict && !(draft.autoBuy && draft.limitFrom !== 'shopPrice' && draft.auto.shopPrice !== null) ? draft.auto : null
  return (
    <div role="group" aria-label={name} className="space-y-3">
      <div className="flex items-start gap-3">
        {product && <ProductTile product={product} className="size-11" />}
        <div className="min-w-0 flex-1">
          <p className="text-lg leading-snug font-semibold wrap-anywhere">{name}</p>
          {product?.season && product.season.name !== product.name && (
            <p className="mt-1">
              <SeasonChip>{product.season.name}</SeasonChip>
            </p>
          )}
          {product && !draft.open && <p>{summary(draft, offer !== null)}</p>}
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
      {product && offer && <AutoOfferField offer={offer} unit={product.unit} limits={draft} onChange={onChange} error={error('maxPrice')} />}
      {product && (conflict ? <Conflict draft={draft} conflict={conflict} onRemove={onRemove} onChanged={onChanged} /> : <WhenText draft={draft} onChange={onChange} />)}
      {product && !draft.open && (
        <Button onClick={() => onChange({ open: true })}>
          Change<span className="sr-only"> {name}</span>
        </Button>
      )}
    </div>
  )
}

/** `offerShown`: the offer below says the automatic limit itself. */
const summary = ({ product, amount: value, howOften, maxPrice, autoBuy, neededBy }: Draft, offerShown: boolean) =>
  [
    value !== null && product && amount(value, product.unit),
    howOftenName[howOften].toLowerCase(),
    maxPrice !== null && product && !(offerShown && autoBuy) && `at most ${money(maxPrice)} per ${unitName(1, product.unit)}${autoBuy ? ', automatic' : ''}`,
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
        limitFrom={draft.limitFrom}
        onChange={onChange}
        error={error('maxPrice')}
      />
      {draft.howOften === 'once' && (
        <div className="max-w-60">
          <TextField
            label="Needed by (optional)"
            type="date"
            min={today}
            value={draft.neededBy}
            onChange={(neededBy) => onChange({ neededBy })}
            error={error('neededBy')}
          />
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
  const possible = once ? (ask ? asked.data : draft.possible) : undefined
  // A seasonal product in its open event without a day for the chosen date: is any day of this event left at all? Asked without
  // "needed by"; with none left the server's first day lies in next year's event (DECISIONS seasons backend #1).
  const inSeason = once && product?.season?.open === true && possible?.day === null && neededBy !== ''
  const free = usePossibleDay(inSeason ? product.id : null, null)
  const firstDays = useFirstDays()
  let content: ReactNode
  if (once) {
    if (!possible) return null
    // A seasonal product without a day in reach (7.9): before its event the wish waits for the opening; near its end it waits and ends
    // with the event. No other date is offered: the server's first day is then in a later event, or already past.
    if (possible.day === null && product?.season) {
      if (inSeason && !free.data) return null // a moment, until it is known
      if (!inSeason || free.data?.day === null)
        return <p className="text-[15px] text-muted">{possible.text}</p>
    }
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
function Conflict({
  draft,
  conflict,
  onRemove,
  onChanged,
}: Pick<RowProps, 'draft' | 'onRemove' | 'onChanged'> & {
  conflict: ExistingWish
}) {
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
                    {
                      id: wishId,
                      amount: draft.amount!,
                      maxPrice: draft.maxPrice,
                      autoBuy: draft.autoBuy,
                      limitFrom: draft.autoBuy ? draft.limitFrom : 'typed',
                      neededBy: draft.neededBy || null,
                    },
                    {
                      onSuccess: (wish) => onChanged(`${conflict.productName}: ${has} changed to ${wanted}.`, wish),
                    },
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
          <TextField
            label="How much (optional)"
            maxLength={80}
            value={draft.freeAmount}
            onChange={(freeAmount) => onChange({ freeAmount })}
            error={error('freeAmount')}
          />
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
