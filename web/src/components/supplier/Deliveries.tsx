import { useState, type FormEvent } from 'react'
import { useSession } from '../../api/account'
import { useNameWorker, useNobodyHome, useReady, useWithoutCode } from '../../api/supplier'
import type { DeliveryRow, ServiceWindow, Statement, SupplierOrderPage, Time, Way } from '../../api/types'
import { amount, day, money, slot, time, unitName } from '../../lib/format'
import { orderLabel, supplierWayName } from '../../lib/labels'
import { TextField } from '../forms'
import { useToast } from '../toast'
import { Actions, Button, ButtonLink, ConfirmDialog, Dialog, Facts, StatusText, Tag } from '../ui'
import { StateTag } from '../work'

/** "Sat 19 Dec, 10:00–14:00" */
export const windowText = (w: ServiceWindow) => `${day(w.day)}, ${slot(w)}`

/** M-12, M-14: what the supplier needs to know of who pays: "Paid from abroad" and nothing else; a business's invoice line. */
export function PaidBy({ paidFromAbroad, invoiceTo }: { paidFromAbroad?: boolean; invoiceTo?: string | null }) {
  if (!paidFromAbroad && !invoiceTo) return null
  return (
    <p className="flex flex-wrap items-center gap-x-3 gap-y-1 text-[15px]">
      {paidFromAbroad && <Tag icon="globe">Paid from abroad</Tag>}
      {invoiceTo && <span className="font-medium">{invoiceTo}</span>}
    </p>
  )
}

/**
 * S-4.2: one row per household order: name, amount, way; for the door also address, phone and window. Works on a phone at the door and on paper.
 * S-4.3: the actions the server allows for each row. The handover with a code is by drop, on /supplier/handover.
 */
export function Deliveries({ order }: { order: SupplierOrderPage }) {
  const unit = order.product.unit
  return (
    <ul className="divide-y divide-line rounded-xl border border-line bg-surface print:rounded-none print:border-0">
      {order.deliveries.map((x) => (
        <li key={x.orderId} className="space-y-2 px-4 py-4 sm:px-5 print:break-inside-avoid print:px-0">
          <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
            {/* M-13: a captain drop names the captain and the flat label, never the neighbour. */}
            <p className="text-[17px] font-semibold wrap-anywhere">
              {x.flat ? `${x.flat.charAt(0).toUpperCase()}${x.flat.slice(1)}, via captain ${x.household ?? ''}` : (x.household ?? `Order ${x.orderId}`)}
            </p>
            <p className="text-[17px] font-semibold tabular-nums">{amount(x.amount, unit)}</p>
          </div>
          <p className="flex flex-wrap items-center gap-x-3 gap-y-1 text-[15px]">
            <span>
              {supplierWayName[x.way]}
              {(x.way === 'door' || x.way === 'captain') && order.window && `, ${slot(order.window)}`}
              {x.way === 'pickup' && order.point && `, ${order.point.name}`}
              {x.window && `, ${windowText(x.window)}`}
            </span>
            <StateTag state={orderLabel(x.state, x.way === 'visit')} status={x.status} />
          </p>
          <PaidBy paidFromAbroad={x.paidFromAbroad} invoiceTo={x.invoiceTo} />
          {x.address && <p className="text-[15px] wrap-anywhere">{x.address}</p>}
          <AddressFrom at={x.addressFrom} hidden={x.way === 'door' && x.address === null} />
          {x.phone && (
            <p className="text-[15px]">
              <a href={`tel:${x.phone.replace(/\s/g, '')}`} className="text-accent underline underline-offset-4">
                {x.phone}
              </a>
            </p>
          )}
          <StatusText status={x.status} />
          {x.way === 'visit' && <Worker row={x} />}
          <RowActions row={x} />
          {x.statement && <StatementPart statement={x.statement} />}
        </li>
      ))}
    </ul>
  )
}

/** 10: a door household's address and phone come from 10:00 the day before until the report time ends. */
export function AddressFrom({ at, hidden }: { at: Time | null; hidden: boolean }) {
  if (!hidden) return null
  return <p className="text-[15px] text-muted">{at ? `Address and phone from ${time(at)}` : 'Address and phone are no longer shown.'}</p>
}

