import { useState } from 'react'
import { Link, Navigate, useSearchParams } from 'react-router'
import { useDemoSignIn, useForgotPassword, useSignIn } from '../../api/account'
import { ApiError } from '../../api/client'
import { fieldError, TextField } from '../../components/forms'
import { ActionError, Actions, Button, linkClass, Notice, Page, Section } from '../../components/ui'
import type { DemoPerson } from '../../api/types'
import { homeOf, useMe } from '../../layouts/AppShell'
import { time } from '../../lib/format'
import { wayBack } from '../../components/member/wayBack'

const demoNames: Record<DemoPerson, string> = {
  nino: 'Nino, a member',
  keti: 'Keti, a new neighbour',
  eka: 'Eka, a building captain',
  dato: 'Dato, paying from abroad',
  tamar: 'Tamar, paid for from abroad',
  whiteCow: 'White Cow Dairy, a supplier',
  cafe: 'Corner Cafe, a small business',
  office: 'Hill Office, a business counted as maybe',
  kartli: 'Kartli Fields, a supplier',
  warmHome: 'Warm Home Service, visits at home',
  mountainRoot: 'Mountain Root, Pro supplier: demand ahead',
  admin: 'Admin',
}

/** /sign-in?to=: PRODUCT.md M-1.6 to M-1.8, D-1 */
export default function SignInPage() {
  const { user, demo } = useMe()
  const [params] = useSearchParams()
  const to = wayBack(params)
  const signIn = useSignIn()
  const demoSignIn = useDemoSignIn()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')

  // Also directly after signing in: the session is new, and the person goes where the link pointed.
  if (user) return <Navigate replace to={to ?? homeOf(user.role)} />

  const waitUntil = signIn.error instanceof ApiError && signIn.error.code === 'tooManyTries' ? signIn.error.problem?.retryAt : null
  return (
    <Page title="Sign in" narrow>
      <div className="max-w-md space-y-8">
        <form
          className="space-y-4"
          onSubmit={(e) => {
            e.preventDefault()
            signIn.mutate({ email: email.trim(), password })
          }}
        >
          <TextField label="Email" type="email" autoComplete="username" required maxLength={254} value={email} onChange={setEmail} error={fieldError(signIn.error, 'email')} />
          <TextField
            label="Password"
            type="password"
            autoComplete="current-password"
            required
            value={password}
            onChange={setPassword}
            error={fieldError(signIn.error, 'password')}
          />
          <Actions error={signIn.error}>
            {waitUntil && <p className="sm:w-full">You can try again from {time(waitUntil)} on.</p>}
            <Button type="submit" kind="primary" busy={signIn.isPending}>
              Sign in
            </Button>
          </Actions>
        </form>
        <p>
          New here?{' '}
          <Link to={to ? `/start?to=${encodeURIComponent(to)}` : '/start'} className={linkClass}>
            Make an account
          </Link>
        </p>
        <p>
          Sell to households?{' '}
          <Link to="/sell" className={linkClass}>
            Sign up as a supplier
          </Link>
        </p>
        <p>
          Living abroad?{' '}
          <Link to="/send-home" className={linkClass}>
            Pay for a home in Georgia
          </Link>
        </p>
        <Forgot />
        {demo && (
          <Section title="Look around in the demo" hint="One tap, no password. All people are made up.">
            <div className="flex flex-wrap gap-2">
              {demo.people.map((x) => (
                <Button key={x} disabled={demoSignIn.isPending} onClick={() => demoSignIn.mutate({ as: x })}>
                  {demoNames[x]}
                </Button>
              ))}
            </div>
            <div className="mt-3">
              <ActionError error={demoSignIn.error} />
            </div>
          </Section>
        )}
      </div>
    </Page>
  )
}

/** M-1: with the recovery code on /recover; "I have no code" always gets the same sentence, also for an unknown email. */
function Forgot() {
  const forgot = useForgotPassword()
  const [email, setEmail] = useState('')
  return (
    <details>
      <summary className="flex min-h-11 cursor-pointer items-center font-medium text-accent hover:underline">Forgot your password</summary>
      <p className="mt-2">
        <Link to="/recover" className={linkClass}>
          Set a new password with your recovery code
        </Link>
      </p>
      <p className="mt-3 font-medium">I have no code</p>
      {forgot.data ? (
        <div role="status" className="mt-2">
          <Notice tone="good">{forgot.data.text}</Notice>
        </div>
      ) : (
        <form
          className="mt-2 space-y-3"
          onSubmit={(e) => {
            e.preventDefault()
            forgot.mutate(email.trim())
          }}
        >
          <TextField label="Your email" type="email" autoComplete="username" required maxLength={254} value={email} onChange={setEmail} error={fieldError(forgot.error, 'email')} />
          <Actions error={forgot.error}>
            <Button type="submit" busy={forgot.isPending}>
              Ask for a new link
            </Button>
          </Actions>
        </form>
      )}
    </details>
  )
}
