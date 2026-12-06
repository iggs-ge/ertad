import { useHome, useSavings } from '../../api/member'
import type { HomePage as Home, Money, OrderCard, OrderState } from '../../api/types'
import { GroupCard } from '../../components/group'
import { GroupCards } from '../../components/member/GroupCards'
import { savedMonth } from '../../components/member/parts'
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
      <Loaded query={home}>{(data) => <HomeContent home={data} />}</Loaded>
    </Page>
  )
}

function HomeContent({ home }: { home: Home }) {
  const household = useMyHousehold()
  return (
    <div className="space-y-8 lg:space-y-10">
      <div className="space-y-4">
        {home.toPay ? (
          <Due
            title={home.toPay.text}
            action={
              <ButtonLink kind="primary" to="/pay">
                Pay or say no
              </ButtonLink>
            }
          >
            No answer means no. Nothing is taken before you say yes.
          </Due>
        ) : (
          !home.isNew && (
            <p className="flex items-center gap-2 text-lg">
              <Icon name="check" className="text-good" />
              Nothing needs you today.
            </p>
          )
        )}
        {home.isNew && (
          <div className="grid gap-4 sm:grid-cols-2">
            <Way title="Write your list" text="Write or paste what you need, like “milk 4 l weekly, 2 kg rice”. We find the groups for it." to="/want" action="Write your list" main />
            <Way title="Choose a basket" text="Ready lists for things a home needs again and again. You change what you like before it starts." to="/list/subscriptions" action="See the baskets" />
          </div>
        )}
        {!home.isNew && (
          <RowList across>
            {home.deliveries.map((x) => (
              <Delivery key={x.id} order={x} />
            ))}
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

/** Coming orders that wait for the household, not for a delivery: they say what to do and by when (M-8). */
const duty: Partial<Record<OrderState, string>> = { readyForPickup: 'To collect', nobodyHome: 'Nobody was at home', handedOver: 'Did you get it?' }

/** M-2.2: product, supplier, day, way, window or point. The code once a supplier accepted. */
function Delivery({ order }: { order: OrderCard }) {
  const { delivery, state } = order
  const todo = duty[state]
  return (
    <LinkRow to={`/orders/${order.id}`}>
      <span className={`block text-sm ${todo ? 'font-semibold text-warn' : 'text-muted'}`}>{todo ?? 'Next delivery'}</span>
      <span className="block text-lg font-semibold">{order.product.name}</span>
      {todo ? (
        <span className="block text-[15px]">
          {order.status.text}
          {state === 'readyForPickup' && delivery?.point && ` ${delivery.point.name}, ${delivery.point.address}, ${delivery.point.hours}.`}
        </span>
      ) : (
        <span className="block text-[15px]">
          {delivery ? delivery.text : order.status.text}
          {order.supplierName && `. ${order.supplierName}`}
        </span>
      )}
    </LinkRow>
  )
}

/** The month starts at 0.00: until it has savings the last month with savings leads, and the total stands beside it. */
function SavedRow({ thisMonth }: { thisMonth: Money }) {
  const { today } = useMe()
  const savings = useSavings().data
  const total = savings?.total
  const shown = savedMonth(thisMonth, savings?.months, today.slice(0, 7))
  return (
    <LinkRow to="/savings">
      {/* Home and the months of Savings leave out the Plus fee (TECHNICAL.md HomePage.savedThisMonth, SavingsPage.months). */}
      <span className="block text-sm text-muted">
        {shown.month === today.slice(0, 7) ? 'Saved on orders in' : 'Saved in'} {month(shown.month, true)}
      </span>
      <span className="block text-lg font-semibold">{money(shown.saved)}</span>
      <span className="block text-[15px]">
        {shown.month === today.slice(0, 7) && shown.saved <= 0 ? 'Counted when your orders are paid out to the supplier.' : total ? `${money(total)} in total, compared with shop prices.` : 'Compared with shop prices.'}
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
