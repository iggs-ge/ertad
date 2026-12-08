import { useState } from 'react'
import { useNavigate } from 'react-router'
import type { GroupCard as GroupCardData } from '../../api/types'
import { useMe } from '../../layouts/AppShell'
import { GroupCard } from '../group'
import { Button, ButtonLink, useShowMore } from '../ui'
import { JoinDialog } from './JoinDialog'

/** Cards of open groups with their one button. After a join the page of the group shows what happens now.
 * `first`: a long list shows that many, then "Show more" (G-13).
 * `showArea` on the start page while Ertad works in more than one area, whatever areas the cards come from: a card must not seem to promise a price in another area. */
export function GroupCards({ groups, showArea = false, first = Infinity }: { groups: GroupCardData[]; showArea?: boolean; first?: number }) {
  const [joining, setJoining] = useState<GroupCardData | null>(null)
  const navigate = useNavigate()
  const { household } = useMe()
  const { shown, more, list } = useShowMore(groups, first)
  return (
    <>
      <div ref={list} className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {shown.map((x) => (
          <GroupCard
            key={x.code}
            group={x}
            showArea={showArea}
            action={
              x.mine !== null ? (
                <ButtonLink to={`/g/${x.code}`} aria-label={`See the group for ${x.product.name}`}>
                  See
                </ButtonLink>
              ) : household ? (
                <Button aria-label={`Join for ${x.product.name}`} onClick={() => setJoining(x)}>
                  Join
                </Button>
              ) : (
                <ButtonLink to={`/g/${x.code}`} aria-label={`See the group for ${x.product.name}`}>
                  See
                </ButtonLink>
              )
            }
          />
        ))}
      </div>
      {more && <div className="mt-4">{more}</div>}
      {joining && (
        <JoinDialog
          code={joining.code}
          name={joining.product.name}
          onClose={() => setJoining(null)}
          onJoined={(saved) => void navigate(`/g/${joining.code}`, { state: { saved } })}
        />
      )}
    </>
  )
}
