import { useState } from 'react'
import { ApiError } from '../../../api/client'
import { useAcceptPayer, useEndPayer, usePayerToken, useStartCaptain, useStopCaptain } from '../../../api/member'
import type { CaptainBox, HouseholdPage, PayerBox } from '../../../api/types'
import { MoneyField } from '../../forms'
import { CopyField } from '../../share'
import { ActionError, Actions, Button, ButtonLink, ConfirmDialog, Notice, Section } from '../../ui'
import { hours, time } from '../../../lib/format'
import { useMe } from '../../../layouts/AppShell'

/**
 * M-12, 14.5: someone abroad pays for this household's orders. The household makes a link (shown once) with an optional monthly limit,
 * accepts a payer who invited itself, or ends the link. The payer never sees the address, phone or members.
 */
export function PayerSection({ payer }: { payer: PayerBox }) {
  const { link, canInvite, ended } = payer
  const token = usePayerToken()
  const accept = useAcceptPayer()
  const end = useEndPayer()
  const [limit, setLimit] = useState<number | null>(null)
  const [ending, setEnding] = useState(false)
  // A link nobody accepted yet: ending it only withdraws the invitation (nothing was shared or held on a payer's card).
  const waiting = link?.state === 'invited'
  // A payer's own offer is declined; the household's own link is withdrawn.
  const offer = waiting && link.canAccept
  return (
    <section id="payer" className="scroll-mt-20">
      <Section
        title="Someone abroad pays"
        hint="A relative abroad pays your orders with their own card. They see your list, orders and savings, never your address, phone or members."
      >
        <div className="space-y-4">
          {/* 8.9: a link that ended in the last 30 days says so above the form for a new one. */}
          {ended && !link && <Notice title="The link ended">{ended}</Notice>}
          {link && (
            <Notice tone={link.state === 'active' ? 'good' : 'neutral'} title={link.payerName ?? undefined}>
              {link.text}
            </Notice>
          )}
          {link?.canAccept && (
            <Button kind="primary" busy={accept.isPending} onClick={() => accept.mutate(link.id)}>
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
            // v5.2: the server sends canInvite false while a link waits, so no second link is made.
            canInvite && (
              <form
                className="space-y-3"
                onSubmit={(e) => {
                  e.preventDefault()
                  token.mutate(limit)
                }}
              >
                <div className="max-w-60">
                  <MoneyField label="Most they pay in 30 days (optional)" value={limit} onChange={setLimit} hint="The payer can change it later." />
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
            <Button kind={waiting ? 'secondary' : 'danger'} onClick={() => setEnding(true)}>
              {offer ? 'Decline the offer' : waiting ? 'Withdraw the invitation' : 'End the link'}
            </Button>
          )}
        </div>
        {ending && (
          <ConfirmDialog
            danger={!waiting}
            title={offer ? `Decline ${link.payerName ?? 'the payer'}’s offer?` : waiting ? 'Withdraw the invitation?' : 'End the payer’s link?'}
            confirm={offer ? 'Decline' : waiting ? 'Withdraw it' : 'End the link'}
            busy={end.isPending}
            error={end.error}
            onConfirm={() =>
              end.mutate(undefined, {
                onSuccess: () => setEnding(false),
              })
            }
            onClose={() => setEnding(false)}
          >
            {waiting ? (
              <p>
                {offer ? 'Nothing was shared yet' : 'The link stops working. Nobody accepted it yet, so nothing was shared'}, and nothing is held on anyone’s
                card. You can make a new link afterwards.
              </p>
            ) : (
              <p>
                Prices held on their card for orders not placed yet are let go. Those rows ask you to pay or say no by their usual deadline; nothing is taken
                from your card unless you pay. Orders already placed go on, and their refunds go to the payer’s card. What the payer added stays on your list.
              </p>
            )}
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
  const [starting, setStarting] = useState(false)
  const { terms } = useMe()
  if (household.kind === 'business') return null
  // The server's own words for a building are 'number street' (Addresses.BuildingName); the household page may not send buildingName.
  const building = household.buildingName ?? (household.address ? `${household.address.number} ${household.address.street}` : null)
  const addressNeeded = start.error instanceof ApiError && start.error.code === 'addressNeeded'
  return (
    <Section
      title="Building captain"
      hint="One neighbour collects for the whole building and hands each flat its order by their own code. Suppliers come to one door, so bids can be lower."
    >
      <div className="space-y-3">
        {captain.isCaptain ? (
          <>
            <p>You are the captain of {building ?? 'your building'}.</p>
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
            <p>{building ?? 'Your building'} has no captain yet. The captain gets Plus free for a period when enough neighbours collect by their own code.</p>
            <Button onClick={() => setStarting(true)}>Be the captain of {building ?? 'your building'}</Button>
          </>
        ) : (
          captain.why && <p className="text-muted">{captain.why}</p>
        )}
        <ActionError error={start.error} />
        {addressNeeded && <p className="text-[15px] font-medium text-warn">Add your street, number and flat above, then try again.</p>}
      </div>
      {starting && (
        <ConfirmDialog
          title={`Be the captain of ${building ?? 'your building'}?`}
          confirm="Start"
          busy={start.isPending}
          error={start.error}
          onConfirm={() => start.mutate(undefined, { onSuccess: () => setStarting(false) })}
          onClose={() => setStarting(false)}
        >
          <ul className="list-disc space-y-1.5 pl-5">
            <li>Suppliers bring your neighbours’ orders to your door, in their window.</li>
            <li>Check each flat’s amount before you give the supplier your captain code. Say then if something is short.</li>
            <li>Hand each order on within {hours(terms.handOnHours)}: the neighbour tells you their own code and you type it.</li>
            <li>
              If a neighbour says “I did not get it” or “missing” after your code, it counts on your record, not the supplier’s. Claims from 2 neighbours in 90
              days end the role, and so do 2 deliveries in which no neighbour gave a code, or 2 in which you were not at home twice.
            </li>
            <li>You see only flat, product and amount, never a neighbour’s name or phone.</li>
          </ul>
          <p>You can stop with one tap. Deliveries already ordered still come to you.</p>
        </ConfirmDialog>
      )}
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
