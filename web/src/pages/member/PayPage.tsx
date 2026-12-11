import { useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { ApiError } from '../../api/client'
import { useChangeWindow, useChooseWay, useHousehold, useLowerAmount, useNextTime, usePay, useSaveDelivery, useSayNo, useStartPay } from '../../api/member'
import type { PayItem, PayPage as Pay, Way } from '../../api/types'
import { ProductTile } from '../../components/drawings'
import { Icon } from '../../components/icons'
import { AmountField, Checkbox, ChoiceCards, fieldError, Segmented } from '../../components/forms'
import { usePayerStartPay } from '../../api/payer'
import { ComparisonText } from '../../components/group'
import { DeliveryAsk, deliveryChoice, deliveryReady, noDelivery, useMissing, type DeliveryDraft } from '../../components/member/autoBuy'
import { CalendarButton, SaveCardButton, SupplierLink, TestPaymentMark, wayText } from '../../components/member/parts'
import { ActionError, Actions, Button, ButtonLink, Card, Dialog, EmptyState, Loaded, Notice, Page, PayBar, StatusText, WindowChip } from '../../components/ui'
import { amount, day, money, timeFrom, unitName } from '../../lib/format'
import { useMe } from '../../layouts/AppShell'
import { wayName } from '../../lib/labels'

/** /pay: every price to pay or say no to, PRODUCT.md M-6 */
export default function PayPage() {
  const [params] = useSearchParams()
  const pay = usePay(params.get('checkout'))
  return (
    <Page title="Pay or say no" narrow back={{ to: '/', label: 'Home' }}>
      <TestPaymentMark />
      <Loaded query={pay}>{(data) => <PayContent page={data} />}</Loaded>
    </Page>
  )
}

/** The way and the service window of each item to pay: the server's choice, or the one the person picked here. */
type Picks = Record<number, { way?: Way | null; window?: number | null }>

/**
 * The page of prices to pay, for a member (M-6) and for a payer abroad (M-12.3, `payer`): then the way is the household's and never chosen,
 * the window is booked by the server (index null), and nothing about the household's address is asked.
 */
export function PayContent({ page, payer }: { page: Pay; payer?: { householdId: number; name: string } }) {
  const navigate = useNavigate()
  const memberStart = useStartPay()
  const payerStart = usePayerStartPay()
  const start = payer ? payerStart : memberStart
  const [picks, setPicks] = useState<Picks>({})
  const { today } = useMe()
  // Only what still waits for an answer: an item said No keeps its own Pay to change the answer (G-5), but the bar does not push it again.
  const toPay = page.items.filter((x) => payable(x) && x.answer === 'asked')
  const wayOf = (x: PayItem) => picks[x.wishId]?.way ?? x.way ?? (x.ways.length === 1 ? x.ways[0] : null)
  const windowOf = (x: PayItem) => (payer ? null : (picks[x.wishId]?.window ?? x.chosenWindow?.index ?? null))
  // M-6.6: the way picked here counts too, so the address is asked for before Pay and not after a refusal.
  const household = useHousehold(!payer).data
  const noAddress = payer ? false : household ? household.address === null || household.phone === null : page.needsAddress
  const needsAddress = (x: PayItem) => noAddress && (x.canPay || x.answer === 'yes') && (wayOf(x) === 'door' || wayOf(x) === 'captain')
  const needsWindow = (x: PayItem) => !payer && isService(x) && windowOf(x) === null
  /** What is still to choose before this item can be paid, said at the item (DESIGN 6: a button is not greyed out for a missing field). 'address': AddressNeeded says it. */
  const missingOf = (x: PayItem) =>
    needsWindow(x) ? 'Choose when the worker comes first.' : wayOf(x) === null ? 'Choose how it comes first.' : needsAddress(x) ? 'address' : null
  // After a Pay with something missing: nothing is sent, and the first such item is shown with what it lacks.
  const [nudged, setNudged] = useState<number | null>(null)

  const onSuccess = (x: { checkoutPath: string }) => void navigate(x.checkoutPath)
  function pay(items: PayItem[]) {
    const first = items.find((x) => missingOf(x) !== null)
    if (first) {
      setNudged(first.wishId)
      document.getElementById(`pay-${first.wishId}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' })
      return
    }
    setNudged(null)
    const chosen = items.map((x) => ({
      wishId: x.wishId,
      price: x.price,
      amount: x.amount,
      way: wayOf(x) as Way,
      windowIndex: windowOf(x),
    }))
    if (payer) payerStart.mutate({ householdId: payer.householdId, items: chosen }, { onSuccess })
    else memberStart.mutate({ items: chosen }, { onSuccess })
  }

  // DESIGN 6: with no price asked there is nothing to do here now; the page says so first and leads on, answered rows stay below.
  const onward = payer ? <ButtonLink to={`/payer/h/${payer.householdId}`}>Back to {payer.name}</ButtonLink> : <ButtonLink to="/groups">See the groups</ButtonLink>
  const nextPrice = `When an auction of ${payer ? `one of ${payer.name}’s groups` : 'one of your groups'} ends, its final price comes here. You then pay or say no.`
  if (page.items.length === 0) {
    return (
      <EmptyState title="Nothing to pay" action={onward}>
        {nextPrice}
      </EmptyState>
    )
  }
  const until = toPay.map((x) => x.payUntil).toSorted()[0]
  // v5: the deadline and the total stand once, on the bar; an item names its own deadline only when it differs.
  const ownUntil = (x: PayItem) => (x.payUntil !== until ? x.payUntil : null)
  const asked = page.items.filter((x) => x.answer === 'asked')
  const waiting = asked.length > 0
  // An item already answered is one short row (product, answer, total, "Change"), automatic or not; its card opens under it.
  // Only one that still lacks something (the address, after a Pay) stays a whole card, so what is missing is seen,
  // and one that offers "Next time buy automatically" (M-6.7, PRODUCT 13 step 2), so the offer is not folded away.
  const answered = page.items.filter((x) => x.answer !== 'asked')
  const opened = (x: PayItem) => needsAddress(x) || nudged === x.wishId || (!payer && x.nextTime !== null)
  const card = (x: PayItem) => (
    <ItemCard
      key={x.wishId}
      item={x}
      payer={payer !== undefined}
      way={wayOf(x)}
      window={windowOf(x)}
      until={ownUntil(x)}
      needsAddress={needsAddress(x)}
      missing={missingOf(x)}
      nudged={nudged === x.wishId}
      onWay={(way) => setPicks((now) => ({ ...now, [x.wishId]: { ...now[x.wishId], way } }))}
      onWindow={(window) =>
        setPicks((now) => ({
          ...now,
          [x.wishId]: { ...now[x.wishId], window },
        }))
      }
      onPay={() => pay([x])}
      paying={start.isPending}
      single={toPay.length === 1 && toPay[0] === x}
    />
  )
  return (
    <div className="space-y-4">
      {page.checkout && (
        <div role="status">
          <Notice tone={page.checkout.held ? 'good' : 'warn'}>{page.checkout.text}</Notice>
        </div>
      )}
      {!waiting && (
        <EmptyState title="Nothing to pay now" action={onward}>
          {nextPrice}
        </EmptyState>
      )}
      {!payer && page.items.some((x) => x.answer !== 'no' && needsAddress(x)) && household && <AddressHere prefers={household.prefers} />}
      {/* M-6.5: where the money goes and what binds stands before the first price, also on a phone; the rest of the terms follow the items.
          With no price asked there is nothing to pay before, so the terms are left out. */}
      {waiting && page.terms.length > 0 && <HoldTerm text={page.terms[0]} />}
      {/* M-6, PRODUCT 13 step 2: the prices to answer first, as short cards; then what is answered, one row each. */}
      {asked.map(card)}
      {answered.filter(opened).map(card)}
      {answered.some((x) => !opened(x)) && (
        <section aria-labelledby="answered" className="space-y-2">
          <h2 id="answered" className="text-sm font-medium text-muted">
            Already answered
          </h2>
          <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
            {answered
              .filter((x) => !opened(x))
              .map((x) =>
                // A payer never changes an answer (14.5: it only pays Asked rows); the row only says it. So does a No that nothing can change
                // (S-9.1: every visit time was full), with the server's reason under it instead of a "Details" fold that would say it again.
                payer || (x.answer === 'no' && !changeable(x)) ? (
                  <li key={x.wishId} className="flex min-h-12 items-center gap-3 px-4 py-2 sm:px-5">
                    <span className="min-w-0 flex-1">
                      <span className="font-medium wrap-anywhere">{x.product.name}</span> <span className="text-muted">· {x.answer === 'yes' ? 'Yes' : 'No'}</span>
                      {x.answer === 'no' && !changeable(x) && <span className="block text-[15px] text-muted">{x.status.text}</span>}
                    </span>
                    {x.answer === 'yes' && <span className="font-medium tabular-nums whitespace-nowrap">{money(x.total)}</span>}
                  </li>
                ) : (
                <li key={x.wishId}>
                  <details className="group">
                    <summary className="flex min-h-12 cursor-pointer list-none items-center gap-3 px-4 py-2 sm:px-5 [&::-webkit-details-marker]:hidden">
                      <span className="min-w-0 flex-1">
                        <span className="font-medium wrap-anywhere">{x.product.name}</span>{' '}
                        <span className="text-muted">· {x.answer === 'yes' ? (x.bound ? 'Yes, bound' : 'Yes') : 'No'}</span>
                      </span>
                      {x.answer === 'yes' && <span className="font-medium tabular-nums whitespace-nowrap">{money(x.total)}</span>}
                      <span className="text-[15px] text-accent">
                        <span className="group-open:hidden">{changeable(x) ? 'Change' : 'Details'}</span>
                        <span className="hidden group-open:inline">Close</span>
                      </span>
                    </summary>
                    <div className="px-2 pb-2 sm:px-3">{card(x)}</div>
                  </details>
                </li>
                ),
              )}
          </ul>
        </section>
      )}
      {waiting && page.terms.length > 1 && <Terms terms={page.terms.slice(1)} />}
      {page.held > 0 && (
        <p className="flex justify-between gap-4 border-t border-line pt-3 font-semibold tabular-nums">
          <span>{page.heldText ?? (payer ? 'Already held, not taken' : 'Held on your test card now, not taken')}</span>
          <span className="shrink-0 whitespace-nowrap">{money(page.held)}</span>
        </p>
      )}
      {toPay.length > 0 && (
        <>
          <div aria-hidden="true" className="h-28 lg:hidden" />
          <PayBar
            total={money(page.toPayTotal)}
            deadline={until ? `${toPay.length === 1 ? '1 price' : `${toPay.length} prices`}, pay by ${timeFrom(until, today)}. No answer means no.` : ''}
          >
            {/* The total stands beside the button; a screen reader hears it in the button's name too. */}
            <Button
              kind="primary"
              busy={start.isPending}
              onClick={() => pay(toPay)}
              className="min-h-12 px-6"
              aria-label={toPay.length === 1 ? undefined : `Pay for all, ${money(page.toPayTotal)}`}
            >
              {toPay.length === 1 ? `Pay ${money(toPay[0].total)}` : 'Pay for all'}
            </Button>
          </PayBar>
          <ActionError error={start.error} />
        </>
      )}
    </div>
  )
}

/** What an answered row still lets change: its answer, amount, way or visit; the card shows those controls only when it can be paid, said no to or lowered. */
// P-10: a bound row is never "Change" (DECISIONS "business households, tester's findings"): it reads "Yes, bound" and its fold shows the Bound sentence.
const changeable = (x: PayItem) => !x.bound && (payable(x) || x.canNo || x.canLower)

/** A service item has visit windows to choose from. A goods item has `windows` null, or (an older server) leaves it out: `!= null`, never `!== null`. */
export const isService = (x: Pick<PayItem, 'windows'>) => x.windows != null && x.windows.length > 0

/**
 * S-9.1, TECHNICAL 8.11: every window of the winner is full and none is booked for this household, so nothing can be paid: the server ends
 * the row as No ("This supplier can visit 7 homes. Your wish waits for the next group."). Until it has, the web offers no Pay that could only fail.
 */
const noRoom = (x: PayItem) => isService(x) && !x.chosenWindow && x.windows!.every((w) => w.left === 0)

/** Pay is offered: the server allows it and, for a service, a window has room. */
const payable = (x: PayItem) => x.canPay && !noRoom(x)

/**
 * The visit beside the supplier: the time picked here or booked, never the winner's first day (that window may be full).
 * Nothing chosen yet: the choice below says the times, so the line only says one is to choose; where nothing can be chosen, the times with room.
 */
function visitLine(item: PayItem, window: number | null, choosing: boolean) {
  const chosen = item.windows?.find((x) => x.index === window) ?? item.chosenWindow
  if (chosen) return `Visit ${chosen.text}`
  if (choosing) return 'Visit at a time you choose below'
  const free = (item.windows ?? []).filter((x) => x.left > 0).map((x) => x.text)
  return free.length > 0 ? `Visit ${free.join(' or ')}` : 'Visit'
}

/**
 * M-6.5: the first sentence of the hold term stands before the prices; the rest (when the money is taken, where it waits) opens under
 * "How the hold works", so a phone shows the prices first and nothing is hidden.
 */
function HoldTerm({ text }: { text: string }) {
  const end = text.indexOf('. ')
  if (end < 0) return <p className="max-w-[65ch] text-[15px]">{text}</p>
  return (
    <details className="group max-w-[65ch] text-[15px]">
      <summary className="flex min-h-11 flex-wrap items-center gap-x-2 [&::-webkit-details-marker]:hidden">
        <span>{text.slice(0, end + 1)}</span>
        <span className="inline-flex items-center gap-1 text-accent underline decoration-accent/40 underline-offset-4">
          How the hold works
          <Icon name="down" className="size-4 transition-transform duration-150 group-open:rotate-180" />
        </span>
      </summary>
      <p className="pt-1">{text.slice(end + 2)}</p>
    </details>
  )
}
/** M-6.5: what happens to the money and the delivery, before anything is paid. */
function Terms({ terms }: { terms: string[] }) {
  return (
    <section aria-labelledby="terms" className="space-y-2 rounded-xl bg-well px-4 py-3.5 text-[15px]">
      <h2 id="terms" className="font-semibold">
        Before you pay
      </h2>
      {terms.map((x) => (
        <p key={x} className="max-w-[65ch]">
          {x}
        </p>
      ))}
    </section>
  )
}

function ItemCard({
  item,
  payer,
  way,
  window,
  until,
  needsAddress,
  missing,
  nudged,
  onWay,
  onWindow,
  onPay,
  paying,
  single,
}: {
  item: PayItem
  payer: boolean
  way: Way | null
  window: number | null
  until: string | null
  needsAddress: boolean
  /** What is still to choose, or null ('address' is said by AddressNeeded). */
  missing: string | null
  /** Pay was tapped while something was missing here: it is said as an alert. */
  nudged: boolean
  onWay: (way: Way) => void
  onWindow: (index: number) => void
  onPay: () => void
  paying: boolean
  /** The only price to pay: the bar's button pays it, so the card has no Pay of its own. */
  single: boolean
}) {
  const { product } = item
  const [keepWish, setKeepWish] = useState(item.keepWish)
  const [lowering, setLowering] = useState(false)
  const no = useSayNo()
  const choose = useChooseWay()
  const { today } = useMe()
  const canPay = payable(item)
  const open = canPay || item.canNo
  // A yes changes its way at once; before paying the choice goes with the payment.
  const changeWay = (x: Way) => (item.answer === 'yes' ? choose.mutate({ wishId: item.wishId, way: x }) : onWay(x))
  // A yes moves its visit at once (8.11 ChangeWindow; `windowFull` says which have room); before paying the window goes with the payment.
  const moveWindow = useChangeWindow()
  const changeWindow = (index: number) => (item.answer === 'yes' ? moveWindow.mutate({ id: item.wishId, index }) : onWindow(index))
  // PRODUCT 13 step 2: a goods price to answer with nothing left to choose is a short row: name, amount, price, Pay or No.
  // Who brings it and when, the calendar, "Buy less" and "Keep my wish" open under "Details".
  const short = item.answer === 'asked' && missing === null && !isService(item) && !nudged
  const head = (
    <div className="flex items-start gap-3">
      <ProductTile product={product} className={short ? 'size-11' : 'size-12'} />
      <div className="min-w-0 flex-1">
        <h2 id={`pay-${item.wishId}`} className="flex flex-wrap items-baseline justify-between gap-x-3 text-lg leading-snug font-semibold">
          <span className="min-w-0 wrap-anywhere">{product.name}</span>
          <span className="tabular-nums whitespace-nowrap">{money(item.total)}</span>
        </h2>
        <p className="text-[15px]">
          {amount(item.amount, product.unit)} at {money(item.price)} per {unitName(1, product.unit)}
          {short ? '' : ', everything included'}
        </p>
        <p className="text-[15px]">
          <ComparisonText comparison={item.comparison} />
        </p>
        {item.aboveBy !== null && item.maxPrice !== null && (
          <p className="text-[15px] font-medium text-warn">
            {money(item.aboveBy)} above your highest price {money(item.maxPrice)}
          </p>
        )}
        {short && open && until && <p className="text-[15px] font-medium">Pay by {timeFrom(until, today)}</p>}
      </div>
    </div>
  )
  const details = (
    <>
      {/* One line: who, when, and its own deadline only when it differs from the bar's (G-13). */}
      <p className="text-[15px]">
        <SupplierLink supplier={item.supplier} />
        <span className="text-muted">
          {' · '}
          {/* A service names its booked window (it moves with "When the worker comes"); deliveryDay is the winner's first visit day. */}
          {isService(item) ? visitLine(item, window, open && !payer) : `Delivery ${day(item.deliveryDay)}`}
        </span>
        {!short && open && until && <span className="font-medium"> · Pay by {timeFrom(until, today)}</span>}
      </p>
      {item.paidBy && <p className="text-[15px] font-medium">{item.paidBy}</p>}
      {item.windows && isService(item) && open && !payer ? (
        <div className="space-y-1.5">
          <ChoiceCards<string>
            label="When the worker comes"
            required
            value={window === null ? null : String(window)}
            onChange={(x) => changeWindow(Number(x))}
            options={item.windows.map((x) => ({
              value: String(x.index),
              label: x.text,
              // The booked one counts the household's own visit, so it is never "Full" to it (DECISIONS web #1: a full one is shown, not choosable).
              text: x.index === item.chosenWindow?.index ? 'Booked now' : x.left > 0 ? `${x.left} of ${x.visits} visits free` : 'Full',
              disabled: x.left === 0 && item.chosenWindow?.index !== x.index,
            }))}
          />
          <ActionError error={moveWindow.error} />
        </div>
      ) : (
        item.chosenWindow && (
          <p>
            <WindowChip>{item.chosenWindow.text}</WindowChip>
          </p>
        )
      )}
      {isService(item) ? null : item.ways.length > 1 && open && !payer ? (
        <div className="space-y-1.5">
          <Segmented<Way>
            label={`How ${product.name} comes`}
            showLabel
            value={way ?? ('' as Way)}
            onChange={changeWay}
            options={item.ways.map((x) => ({ value: x, label: wayName[x] }))}
          />
          {way && <p className="text-[15px] text-muted">{wayText(way, item.window, item.point)}</p>}
          <ActionError error={choose.error} />
          {needsAddress && <AddressNeeded pickup={item.ways.includes('pickup')} />}
        </div>
      ) : (
        way && (
          <div className="space-y-1.5">
            <p className="text-[15px]">{wayText(way, item.window, item.point)}</p>
            {needsAddress && <AddressNeeded pickup={item.ways.includes('pickup')} />}
          </div>
        )
      )}
      {item.result && <p className="font-medium">{item.result}</p>}
      {item.nextTime && <NextTime wishId={item.wishId} text={item.nextTime.text} />}
      {item.calendar && <CalendarButton event={item.calendar} kind="plain" />}
    </>
  )
  const keepAndLower = (
    <>
      {item.canNo && item.canKeepWish && (
        <Checkbox checked={keepWish} onChange={setKeepWish}>
          Keep my wish for the next group
        </Checkbox>
      )}
      {item.canLower && (
        <Button kind="plain" onClick={() => setLowering(true)}>
          Buy less
        </Button>
      )}
    </>
  )
  return (
    <Card>
      <article className={short ? 'space-y-3' : 'space-y-4'} aria-labelledby={`pay-${item.wishId}`}>
        {head}
        {!short && details}
        {/* 6.4: while the hold is Pending the status says "Holding …"; the page asks again every second (TECHNICAL.md 17).
            A price still to answer says its price and deadline above and on the bar already, so its status is not repeated. */}
        <div aria-live="polite" aria-busy={item.pending || undefined}>
          {(item.answer !== 'asked' || item.pending || noRoom(item)) && <StatusText status={item.status} />}
        </div>
        {open && (
          <div className="space-y-3">
            <div className={canPay && !single ? 'grid grid-cols-2 gap-2' : 'flex'}>
              {canPay && !single && (
                <Button busy={paying} onClick={onPay} className="min-h-12">
                  Pay {money(item.total)}
                </Button>
              )}
              {item.canNo && (
                <Button
                  busy={no.isPending}
                  onClick={() =>
                    no.mutate({
                      wishId: item.wishId,
                      keepWish: item.canKeepWish && keepWish,
                    })
                  }
                  className="min-h-12"
                >
                  {item.answer === 'yes' ? 'Change to no' : 'No'}
                </Button>
              )}
            </div>
            {canPay && missing && missing !== 'address' && (
              <p role={nudged ? 'alert' : undefined} className={nudged ? 'text-[15px] font-medium text-warn' : 'text-[15px] text-muted'}>
                {missing}
              </p>
            )}
            <ActionError error={no.error} />
            {!short && keepAndLower}
          </div>
        )}
        {short && (
          <details className="group">
            <summary className="flex min-h-11 cursor-pointer list-none items-center gap-1 text-[15px] text-accent [&::-webkit-details-marker]:hidden">
              Details
              <Icon name="down" className="size-4 transition-transform duration-150 group-open:rotate-180" />
            </summary>
            <div className="space-y-3 pt-1">
              {details}
              {open && keepAndLower}
            </div>
          </details>
        )}
      </article>
      {lowering && <LowerDialog item={item} onClose={() => setLowering(false)} />}
    </Card>
  )
}

/** M-6.7: one tap and the subscription item buys automatically next time, up to this price (or the shop price). It needs a saved test card. */
function NextTime({ wishId, text }: { wishId: number; text: string }) {
  const next = useNextTime()
  const noCard = next.error instanceof ApiError && next.error.code === 'noSavedCard'
  return (
    <div className="space-y-2">
      <Button icon="repeat" busy={next.isPending} onClick={() => next.mutate(wishId)}>
        {text}
      </Button>
      <ActionError error={next.error} />
      {noCard && <SaveCardButton returnPath="/pay" />}
    </div>
  )
}

/** M-6.6 at the item: door delivery is not paid for before the household has an address and a phone. They are asked at the top of the page. */
function AddressNeeded({ pickup }: { pickup: boolean }) {
  return (
    <p className="text-[15px] font-medium text-warn">
      Door delivery needs your address and phone. {pickup ? 'Add them above, or choose pickup.' : 'Add them above.'}
    </p>
  )
}

/** M-6.6: asked in place and saved to the household with its way unchanged; then "Pay" works at once. */
function AddressHere({ prefers }: { prefers: Way }) {
  const save = useSaveDelivery()
  const missing = useMissing()
  const [value, setValue] = useState<DeliveryDraft>({
    ...noDelivery,
    prefers: 'door',
  })
  return (
    <Notice tone="warn" title="Delivery to the door needs your address and phone">
      <form
        className="mt-2 space-y-3"
        onSubmit={(e) => {
          e.preventDefault()
          if (deliveryReady(value, missing)) save.mutate({ ...deliveryChoice(value), prefers })
        }}
      >
        <DeliveryAsk pickup={false} value={value} onChange={setValue} error={(field) => fieldError(save.error, field)} />
        <Actions error={save.error}>
          <Button type="submit" busy={save.isPending}>
            Save for door delivery
          </Button>
        </Actions>
      </form>
    </Notice>
  )
}

/** P-10: only lower. A lowered yes keeps its yes and holds the new amount (M-6.6). */
function LowerDialog({ item, onClose }: { item: PayItem; onClose: () => void }) {
  const lower = useLowerAmount()
  const { product } = item
  const [value, setValue] = useState<number | null>(item.amount)
  return (
    <Dialog title={`Buy less ${product.name}`} onClose={onClose}>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          if (value !== null) lower.mutate({ wishId: item.wishId, amount: value }, { onSuccess: onClose })
        }}
        className="space-y-4"
      >
        <AmountField
          label="Amount"
          unit={product.unit}
          smallest={product.smallest}
          most={item.amount}
          aboveMost={`You can only lower it. You have ${amount(item.amount, product.unit)} now.`}
          hint="You can only lower it, because the price was won for this quantity."
          value={value}
          onChange={setValue}
          error={fieldError(lower.error, 'amount')}
        />
        {item.answer === 'yes' && <p className="text-[15px]">Your yes stays. The new amount is held in place of the old one.</p>}
        <Actions error={lower.error}>
          <Button type="submit" kind="primary" busy={lower.isPending}>
            Save the amount
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}
