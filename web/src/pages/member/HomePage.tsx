import { useHome, useSavings } from '../../api/member'
import type { CalendarEvent, DecideKind, HomePage as Home, Money } from '../../api/types'
import { GroupCard } from '../../components/group'
import { DropRow } from '../../components/member/DropCard'
import { GroupCards } from '../../components/member/GroupCards'
import { RecoveryCodeFromState } from '../../components/member/RecoveryOnHome'
import { CalendarButton, savedMonth } from '../../components/member/parts'
import { Icon } from '../../components/icons'
import { ButtonLink, Due, LinkRow, Loaded, Page, RowList, Section } from '../../components/ui'
import { money, month } from '../../lib/format'
import { useMe, useMyHousehold } from '../../layouts/AppShell'

/** / for members: PRODUCT.md M-2 */
export default function HomePage() {
  const { user } = useMe()
  const home = useHome()
  return (
    <Page title={`Hello ${user?.name}`}>
      <RecoveryCodeFromState />
      <Loaded query={home}>{(data) => <HomeContent home={data} />}</Loaded>
    </Page>
  )
}

/** What waits for the household by a deadline: the last collect day, prices to pay, and answers to an order (M-2.1). */
interface Need {
  key: string
  orderId: number | null
  title: string
  /** A collect code: a chip under the title (M-2.1). */
  code?: string | null
  to: string
  action: string
  note?: string
  /** The last day to collect: "Add to my calendar" beside the action (PRODUCT 13 step 2, M-11). */
  calendar?: CalendarEvent
}

// A visit's "got it" is about the worker (S-9.4): the server's sentence for a visit says "… says the worker came" (the row has no way of its own).
const decideAction: Record<DecideKind | 'gotItVisit', string> = { keep: 'Keep it or not', gotIt: 'Say if you got it', gotItVisit: 'Say if the worker came', part: 'Answer' }

/**
 * DESIGN.md 5: one Due; the others are rows under it. First the last day to collect, where all the money is lost (M-2.1);
 * then by deadline: an order to keep or to confirm, and the prices to pay.
 */
function needsOf(home: Home): Need[] {
  const pay = home.toPay
  const timed = [
    ...home.decide.map((x) => ({ until: x.until, need: { key: `${x.kind}-${x.orderId}`, orderId: x.orderId, title: x.text, to: `/orders/${x.orderId}`, action: decideAction[x.kind === 'gotIt' && /the worker came/.test(x.text) ? 'gotItVisit' : x.kind] } })),
    ...(pay ? [{ until: pay.until, need: { key: 'pay', orderId: null, title: pay.text, to: '/pay', action: 'Pay or say no', note: 'No answer means no. Nothing is taken before you say yes.' } }] : []),
  ]
  return [
    ...home.collect.map((x) => ({ key: `collect-${x.orderId}`, orderId: x.orderId, title: x.text, code: x.code, calendar: x.calendar, to: `/orders/${x.orderId}`, action: 'See the order' })),
    ...timed.toSorted((x, y) => Date.parse(x.until) - Date.parse(y.until)).map((x) => x.need),
  ]
}

