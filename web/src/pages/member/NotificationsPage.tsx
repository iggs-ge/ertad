import { Link } from 'react-router'
import { useMarkRead, useNotifications } from '../../api/member'
import type { NotificationKind, Notification } from '../../api/types'
import { Icon, type IconName } from '../../components/icons'
import { ActionError, Button, ButtonLink, EmptyState, Loaded, Page, RowList, rowClass } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { time } from '../../lib/format'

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
}

/** /notifications: PRODUCT.md 12, for members and suppliers */
export default function NotificationsPage() {
  const { household, user } = useMe()
  const notifications = useNotifications()
  const read = useMarkRead()
  return (
    <Page
      title="Notifications"
      lead={user?.role === 'supplier' ? 'The last 90 days. With email set up on this PC, a copy goes to your email.' : 'The last 90 days. We tell you here in the app and send no email or SMS.'}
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
              <RowList>
                {list.map((x) => (
                  <li key={x.id}>
                    <Row notification={x} onOpen={() => !x.read && read.mutate([x.id])} />
                  </li>
                ))}
              </RowList>
            </div>
          ) : (
            <EmptyState
              title="Nothing yet"
              action={user?.role === 'supplier' ? <ButtonLink to="/supplier">See the auctions</ButtonLink> : household ? <ButtonLink to="/groups">See the groups</ButtonLink> : <ButtonLink to="/start">Tell us about your home</ButtonLink>}
            >
              {user?.role === 'supplier' ? 'Auctions, orders to accept, problems and payouts appear here.' : 'Final prices, payments, orders with your delivery code and answers to problems appear here.'}
            </EmptyState>
          )
        }
      </Loaded>
    </Page>
  )
}

const Row = ({ notification: x, onOpen }: { notification: Notification; onOpen: () => void }) => (
  <Link to={x.link} onClick={onOpen} className={`flex gap-3 rounded-xl transition-colors duration-150 hover:bg-well/60 ${rowClass}`}>
    <Icon name={icons[x.kind] ?? 'info'} className={`mt-0.5 ${x.read ? 'text-muted' : 'text-accent'}`} />
    <span className="min-w-0 flex-1">
      <span className={`block break-words ${x.read ? '' : 'font-semibold'}`}>{x.title}</span>
      {x.lines.map((line, i) => (
        <span key={i} className="block text-[15px] break-words">
          {line}
        </span>
      ))}
      <span className="block text-sm text-muted">{time(x.at)}</span>
    </span>
    {!x.read && <span className="h-fit shrink-0 rounded-md bg-accent-soft px-1.5 text-sm font-medium text-accent">New</span>}
  </Link>
)
