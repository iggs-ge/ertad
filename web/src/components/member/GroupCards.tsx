import { useState } from 'react'
import { useNavigate } from 'react-router'
import type { GroupCard as GroupCardData } from '../../api/types'
import { useMe } from '../../layouts/AppShell'
import { GroupCard } from '../group'
import { Button, ButtonLink } from '../ui'
import { JoinDialog } from './JoinDialog'

/** Cards of open groups with their one button. After a join the page of the group shows what happens now.
 * `showArea` on the start page while Ertad works in more than one area, whatever areas the cards come from: a card must not seem to promise a price in another area. */
export function GroupCards({ groups, showArea = false }: { groups: GroupCardData[]; showArea?: boolean }) {
  const [joining, setJoining] = useState<GroupCardData | null>(null)
  const navigate = useNavigate()
  const { household } = useMe()
  return (
    <>
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {groups.map((x) => (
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
                <Button kind="primary" aria-label={`Join for ${x.product.name}`} onClick={() => setJoining(x)}>
                  Join
                </Button>
              ) : (
                <ButtonLink kind="primary" to={`/g/${x.code}`} aria-label={`See the group for ${x.product.name}`}>
                  See
                </ButtonLink>
              )
            }
          />
        ))}
      </div>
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
