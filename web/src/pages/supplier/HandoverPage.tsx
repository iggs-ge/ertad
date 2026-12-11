import { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router'
import { useFindCode, useHandover } from '../../api/supplier'
import type { CodeHit, HandoverDone } from '../../api/types'
import { Checkbox, NumberField, TextField } from '../../components/forms'
import { Actions, Button, Card, linkClass, Notice, Page } from '../../components/ui'
import { amount, day, slot } from '../../lib/format'

/**
 * /supplier/handover?code=: PRODUCT.md S-4.3. One code is one drop: a household, this supplier, one day, way and window or point.
 * The code is looked up only when the supplier sends it, because each wrong code counts against the limit (TECHNICAL.md 10).
 * Nothing is ticked: the supplier ticks what it hands over, shows the ticked list in large print to the household, and confirms.
 * A code confirms in one handover only; the unticked orders get a new code that the household has.
 */
export default function HandoverPage() {
  const [params] = useSearchParams()
  const [code, setCode] = useState(params.get('code') ?? '')
  const find = useFindCode()
  const [round, setRound] = useState(0) // a new, untouched field for the next household
  const [done, setDone] = useState<HandoverDone | null>(null)
  const clean = code.replace(/\s/g, '')

  function submit(e: FormEvent) {
    e.preventDefault()
    setDone(null)
    find.mutate(clean)
  }

  function next() {
    find.reset()
    setDone(null)
    setCode('')
    setRound((x) => x + 1)
  }

  return (
    <Page title="Hand over with a code" narrow back={{ to: '/supplier/deliveries', label: 'Delivery list' }}>
      {done ? (
        <Done done={done} onNext={next} />
      ) : (
        <>
          {/* Once a delivery is found its card leads; its "Another code" brings the field back. */}
          {!find.data && (
            <form onSubmit={submit}>
              <TextField
                key={round}
                label="Delivery code"
                inputMode="numeric"
                autoComplete="one-time-code"
                required
                maxLength={7}
                value={code}
                onChange={(x) => {
                  setCode(x)
                  find.reset()
                }}
                check={(x) => (/^\d{3}\s?\d{3}$/.test(x.trim()) ? '' : 'The code has 6 digits.')}
                hint="6 digits. The household reads it out, or you scan its QR code with the phone’s camera."
              />
              <Actions error={find.error}>
                <Button type="submit" kind="primary" busy={find.isPending}>
                  Find the delivery
                </Button>
              </Actions>
            </form>
          )}
          {find.data && <Drop key={find.data.dropId} hit={find.data} code={clean} onDone={setDone} onBack={next} />}
        </>
      )}
    </Page>
  )
}

/** Where and when the drop is: "Sat 26 Dec, to the door, 17–20". */
function dropText(hit: CodeHit) {
  const window = hit.window ? `, ${slot(hit.window)}` : ''
  const place =
    hit.way === 'door'
      ? `to the door${window}`
      : hit.way === 'captain'
        ? `to the captain’s door${window}`
        : hit.way === 'visit'
          ? `visit${window}`
          : hit.point
            ? `at ${hit.point.name}`
            : 'pickup'
  return `${day(hit.day)}, ${place}`
}

type HitOrder = CodeHit['orders'][number]

/** M-13: a captain code lists its orders per flat label ("flat 5"), never a neighbour's name, flat 5 before flat 12. Other drops have one group without a label. */
function byFlat(orders: HitOrder[]) {
  const groups = new Map<string | null, HitOrder[]>()
  for (const o of orders) groups.set(o.flat ?? null, [...(groups.get(o.flat ?? null) ?? []), o])
  return [...groups.entries()].toSorted(([a], [b]) => (a ?? '').localeCompare(b ?? '', undefined, { numeric: true }))
}

const flatLabel = (flat: string) => flat.charAt(0).toUpperCase() + flat.slice(1)

/** "Milk 2 l", and for a captain drop "flat 5: milk 2 l": two flats can both have milk. */
const orderText = (o: HitOrder) => `${o.flat ? `${flatLabel(o.flat)}: ${o.product.name.toLowerCase()}` : o.product.name} ${amount(o.amount, o.product.unit)}`

function Drop({ hit, code, onDone, onBack }: { hit: CodeHit; code: string; onDone: (done: HandoverDone) => void; onBack: () => void }) {
  const handover = useHandover()
  // Nothing ticked (S-4.3). A ticked order starts at its ordered amount; less is allowed (R-3).
  const [ticked, setTicked] = useState<Record<number, number | null>>({})
  const [showing, setShowing] = useState(false)
  // The hint comes after a tap with nothing to show, not as soon as the delivery is found (as on PriceListPage).
  const [tried, setTried] = useState(false)
  const chosen = hit.orders.filter((o) => o.orderId in ticked)
  const ready = chosen.length > 0 && chosen.every((o) => ticked[o.orderId] !== null)

  function confirm() {
    handover.mutate(
      {
        dropId: hit.dropId,
        code,
        items: chosen.map((o) => ({
          orderId: o.orderId,
          delivered: ticked[o.orderId]!,
        })),
      },
      { onSuccess: onDone },
    )
  }

  /** A row per order: its box and, once ticked, the amount handed over. */
  const rows = (flat: string | null, list: HitOrder[]) =>
    list.map((o) => {
      const on = o.orderId in ticked
      return (
        <div key={o.orderId} className="py-1">
          <Checkbox
            checked={on}
            onChange={(x) =>
              setTicked((t) => {
                const next = { ...t }
                if (x) next[o.orderId] = o.amount
                else delete next[o.orderId]
                return next
              })
            }
          >
            {/* The flat stands once, above its rows; a screen reader hears it with each box. */}
            {flat && <span className="sr-only">{flatLabel(flat)}: </span>}
            {o.product.name}, {amount(o.amount, o.product.unit)}
          </Checkbox>
          {on && (
            <div className="max-w-56 pb-1 pl-8">
              <NumberField
                label={`${o.product.name} handed over`}
                unit={o.product.unit}
                decimals={3}
                min={0.001}
                max={o.amount}
                tooHigh={`At most the ${amount(o.amount, o.product.unit)} that were ordered.`}
                required
                value={ticked[o.orderId]}
                onChange={(v) => setTicked((t) => ({ ...t, [o.orderId]: v }))}
                hint={(ticked[o.orderId] ?? o.amount) < o.amount ? `Less than ordered: the ${flat ? 'flat' : 'household'} gets the difference back.` : undefined}
              />
            </div>
          )}
        </div>
      )
    })

  const captain = hit.way === 'captain'
  const visit = hit.way === 'visit'
  if (showing)
    return (
      <Card>
        <p className="text-[15px] text-muted">{captain ? `Show this to the captain, ${hit.household}. They check each flat before giving the code.` : `Show this to ${hit.household}:`}</p>
        {/* Large print for the household, or the captain, to read at the door. */}
        <p className="mt-2 text-lg font-semibold">{visit ? 'You confirm the worker arrived for' : 'You confirm'}</p>
        <ul aria-label="You confirm" className="mt-1 space-y-2 text-3xl leading-tight font-semibold sm:text-4xl">
          {byFlat(chosen).map(([flat, list]) => (
            <li key={flat ?? 'drop'}>
              {flat && <span className="block text-xl text-muted">{flatLabel(flat)}</span>}
              {list.map((o) => (
                <span key={o.orderId} className="block">
                  {o.product.name} {amount(ticked[o.orderId]!, o.product.unit)}
                </span>
              ))}
            </li>
          ))}
        </ul>
        {chosen.length < hit.orders.length && (
          <p className="mt-3 text-[15px]">
            Not in this handover:{' '}
            {hit.orders
              .filter((o) => !(o.orderId in ticked))
              .map((o) => orderText(o))
              .join('; ')}
            . They stay open with a new code.
          </p>
        )}
        <Actions error={handover.error}>
          <Button kind="primary" busy={handover.isPending} onClick={confirm}>
            {visit ? 'Arrived: start the work' : 'Confirm the handover'}
          </Button>
          <Button onClick={() => setShowing(false)}>Change it</Button>
        </Actions>
      </Card>
    )

  return (
    <Card>
      <p className="text-lg font-semibold wrap-anywhere">{captain ? `Captain: ${hit.household}` : hit.household}</p>
      <p className="text-[15px] text-muted">{dropText(hit)}</p>
      {/* S-9.3: the code is asked on arrival, before the work starts. */}
      {visit && <p className="mt-2 text-[15px] font-medium">Ask for the code before you start. No code: the household is not at home for this visit.</p>}
      <fieldset className="mt-4">
        <legend className="mb-1 text-[15px] font-medium">{captain ? 'Tick what you hand over, flat by flat' : visit ? 'Tick the visit you start now' : 'Tick what you hand over now'}</legend>
        {byFlat(hit.orders).map(([flat, list]) =>
          // A captain drop groups by flat: a nested fieldset, so a screen reader also hears the flat with each amount field ("Flat 5, Milk handed over").
          flat ? (
            <fieldset key={flat} className="border-t border-line pt-2 first-of-type:border-t-0">
              <legend className="pt-1 font-semibold">{flatLabel(flat)}</legend>
              {rows(flat, list)}
            </fieldset>
          ) : (
            <div key="drop">{rows(null, list)}</div>
          ),
        )}
      </fieldset>
      <Actions>
        <Button kind="primary" onClick={() => (ready ? setShowing(true) : setTried(true))}>
          {captain ? 'Show the captain' : 'Show the household'}
        </Button>
        <Button onClick={onBack}>Another code</Button>
      </Actions>
      {tried && !ready && (
        <p role="alert" className="mt-2 text-sm text-warn">
          {chosen.length === 0 ? 'Tick at least one order.' : 'Give the amount of each ticked order.'}
        </p>
      )}
    </Card>
  )
}

/** Stable, so React calls it once, when the element mounts. */
const focusOnMount = (el: HTMLElement | null) => el?.focus()

/** The server's sentence of what the code confirmed, and what stays open with the household's new code. */
function Done({ done, onNext }: { done: HandoverDone; onNext: () => void }) {
  // The handover screen is gone: focus goes to the result, so a keyboard or screen-reader user lands on it and not on the page's top.
  return (
    <div ref={focusOnMount} tabIndex={-1} className="space-y-4 outline-none">
      <Notice tone="good" title="Handed over">
        {done.text}
      </Notice>
      {done.left && (
        <Notice tone="warn" title="Still to hand over">
          <p>
            {done.left.orders.map((o) => orderText(o)).join('; ')}: {dropText(done.left)}.
          </p>
          <p className="mt-1">The {done.left.way === 'captain' ? 'captain' : 'household'} got a new code for these. Ask for it at the next handover, or mark them on the delivery list.</p>
        </Notice>
      )}
      <div className="flex flex-wrap items-center gap-4">
        <Button kind="primary" onClick={onNext}>
          Next household
        </Button>
        <Link to="/supplier/deliveries" className={linkClass}>
          Delivery list
        </Link>
      </div>
    </div>
  )
}
