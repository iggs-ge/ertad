import { fieldError, TextField } from '../forms'

export interface AccountInput {
  name: string
  email: string
  password: string
}

export const emptyAccount: AccountInput = { name: '', email: '', password: '' }

export const checkPassword = (value: string) => (value.length < 10 ? 'At least 10 characters.' : '')

/** Name, email and a new password: sign-up, and joining a household. */
export function AccountFields({ value, onChange, error }: { value: AccountInput; onChange: (value: AccountInput) => void; error: unknown }) {
  return (
    <>
      <TextField
        label="Your first name"
        autoComplete="given-name"
        required
        maxLength={80}
        value={value.name}
        onChange={(name) => onChange({ ...value, name })}
        error={fieldError(error, 'name')}
      />
      <TextField
        label="Email"
        type="email"
        autoComplete="email"
        required
        maxLength={254}
        value={value.email}
        onChange={(email) => onChange({ ...value, email })}
        check={(x) => (/^\S+@\S+$/.test(x.trim()) ? '' : 'Please write an email address, like nino@example.com.')}
        error={fieldError(error, 'email')}
        hint="Only to sign in. We send no email."
      />
      <TextField
        label="Password"
        type="password"
        autoComplete="new-password"
        required
        maxLength={200}
        value={value.password}
        onChange={(password) => onChange({ ...value, password })}
        check={checkPassword}
        error={fieldError(error, 'password')}
        hint="At least 10 characters."
      />
    </>
  )
}
