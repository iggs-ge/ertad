import { useSearchParams } from 'react-router'
import { useDrops } from '../../api/supplier'
import type { DropList } from '../../api/types'
import { Segmented } from '../../components/forms'
import { AddressFrom, PaidBy, RowActions, windowText } from '../../components/supplier/Deliveries'
import { Button, ButtonLink, EmptyState, Loaded, Page, Tag } from '../../components/ui'
import { StateTag } from '../../components/work'
import { amount, day, slot } from '../../lib/format'
import { orderLabel, supplierWayName } from '../../lib/labels'

/**
 * /supplier/deliveries?day=: PRODUCT.md S-4.2, the delivery list of one day by drop. A drop is one household, one way and one window or
 * point; it has one code. Printable, and usable on a phone at the door. Orders of a second try after "Nobody at home" come on their day.
 */
export default function DeliveriesPage() {
  const [params, setParams] = useSearchParams()
  const query = useDrops(params.get('day') ?? undefined)
  return (
    <Page
      title="Delivery list"
      back={{ to: '/supplier/orders', label: 'Orders' }}
      actions={
        <div className="flex flex-wrap gap-2 print:hidden">
          <ButtonLink kind="primary" to="/supplier/handover" icon="deliveries">
            Hand over with a code
          </ButtonLink>
          <Button icon="print" onClick={() => window.print()}>
            Print
          </Button>
        </div>
      }
    >
      <Loaded query={query}>{(x) => <Content list={x} onDay={(d) => setParams({ day: d }, { replace: true })} />}</Loaded>
    </Page>
  )
}

function Content({ list, onDay }: { list: DropList; onDay: (day: string) => void }) {
  return (
    <div className="space-y-6">
      {list.days.length > 1 && (
        <div className="print:hidden">
          <Segmented label="Day" showLabel value={list.day} onChange={onDay} options={list.days.map((x) => ({ value: x, label: day(x) }))} />
        </div>
      )}
      <h2 className="text-xl font-semibold">{day(list.day)}</h2>
      {list.drops.length === 0 ? (
        <EmptyState title="Nothing to deliver on this day">Accepted orders appear here by delivery day, one block per household and drop.</EmptyState>
      ) : (
        <ul className="grid gap-3 lg:grid-cols-2 print:block print:space-y-4">
          {list.drops.map((d) => (
            <li key={d.dropId} className="space-y-3 rounded-xl border border-line bg-surface px-4 py-4 sm:px-5 print:break-inside-avoid print:rounded-none print:border-x-0 print:px-0">
              <div>
                {/* M-13: one stop at the captain's door; only the captain's name, address and phone. */}
                {d.captain && <p className="text-[15px] font-medium text-accent">{d.captain.text}</p>}
                <p className="text-[17px] font-semibold wrap-anywhere">{d.household}</p>
                <p className="text-[15px]">
                  {supplierWayName[d.way]}
                  {(d.way === 'door' || d.way === 'captain') && d.window && `, ${slot(d.window)}`}
                  {d.way === 'pickup' && d.point && `, ${d.point.name}, ${d.point.address} (${d.point.hours})`}
                </p>
                {d.address && <p className="text-[15px] wrap-anywhere">{d.address}</p>}
                {d.phone && (
                  <p className="text-[15px]">
                    <a href={`tel:${d.phone.replace(/\s/g, '')}`} className="text-accent underline underline-offset-4">
                      {d.phone}
                    </a>
                  </p>
                )}
                <AddressFrom at={d.addressFrom} hidden={(d.way === 'door' || d.way === 'captain') && d.address === null} />
                {/* M-13: "Nobody at home" at the captain's door is one step for the whole drop (the server moves every flat); it stands once, not per flat. */}
                {d.way === 'captain' && <CaptainNobodyHome drop={d} day={list.day} />}
                {d.way === 'visit' && <p className="text-[15px] font-medium">Ask for the code before you start.</p>}
              </div>
              <ul className="divide-y divide-line border-t border-line">
                {d.orders.map((o) => (
                  <li key={o.orderId} className="space-y-2 py-2.5">
                    <p className="flex flex-wrap items-center gap-x-3 gap-y-1">
                      <span className="font-medium">
                        {o.flat && `${o.flat.charAt(0).toUpperCase()}${o.flat.slice(1)}: `}
                        {o.product.name}, {amount(o.amount, o.product.unit)}
                      </span>
                      <StateTag state={orderLabel(o.state, o.window != null)} />
                      {o.secondTry && <Tag tone="warn">Second try</Tag>}
                    </p>
                    {o.window && (
                      <p className="text-[15px]">
                        Visit {windowText(o.window)}
                        {o.worker ? `, worker ${o.worker}` : ', worker not named yet'}
                      </p>
                    )}
                    <PaidBy paidFromAbroad={o.paidFromAbroad} invoiceTo={o.invoiceTo} />
                    <RowActions
                      row={{
                        orderId: o.orderId,
                        household: o.flat ? `${d.household}, for ${o.flat}` : d.household,
                        secondTryDay: o.secondTry ? list.day : null,
                        can: d.way === 'captain' ? { ...o.can, nobodyHome: false } : o.can,
                        way: d.way,
                      }}
                      byDrop
                    />
                  </li>
                ))}
              </ul>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

/** The captain drop's one "Nobody at home" (M-13.6): sent for its first order that allows it, which moves the whole drop. */
function CaptainNobodyHome({ drop, day: listDay }: { drop: DropList['drops'][number]; day: DropList['day'] }) {
  const first = drop.orders.find((o) => o.can.nobodyHome)
  if (!first) return null
  return (
    <RowActions
      row={{
        orderId: first.orderId,
        household: `${drop.household}, all ${drop.orders.length} flats`,
        secondTryDay: first.secondTry ? listDay : null,
        can: {
          handover: false,
          withoutCode: false,
          nobodyHome: true,
          ready: false,
        },
        way: drop.way,
      }}
      byDrop
    />
  )
}
