import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { useMarkRead, useNotifications } from '../../api/member'
import type { NotificationKind, Notification } from '../../api/types'
import { Icon, type IconName } from '../../components/icons'
import { ActionError, Button, ButtonLink, CodeChip, EmptyState, Folds, Loaded, Page, rowClass, useShowMore } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { day, dayOf, daysBetween, time, weekOf } from '../../lib/format'

const icons: Partial<Record<NotificationKind, IconName>> = {
  auctionOpened: 'groups',
  payNeeded: 'money',
  payReminder: 'clock',
  yesForYou: 'check',
  paid: 'money',
  ordered: 'check',
  supplierChanged: 'suppliers',
  notOrdered: 'close',
  refunded: 'money',
  tomorrow: 'orders',
  readyForPickup: 'orders',
  handedOverWithoutCode: 'help',
  nobodyHome: 'home',
  notCollected: 'warning',
  problemAnswered: 'problems',
  paidOut: 'savings',
  subscriptionSoon: 'repeat',
  wishEnding: 'clock',
  plusCharged: 'star',
  plusFailed: 'warning',
  supplierGaveUp: 'warning',
  lastDayToCollect: 'clock',
  refundDelayed: 'warning',
  plusReview: 'star',
  auctionsOpened: 'groups',
  outbid: 'warning',
  auctionWon: 'check',
  orderToAccept: 'orders',
  takeoverOffered: 'orders',
  deliveryTomorrow: 'deliveries',
  problemReported: 'problems',
  supplierPaid: 'money',
  recordWarning: 'warning',
  suspended: 'warning',
  planFailed: 'warning',
  acceptedAutomatically: 'check',
  auctionsForYou: 'groups',
  payoutFailed: 'warning',
  payerInvited: 'globe',
  payerAdded: 'globe',
  payerEnded: 'globe',
  payerMonth: 'savings',
  withCaptain: 'building',
  handedOn: 'check',
  captainNotHome: 'warning',
  captainEnded: 'building',
  freePlus: 'star',
  handOnAgain: 'building',
  workerNamed: 'household',
  seasonOver: 'leaf',
}

/** /notifications: PRODUCT.md 12, for members and suppliers */
export default function NotificationsPage() {
  const { household, user, today } = useMe()
  const notifications = useNotifications()
  const read = useMarkRead()
  const rows = (items: Notification[]) =>
    items.map((x) => (
      <li key={x.id}>
        <Row notification={x} onOpen={() => !x.read && read.mutate([x.id])} />
      </li>
    ))
  return (
    <Page
      title="Notifications"
      lead={user?.role === 'supplier' ? 'The last 90 days. With email set up on this PC, a copy goes to your email.' : 'The last 90 days, here in the app. No email or SMS.'}
      narrow
      actions={
        notifications.data?.some((x) => !x.read) && (
          <Button icon="check" busy={read.isPending} onClick={() => read.mutate(null)}>
            Mark all as read
          </Button>
        )
      }
    >
      <Loaded query={notifications}>
        {(list) =>
          list.length > 0 ? (
            <div className="space-y-4">
              <ActionError error={read.error} />
              {(() => {
                // G-14: the last 7 days as they are; older ones folded under the week they came in.
                const recent = list.filter((x) => daysBetween(dayOf(x.at), today) < 7)
                const older = list.filter((x) => daysBetween(dayOf(x.at), today) >= 7)
                const weeks = [...new Set(older.map((x) => weekOf(dayOf(x.at))))].map((week) => ({
                  title: `Week of ${day(week)}`,
                  items: older.filter((x) => weekOf(dayOf(x.at)) === week),
                }))
                return (
                  <>
                    {recent.length > 0 ? <Recent items={recent} rows={rows} /> : <p className="text-muted">Nothing in the last 7 days.</p>}
                    {weeks.length > 0 && (
                      <Folds groups={weeks} open={() => false}>
                        {(items) => <ul className="divide-y divide-line">{rows(items)}</ul>}
                      </Folds>
                    )}
                  </>
                )
              })()}
            </div>
          ) : (
            <EmptyState
              title="Nothing yet"
              action={
                user?.role === 'supplier' ? (
                  <ButtonLink to="/supplier">See the auctions</ButtonLink>
                ) : user?.role === 'payer' ? (
                  <ButtonLink to="/payer">Go to your homes</ButtonLink>
                ) : household ? (
                  <ButtonLink to="/groups">See the groups</ButtonLink>
                ) : (
                  <ButtonLink to="/start">Tell us about your home</ButtonLink>
                )
              }
            >
              {user?.role === 'supplier' ? 'Auctions, orders to accept, problems and payouts appear here.' : 'Final prices, payments, orders with your delivery code and answers to problems appear here.'}
            </EmptyState>
          )
        }
      </Loaded>
    </Page>
  )
}

/** G-13: the last 7 days can be many messages; the first 8, then "Show more". */
function Recent({ items, rows }: { items: Notification[]; rows: (items: Notification[]) => ReactNode }) {
  const { shown, more, list } = useShowMore(items, 8)
  return (
    <div className="space-y-3">
      <ul ref={list} className="divide-y divide-line rounded-xl border border-line bg-surface">
        {rows(shown)}
      </ul>
      {more}
    </div>
  )
}

/** "… Your code: 865 066." or "… Code 091 660." at the end of a line of the server's message. */
const codeAtEnd = /\s*(?:Your code:|Code)\s*(\d{3} ?\d{3})\.?\s*$/

const Row = ({ notification: x, onOpen }: { notification: Notification; onOpen: () => void }) => (
  <Link to={x.link} onClick={onOpen} className={`flex gap-3 rounded-xl transition-colors duration-150 hover:bg-well/60 ${rowClass}`}>
    <Icon name={icons[x.kind] ?? 'info'} className={`mt-0.5 ${x.read ? 'text-muted' : 'text-accent'}`} />
    <span className="min-w-0 flex-1">
      <span className={`block wrap-anywhere ${x.read ? '' : 'font-semibold'}`}>{x.title}</span>
      {x.lines.map((line, i) => {
        // M-2.1: a code is never the last word of a sentence. The server's message ends with it; it is drawn as the chip of Home.
        const code = codeAtEnd.exec(line)
        return (
          <span key={i} className="block text-[15px] wrap-anywhere">
            {code ? line.slice(0, code.index) : line}
            {code && (
              <span className="mt-1.5 block">
                <CodeChip code={code[1].replace(' ', '')} label="Your code" />
              </span>
            )}
          </span>
        )
      })}
      <span className="block text-sm text-muted">{time(x.at)}</span>
    </span>
    {!x.read && <span className="h-fit shrink-0 rounded-md bg-accent-soft px-1.5 text-sm font-medium text-accent">New</span>}
  </Link>
)
