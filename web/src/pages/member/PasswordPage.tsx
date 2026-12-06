import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { useNewPassword, usePasswordLink } from '../../api/account'
import { ApiError } from '../../api/client'
import { fieldError, TextField } from '../../components/forms'
import { checkPassword } from '../../components/member/AccountFields'
import { Phone } from '../../components/member/parts'
import { Actions, Button, EmptyState, Loaded, Page } from '../../components/ui'

/** /password/:token: PRODUCT.md O-13.3 */
export default function PasswordPage() {
  const { token = '' } = useParams()
  const link = usePasswordLink(token)
  const save = useNewPassword()
  const navigate = useNavigate()
  const [password, setPassword] = useState('')
  const used = [link.error, save.error].some((x) => x instanceof ApiError && x.status === 404)
  return (
    <Page title="Choose a new password" narrow>
      {used ? (
        <EmptyState title="This link no longer works" action={<Phone button />}>
          It works once and for 24 hours. Call us and ask for a new link.
        </EmptyState>
      ) : (
        <Loaded query={link} rows={1}>
          {({ name }) => (
            <form
              className="max-w-md space-y-4"
              onSubmit={(e) => {
                e.preventDefault()
                save.mutate({ token, password }, { onSuccess: () => void navigate('/', { replace: true }) })
              }}
            >
              <p>Hello {name}. After this you are signed in here, and signed out everywhere else.</p>
              <TextField
                label="New password"
                type="password"
                autoComplete="new-password"
                required
                value={password}
                onChange={setPassword}
                check={checkPassword}
                error={fieldError(save.error, 'password')}
                hint="At least 10 characters."
              />
              <Actions error={save.error}>
                <Button type="submit" kind="primary" busy={save.isPending}>
                  Save and sign in
                </Button>
              </Actions>
            </form>
          )}
        </Loaded>
      )}
    </Page>
  )
}
