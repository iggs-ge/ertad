import { useEffect, useState, type FormEvent } from 'react'
import { ApiError } from '../../api/client'
import { usePlaceBid, usePreviewBid } from '../../api/supplier'
import type { AuctionPage, BidForm as Form, BidInput, BidView, Day, ErrorCode, Unit } from '../../api/types'
import { amount, day, money, unitName } from '../../lib/format'
import { Checkbox, ClockField, fieldError, MoneyField, NumberField, Segmented, SelectField, SuggestPrice } from '../forms'
import { useToast } from '../toast'
import { Actions, Button, ButtonLink, ConfirmDialog, IconButton, Notice, Sum } from '../ui'
import { rate } from '../work'
import { ServiceWindows, windowsReady, type WindowDraft } from './ServiceWindows'

interface Step {
  from: number | null
  price: number | null
}

/**
 * S-3.2: price per unit, up to 3 lower prices for more, minimum, delivery day and ways. While typing, the server says what the bid
 * would mean (total, commission, payout) and why it would be refused (S-3.3). After a refusal the form keeps everything.
 * P-4: a price below the floor (`minPrice`) is not sent; the server's sentence says why. A price at or below `askAtOrBelow`, or a 409
 * `confirmNeeded`, asks once: "Place it" sends the same bid with `confirmed`, "Change it" goes back to the price.
 * DESIGN.md 9: a bid binds, so it is never sent before its totals were shown: a tap before the answer asks for them ("Check the totals") and places nothing.
 * `justPlaced`: a bid was placed a moment ago. The page keeps it, as the form starts anew after the own bid changed.
 */
