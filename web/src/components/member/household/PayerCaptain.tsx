import { useState } from 'react'
import { ApiError } from '../../../api/client'
import { useAcceptPayer, useEndPayer, usePayerToken, useStartCaptain, useStopCaptain } from '../../../api/member'
import type { CaptainBox, HouseholdPage, PayerBox } from '../../../api/types'
import { MoneyField } from '../../forms'
import { CopyField } from '../../share'
import { ActionError, Actions, Button, ButtonLink, ConfirmDialog, Notice, Section } from '../../ui'
import { time } from '../../../lib/format'

/**
 * M-12, 14.5: someone abroad pays for this household's orders. The household makes a link (shown once) with an optional monthly limit,
 * accepts a payer who invited itself, or ends the link. The payer never sees the address, phone or members.
 */
export function PayerSection({ payer }: { payer: PayerBox }) {
  const { link, canInvite } = payer
  const token = usePayerToken()
  const accept = useAcceptPayer()
  const end = useEndPayer()
  const [limit, setLimit] = useState<number | null>(null)
  const [ending, setEnding] = useState(false)
  return (
    <section id="payer" className="scroll-mt-20">
      <Section title="Someone abroad pays" hint="A relative abroad pays your orders with their own card. They see your list, orders and savings, never your address, phone or members.">
        <div className="space-y-4">
          {link && (
            <Notice tone={link.state === 'active' ? 'good' : 'neutral'} title={link.payerName ?? undefined}>
              {link.text}
            </Notice>
          )}
          {link?.canAccept && (
            <Button kind="primary" busy={accept.isPending} onClick={() => accept.mutate()}>
              Accept {link.payerName ?? 'the payer'}
            </Button>
          )}
          <ActionError error={accept.error} />
          {token.data ? (
            <div className="space-y-2">
              <CopyField label="Send this link to the person who pays" value={window.location.origin + token.data.path} />
              <p className="text-sm text-muted">It works once, until {time(token.data.expiresAt)}. We show it only now.</p>
            </div>
          ) : (
            canInvite && (
              <form
                className="space-y-3"
                onSubmit={(e) => {
                  e.preventDefault()
                  token.mutate(limit)
                }}
              >
                <div className="max-w-60">
                  <MoneyField label="Most they pay in 30 days (optional)" value={limit} onChange={setLimit} hint="They can lower it, never raise it above what you set." />
                </div>
                <Actions error={token.error}>
                  <Button type="submit" busy={token.isPending}>
                    Make a link for the payer
                  </Button>
                </Actions>
              </form>
            )
          )}
          {link?.canEnd && (
            <Button kind="danger" onClick={() => setEnding(true)}>
              End the link
            </Button>
          )}
        </div>
        {ending && (
          <ConfirmDialog
            danger
            title="End the payer’s link?"
            confirm="End the link"
            busy={end.isPending}
            error={end.error}
            onConfirm={() => end.mutate(undefined, { onSuccess: () => setEnding(false) })}
            onClose={() => setEnding(false)}
          >
            <p>What the payer added and is not ordered yet stays on your list and asks you for each price. Prices already held stay held.</p>
          </ConfirmDialog>
        )}
      </Section>
    </section>
  )
}

/** M-13: one neighbour per building collects for the building; the supplier comes to one door. */
export function CaptainSection({ household, captain }: { household: HouseholdPage; captain: CaptainBox }) {
  const start = useStartCaptain()
  const stop = useStopCaptain()
  const [stopping, setStopping] = useState(false)
  if (household.kind === 'business') return null
  const addressNeeded = start.error instanceof ApiError && start.error.code === 'addressNeeded'
  return (
    <Section title="Building captain" hint="One neighbour collects for the whole building and hands each flat its order by their own code. Suppliers come to one door, so bids can be lower.">
      <div className="space-y-3">
        {captain.isCaptain ? (
          <>
            <p>You are the captain of {household.buildingName ?? 'your building'}.</p>
            <div className="flex flex-wrap gap-2">
              <ButtonLink kind="primary" to="/captain">
                Open the captain page
              </ButtonLink>
              <Button onClick={() => setStopping(true)}>Stop being captain</Button>
            </div>
          </>
        ) : captain.captainOfBuilding ? (
          <p>Your building’s captain is {captain.captainOfBuilding}. You can choose “From my captain” as your way above.</p>
        ) : captain.canStart ? (
          <>
            <p>Your building has no captain yet.</p>
            <Button busy={start.isPending} onClick={() => start.mutate()}>
              Become the captain
            </Button>
          </>
        ) : (
          captain.why && <p className="text-muted">{captain.why}</p>
        )}
        <ActionError error={start.error} />
        {addressNeeded && <p className="text-[15px] font-medium text-warn">Add your street, number and flat above, then try again.</p>}
      </div>
      {stopping && (
        <ConfirmDialog
          title="Stop being the captain?"
          confirm="Stop"
          busy={stop.isPending}
          error={stop.error}
          onConfirm={() => stop.mutate(undefined, { onSuccess: () => setStopping(false) })}
          onClose={() => setStopping(false)}
        >
          <p>Deliveries already on their way still come to you; hand them on as before. New orders go to each flat’s own way.</p>
        </ConfirmDialog>
      )}
    </Section>
  )
}
