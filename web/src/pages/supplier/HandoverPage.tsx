import { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router'
import { useFindCode } from '../../api/supplier'
import { HandoverDialog } from '../../components/supplier/Deliveries'
import { TextField } from '../../components/forms'
import { Actions, Button, Card, linkClass, Page, StatusText } from '../../components/ui'
import { amount } from '../../lib/format'
import { wayName } from '../../lib/labels'

/**
 * /supplier/handover?code=: PRODUCT.md S-4.3. The QR code of a delivery opens this page with the code in it.
 * The code is looked up only when the supplier sends it, because each wrong code counts against the limit.
 */
export default function HandoverPage() {
  const [params] = useSearchParams()
  const [code, setCode] = useState(params.get('code') ?? '')
  const find = useFindCode()
  const [open, setOpen] = useState(false)
  const [round, setRound] = useState(0) // a new, untouched field for the next household
  const hit = find.data
  const clean = code.replace(/\s/g, '')

  function submit(e: FormEvent) {
    e.preventDefault()
    find.mutate(clean)
  }

  return (
    <Page title="Hand over with a code" narrow back={{ to: '/supplier/orders', label: 'Orders' }}>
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
          hint="6 digits. The household reads it out, or you scan its QR code with the phone's camera."
        />
        <Actions error={find.error}>
          <Button type="submit" kind="primary" busy={find.isPending}>
            Find the order
          </Button>
        </Actions>
      </form>

      {hit && (
        <Card>
          <p className="text-lg font-semibold">
            {hit.product.name}, {amount(hit.delivery.amount, hit.product.unit)}
          </p>
          <p className="text-[15px]">
            {hit.delivery.household ?? 'Household'}, {wayName[hit.delivery.way].toLowerCase()}
          </p>
          {hit.delivery.address && <p className="text-[15px] text-muted">{hit.delivery.address}</p>}
          <div className="mt-2">
            <StatusText status={hit.delivery.status} />
          </div>
          <div className="mt-4 flex flex-wrap items-center gap-4">
            {hit.delivery.can.handover && (
              <Button kind="primary" onClick={() => setOpen(true)}>
                Hand over
              </Button>
            )}
            <Link to={`/supplier/orders/${hit.supplierOrderId}`} className={linkClass}>
              Open the whole order
            </Link>
          </div>
          {open && (
            <HandoverDialog
              row={hit.delivery}
              product={hit.product}
              code={clean}
              onClose={() => setOpen(false)}
              onDone={() => {
                find.reset()
                setCode('')
                setRound((x) => x + 1)
              }}
            />
          )}
        </Card>
      )}
    </Page>
  )
}