/**
 * S-9.2: the first name of the worker, shown only to that household. Due by 10:00 the day before (`workerUntil`), accepted until the
 * window starts, because a worker can fall ill.
 */
function Worker({ row }: { row: DeliveryRow }) {
  const name = useNameWorker()
  const toast = useToast()
  const [open, setOpen] = useState(false)
  const [first, setFirst] = useState(row.worker ?? '')
  function submit(e: FormEvent) {
    e.preventDefault()
    name.mutate(
      { orderId: row.orderId, firstName: first.trim() },
      {
        onSuccess: () => {
          toast({
            text: `${first.trim()} is named for this visit. Only this household sees it.`,
          })
          setOpen(false)
        },
      },
    )
  }
  // Only a visit still to come can get or change its worker (`can.nameWorker`); after the window started the name stays as history.
  const can = row.can.nameWorker === true
  if (!can && !row.worker) return null
  return (
    <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-[15px] print:hidden">
      {/* The label says the state, the button the action. */}
      {row.worker ? (
        <span>Worker: {row.worker}</span>
      ) : (
        <span className="font-medium text-warn">{row.workerUntil ? `Worker due by ${time(row.workerUntil)}` : 'No worker named yet'}</span>
      )}
      {can && (
        <Button kind={row.worker ? 'plain' : 'secondary'} onClick={() => setOpen(true)}>
          {row.worker ? 'Change' : 'Name the worker'}
        </Button>
      )}
      {open && (
        <Dialog title="Who comes for this visit?" onClose={() => setOpen(false)}>
          <form onSubmit={submit} className="space-y-4">
            <TextField label="First name" required maxLength={40} value={first} onChange={setFirst} hint="Only this household sees it, with the visit window." />
            <Actions error={name.error}>
              <Button type="submit" kind="primary" busy={name.isPending}>
                Save
              </Button>
              <Button onClick={() => setOpen(false)}>Back</Button>
            </Actions>
          </form>
        </Dialog>
      )}
    </div>
  )
}

/** M-14: the printable per-order statement for a business. Ertad makes no tax documents; the supplier issues its own invoice. */
export function StatementPart({ statement: s }: { statement: Statement }) {
  return (
    <details className="text-[15px]">
      <summary className="flex min-h-11 cursor-pointer items-center font-medium text-accent print:hidden">Statement of this order</summary>
      <div className="space-y-3 pt-1">
        <Facts
          items={[
            { label: 'Day', value: day(s.day) },
            {
              label: 'Product',
              value: `${s.product}, ${amount(s.amount, s.unit)}`,
            },
            { label: 'Price', value: `${money(s.unitPrice)} per ${unitName(1, s.unit)}` },
            { label: 'Total', value: money(s.total) },
            { label: 'Supplier', value: s.supplier },
            { label: 'Buyer', value: `${s.company}, ID ${s.companyCode}` },
          ]}
        />
        <Button icon="print" onClick={() => window.print()}>
          Print
        </Button>
      </div>
    </details>
  )
}

