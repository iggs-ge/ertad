import { useEffect, useRef, useState } from 'react'
import { useCaptain, useHandOn, useWasHome } from '../../api/member'
import type { CaptainPage as Captain } from '../../api/types'
import { fieldError, TextArea, TextField } from '../../components/forms'
import { Windows } from '../../components/group'
import { Actions, Button, ButtonLink, CodeChip, Dialog, EmptyState, Folds, Loaded, Notice, Page, Section, StatusText, WindowChip } from '../../components/ui'
import { amount, day, money, month, slot, time } from '../../lib/format'

type CaptainOrder = Captain['drops'][number]['orders'][number]

/** The server says "flat 5"; a row starts with a capital. */
const flatLabel = (flat: string) => flat.charAt(0).toUpperCase() + flat.slice(1)

/** "482913" → "482 913", as a code chip writes it. */
const spaced = (code: string) => (code.length === 6 ? `${code.slice(0, 3)} ${code.slice(3)}` : code)

/**
 * /captain: PRODUCT.md M-13.3. The captain's drops: one door, one captain code for the supplier, then a row per flat ("Flat 7: potatoes 10 kg")
 * handed on by the neighbour's own code, which the captain types. Never a neighbour's name or phone.
 */
export default function CaptainPage() {
  const captain = useCaptain()
  return (
    <Page title="Your building" narrow back={{ to: '/', label: 'Home' }}>
      <Loaded query={captain}>
        {({ page, text }) =>
          // No page: not captain, or the role ended (M-13.5) and nothing is left to hand on or to report on (TECHNICAL 14.6, v5.2). The server says which.
          page === null ? (
            <EmptyState title="Nothing to hand on" action={<ButtonLink to="/household">Go to Household</ButtonLink>}>
              {text}
            </EmptyState>
          ) : (
            <Content page={page} />
          )
        }
      </Loaded>
    </Page>
  )
}

function Content({ page }: { page: Captain }) {
  // After a hand-on or a report its button is gone, so focus would fall to the page's top. Once the server's answer is shown (a newer page
  // than the one it was sent from), focus goes once to the first of these on the page: the row that now says what happened, or its drop
  // (under Done once its last flat is handed on).
  const [focusTo, setFocusTo] = useState<{
    ids: string[]
    from: Captain
  } | null>(null)
  const focused = useRef(focusTo)
  useEffect(() => {
    if (!focusTo || focusTo.from === page || focused.current === focusTo) return
    focused.current = focusTo
    focusTo.ids
      .map((id) => document.getElementById(id))
      .find(Boolean)
      ?.focus()
  }, [focusTo, page])
  const flats = new Set(page.drops.flatMap((x) => x.orders.map((o) => o.flat))).size
  // The server sends the newest day first: the coming drops read soonest first, the done ones stay newest first.
  const coming = page.drops.filter((x) => !isDone(x)).toReversed()
  const done = page.drops.filter(isDone)
  return (
    <div className="space-y-8 lg:space-y-10">
      <div className="overflow-hidden rounded-xl border border-line bg-surface">
        <div className="space-y-1 p-4 sm:p-5">
          <p className="text-lg font-semibold">{page.building}</p>
          <p className="text-[15px] text-muted">Captain since {day(page.since)}</p>
        </div>
        {/* DESIGN 1: no empty windows. A building with no captain drop yet has no strip. */}
        {flats > 0 && <Windows households={flats} noun="flat" />}
      </div>
      {/* M-13.5: an ended role keeps the page for what is still with the captain; free Plus already earned stays. */}
      {page.active ? (
        <Progress page={page} />
      ) : (
        <Notice tone="warn" title="You are no longer your building’s captain">
          New orders go to each flat’s own door. Hand on what is still with you, and answer for the drops below.
        </Notice>
      )}
      <Section title="Deliveries to your door">
        {coming.length === 0 ? (
          <p className="text-muted">No delivery to your building is planned. When a neighbour’s order is placed with you as the way, it shows here with its day.</p>
        ) : (
          <div className="space-y-4">
            {coming.map((drop) => (
              <Drop key={drop.id} drop={drop} onDone={(ids) => setFocusTo({ ids, from: page })} />
            ))}
          </div>
        )}
      </Section>
      <p className="max-w-[65ch] text-[15px] text-muted">{page.rule}</p>
      {done.length > 0 && (
        <Section title="Done">
          {/* G-14: done drops fold by month, newest open. */}
          <Folds groups={byMonth(done)} open={(i) => i === 0}>
            {(drops) => (
              <ul className="divide-y divide-line">
                {drops.map((drop) => (
                  <DoneDrop key={drop.id} drop={drop} />
                ))}
              </ul>
            )}
          </Folds>
        </Section>
      )}
    </div>
  )
}