export function BidForm({ auction, form, justPlaced, onPlaced }: { auction: AuctionPage; form: Form; justPlaced: boolean; onPlaced: () => void }) {
  const unit = auction.product.unit
  const mine = auction.myBid
  const place = usePlaceBid(auction.groupId)
  const preview = usePreviewBid(auction.groupId)
  const toast = useToast()

  const [price, setPrice] = useState<number | null>(null)
  const [steps, setSteps] = useState<Step[]>(mine?.steps ?? [])
  const [minimum, setMinimum] = useState<number | null>(mine?.minimum ?? null)
  const [deliveryDay, setDeliveryDay] = useState<Day | null>(startDay(mine, form))
  const [door, setDoor] = useState(form.door !== null && (mine ? mine.door !== null : true))
  const [window, setWindow] = useState(mine?.door ?? form.door ?? { from: '17:00', to: '20:00' })
  const [pickup, setPickup] = useState(form.points.length > 0 && (mine ? mine.pickupPoint !== null : true))
  const [pointId, setPointId] = useState(String(mine?.pickupPoint?.id ?? form.points[0]?.id ?? ''))
  // S-9.1: a service bids visit windows instead of a day, door and point.
  const [windows, setWindows] = useState<WindowDraft[]>(() => startWindows(mine, form))

  const stepsDone = steps.every((x) => x.from !== null && x.price !== null)
  const input: BidInput | null =
    price === null || !stepsDone
      ? null
      : form.service
        ? windowsReady(windows)
          ? {
              price,
              steps: steps.map((x) => ({ from: x.from!, price: x.price! })),
              minimum,
              deliveryDay: windows[0].day,
              door: null,
              pickupPointId: null,
              windows: windows.map((x) => ({ day: x.day, from: x.from, to: x.to, visits: x.visits! })),
              confirmed: false,
            }
          : null
        : deliveryDay !== null && (door || pickup)
          ? {
              price,
              steps: steps.map((x) => ({ from: x.from!, price: x.price! })),
              minimum,
              deliveryDay,
              door: door ? window : null,
              pickupPointId: pickup ? Number(pointId) : null,
              windows: null,
              confirmed: false,
            }
          : null
  const text = input && JSON.stringify(input)

  // Ask the server what the bid would mean, a moment after the last key.
  const [seen, setSeen] = useState<{
    text: string
    answer: NonNullable<typeof preview.data>
  } | null>(null)
  const { mutate: ask } = preview
  useEffect(() => {
    if (!text) return
    const timer = setTimeout(
      () =>
        ask(JSON.parse(text) as BidInput, {
          onSuccess: (answer) => setSeen({ text, answer }),
        }),
      400,
    )
    return () => clearTimeout(timer)
  }, [text, ask])
  const shown = seen && seen.text === text ? seen.answer : null

  // The button stays usable in the last minutes: a try says at the day buttons what is missing (the fields say their own).
  const [tried, setTried] = useState(false)
  // P-4: the question asked once before a bid far below the lowest price, in the server's words.
  const [question, setQuestion] = useState<string | null>(null)
  // A price below the floor: the server's sentence, from the preview of this very bid.
  const [floor, setFloor] = useState<string | null>(null)
  const prices = input ? [input.price, ...input.steps.map((x) => x.price)] : []

  function send(bid: BidInput) {
    place.mutate(bid, {
      onSuccess: () => {
        toast({
          text: `Your bid of ${money(bid.price)} per ${unitName(1, unit)} is placed`,
        })
        setQuestion(null)
        setPrice(null)
        onPlaced()
      },
      onError: (error) => {
        if (error instanceof ApiError && error.code === 'confirmNeeded') setQuestion(error.message)
      },
    })
  }

  function submit(e: FormEvent) {
    e.preventDefault()
    setTried(true)
    setFloor(null)
    if (!input) return
    if (!shown) return ask(input, { onSuccess: (answer) => setSeen({ text: text!, answer }) })
    // Below the floor the server would refuse it anyway; with its sentence at hand the bid is not sent. Without it the server says it.
    if (prices.some((x) => x < form.minPrice) && shown?.refusal) return setFloor(shown.refusal)
    if (prices.some((x) => x <= form.askAtOrBelow) && shown?.confirm) return setQuestion(shown.confirm)
    send(input)
  }

  // The question of confirmNeeded is shown in its dialog, not as an error under the button.
  const error = place.error instanceof ApiError && place.error.code === 'confirmNeeded' ? null : place.error
  return (
    <form onSubmit={submit} className="space-y-5">
      <div className="space-y-2">
        <MoneyField
          label={mine ? 'Your new price' : 'Your price'}
          unit={unit}
          required
          max={form.maxPrice}
          tooHigh={auction.bids === 0 && auction.ceiling === form.maxPrice ? `Above the ceiling ${money(form.maxPrice)}.` : `Your price must be ${money(form.maxPrice)} or lower.`}
          value={price}
          onChange={setPrice}
          hint={<SuggestPrice price={form.maxPrice} text="The highest price allowed now is" onUse={setPrice} />}
          error={fieldError(error, 'price')}
        />
        <p className="text-sm text-muted">
          All-inclusive: {form.service ? 'the work, travel' : 'goods, delivery'}, taxes and the commission. {form.rateText}
        </p>
      </div>

      <Steps unit={unit} steps={steps} onChange={setSteps} error={error} />

      <NumberField
        label="Minimum to deliver (optional)"
        unit={unit}
        decimals={3}
        min={0.001}
        max={form.minimumMost}
        tooHigh={`Your minimum can be at most ${amount(form.minimumMost, unit)}.`}
        value={minimum}
        onChange={setMinimum}
        hint={`If households pay for less, nothing is ordered. At most ${amount(form.minimumMost, unit)} now.`}
        error={fieldError(error, 'minimum')}
      />

      {form.service ? (
        <ServiceWindows days={form.days.map((x) => ({ value: x, label: day(x) }))} value={windows} onChange={setWindows} error={error} />
      ) : (
        <>
      <Segmented
        label="Delivery day"
        showLabel
        value={deliveryDay ?? ''}
        onChange={setDeliveryDay}
        options={form.days.map((x) => ({ value: x, label: day(x) }))}
        error={tried && deliveryDay === null ? 'Choose a delivery day.' : undefined}
      />

      <fieldset className="space-y-1">
        <legend className="mb-1 text-[15px] font-medium">How you deliver</legend>
        {form.door && (
          <>
            <Checkbox checked={door} onChange={setDoor} hint="To the household's address, in a time window.">
              To the door
            </Checkbox>
            {door && <WindowFields value={window} onChange={setWindow} />}
          </>
        )}
        {form.points.length > 0 && (
          <>
            <Checkbox checked={pickup} onChange={setPickup} hint="Households of this group collect only at this point.">
              At my pickup point
            </Checkbox>
            {pickup &&
              (form.points.length > 1 ? (
                <div className="pl-8">
                  <SelectField
                    label="Pickup point"
                    value={pointId}
                    onChange={setPointId}
                    options={form.points.map((x) => ({
                      value: String(x.id),
                      label: `${x.name}, ${x.address}`,
                    }))}
                  />
                </div>
              ) : (
                <p className="pl-8 text-[15px] text-muted">
                  {form.points[0].name}, {form.points[0].address}, {form.points[0].hours}
                </p>
              ))}
          </>
        )}
        {!door && !pickup && <p className="text-sm text-bad">Choose at least one way.</p>}
        {fieldError(error, 'door') && <p className="text-sm text-bad">{fieldError(error, 'door')}</p>}
      </fieldset>
        </>
      )}

      <div role="status" aria-live="polite">
        {shown && (
          <div className="space-y-3 rounded-xl bg-well px-4 py-3.5">
            <p className="font-medium">
              At {amount(auction.quantity, unit)} your price is {money(shown.priceNow)} per {unitName(1, unit)}
            </p>
            <Sum
              lines={[
                { label: 'Households pay', value: money(shown.total) },
                {
                  label: `Commission ${rate(form.commissionPercent)}, at least the minimum`,
                  value: `− ${money(shown.commission)}`,
                },
              ]}
              total={{ label: shown.fee === null ? 'You get' : 'You get, before a fee', value: money(shown.payout) }}
            />
            <p className="text-[15px]">{shown.totals}</p>
            {/* P-21: information only; Ertad pays the provider's fees. */}
            {form.feeGuess && <p className="text-sm text-muted">{form.feeGuess}</p>}
            {/* P-15: the fee is the server's number; the browser does not take it off. */}
            {shown.fee !== null && (
              <p className="flex justify-between gap-4 text-[15px] tabular-nums">
                <span>Extra-win fee, if this win counts as one</span>
                <span>− {money(shown.fee)}</span>
              </p>
            )}
            {shown.removedSteps.length > 0 && (
              <p className="text-sm">
                These lower prices are not below your new price and are left out: {shown.removedSteps.map((x) => `from ${amount(x.from, unit)} ${money(x.price)}`).join(', ')}.
              </p>
            )}
            {shown.refusal && <Notice tone="warn">{shown.refusal}</Notice>}
          </div>
        )}
      </div>

      {/* P-15: on Free, whenever this win could be a counted extra win. */}
      {(shown?.extraWinText ?? form.extraWinText) && <Notice title="Extra-win fee">{shown?.extraWinText ?? form.extraWinText}</Notice>}

      {floor && <p className="text-[15px] font-medium text-bad" role="alert">{floor}</p>}
      <Actions error={error ?? preview.error}>
        <Button type="submit" kind="primary" busy={place.isPending || (input !== null && !shown && preview.isPending)} disabled={justPlaced}>
          {input && !shown ? 'Check the totals' : mine ? 'Lower my bid' : 'Place my bid'}
        </Button>
        {error instanceof ApiError && <RefusalLink text={error.message} code={error.code} />}
      </Actions>
      <p className="text-sm text-muted">A bid cannot be withdrawn. It binds until the auction ends.</p>
      {question && input && (
        <ConfirmDialog
          title="Place this bid?"
          confirm="Place it"
          cancel="Change it"
          busy={place.isPending}
          error={place.error instanceof ApiError && place.error.code === 'confirmNeeded' ? null : place.error}
          onConfirm={() => send({ ...input, confirmed: true })}
          onClose={() => setQuestion(null)}
        >
          <p>{question}</p>
        </ConfirmDialog>
      )}
    </form>
  )
}

