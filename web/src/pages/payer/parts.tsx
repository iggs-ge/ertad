import { useState } from 'react'
import { useParams } from 'react-router'
import { useFirstPayerRecoveryCode } from '../../api/account'
import { usePayerInvite } from '../../api/payer'
import type { PayerHome } from '../../api/types'
import { fieldError, MoneyField, TextField } from '../../components/forms'
import { ActionError, Actions, Button, Notice, Section } from '../../components/ui'
import { money } from '../../lib/format'

/**
 * M-1: a payer abroad gets no email, so its recovery code is its only way back in. Without one (`recoveryAt` null), its home pages say so and
 * make one here; the shell then shows it once (RecoveryDueNotice) and this notice goes, as the server now has a date.
 */
export function NoRecoveryNotice({ home }: { home: PayerHome | undefined }) {
  const [make, run] = useFirstPayerRecoveryCode()
  if (!home || home.recoveryAt) return null
  return (
    <Notice
      tone="warn"
      title="You have no recovery code"
      actions={
        <Button busy={make.isPending} onClick={run}>
          Make a recovery code
        </Button>
      }
    >
      Without it you cannot get back in if you forget your password.
      <ActionError error={make.error} />
    </Notice>
  )
}

/** The household of a /payer/h/:householdId page. */
export const useHouseholdId = () => Number(useParams().householdId)

/**
 * M-12.2: the month's "sent and saved", as two numbers the server gives. A stat pair, not a chart; the server's sentence says the same
 * facts, so it is not shown beside them (DESIGN 8). Nothing sent yet: one quiet line instead of two zero tiles. Green only for a real saving.
 */
export function MonthLine({ month }: { month: PayerHome['month'] }) {
  if (month.sent === 0 && month.saved === 0)
    return (
      <p className="text-[15px] text-muted">
        Nothing sent this month yet.
      </p>
    )
  return (
    <section aria-label="This month">
      <dl className="flex flex-wrap gap-x-10 gap-y-2">
        <div>
          <dt className="text-sm text-muted">Sent this month</dt>
          <dd className="text-[1.75rem] leading-tight font-semibold tabular-nums">{money(month.sent)}</dd>
        </div>
        <div>
          <dt className="text-sm text-muted">Saved against shop prices</dt>
          <dd className={`text-[1.75rem] leading-tight font-semibold tabular-nums ${month.saved > 0 ? 'text-good' : ''}`}>{money(month.saved)}</dd>
        </div>
      </dl>
    </section>
  )
}

/** M-12.1: the payer invites a household by a member's email (P /payer/invite). The answer is the same for every email, so it tells nothing about who is on Ertad. */
export function InviteHome({ title }: { title: string }) {
  const invite = usePayerInvite()
  const [email, setEmail] = useState('')
  const [limit, setLimit] = useState<number | null>(null)
  return (
    <Section title={title} hint="The family accepts on their Household page. Until then nothing is shared.">
      {invite.data ? (
        <Notice tone="good">{invite.data.text}</Notice>
      ) : (
        <form
          className="max-w-md space-y-4"
          onSubmit={(e) => {
            e.preventDefault()
            if (limit !== null) invite.mutate({ email: email.trim(), limit })
          }}
        >
          <TextField label="Email of someone in the family" type="email" autoComplete="off" required maxLength={254} value={email} onChange={setEmail} error={fieldError(invite.error, 'email')} />
          <div className="max-w-60">
            <MoneyField label="Most you pay in any 30 days" required value={limit} onChange={setLimit} error={fieldError(invite.error, 'limit')} />
          </div>
          <Actions error={invite.error}>
            <Button type="submit" kind="secondary" busy={invite.isPending}>
              Send the invitation
            </Button>
          </Actions>
        </form>
      )}
    </Section>
  )
}
