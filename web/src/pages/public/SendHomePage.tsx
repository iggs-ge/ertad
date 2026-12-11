import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { usePayerInvitation, usePayerSignUp } from '../../api/account'
import { usePayerAccept } from '../../api/payer'
import { ApiError } from '../../api/client'
import { AccountFields, emptyAccount } from '../../components/member/AccountFields'
import { Icon } from '../../components/icons'
import { ActionError, Actions, Button, ButtonLink, EmptyState, linkClass, Loaded, Page, Section } from '../../components/ui'
import { useMe } from '../../layouts/AppShell'
import { time } from '../../lib/format'

/** /send-home: PRODUCT.md M-12.1. Someone abroad signs up to pay for a home in Georgia with their own (foreign test) card. */
export default function SendHomePage() {
  return (
    <Page title="Pay for your family’s shopping at home" lead="You pay with your card from abroad; neighbours in Georgia buy together, so it costs less than in a shop." narrow>
      <div className="space-y-8">
        <ul className="space-y-3">
          {[
            'The family adds what they need. You see their list and pay what they choose, or add things yourself.',
            'You set a limit for 30 days. Nothing is taken above it.',
            'You never see their address or phone, and they never see your card.',
          ].map((x) => (
            <li key={x} className="flex gap-2.5">
              <Icon name="check" className="mt-0.5 text-good" />
              <span>{x}</span>
            </li>
          ))}
        </ul>
        <SignUp token={null} />
      </div>
    </Page>
  )
}

/** /send-home/:token: the household's link (shown to it once); its name and area only. */
export function SendHomeTokenPage() {
  const { token = '' } = useParams()
  const invitation = usePayerInvitation(token)
  const { user } = useMe()
  if (invitation.error instanceof ApiError && invitation.error.status === 404)
    return (
      <Page title="This link no longer works" narrow>
        <EmptyState title="Ask the family for a new link" action={<ButtonLink to="/send-home">Sign up without a link</ButtonLink>}>
          A link works once and for a few days. The family makes a new one in their Household page.
        </EmptyState>
      </Page>
    )
  return (
    <Page title="Pay for a home in Georgia" narrow>
      <Loaded query={invitation}>
        {(x) => (
          <div className="space-y-8">
            <p className="text-lg">
              {x.invitedBy} asks you to pay for <strong className="font-semibold">{x.householdName}</strong> in {x.areaName}. The link works until {time(x.expiresAt)}.
            </p>
            {user ? user.role === 'payer' ? <Accept token={token} householdName={x.householdName} /> : <p>Sign out first: a payer has an account of its own.</p> : <SignUp token={token} />}
          </div>
        )}
      </Loaded>
    </Page>
  )
}

/** A payer that already has an account accepts the household's link (P /payer/accept). */
function Accept({ token, householdName }: { token: string; householdName: string }) {
  const accept = usePayerAccept()
  const navigate = useNavigate()
  return (
    <div className="space-y-3">
      <Button kind="primary" busy={accept.isPending} onClick={() => accept.mutate(token, { onSuccess: () => void navigate('/payer') })}>
        Pay for {householdName}
      </Button>
      <ActionError error={accept.error} />
    </div>
  )
}

function SignUp({ token }: { token: string | null }) {
  const signUp = usePayerSignUp()
  const navigate = useNavigate()
  const [account, setAccount] = useState(emptyAccount)
  return (
    <Section title="Make your payer account">
      <form
        className="max-w-md space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          signUp.mutate({ ...account, name: account.name.trim(), email: account.email.trim(), token }, { onSuccess: () => void navigate('/payer') })
        }}
      >
        <AccountFields value={account} onChange={setAccount} error={signUp.error} />
        <Actions error={signUp.error}>
          <Button type="submit" kind="primary" busy={signUp.isPending}>
            Make my account
          </Button>
        </Actions>
        <p>
          You have an account?{' '}
          <Link to={`/sign-in?to=${encodeURIComponent(token ? `/send-home/${token}` : '/payer')}`} className={linkClass}>
            Sign in
          </Link>
        </p>
      </form>
    </Section>
  )
}