/**
 * Where a refusal of 8.3 is lifted (S-1.5, S-2.2): the profile for categories, areas and the payout account, Pro for the Free win limit.
 * The sentence is the server's; it is checked at every bid (0.5), so it may come while the form is open.
 */
export function RefusalLink({ text, code = null }: { text: string; code?: ErrorCode | null }) {
  if (code === 'debtOwed') return <ButtonLink to="/supplier/money">Pay now</ButtonLink>
  if (code === 'notEligible' || code === 'noPayoutAccount' || /your profile|payout account/i.test(text)) return <ButtonLink to="/supplier/profile">Open your profile</ButtonLink>
  if (code === 'planLimit' || /\b(Free|Pro)\b/.test(text)) return <ButtonLink to="/supplier/profile#plan">See Pro</ButtonLink>
  return null
}

/** The day of the own bid, or the delivery day itself when the supplier has not chosen yet. */
function startDay(mine: BidView | null, form: Form): Day | null {
  if (mine && form.days.includes(mine.deliveryDay)) return mine.deliveryDay
  return form.days.length === 1 ? form.days[0] : null
}

/** A lower bid starts from the own bid's windows (those on a day still open), so nothing is typed again; a first bid from one empty window. */
function startWindows(mine: BidView | null, form: Form): WindowDraft[] {
  const own = (mine?.windows ?? []).filter((x) => form.days.includes(x.day)).map((x) => ({ day: x.day, from: x.from, to: x.to, visits: x.visits }))
  return own.length > 0 ? own : [{ day: form.days[form.days.length - 1] ?? '', from: '10:00', to: '14:00', visits: null }]
}

