import { useState } from 'react'
import { useParams } from 'react-router'
import { useAdminSupplier, useLift, useSuspend } from '../../api/admin'
import type { AdminSupplier } from '../../api/types'
import { useToast } from '../../components/toast'
import { Button, cellClass, ConfirmDialog, Facts, Loaded, Notice, numberCellClass, Page, Section, Table } from '../../components/ui'
import { ReasonDialog, StateTag } from '../../components/work'
import { amount, day, money, time } from '../../lib/format'
import { useCategoryInfo } from '../../components/supplier/categories'
import { bidState, planName, supplierOrderState, supplierState, wayName } from '../../lib/labels'

/** /admin/suppliers/:id: PRODUCT.md A-3, the profile as S-7 with its bids and orders. */
export default function SupplierPage() {
  const id = Number(useParams().id)
  const query = useAdminSupplier(id)
  return (
    <Page title={query.data?.name ?? 'Supplier'} back={{ to: '/admin/suppliers', label: 'Suppliers' }}>
      <Loaded query={query}>{(x) => <Content supplier={x} />}</Loaded>
    </Page>
  )
}

function Content({ supplier: x }: { supplier: AdminSupplier }) {
  const record = x.record
  const { name } = useCategoryInfo()
  return (
    <div className="space-y-8 lg:space-y-10">
      <Suspension supplier={x} />
      <div className="grid grid-cols-[minmax(0,1fr)] gap-8 lg:grid-cols-2 lg:gap-10">
        <Section title="Company">
          <Facts
            items={[
              { label: 'Code', value: x.companyCode },
              { label: 'Contact', value: x.contact },
              { label: 'Email', value: x.email },
              { label: 'Phone', value: x.phone },
              { label: 'Plan', value: planName[x.plan] },
              {
                label: 'Payout account',
                value: x.payoutConnected ? 'Connected (test provider)' : 'Not connected: cannot bid',
              },
              { label: 'Joined', value: day(x.joined) },
              {
                label: 'Sells',
                value: x.profile.categories.map(name).join(', '),
              },
              { label: 'Areas', value: x.profile.areas.join(', ') },
              {
                label: 'Ways',
                value: x.profile.ways.map((w) => wayName[w]).join(', '),
              },
            ]}
          />
        </Section>
        <Section title="Record" hint="Last 90 days." actions={<StateTag state={supplierState[record.state]} />}>
          <Facts
            items={[
              { label: 'Missed', value: String(record.missed) },
              {
                label: 'Late',
                value: `${record.late} of the last ${record.lateOf}`,
              },
              {
                label: 'Rating',
                value: record.rating === null ? 'No rating yet' : `${record.rating.toFixed(1)} of 5, ${record.ratings} ratings`,
              },
              {
                label: 'Delivered',
                value: x.profile.isNew ? 'New supplier' : `${x.profile.delivered} orders`,
              },
              {
                label: 'On time',
                value: x.profile.onTimePercent === null ? '–' : `${x.profile.onTimePercent} %`,
              },
            ]}
          />
          {record.warning && (
            <div className="mt-3">
              <Notice tone="warn">{record.warning}</Notice>
            </div>
          )}
        </Section>
      </div>

      <Section title="Bids" hint="The last 50.">
        {x.bids.length > 0 ? (
          <Table label="Bids" head={[{ text: 'Group' }, { text: 'Delivery' }, { text: 'State' }, { text: 'Price', right: true }, { text: 'Placed' }]}>
            {x.bids.map((b) => (
              <tr key={`${b.groupId}-${b.at}`}>
                <th scope="row" className={`min-w-40 font-normal ${cellClass}`}>
                  {b.product}, {b.areaName}
                </th>
                <td className={`whitespace-nowrap ${cellClass}`}>{day(b.day)}</td>
                <td className={cellClass}>
                  <StateTag state={bidState[b.state]} />
                </td>
                <td className={numberCellClass}>{money(b.price)}</td>
                <td className={`whitespace-nowrap ${cellClass}`}>{time(b.at)}</td>
              </tr>
            ))}
          </Table>
        ) : (
          <p className="text-muted">No bid yet.</p>
        )}
      </Section>

      <Section title="Orders" hint="The last 50.">
        {x.orders.length > 0 ? (
          <Table label="Orders" head={[{ text: 'Order' }, { text: 'State' }, { text: 'Quantity', right: true }, { text: 'Total', right: true }, { text: 'Payout', right: true }]}>
            {x.orders.map((o) => (
              <tr key={o.id}>
                <th scope="row" className={`min-w-44 font-normal ${cellClass}`}>
                  {o.product.name}, {o.areaName}
                  <span className="block text-muted">{day(o.deliveryDay)}</span>
                </th>
                <td className={`min-w-40 ${cellClass}`}>
                  <StateTag state={supplierOrderState[o.state]} status={o.status} />
                  <span className="mt-1 block text-muted">{o.status.text}</span>
                </td>
                <td className={numberCellClass}>{amount(o.quantity, o.product.unit)}</td>
                <td className={numberCellClass}>{o.total === null ? '–' : money(o.total)}</td>
                <td className={numberCellClass}>{o.payout === null ? '–' : money(o.payout)}</td>
              </tr>
            ))}
          </Table>
        ) : (
          <p className="text-muted">No order yet.</p>
        )}
      </Section>

      {x.history.length > 0 && (
        <Section title="History">
          <ol className="space-y-1.5 text-[15px]">
            {x.history.map((h, i) => (
              <li key={i}>
                <span className="text-muted tabular-nums">{time(h.at)}</span> {h.text}
              </li>
            ))}
          </ol>
        </Section>
      )}
    </div>
  )
}