type CaptainDrop = Captain['drops'][number]

/** The orders of a drop by flat, in the server's order (flat 5 before flat 12, TECHNICAL 14.6). */
function byFlat(orders: CaptainOrder[]) {
  const flats = new Map<string, CaptainOrder[]>()
  for (const o of orders) flats.set(o.flat, [...(flats.get(o.flat) ?? []), o])
  return [...flats]
}

/** Still coming, with the captain, or to answer for: a code not used yet, an "I was at home" to tell, or a flat not handed on or not delivered. */
const openStates = new Set(['ordered', 'readyForPickup', 'handedOver', 'nobodyHome'])
const isDone = (drop: CaptainDrop) => drop.captainCode === null && drop.wasHomeUntil === null && drop.orders.every((o) => o.until === null && !openStates.has(o.state))

function byMonth(drops: CaptainDrop[]) {
  const groups: { title: string; items: CaptainDrop[] }[] = []
  for (const drop of drops) {
    const title = month(drop.day, true)
    const last = groups.at(-1)
    if (last?.title === title) last.items.push(drop)
    else groups.push({ title, items: [drop] })
  }
  return groups
}

/** A done drop in its month: one heading line and a short line per flat, no card inside the month's fold. */
function DoneDrop({ drop }: { drop: CaptainDrop }) {
  return (
    <li id={`drop-box-${drop.id}`} tabIndex={-1} className="space-y-1.5 px-4 py-3 outline-offset-2 sm:px-5">
      <p className="flex flex-wrap items-baseline justify-between gap-x-3">
        <span className="min-w-0 font-medium wrap-anywhere">{drop.supplierName}</span>
        <span className="text-sm text-muted">{day(drop.day)}</span>
      </p>
      <p className="text-sm text-muted">{drop.text}</p>
      <ul className="space-y-0.5 text-sm">
        {byFlat(drop.orders).map(([flat, orders]) => (
          <li key={flat}>
            {flatLabel(flat)}:{' '}
            {orders.map((o, i) => (
              <span key={o.id}>
                {i > 0 && '; '}
                {o.product} {amount(o.amount, o.unit)}
                <span className="text-muted"> · </span>
                <span className="text-muted">{o.text}</span>
              </span>
            ))}
          </li>
        ))}
      </ul>
    </li>
  )
}

/**
 * M-13.4: this period's way to free Plus, by rule. Two meters against the server's goals (neighbours who count, and the sum handed on by code);
 * the numbers are the server's, the bar only shows how far. Until both are met the server's `progress.text` says the same numbers as the meters,
 * so the rule stands under them; once both are met (v5.2) it is the outcome and stands instead of the rule.
 */