/** P-1: up to 3 "from this quantity, this lower price". */
function Steps({ unit, steps, onChange, error }: { unit: Unit; steps: Step[]; onChange: (steps: Step[]) => void; error: unknown }) {
  const set = (i: number, step: Step) => onChange(steps.map((x, j) => (j === i ? step : x)))
  return (
    <fieldset>
      <legend className="text-[15px] font-medium">Lower prices for more (optional)</legend>
      <p className="mb-2 text-sm text-muted">Applies to the whole quantity once it reaches the step. Each must be below your price.</p>
      <ul className="space-y-3">
        {steps.map((x, i) => (
          <li key={i} className="grid grid-cols-[minmax(0,1fr)_minmax(0,1fr)_auto] items-end gap-2">
            <NumberField
              label={`From (${i + 1})`}
              unit={unit}
              decimals={3}
              min={0.001}
              required
              value={x.from}
              onChange={(from) => set(i, { ...x, from })}
              error={fieldError(error, `steps[${i}].from`)}
            />
            <MoneyField
              label={`Price (${i + 1})`}
              unit={unit}
              required
              value={x.price}
              onChange={(price) => set(i, { ...x, price })}
              error={fieldError(error, `steps[${i}].price`)}
            />
            <IconButton icon="remove" label={`Remove lower price ${i + 1}`} onClick={() => onChange(steps.filter((_, j) => j !== i))} />
          </li>
        ))}
      </ul>
      {steps.length < 3 && (
        <Button kind="plain" icon="plus" className="mt-1 -ml-2" onClick={() => onChange([...steps, { from: null, price: null }])}>
          Add a lower price
        </Button>
      )}
    </fieldset>
  )
}

function WindowFields({ value, onChange }: { value: { from: string; to: string }; onChange: (value: { from: string; to: string }) => void }) {
  return (
    <div className="grid max-w-xs grid-cols-2 gap-3 pb-2 pl-8">
      <ClockField label="From" value={value.from} onChange={(from) => onChange({ ...value, from })} />
      <ClockField label="To" value={value.to} onChange={(to) => onChange({ ...value, to })} />
    </div>
  )
}