/** A-3: suspend with a reason the supplier reads, or lift early. */
function Suspension({ supplier: x }: { supplier: AdminSupplier }) {
  const suspend = useSuspend(x.id)
  const lift = useLift(x.id)
  const toast = useToast()
  const [open, setOpen] = useState<'suspend' | 'lift' | null>(null)
  const suspended = x.record.suspended
  return (
    <>
      {suspended ? (
        <Notice tone="bad" title={`Suspended until ${time(suspended.until)}`} actions={<Button onClick={() => setOpen('lift')}>Lift now</Button>}>
          <p>{suspended.reason}</p>
          <p className="mt-1">{suspended.byAdmin ? 'Suspended by the admin.' : 'Suspended by the rules.'}</p>
        </Notice>
      ) : (
        <div className="flex justify-end">
          <Button kind="danger" onClick={() => setOpen('suspend')}>
            Suspend
          </Button>
        </div>
      )}
      {open === 'suspend' && (
        <ReasonDialog
          title={`Suspend ${x.name}`}
          hint="The supplier reads it."
          confirm="Suspend"
          danger
          busy={suspend.isPending}
          error={suspend.error}
          onClose={() => setOpen(null)}
          onConfirm={(reason) =>
            suspend.mutate(
              { reason },
              {
                onSuccess: () => (toast({ text: `${x.name} is suspended` }), setOpen(null)),
              },
            )
          }
        >
          <p>It cannot bid or take new orders. Its active bids are removed and orders waiting for it go to the next bid. Accepted orders must still be delivered.</p>
        </ReasonDialog>
      )}
      {open === 'lift' && (
        <ConfirmDialog
          title={`Lift the suspension of ${x.name}?`}
          confirm="Lift now"
          busy={lift.isPending}
          error={lift.error}
          onClose={() => setOpen(null)}
          onConfirm={() =>
            lift.mutate(
              {},
              {
                onSuccess: () => (toast({ text: 'Suspension lifted' }), setOpen(null)),
              },
            )
          }
        >
          <p>It can bid again at once. Counting for the thresholds starts again from now.</p>
        </ConfirmDialog>
      )}
    </>
  )
}
