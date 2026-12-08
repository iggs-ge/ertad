import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { useAcceptInvitation, useInvitation, useJoinHousehold } from '../../api/account'
import { ApiError } from '../../api/client'
import type { InvitationView } from '../../api/types'
import { AccountFields, emptyAccount } from '../../components/member/AccountFields'
import { useHomeWithCode } from '../../components/member/RecoveryOnHome'
import { Actions, Button, ButtonLink, EmptyState, linkClass, Loaded, Notice, Page, Section } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { time } from '../../lib/format'

/** /join/:token: PRODUCT.md M-10.10, M-10.3 */
export default function JoinPage() {
  const { token = '' } = useParams()
  const invitation = useInvitation(token)
  const gone = invitation.error instanceof ApiError && invitation.error.status === 404
  return (
    <Page title={invitation.data ? `Join ${invitation.data.householdName}` : 'Join a household'} narrow>
      {gone ? (
        <EmptyState title="This link no longer works" action={<ButtonLink to="/">Go to the start</ButtonLink>}>
          Ask for a new link. An invitation works once and for 7 days.
        </EmptyState>
      ) : (
        <Loaded query={invitation}>{(data) => <Invitation invitation={data} token={token} />}</Loaded>
      )}
    </Page>
  )
}

function Invitation({ invitation, token }: { invitation: InvitationView; token: string }) {
  const { user } = useMe()
  const { householdName, invitedBy, leaving } = invitation
  if (invitation.alreadyMember) {
    return (
      <EmptyState title={`You are already in ${householdName}`} action={<ButtonLink kind="primary" to="/">Go to Home</ButtonLink>} />
    )
  }
  return (
    <div className="space-y-8">
      <div className="space-y-3">
        <p className="text-lg">
          {invitedBy} invites you to {householdName}. You buy together and see the same things:
        </p>
        <ul className="list-disc space-y-1 pl-5">
          {invitation.shared.map((x) => (
            <li key={x}>{x}</li>
          ))}
        </ul>
        <p className="text-muted">This link works until {time(invitation.expiresAt)}.</p>
      </div>
      {user && user.role !== 'member' ? (
        <Notice>A supplier or admin account does not belong to a household. Sign out to join as a member.</Notice>
      ) : user ? (
        <Accept token={token} householdName={householdName} leaving={leaving} />
      ) : (
        <NewPerson token={token} />
      )}
    </div>
  )
}

/** The invitation is used up now, so its page goes away at once and takes the callbacks of the mutation with it. The promise stays. */
function useGoHome() {
  const navigate = useNavigate()
  return () => void navigate('/', { replace: true })
}

function Accept({ token, householdName, leaving }: { token: string; householdName: string; leaving: InvitationView['leaving'] }) {
  const accept = useAcceptInvitation()
  const home = useGoHome()
  if (leaving?.refused) {
    return (
      <Notice tone="warn" title={`You cannot leave ${leaving.householdName} now`}>
        {leaving.refused}
      </Notice>
    )
  }
  return (
    <div>
      {leaving && (
        <Notice tone="warn" title={`You leave ${leaving.householdName}`}>
          <ul className="space-y-1">
            {leaving.texts.map((x) => (
              <li key={x}>{x}</li>
            ))}
          </ul>
        </Notice>
      )}
      <Actions error={accept.error}>
        <Button kind="primary" busy={accept.isPending} onClick={() => void accept.mutateAsync({ token }).then(home, () => {})}>
          {leaving ? `Leave ${leaving.householdName} and join ${householdName}` : 'Join this household'}
        </Button>
        <ButtonLink to="/">Not now</ButtonLink>
      </Actions>
    </div>
  )
}

function NewPerson({ token }: { token: string }) {
  const join = useJoinHousehold()
  const showRecoveryCode = useHomeWithCode()
  const [account, setAccount] = useState(emptyAccount)
  return (
    <Section title="Join this household">
      <div className="max-w-md space-y-6">
        <form
          className="space-y-4"
          onSubmit={(e) => {
            e.preventDefault()
            // A new account: Home shows its recovery code once (M-1).
            void join.mutateAsync({ token, ...account, name: account.name.trim(), email: account.email.trim() }).then((x) => showRecoveryCode(x.recoveryCode), () => {})
          }}
        >
          <AccountFields value={account} onChange={setAccount} error={join.error} />
          <Actions error={join.error}>
            <Button type="submit" kind="primary" busy={join.isPending}>
              Join this household
            </Button>
          </Actions>
        </form>
        <p>
          You have an account?{' '}
          <Link to={`/sign-in?to=${encodeURIComponent(`/join/${token}`)}`} className={linkClass}>
            Sign in
          </Link>
        </p>
      </div>
    </Section>
  )
}
