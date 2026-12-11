import { useState } from 'react'
import { useNewRecoveryCode } from '../../api/account'
import { useEndLink, usePayerHome, usePayerRemoveCard, usePayerSaveCard, useSetLimit } from '../../api/payer'
import type { PayerHome } from '../../api/types'
import { MoneyField, fieldError } from '../../components/forms'
import { RecoveryCodeNotice } from '../../components/RecoveryCode'
import { ActionError, Actions, Button, ConfirmDialog, Loaded, Notice, Page, Section, StatusText } from '../../components/ui'
import { dayOf, dayWithYear, money, time } from '../../lib/format'
import { disputeState } from '../../lib/labels'
import { InviteHome } from './parts'

/** /payer/card: PRODUCT.md M-12.1, M-12.5. The foreign test card (with 3-D Secure, test), the limit per home, the payer's own record. */
export default function PayerCardPage() {
  const home = usePayerHome()
  return (
    <Page title="Card and limit" lead="Test payment: no real money." narrow>
      <Loaded query={home}>{(data) => <Content home={data} />}</Loaded>
    </Page>
  )
}

function Content({ home }: { home: PayerHome }) {
  const save = usePayerSaveCard()
  const remove = usePayerRemoveCard()
  const [removing, setRemoving] = useState(false)
  return (
    <div className="space-y-8 lg:space-y-10">
      <Section title="Your card">
        {home.card ? (
          <div className="space-y-3">
            <p className="text-lg font-semibold">
              {home.card.foreign ? 'Foreign test card' : 'Test card'}, saved {dayWithYear(dayOf(home.card.savedAt))}
            </p>
            <p className="text-[15px] text-muted">Prices are held on it, not taken, until the order is placed. Refunds come back to it.</p>
            <Button kind="danger" onClick={() => setRemoving(true)}>
              Remove the card
            </Button>
          </div>
        ) : (
          <div className="space-y-3">
            <p>No saved card. Save one so you can pay for the home in one step; your bank may ask a 3-D Secure check.</p>
            <Button
              kind="primary"
              icon="money"
              busy={save.isPending}
              onClick={() =>
                save.mutate('/payer/card', {
                  onSuccess: (x) => window.location.assign(x.checkoutPath),
                })
              }
            >
              Save a foreign test card
            </Button>
            <ActionError error={save.error} />
          </div>
        )}
      </Section>
      {home.newText && <Notice title="While you are new">{home.newText}</Notice>}
      {/* An ended link (8.9) has no limit to set and nothing to stop. */}
      {home.households
        .filter((x) => !x.ended)
        .map((x) => (
          <Limit key={x.id} household={x} />
        ))}
      <InviteHome title="Pay for another home" />
      <Section title="Your record" hint="Your own, over all homes you pay for. Problems a home reports count on the home, not on you.">
        <div className="space-y-3">
          <p>{home.record.claims === 0 ? 'No claims.' : home.record.claims === 1 ? '1 claim in 90 days.' : `${home.record.claims} claims in 90 days.`}</p>
          {home.record.autosStopped && <Notice tone="warn">{home.record.autosStopped.text}</Notice>}
          {home.record.disputes.map((d, i) => (
            <div key={i}>
              <p className="font-medium">
                {d.householdName}, {d.product}: {disputeState[d.state].label}
              </p>
              <StatusText status={{ tone: disputeState[d.state].tone, text: d.text }} />
              <p className="text-sm text-muted">{time(d.at)}</p>
            </div>
          ))}
        </div>
      </Section>
      <Recovery at={home.recoveryAt ?? null} />
      {removing && (
        <ConfirmDialog
          danger
          title="Remove the card?"
          confirm="Remove the card"
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() => remove.mutate(undefined, { onSuccess: () => setRemoving(false) })}
          onClose={() => setRemoving(false)}
        >
          <p>
            Prices held on it for orders not placed yet are let go, and the homes are asked to pay each of them themselves. Orders already placed go on, and
            their refunds still come back to this card.
          </p>
        </ConfirmDialog>
      )}
    </div>
  )
}

function Limit({ household }: { household: PayerHome['households'][number] }) {
  const set = useSetLimit()
  const end = useEndLink()
  const [limit, setLimit] = useState<number | null>(household.limit)
  const [ending, setEnding] = useState(false)
  return (
    <Section
      title={`Limit for ${household.name}`}
      // M-12.2, v5.2: the server's line names the new-payer cap while it is lower than the limit typed here.
      hint={household.limitText ?? `${money(household.used)} used of ${money(household.limit)} in the last 30 days.`}
    >
      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(e) => {
          e.preventDefault()
          if (limit !== null) set.mutate({ householdId: household.id, limit })
        }}
      >
        <div className="w-48">
          <MoneyField label="Most in any 30 days" required value={limit} onChange={setLimit} error={fieldError(set.error, 'limit')} />
        </div>
        <Actions error={set.error}>
          <Button type="submit" busy={set.isPending}>
            Save the limit
          </Button>
          <Button kind="plain" onClick={() => setEnding(true)}>
            Stop paying for {household.name}
          </Button>
        </Actions>
      </form>
      {ending && (
        <ConfirmDialog
          danger
          title={`Stop paying for ${household.name}?`}
          confirm="Stop paying"
          busy={end.isPending}
          error={end.error}
          onConfirm={() => end.mutate(household.id, { onSuccess: () => setEnding(false) })}
          onClose={() => setEnding(false)}
        >
          <p>
            Prices held on your card for {household.name}’s orders not placed yet are let go, and {household.name} is asked to pay them or say no. Orders
            already placed go on, and their refunds come back to your card. What you added stays on their list.
          </p>
        </ConfirmDialog>
      )}
    </Section>
  )
}

/** M-1: a payer abroad gets no email, so its recovery code is the only way back in. A new one replaces the old one at once; shown once. */
function Recovery({ at }: { at: string | null }) {
  const make = useNewRecoveryCode('payer')
  const [asking, setAsking] = useState(false)
  return (
    <Section title="Recovery code" hint="With your email and this code you set a new password yourself, if you forget it.">
      {make.data ? (
        <RecoveryCodeNotice code={make.data.code} onSaved={() => make.reset()} />
      ) : at ? (
        <div className="space-y-3">
          <p>Your code was made on {dayWithYear(dayOf(at))}. Lost it? Make a new one; the old one stops working at once.</p>
          <Button onClick={() => setAsking(true)}>Make a new recovery code</Button>
        </div>
      ) : (
        // No code yet: nothing to replace, so nothing to confirm (as on the member Household page).
        <div className="space-y-3">
          <p>You have no recovery code yet. Without it you cannot get back in if you forget your password.</p>
          <Button busy={make.isPending} onClick={() => make.mutate()}>
            Make a recovery code
          </Button>
          <ActionError error={make.error} />
        </div>
      )}
      {asking && (
        <ConfirmDialog
          title="Make a new recovery code?"
          confirm="Make a new code"
          busy={make.isPending}
          error={make.error}
          onConfirm={() => make.mutate(undefined, { onSuccess: () => setAsking(false) })}
          onClose={() => setAsking(false)}
        >
          <p>Your old code stops working at once. The new one is shown only once: print it or write it down.</p>
        </ConfirmDialog>
      )}
    </Section>
  )
}
