import { useState, type FormEvent } from 'react'
import { useMakePasswordLink } from '../../api/admin'
import { time } from '../../lib/format'
import { TextField, fieldError } from '../forms'
import { CopyField } from '../share'
import { Actions, Button, Dialog, Notice } from '../ui'

/** A-8: a one-time password link for a member or a supplier. The admin passes it on; it is shown once. */
export function PasswordLinkDialog({ email: asked = '', onClose }: { email?: string; onClose: () => void }) {
  const make = useMakePasswordLink()
  const [email, setEmail] = useState(asked)
  function submit(e: FormEvent) {
    e.preventDefault()
    make.mutate(email.trim())
  }
  return (
    <Dialog title="Password link" onClose={onClose}>
      {make.data ? (
        <div className="space-y-4">
          <CopyField label="Link for a new password" value={`${window.location.origin}${make.data.path}`} />
          <Notice tone="warn">Shown only now. It works once, until {time(make.data.expiresAt)}, and only on this PC.</Notice>
          <Actions>
            <Button kind="primary" onClick={onClose}>
              Done
            </Button>
          </Actions>
        </div>
      ) : (
        <form onSubmit={submit} className="space-y-4">
          <TextField label="Email of the member or supplier" type="email" required maxLength={254} value={email} onChange={setEmail} error={fieldError(make.error, 'email')} />
          <Actions error={make.error}>
            <Button type="submit" kind="primary" busy={make.isPending}>
              Make the link
            </Button>
            <Button onClick={onClose}>Back</Button>
          </Actions>
        </form>
      )}
    </Dialog>
  )
}
