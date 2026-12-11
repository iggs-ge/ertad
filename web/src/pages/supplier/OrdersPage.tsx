import type { ReactNode } from 'react'
import { useSupplierOrders } from '../../api/supplier'
import type { SupplierOrderRow } from '../../api/types'
import { ButtonLink, EmptyState, Folds, LinkRow, Loaded, Page, RowList, Section, StatusText, Tag } from '../../components/ui'
import { count, StateTag } from '../../components/work'
import { amount, day, money, month, unitName } from '../../lib/format'
import { passedOnState, supplierOrderState, wayName } from '../../lib/labels'

/** /supplier/orders: PRODUCT.md S-4. What waits for an answer first, with its deadline. */
export default function OrdersPage() {
  const query = useSupplierOrders()
  return (
    <Page
      title="Orders"
      actions={
        <>
          <ButtonLink to="/supplier/deliveries" icon="deliveries">
            Delivery list
          </ButtonLink>
          <ButtonLink to="/supplier/handover">Hand over with a code</ButtonLink>
        </>
      }
    >
      <Loaded query={query}>
        {(x) =>
          x.toAccept.length + x.active.length + x.waitingForPayout.length + x.past.length === 0 ? (
            <EmptyState title="No orders yet" action={<ButtonLink to="/supplier">See the auctions</ButtonLink>}>
              An order comes when you win an auction and households have paid, or when you are offered an order that the winner could not take.
            </EmptyState>
          ) : (
            <div className="space-y-8 lg:space-y-10">
              {x.toAccept.length > 0 && (
                <Section
                  title="To accept"
                  hint="Paid by the households. Accept before the time given, or the order goes to the next bid. With automatic accept on, won orders skip this list."
                >
                  <Rows rows={x.toAccept} />
                </Section>
              )}
              <Section title="To deliver">{x.active.length > 0 ? <Rows rows={x.active} /> : <p className="text-muted">Nothing to deliver now.</p>}</Section>
              {x.waitingForPayout.length > 0 && (
                <Section title="Waiting for payout" hint="Everything is handed over. Each row says when the money comes.">
                  <Rows rows={x.waitingForPayout} handedOver />
                </Section>
              )}
              {x.past.length > 0 && (
                <Section title="Past">
                  {/* G-14: long lists fold by month, newest open. */}
                  <Folds groups={byMonth(x.past)} open={(i) => i === 0}>
                    {(rows) => <Rows rows={rows} past />}
                  </Folds>
                </Section>
              )}
            </div>
          )
        }
      </Loaded>
    </Page>
  )
}

const List = ({ bare, children }: { bare: boolean; children: ReactNode }) => (bare ? <ul className="divide-y divide-line">{children}</ul> : <RowList>{children}</RowList>)

/** Past orders by the month of their delivery day, newest first (the server sends them newest first). */
function byMonth(rows: SupplierOrderRow[]) {
  const groups: { title: string; items: SupplierOrderRow[] }[] = []
  for (const row of rows) {
    const title = month(row.deliveryDay, true)
    const last = groups.at(-1)
    if (last?.title === title) last.items.push(row)
    else groups.push({ title, items: [row] })
  }
  return groups
}

/**
 * `handedOver`: the "Waiting for payout" list, whose orders are still Delivering to the server but have nothing left to deliver. They carry no tag:
 * the heading and the server's line ("All delivered. A payout …") say it.
 * `past`: an order this supplier passed on is still Waiting to accept for the next bids; to it, it is passed on.
 */
function Rows({ rows, handedOver = false, past = false }: { rows: SupplierOrderRow[]; handedOver?: boolean; past?: boolean }) {
  return (
    // Past rows sit inside a month fold, which has its own frame.
    <List bare={past}>
      {rows.map((x) => (
        <LinkRow key={x.id} to={`/supplier/orders/${x.id}`}>
          <span className="flex flex-wrap items-center gap-x-3 gap-y-1">
            <span className="text-[17px] font-semibold">{x.product.name}</span>
            {x.takeover && x.state === 'waitingToAccept' ? (
              <Tag tone="warn" icon="info">
                Offered to you
              </Tag>
            ) : handedOver ? null : (
              <StateTag state={past && x.state === 'waitingToAccept' ? passedOnState : supplierOrderState[x.state]} status={x.status} />
            )}
          </span>
          <span className="mt-0.5 block text-[15px]">
            {x.areaName}, {day(x.deliveryDay)}, {x.ways.map((w) => wayName[w].toLowerCase()).join(' and ')}
          </span>
          <span className="block text-[15px] text-muted tabular-nums">
            {amount(x.quantity, x.product.unit)} for {count(x.households, 'household')} at {money(x.price)} per {unitName(1, x.product.unit)}. {x.payout === null ? '' : `You get ${money(x.payout)}.`}
          </span>
          {/* Under "Past" a plain "Done." says nothing new; another end (cancelled, passed on, refunds) is still said. */}
          {!(past && x.state === 'done' && x.status.text === 'Done.') && (
            <span className="mt-1.5 block">
              <StatusText status={x.status} />
            </span>
          )}
        </LinkRow>
      ))}
    </List>
  )
}
