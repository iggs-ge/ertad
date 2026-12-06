import { useState } from 'react'
import { useWishes } from '../../api/member'
import type { Wish } from '../../api/types'
import { ListTabs } from '../../components/member/ListTabs'
import { wishAmount, wishName } from '../../components/member/SavedThings'
import { groupBy, WishGroups } from '../../components/member/WishGroups'
import { WishItem } from '../../components/member/WishItem'
import { Button, ButtonLink, EmptyState, LinkRow, Loaded, Page, RowList, rowClass, Section } from '../../components/ui'
import { day, dayOf, dayWithYear } from '../../lib/format'

/** /list: PRODUCT.md M-7.1, M-7.2 */
export default function WishesPage() {
  const wishes = useWishes()
  return (
    <Page
      title="My list"
      narrow
      actions={
        <ButtonLink icon="plus" to="/want">
          Add
        </ButtonLink>
      }
    >
      <ListTabs />
      <Loaded query={wishes}>
        {({ needAnswer, active, ended }) => (
          <div className="space-y-8 lg:space-y-10">
            {needAnswer.length > 0 && (
              <Section title={needAnswer.length === 1 ? '1 price needs your answer' : `${needAnswer.length} prices need your answer`}>
                <WishGroups wishes={needAnswer} />
              </Section>
            )}
            {byDay(active).map(([when, list]) => (
              <Section key={when} title={when ? `For ${day(when)}` : 'Waiting for a group'}>
                <WishGroups wishes={list} />
              </Section>
            ))}
            {needAnswer.length + active.length === 0 && (
              <EmptyState
                title="You want nothing now"
                action={
                  <>
                    <ButtonLink kind="primary" to="/want">
                      Write your list
                    </ButtonLink>
                    <ButtonLink to="/groups">See the open groups</ButtonLink>
                  </>
                }
              >
                Here you see each wish, its group and whether you are bound.
              </EmptyState>
            )}
            {ended.length > 0 && (
              <Ended wishes={ended} />
            )}
          </div>
        )}
      </Loaded>
    </Page>
  )
}

function Ended({ wishes }: { wishes: Wish[] }) {
  const [all, setAll] = useState(false)
  return (
    <Section title="Ended" hint="The last 90 days.">
      <RowList>
        {(all ? wishes : wishes.slice(0, 5)).map((x) =>
          x.state === 'received' && x.orderId !== null ? (
            <LinkRow key={x.id} to={`/orders/${x.orderId}`}>
              <span className="flex flex-wrap items-baseline justify-between gap-x-4">
                <span className="min-w-0 font-semibold break-words">
                  {wishName(x)}, {wishAmount(x)}
                </span>
                <span className="text-[15px] text-muted">
                  {x.status.text}
                  {x.endedAt && ` ${dayWithYear(dayOf(x.endedAt))}`}
                </span>
              </span>
            </LinkRow>
          ) : (
            <li key={x.id} className={rowClass}>
              <WishItem wish={x} />
            </li>
          ),
        )}
      </RowList>
      {!all && wishes.length > 5 && (
        <Button className="mt-4" onClick={() => setAll(true)}>
          Show all {wishes.length} of the last 90 days
        </Button>
      )}
    </Section>
  )
}

/** Those without a group have no day. */
const byDay = (wishes: Wish[]) => groupBy(wishes, (x) => x.group?.day ?? '')