function Progress({ page }: { page: Captain }) {
  const { progress, freePeriods } = page
  const reached = progress.neighbours >= progress.neededNeighbours && progress.sum >= progress.neededSum
  return (
    <Section title="Free Plus this period">
      <div className="space-y-4">
        <div className="grid gap-4 sm:grid-cols-2">
          <Meter label="Neighbours who count" value={progress.neighbours} goal={progress.neededNeighbours} text={`${progress.neighbours} of ${progress.neededNeighbours}`} />
          <Meter label="Handed on by their code" value={progress.sum} goal={progress.neededSum} text={`${money(progress.sum)} of ${money(progress.neededSum)}`} />
        </div>
        {reached ? (
          <StatusText status={{ tone: 'good', text: progress.text }} />
        ) : (
          <p className="max-w-[65ch] text-[15px]">When both are reached, Plus is free for your next period. Only neighbours who collect by their own code count.</p>
        )}
        {/* Version 5.2 (M-13.4, 8.10): which flats cannot count, in the server's words; never a household's name or card. */}
        {progress.notCounted && <Notice>{progress.notCounted}</Notice>}
        {freePeriods > 0 && <p className="text-[15px] text-muted">Plus was free for you {freePeriods === 1 ? 'for 1 period' : `for ${freePeriods} periods`} so far.</p>}
      </div>
    </Section>
  )
}

function Meter({ label, value, goal, text }: { label: string; value: number; goal: number; text: string }) {
  const share = goal > 0 ? Math.min(1, value / goal) : 1
  return (
    <div className="space-y-1.5">
      <p className="flex flex-wrap items-baseline justify-between gap-x-3">
        <span className="text-[15px] text-muted">{label}</span>
        <span className="font-semibold tabular-nums">{text}</span>
      </p>
      <div aria-hidden="true" className="h-2 overflow-hidden rounded-full bg-well">
        <div className={`h-full rounded-full ${share >= 1 ? 'bg-good' : 'bg-accent'}`} style={{ width: `${share * 100}%` }} />
      </div>
    </div>
  )
}

/**
 * Per flat: "Hand on" while the order is with the captain (`until` is set only then), else the server's sentence for the flat
 * ("Coming", "Handed on by code at 19:02", "Refunded by Ertad: not at home twice"). Never the order's state label: a captain miss is not "Not collected" (M-13.6).
 */
function OrderAction({ order, onHandOn }: { order: CaptainOrder; onHandOn: () => void }) {
  // A flat with milk and yoghurt has two "Hand on": the name says which, starting with the visible words.
  if (order.until)
    return (
      <Button onClick={onHandOn} aria-label={`Hand on ${order.product.toLowerCase()} to ${order.flat}`}>
        Hand on
      </Button>
    )
  return <StatusText status={{ tone: order.handedOn ? 'good' : 'neutral', text: order.text }} />
}

