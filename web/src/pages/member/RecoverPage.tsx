import { useState } from 'react'
import { Link, Navigate, useNavigate } from 'react-router'
import { useRecover } from '../../api/account'
import { ApiError } from '../../api/client'
import { fieldError, TextField } from '../../components/forms'
import { checkPassword } from '../../components/member/AccountFields'
import { RecoveryCodeNotice } from '../../components/RecoveryCode'
import { Actions, Button, linkClass, Page } from '../../components/ui'
import { homeOf, useMe } from '../../layouts/AppShell'
import { time } from '../../lib/format'

/**
 * /recover: "Forgot password" without the admin (PRODUCT.md M-1, TECHNICAL.md 13.1). Email, recovery code and a new password;
 * then the person is signed in, and the new recovery code that replaces the used one is shown once.
 */
export default function RecoverPage() {
  const { user } = useMe()
  const recover = useRecover()
  const navigate = useNavigate()
  const [email, setEmail] = useState('')
  const [code, setCode] = useState('')
  const [password, setPassword] = useState('')

  if (recover.data) {
    const { session, recoveryCode } = recover.data
    return (
      <Page title="Your new password is saved" lead="You are signed in. Your old recovery code is used up; here is your new one." narrow>
        <RecoveryCodeNotice code={recoveryCode} onSaved={() => void navigate(homeOf(session.user?.role ?? 'member'), { replace: true })} />
      </Page>
    )
  }
  if (user) return <Navigate replace to={homeOf(user.role)} />

  const waitUntil = recover.error instanceof ApiError && recover.error.code === 'tooManyTries' ? recover.error.problem?.retryAt : null
  return (
    <Page title="Set a new password" lead="With your email and the recovery code you printed or saved when you made your account." narrow>
      <div className="max-w-md space-y-8">
        <form
          className="space-y-4"
          onSubmit={(e) => {
            e.preventDefault()
            recover.mutate({ email: email.trim(), code: code.trim(), password })
          }}
        >
          <TextField label="Email" type="email" autoComplete="username" required maxLength={254} value={email} onChange={setEmail} error={fieldError(recover.error, 'email')} />
          <TextField
            label="Recovery code"
            autoComplete="one-time-code"
            required
            maxLength={40}
            value={code}
            onChange={setCode}
            error={fieldError(recover.error, 'code')}
            hint="12 characters, like k7Qm-2xTp-9bWe."
          />
          <TextField
            label="New password"
            type="password"
            autoComplete="new-password"
            required
            value={password}
            onChange={setPassword}
            check={checkPassword}
            error={fieldError(recover.error, 'password')}
            hint="At least 10 characters."
          />
          <Actions error={recover.error}>
            {waitUntil && <p className="sm:w-full">You can try again from {time(waitUntil)} on.</p>}
            <Button type="submit" kind="primary" busy={recover.isPending}>
              Save and sign in
            </Button>
          </Actions>
        </form>
        <p>
          No code?{' '}
          <Link to="/sign-in" className={linkClass}>
            Ask for a new link on the sign-in page
          </Link>
          . A member of your household can also make you a password link in Household.
        </p>
      </div>
    </Page>
  )
}
