import { useState } from 'react'
import { useCaptain, useHandOn, useWasHome } from '../../api/member'
import type { CaptainPage as Captain } from '../../api/types'
import { fieldError, TextArea, TextField } from '../../components/forms'
import { Windows } from '../../components/group'
import { Actions, Button, CodeChip, Dialog, Loaded, Notice, Page, Section, StatusText, WindowChip } from '../../components/ui'
import { day, number, slot, time } from '../../lib/format'

/**
 * /captain: PRODUCT.md M-13.3. The captain's drops: one door, one captain code for the supplier, then a row per flat ("Flat 7: potatoes 10 kg")
 * handed on by the neighbour's own code, which the captain types. Never a neighbour's name or phone.
 */
export default function CaptainPage() {
  const captain = useCaptain()
  return (
    <Page title="Your building" narrow back={{ to: '/', label: 'Home' }}>
      <Loaded query={captain}>{(data) => <Content page={data} />}</Loaded>
    </Page>
  )
}

function Content({ page }: { page: Captain }) {
  const flats = new Set(page.drops.flatMap((x) => x.orders.map((o) => o.flat))).size
  return (
    <div className="space-y-8 lg:space-y-10">
      <div className="overflow-hidden rounded-xl border border-line bg-surface">
        <div className="space-y-1 p-4 sm:p-5">
          <p className="text-lg font-semibold">{page.building}</p>
          <p className="text-[15px] text-muted">Captain since {day(page.since)}</p>
          <p className="text-[15px]">{page.progress.text}</p>
          {page.freePeriods > 0 && <p className="text-[15px]">Plus is free for you: {page.freePeriods === 1 ? '1 period' : `${page.freePeriods} periods`} so far.</p>}
        </div>
        <Windows households={flats} noun="flat" />
      </div>
      <Section title="Deliveries to your door">
        {page.drops.length === 0 ? (
          <p className="text-muted">No delivery to your building is planned. When a neighbour’s order is placed with you as the way, it shows here with its day.</p>
        ) : (
          <div className="space-y-4">
            {page.drops.map((drop) => (
              <Drop key={drop.id} drop={drop} />
            ))}
          </div>
        )}
      </Section>
      <p className="max-w-[65ch] text-[15px] text-muted">{page.rule}</p>
    </div>
  )
}

function Drop({ drop }: { drop: Captain['drops'][number] }) {
  const [handing, setHanding] = useState<Captain['drops'][number]['orders'][number] | null>(null)
  const [reporting, setReporting] = useState(false)
  return (
    <article aria-labelledby={`drop-${drop.id}`} className="rounded-xl border border-line bg-surface">
      <div className="space-y-3 p-4 sm:p-5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h3 id={`drop-${drop.id}`} className="text-lg font-semibold">
            {drop.supplierName}
          </h3>
          <WindowChip>
            {day(drop.day)}, {slot(drop.window)}
          </WindowChip>
        </div>
        {drop.captainCode ? (
          <div className="space-y-1">
            <CodeChip code={drop.captainCode} label="Captain code" />
            <p className="text-sm text-muted">Give it to the supplier when you have checked each flat’s amount.</p>
          </div>
        ) : (
          <p className="text-[15px]">Received with your captain code.</p>
        )}
        {drop.wasHomeUntil && (
          <Notice tone="warn" title="The supplier marked nobody at home twice" actions={<Button onClick={() => setReporting(true)}>I was at home</Button>}>
            Tell us by {time(drop.wasHomeUntil)}.
          </Notice>
        )}
      </div>
      <ul className="divide-y divide-line border-t border-line">
        {drop.orders.map((order) => (
          <li key={order.id} className="flex flex-wrap items-center justify-between gap-3 px-4 py-3 sm:px-5">
            <span className="min-w-0">
              <span className="block font-medium">Flat {order.flat}</span>
              <span className="block text-[15px]">
                {order.product}: {number(order.amount, 3)}
              </span>
            </span>
            {order.handedOn ? (
              <StatusText status={{ tone: 'good', text: `Handed on: ${order.handedOn}` }} />
            ) : (
              <Button onClick={() => setHanding(order)} disabled={drop.captainCode !== null}>
                Hand on
              </Button>
            )}
          </li>
        ))}
      </ul>
      {handing && <HandOnDialog order={handing} onClose={() => setHanding(null)} />}
      {reporting && <WasHomeDialog dropId={drop.id} onClose={() => setReporting(false)} />}
    </article>
  )
}

/** The neighbour reads out its own code; the captain types it (M-13.3). A wrong code says so; five wrong ones stop the tries. */
function HandOnDialog({ order, onClose }: { order: Captain['drops'][number]['orders'][number]; onClose: () => void }) {
  const handOn = useHandOn()
  const [code, setCode] = useState('')
  return (
    <Dialog title={`Hand on to flat ${order.flat}`} onClose={onClose}>
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          handOn.mutate({ orderId: order.id, code: code.replace(/\s/g, '') }, { onSuccess: onClose })
        }}
      >
        <p>
          {order.product}: {number(order.amount, 3)}. Ask for the neighbour’s own code and type it here.
        </p>
        {order.until && <p className="text-[15px] text-muted">Hand on by {time(order.until)}.</p>}
        <div className="max-w-48">
          <TextField label="Neighbour’s code" required inputMode="numeric" autoComplete="off" maxLength={9} value={code} onChange={setCode} error={fieldError(handOn.error, 'code')} />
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

function WasHomeDialog({ dropId, onClose }: { dropId: number; onClose: () => void }) {
  const report = useWasHome()
  const [text, setText] = useState('')
  return (
    <Dialog title="I was at home" onClose={onClose}>
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          report.mutate({ dropId, text: text.trim() }, { onSuccess: onClose })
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