/** "Without code", "Nobody at home" and "Ready" stay per order (S-4.3). A visit says "Arrived without code" (S-9.3). */
export function RowActions({
  row,
  byDrop = false,
}: {
  row: Pick<DeliveryRow, 'orderId' | 'household' | 'secondTryDay' | 'can'> & {
    way?: Way
  }
  byDrop?: boolean
}) {
  const [open, setOpen] = useState<'without' | 'nobody' | 'ready' | null>(null)
  const hours = useSession().data?.terms.confirmWithoutCodeHours
  const visit = row.way === 'visit'
  const { can } = row
  if (!can.handover && !can.withoutCode && !can.nobodyHome && !can.ready) return null
  return (
    <div className="flex flex-wrap gap-2 pt-1 print:hidden">
      {/* On the delivery list the code is asked once per drop, by the page's own button. */}
      {can.handover && !byDrop && (
        <ButtonLink kind="primary" to="/supplier/handover">
          {visit ? 'Arrived: ask for the code' : 'Hand over with the code'}
        </ButtonLink>
      )}
      {can.ready && <Button onClick={() => setOpen('ready')}>Ready for pickup</Button>}
      {can.nobodyHome && <Button onClick={() => setOpen('nobody')}>Nobody at home</Button>}
      {can.withoutCode && (
        <Button kind="plain" onClick={() => setOpen('without')}>
          {visit ? 'Arrived without code' : 'Handed over without code'}
        </Button>
      )}
      {open === 'ready' && (
        <Step
          row={row}
          kind="ready"
          title="Ready for pickup"
          confirm="Mark it ready"
          done="Marked ready. The household is told."
          onClose={() => setOpen(null)}
          text="The household is told that it can collect. It gives you its code when it comes."
        />
      )}
      {open === 'nobody' && (
        <Step
          row={row}
          kind="nobody"
          title="Nobody at home"
          confirm="Nobody was at home"
          done={
            row.secondTryDay
              ? visit
                ? 'Saved. There is no further visit; the household is told.'
                : row.way === 'captain'
                  ? 'Saved. The captain and the flats are told.'
                  : 'Saved. The order counts as not collected; the household is told.'
              : 'Saved. The household is told when you come again.'
          }
          onClose={() => setOpen(null)}
          text={
            row.secondTryDay
              ? row.way === 'captain'
                ? // M-13.6: the neighbours are refunded by Ertad, the supplier is paid as for Not collected; the captain may answer "I was at home".
                  'This is the second try. The captain’s neighbours get their money back from Ertad, and you are paid as for not collected, with no missed mark. If the captain says “I was at home”, you answer that.'
                : visit
                  ? 'This is the second visit. There is no further one: the household was not at home twice and gets no refund.'
                  : 'This is the second try. The order counts as not collected and the household gets no refund.'
              : row.way === 'captain'
                ? 'This counts for every flat of the drop. You come again the next day in the same window, to the captain’s door. The captain and the flats are told.'
                : visit
                  ? 'Only inside the window, and before any work. You come again the next day in the same hours. The household is told.'
                  : 'You come again the next day in the same window. The household is told.'
          }
        />
      )}
      {open === 'without' && (
        <Step
          row={row}
          kind="without"
          title={visit ? 'Arrived without code' : 'Handed over without code'}
          confirm={visit ? 'I arrived' : 'I handed it over'}
          done="Saved. The household is asked to confirm."
          onClose={() => setOpen(null)}
          text={
            row.way === 'captain'
              ? // M-13, R-10: left with the captain without the captain code; the flat confirms, and its "I did not get it" comes to the supplier.
                `Left with the captain without the captain code. The captain is told, and the flat is asked to confirm. Without an answer it is confirmed${hours ? ` after ${hours} hours` : ' by itself'}. If the flat says it did not get it, this is a problem you answer.`
              : `The household is asked to confirm. Without an answer it is confirmed${hours ? ` after ${hours} hours` : ' by itself'}. If it says ${visit ? 'no one came' : 'it did not get them'}, this is a problem you answer.`
          }
        />
      )}
    </div>
  )
}

function Step({
  row,
  kind,
  title,
  confirm,
  done,
  text,
  onClose,
}: {
  row: Pick<DeliveryRow, 'orderId' | 'household'>
  kind: 'ready' | 'nobody' | 'without'
  title: string
  confirm: string
  done: string
  text: string
  onClose: () => void
}) {
  const actions = {
    ready: useReady(),
    nobody: useNobodyHome(),
    without: useWithoutCode(),
  }
  const action = actions[kind]
  const toast = useToast()
  return (
    <ConfirmDialog
      title={`${title}: ${row.household ?? `order ${row.orderId}`}`}
      confirm={confirm}
      busy={action.isPending}
      error={action.error}
      onClose={onClose}
      onConfirm={() =>
        action.mutate(
          { orderId: row.orderId },
          {
            onSuccess: () => {
              toast({ text: done })
              onClose()
            },
          },
        )
      }
    >
      <p>{text}</p>
    </ConfirmDialog>
  )
}