function Drop({ drop, onDone }: { drop: Captain['drops'][number]; onDone: (focusTo: string[]) => void }) {
  const [handing, setHanding] = useState<CaptainOrder | null>(null)
  const [reporting, setReporting] = useState(false)
  return (
    <article id={`drop-box-${drop.id}`} tabIndex={-1} aria-labelledby={`drop-${drop.id}`} className="rounded-xl border border-line bg-surface outline-offset-4">
      <div className="space-y-3 p-4 sm:p-5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h3 id={`drop-${drop.id}`} className="min-w-0 text-lg font-semibold wrap-anywhere">
            {drop.supplierName}
          </h3>
          <WindowChip>
            {day(drop.day)}
            {drop.window && `, ${slot(drop.window)}`}
          </WindowChip>
        </div>
        {drop.captainCode && <CodeChip code={drop.captainCode} label="Captain code" />}
        {/* The server's sentence: when it comes and what to check, confirmed by the captain code, not at home twice, or the "I was at home" report and its answer. */}
        <p className="text-[15px]">{drop.text}</p>
        {drop.wasHomeUntil && (
          <Notice tone="warn" title="The supplier marked nobody at home twice" actions={<Button onClick={() => setReporting(true)}>I was at home</Button>}>
            Tell us by {time(drop.wasHomeUntil)}.
          </Notice>
        )}
      </div>
      <ul className="divide-y divide-line border-t border-line">
        {/* One row per flat, named once, its orders under it: a flat with milk and yoghurt hands each on by its own code. */}
        {byFlat(drop.orders).map(([flat, orders]) => (
          <li key={flat} className="space-y-2 px-4 py-3 sm:px-5">
            <p className="font-medium">{flatLabel(flat)}</p>
            {orders.map((order) => (
              <div key={order.id} id={`order-${order.id}`} tabIndex={-1} className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 outline-offset-4">
                <span className="min-w-0">
                  <span className="block text-[15px]">
                    {order.product}: {amount(order.amount, order.unit)}
                  </span>
                  {order.until && <span className="block text-sm text-muted">{order.text}</span>}
                </span>
                <OrderAction order={order} onHandOn={() => setHanding(order)} />
              </div>
            ))}
          </li>
        ))}
      </ul>
      {handing && (
        <HandOnDialog
          order={handing}
          onClose={() => setHanding(null)}
          onDone={() => {
            setHanding(null)
            onDone([`order-${handing.id}`, `drop-box-${drop.id}`])
          }}
        />
      )}
      {reporting && (
        <WasHomeDialog
          dropId={drop.id}
          onClose={() => setReporting(false)}
          onDone={() => {
            setReporting(false)
            onDone([`drop-box-${drop.id}`])
          }}
        />
      )}
    </article>
  )
}

/** The neighbour reads out its own code; the captain types it (M-13.3). A wrong code says so; five wrong ones stop the tries. */
function HandOnDialog({ order, onClose, onDone }: { order: CaptainOrder; onClose: () => void; onDone: () => void }) {
  const handOn = useHandOn()
  const [code, setCode] = useState('')
  return (
    <Dialog title={`Hand on to ${order.flat}`} onClose={onClose}>
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          // mutateAsync: the answer can move the drop under Done, which unmounts this dialog before a mutate callback would run. An error shows in Actions.
          handOn.mutateAsync({ orderId: order.id, code: code.replace(/\s/g, '') }).then(onDone, () => {})
        }}
      >
        <p>
          {order.product}: {amount(order.amount, order.unit)}. Ask for the neighbour’s own code and type it here.
        </p>
        {order.until && <p className="text-[15px] text-muted">Hand on by {time(order.until)}.</p>}
        {/* Demo only: the server sends the neighbour's code, as the neighbours cannot be signed in as. */}
        {order.demoCode && (
          <p className="flex flex-wrap items-center gap-x-3 gap-y-1 text-[15px] text-muted">
            <span>
              Demo: {order.flat} reads out <span className="font-semibold tracking-wide text-ink tabular-nums">{spaced(order.demoCode)}</span>
            </span>
            <Button kind="plain" className="-ml-2" onClick={() => setCode(order.demoCode!)}>
              Type it in
            </Button>
          </p>
        )}
        <div className="max-w-48">
          <TextField
            label="Neighbour’s code"
            required
            inputMode="numeric"
            autoComplete="off"
            maxLength={9}
            value={code}
            onChange={setCode}
            error={fieldError(handOn.error, 'code')}
          />
        </div>
        <Actions error={handOn.error}>
          <Button type="submit" kind="primary" busy={handOn.isPending}>
            Hand on
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}

function WasHomeDialog({ dropId, onClose, onDone }: { dropId: number; onClose: () => void; onDone: () => void }) {
  const report = useWasHome()
  const [text, setText] = useState('')
  return (
    <Dialog title="I was at home" onClose={onClose}>
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          report.mutateAsync({ dropId, text: text.trim() }).then(onDone, () => {})
        }}
      >
        <TextArea label="What happened" required rows={3} maxLength={1000} value={text} onChange={setText} error={fieldError(report.error, 'text')} />
        <Actions error={report.error}>
          <Button type="submit" kind="primary" busy={report.isPending}>
            Send
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}