function HomeContent({ home }: { home: Home }) {
  const household = useMyHousehold()
  // The server leaves the orders of collect and decide out of the deliveries, so each stands once (M-2.1).
  const [first, ...more] = needsOf(home)
  return (
    <div className="space-y-8 lg:space-y-10">
      {/* v5: the area or the captain's building, as the wall of the house (M-2.1, G-18: "a few neighbours" below the minimum). */}
      {/* Left out when the server sends no header (an older server), so Home never opens on an empty strip. */}
      {home.header && (
        <p className="-mx-4 -mt-1 flex items-center gap-2 bg-wall px-4 py-3 text-on-wall sm:mx-0 sm:rounded-xl sm:px-5">
          <Icon name={household.isCaptain ? 'building' : 'home'} className="size-5 text-lamp" />
          <span className="font-medium">{home.header}</span>
        </p>
      )}
      <div className="space-y-4">
        {first ? (
          <Due
            title={first.title}
            code={first.code}
            action={
              <>
                <ButtonLink kind="primary" to={first.to}>
                  {first.action}
                </ButtonLink>
                {first.calendar && <CalendarButton event={first.calendar} />}
              </>
            }
          >
            {first.note}
          </Due>
        ) : (
          !home.isNew && (
            <p className="flex items-center gap-2 text-lg">
              <Icon name="check" className="text-good" />
              Nothing needs you today.
            </p>
          )
        )}
        {more.length > 0 && (
          // v5: the other needs fold into one line, so the Due stays the one thing to do.
          <details className="group rounded-xl border border-line bg-surface">
            <summary className="flex min-h-12 items-center justify-between gap-3 rounded-xl px-4 font-medium text-warn sm:px-5 [&::-webkit-details-marker]:hidden">
              {more.length === 1 ? '1 more needs you' : `${more.length} more need you`}
              <Icon name="down" className="size-4.5 transition-transform duration-150 group-open:rotate-180" />
            </summary>
            <ul className="divide-y divide-line border-t border-line">
              {more.map((x) => (
                <LinkRow key={x.key} to={x.to}>
                  <span className="block text-[15px]">{x.title}</span>
                  <span className="block text-sm text-muted">{x.action}</span>
                </LinkRow>
              ))}
            </ul>
          </details>
        )}
        {home.firstDelivery && <p className="text-[15px]">{home.firstDelivery}</p>}
        {home.captain && (
          <RowList>
            <LinkRow to={home.captain.link}>
              <span className="block text-sm text-muted">Your building</span>
              <span className="block text-[15px]">{home.captain.text}</span>
            </LinkRow>
          </RowList>
        )}
        {home.payer && (
          <p className="flex items-start gap-2 text-[15px]">
            <Icon name="globe" className="mt-0.5 size-4.5 text-muted" />
            {home.payer.text}
          </p>
        )}
        {home.isNew && (
          <div className="grid gap-4 sm:grid-cols-2">
            <Way title="Write your list" text="Write or paste what you need, like “milk 4 l weekly, 2 kg rice”. We find the groups for it." to="/want" action="Write your list" main />
            <Way title="Choose a basket" text="Ready lists for things a home needs again and again. You change what you like before it starts." to="/list/subscriptions" action="See the baskets" />
          </div>
        )}
        {!home.isNew && home.deliveries.length > 0 && (
          <RowList>
            {home.deliveries.map((x) => (
              <DropRow key={x.id} drop={x} />
            ))}
          </RowList>
        )}
        {!home.isNew && (
          <RowList>
            <SavedRow thisMonth={home.savedThisMonth} />
          </RowList>
        )}
      </div>
      {home.live.length > 0 && (
        <Section title="Live auctions of your groups" hint="The price can still fall. It updates by itself.">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            {home.live.map((x) => (
              <GroupCard key={x.code} group={x} />
            ))}
          </div>
        </Section>
      )}
      <Section
        title={`Groups in ${household.areaName}`}
        actions={
          <ButtonLink kind="plain" to="/groups">
            All groups
          </ButtonLink>
        }
      >
        {home.groups.length > 0 ? (
          <GroupCards groups={home.groups} />
        ) : (
          <p className="text-muted">No open group for the things you want to save on. Say what you want, and we start one.</p>
        )}
      </Section>
    </div>
  )
}

/** The month starts at 0.00: until it has savings the last month with savings leads, and the total stands beside it. */
function SavedRow({ thisMonth }: { thisMonth: Money }) {
  const { today } = useMe()
  const savings = useSavings().data
  // The server's one total, the same number as "In total" on Savings (DESIGN 8: the web never works out a saving); with Plus fees paid it says so.
  const total = savings?.total
  const totalText = savings && savings.plusFees < 0 ? 'in total, after Plus fees.' : 'in total, compared with shop prices.'
  const shown = savedMonth(thisMonth, savings?.months, today.slice(0, 7))
  return (
    <LinkRow to="/savings">
      {/* Home and the months of Savings leave out the Plus fee (TECHNICAL.md HomePage.savedThisMonth, SavingsPage.months). */}
      <span className="block text-sm text-muted">
        {shown.month === today.slice(0, 7) ? 'Saved on orders in' : 'Saved in'} {month(shown.month, true)}
      </span>
      <span className="block text-lg font-semibold">{money(shown.saved)}</span>
      <span className="block text-[15px]">
        {shown.month === today.slice(0, 7) && shown.saved <= 0 ? 'Counted when your orders are paid out to the supplier.' : total ? `${money(total)} ${totalText}` :'Compared with shop prices.'}
      </span>
    </LinkRow>
  )
}

function Way({ title, text, to, action, main = false }: { title: string; text: string; to: string; action: string; main?: boolean }) {
  return (
    <div className="flex flex-col items-start gap-4 rounded-xl border border-line bg-surface p-5">
      <div>
        <h2 className="text-lg font-semibold">{title}</h2>
        <p className="mt-1 text-muted">{text}</p>
      </div>
      <ButtonLink kind={main ? 'primary' : 'secondary'} to={to} className="mt-auto max-sm:w-full">
        {action}
      </ButtonLink>
    </div>
  )
}
