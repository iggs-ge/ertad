import { useState } from 'react'
import { Navigate } from 'react-router'
import { useWishes } from '../../api/member'
import type { Wish } from '../../api/types'
import { hasKeptList } from '../../components/member/drafts'
import { ListTabs } from '../../components/member/ListTabs'
import { wishAmount, wishName } from '../../components/member/SavedThings'
import { groupBy, WishGroups } from '../../components/member/WishGroups'
import { WishItem } from '../../components/member/WishItem'
import { Button, ButtonLink, EmptyState, LinkRow, Loaded, Page, RowList, rowClass, Section, useShowMore } from '../../components/ui'
import { useMyHousehold } from '../../layouts/AppShell'
import { day, dayOf, dayWithYear } from '../../lib/format'

/** /list: PRODUCT.md M-7.1, M-7.2 */
export default function WishesPage() {
  const wishes = useWishes()
  // Back from saving a test card in "Check your list": the list that was being checked opens again (M-3.9).
  if (hasKeptList()) return <Navigate replace to="/want?restore=1" />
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
              <Section
                title={needAnswer.length === 1 ? '1 price needs your answer' : `${needAnswer.length} prices need your answer`}
                actions={
                  <ButtonLink kind="primary" to="/pay">
                    Pay or say no
                  </ButtonLink>
                }
              >
                {/* One "Pay or say no" for the block (above); the rows say only what is their own, the deadline stands once. */}
                <WishGroups wishes={needAnswer} pay={false} />
              </Section>
            )}
            <Active wishes={active} />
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
            {ended.length > 0 && <Ended wishes={ended} />}
          </div>
        )}
      </Loaded>
    </Page>
  )
}

/** G-13: the first 5 wishes of all days, then one "Show more" under the last day shown, so it comes within 3 phone screens. */
function Active({ wishes }: { wishes: Wish[] }) {
  const { shown, more } = useShowMore(wishes, 5)
  const days = byDay(shown)
  return (
    <>
      {days.map(([when, list], i) => (
        <DaySection key={when} when={when} wishes={list} first={when !== '' && days.findIndex(([w]) => w !== '') === i} />
      ))}
      {more && <div className="-mt-4 lg:-mt-6">{more}</div>}
    </>
  )
}

function DaySection({ when, wishes, first }: { when: string; wishes: Wish[]; first: boolean }) {
  // P-10: a business's counted amount binds once held; a home's yes can change until the pay deadline.
  const business = useMyHousehold().kind === 'business'
  return (
    <Section
      title={when ? `For ${day(when)}` : 'Waiting for a group'}
      // Said once, at the first day, not under every day.
      hint={
        !first
          ? undefined
          : business
            ? 'A counted amount binds once it is held at the end of the auction.'
            : 'Joining binds you to nothing. A yes to the final price does, until you change it by the pay deadline.'
      }
    >
      <WishGroups wishes={wishes} />
    </Section>
  )
}

function Ended({ wishes }: { wishes: Wish[] }) {
  const [all, setAll] = useState(false)
  // A wish that still asks "Keep your wish for next year?" comes first, so the seasonOver message's link finds it without "Show all".
  const sorted = wishes.filter((x) => x.can.nextSeason).concat(wishes.filter((x) => !x.can.nextSeason))
  return (
    <Section title="Ended" hint="The last 90 days.">
      <RowList>
        {(all ? sorted : sorted.slice(0, 3)).map((x) =>
          x.state === 'received' && x.orderId !== null ? (
            <LinkRow key={x.id} to={`/orders/${x.orderId}`}>
              <span className="flex flex-wrap items-baseline justify-between gap-x-4">
                <span className="min-w-0 font-semibold wrap-anywhere">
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
      {!all && wishes.length > 3 && (
        <Button className="mt-4" onClick={() => setAll(true)}>
          Show all {wishes.length} of the last 90 days
        </Button>
      )}
    </Section>
  )
}

/** Those without a group have no day. */
const byDay = (wishes: Wish[]) => groupBy(wishes, (x) => x.group?.day ?? '')
