import { useBaskets, useSubscriptions } from '../../api/member'
import type { SubscriptionCard } from '../../api/types'
import { BasketRows } from '../../components/member/BasketRows'
import { ListTabs } from '../../components/member/ListTabs'
import { ButtonLink, EmptyState, LinkRow, Loaded, Page, RowList, Section, StatusText, Tag } from '../../components/ui'
import { howOftenName, subscriptionState } from '../../lib/labels'

/** /list/subscriptions: PRODUCT.md M-7.3, M-7.7 */
export default function SubscriptionsPage() {
  const subscriptions = useSubscriptions()
  const baskets = useBaskets()
  return (
    <Page title="My list" narrow>
      <ListTabs />
      <Loaded query={subscriptions}>
        {(list) => {
          const now = list.filter((x) => x.state !== 'cancelled')
          const old = list.filter((x) => x.state === 'cancelled')
          return (
            <div className="space-y-8 lg:space-y-10">
              {now.length > 0 ? (
                <Cards list={now} />
              ) : (
                <EmptyState title="No subscription yet">
                  Things that your home needs again and again come by themselves, every week, every 2 weeks or every 4 weeks. Start from a basket below, or write “milk 4 l weekly” in I want.
                </EmptyState>
              )}
              <Section
                title="Baskets"
                hint="Ready lists to start from, with amounts for your home. You change them before they start."
                actions={
                  <ButtonLink kind="plain" to="/want">
                    Write my own list
                  </ButtonLink>
                }
              >
                <Loaded query={baskets}>{(all) => (all.length > 0 ? <BasketRows baskets={all} /> : <p className="text-muted">There is no basket now.</p>)}</Loaded>
              </Section>
              {old.length > 0 && (
                <Section title="Cancelled">
                  <Cards list={old} />
                </Section>
              )}
            </div>
          )
        }}
      </Loaded>
    </Page>
  )
}

const Cards = ({ list }: { list: SubscriptionCard[] }) => (
  <RowList>
    {list.map((x) => (
      <LinkRow key={x.id} to={`/subscriptions/${x.id}`}>
        <span className="flex flex-wrap items-center gap-x-3 gap-y-1">
          <span className="text-lg font-semibold">{x.name}</span>
          {x.state !== 'active' && <Tag tone={subscriptionState[x.state].tone}>{subscriptionState[x.state].label}</Tag>}
        </span>
        <span className="block text-muted">
          {howOftenName[x.rhythm]}, {x.products === 1 ? '1 product' : `${x.products} products`}
        </span>
        <StatusText status={x.status} />
      </LinkRow>
    ))}
  </RowList>
)
