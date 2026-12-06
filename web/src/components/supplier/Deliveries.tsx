import { useState, type FormEvent } from 'react'
import { useHandover, useNobodyHome, useReady, useWithoutCode } from '../../api/supplier'
import type { DeliveryRow, Product, SupplierOrderPage } from '../../api/types'
import { amount, slot } from '../../lib/format'
import { orderState, wayName } from '../../lib/labels'
import { fieldError, NumberField, TextField } from '../forms'
import { useToast } from '../toast'
import { Actions, Button, ConfirmDialog, Dialog, StatusText } from '../ui'
import { StateTag } from '../work'

/**
 * S-4.2: one row per household order: name, amount, way; for the door also address, phone and window. Works on a phone at the door and on paper.
 * S-4.3: the actions the server allows for each row.
 */
export function Deliveries({ order }: { order: SupplierOrderPage }) {
  const unit = order.product.unit
  return (
    <ul className="divide-y divide-line rounded-xl border border-line bg-surface print:rounded-none print:border-0">
      {order.deliveries.map((x) => (
        <li key={x.orderId} className="space-y-2 px-4 py-4 sm:px-5 print:break-inside-avoid print:px-0">
          <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
            <p className="text-[17px] font-semibold break-words">{x.household ?? `Order ${x.orderId}`}</p>
            <p className="text-[17px] font-semibold tabular-nums">{amount(x.amount, unit)}</p>
          </div>
          <p className="flex flex-wrap items-center gap-x-3 gap-y-1 text-[15px]">
            <span>
              {wayName[x.way]}
              {x.way === 'door' && order.window && `, ${slot(order.window)}`}
              {x.way === 'pickup' && order.point && `, ${order.point.name}`}
            </span>
            <StateTag state={orderState[x.state]} status={x.status} />
          </p>
          {x.address && <p className="text-[15px] break-words">{x.address}</p>}
          {x.phone && (
            <p className="text-[15px]">
              <a href={`tel:${x.phone.replace(/\s/g, '')}`} className="text-accent underline underline-offset-4">
                {x.phone}
              </a>
            </p>
          )}
          <StatusText status={x.status} />
          <RowActions row={x} product={order.product} />
        </li>
      ))}
    </ul>
  )
}

function RowActions({ row, product }: { row: DeliveryRow; product: Product }) {
  const [open, setOpen] = useState<'code' | 'without' | 'nobody' | 'ready' | null>(null)
  const { can } = row
  if (!can.handover && !can.withoutCode && !can.nobodyHome && !can.ready) return null
  return (
    <div className="flex flex-wrap gap-2 pt-1 print:hidden">
      {can.handover && (
        <Button kind="primary" onClick={() => setOpen('code')}>
          Hand over with the code
        </Button>
      )}
      {can.ready && <Button onClick={() => setOpen('ready')}>Ready for pickup</Button>}
      {can.nobodyHome && <Button onClick={() => setOpen('nobody')}>Nobody at home</Button>}
      {can.withoutCode && (
        <Button kind="plain" onClick={() => setOpen('without')}>
          Handed over without code
        </Button>
      )}
      {open === 'code' && <HandoverDialog row={row} product={product} onClose={() => setOpen(null)} />}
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
          done="Saved. The household is told when you come again."
          onClose={() => setOpen(null)}
          text={
            row.secondTryDay ? 'This is the second try. The order counts as not collected and the household gets no refund.' : 'You come again the next day in the same window. The household is told.'
          }
        />
      )}
      {open === 'without' && (
        <Step
          row={row}
          kind="without"
          title="Handed over without code"
          confirm="I handed it over"
          done="Saved. The household is asked to confirm."
          onClose={() => setOpen(null)}
          text="The household is asked whether it got the goods. Without an answer it is confirmed after 48 hours. If it says it did not get them, this is a problem you answer."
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
  row: DeliveryRow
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

/** The household says its 6 digits. Less than ordered: the household gets the difference back (R-3). */
export function HandoverDialog({ row, product, code: given = '', onClose, onDone }: { row: DeliveryRow; product: Product; code?: string; onClose: () => void; onDone?: () => void }) {
  const handover = useHandover()
  const toast = useToast()
  const [code, setCode] = useState(given)
  const [delivered, setDelivered] = useState<number | null>(row.amount)
  const unit = product.unit
  function submit(e: FormEvent) {
    e.preventDefault()
    if (delivered === null) return
    handover.mutate(
      { orderId: row.orderId, code: code.replace(/\s/g, ''), delivered },
      {
        onSuccess: () => {
          toast({
            text: `Handed over: ${amount(delivered, unit)} of ${product.name}`,
          })
          onDone?.()
          onClose()
        },
      },
    )
  }
  const codeError = fieldError(handover.error, 'code')
  return (
    <Dialog title={`Hand over to ${row.household ?? `order ${row.orderId}`}`} onClose={onClose}>
      <form onSubmit={submit} className="space-y-4">
        <TextField
          label="Delivery code"
          inputMode="numeric"
          autoComplete="one-time-code"
          required
          maxLength={7}
          value={code}
          onChange={setCode}
          check={(x) => (/^\d{3}\s?\d{3}$/.test(x.trim()) ? '' : 'The code has 6 digits.')}
          hint="6 digits. The household reads it out or shows its QR code."
          error={codeError}
        />
        <NumberField
          label="Delivered"
          unit={unit}
          decimals={3}
          min={0.001}
          max={row.amount}
          tooHigh={`At most the ${amount(row.amount, unit)} that were ordered.`}
          required
          value={delivered}
          onChange={setDelivered}
          hint={`Ordered ${amount(row.amount, unit)}. If you hand over less, the household gets the difference back.`}
          error={fieldError(handover.error, 'delivered')}
        />
        <Actions error={codeError ? undefined : handover.error}>
          <Button type="submit" kind="primary" busy={handover.isPending} disabled={delivered === null}>
            {delivered === null ? 'Delivered' : `Delivered ${amount(delivered, unit)}`}
          </Button>
          <Button onClick={onClose}>Back</Button>
        </Actions>
      </form>
    </Dialog>
  )
}
