import { useState } from 'react'
import { useDeleteAccount, useDeleteEffect } from '../../../api/member'
import { useMe } from '../../../layouts/AppShell'
import { Actions, Button, Dialog, Loaded, Notice, Section } from '../../ui'

/** M-10.5 */
export function DeleteAccount() {
  const { user } = useMe()
  const [open, setOpen] = useState(false)
  const effect = useDeleteEffect(open)
  const remove = useDeleteAccount()
  return (
    <Section title="Delete my account" hint="We erase your name, email, phone and address. Numbers of past orders stay, without you.">
      <Button kind="danger" onClick={() => setOpen(true)}>
        Delete my account
      </Button>
      {open && (
        <Dialog title={`Delete the account of ${user?.name}?`} onClose={() => setOpen(false)}>
          <Loaded query={effect} rows={1}>
            {({ refused, texts }) => (
              <>
                {refused ? (
                  <Notice tone="warn" title="Not possible now">
                    {refused}
                  </Notice>
                ) : (
                  <ul className="list-disc space-y-1 pl-5">
                    {texts.map((x) => (
                      <li key={x}>{x}</li>
                    ))}
                  </ul>
                )}
                <Actions error={remove.error}>
                  {!refused && (
                    // A new load, because the gate of this page would send a person without an account to "Sign in".
                    <Button kind="danger" busy={remove.isPending} onClick={() => void remove.mutateAsync().then(() => window.location.replace('/'), () => {})}>
                      Delete my account
                    </Button>
                  )}
                  <Button onClick={() => setOpen(false)}>Back</Button>
                </Actions>
              </>
            )}
          </Loaded>
        </Dialog>
      )}
    </Section>
  )
}
