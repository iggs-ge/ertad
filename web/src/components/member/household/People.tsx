import { useState } from 'react'
import { useInvite, usePasswordLinkFor, useRemovePerson } from '../../../api/member'
import type { HouseholdPage } from '../../../api/types'
import { dayWithYear, time } from '../../../lib/format'
import { CopyField, QrCode } from '../../share'
import { ActionError, Button, ConfirmDialog, Dialog, RowList, rowClass, Section } from '../../ui'

/** M-10.2 */
export function People({ household }: { household: HouseholdPage }) {
  const invite = useInvite()
  const remove = useRemovePerson()
  const passwordLink = usePasswordLinkFor()
  const [linkFor, setLinkFor] = useState<HouseholdPage['persons'][number] | null>(null)
  const [removing, setRemoving] = useState<HouseholdPage['persons'][number] | null>(null)
  const link = invite.data && window.location.origin + invite.data.path
  return (
    <Section
      title="People"
      actions={
        <Button icon="plus" busy={invite.isPending} onClick={() => invite.mutate()}>
          Invite a person
        </Button>
      }
    >
      <div className="space-y-3">
        <ActionError error={invite.error} />
        <ActionError error={passwordLink.error} />
        <RowList>
          {household.persons.map((x) => (
            <li key={x.id} className={`flex flex-wrap items-center justify-between gap-x-4 gap-y-2 ${rowClass}`}>
              <div className="min-w-0">
                <p className="font-semibold wrap-anywhere">
                  {x.name}
                  {x.isMe && ' (you)'}
                </p>
                <p className="text-[15px] text-muted">
                  Since {dayWithYear(x.since)}
                  {x.isOwner && '. Owner, can remove others'}
                </p>
              </div>
              <div className="flex flex-wrap justify-end gap-2">
                {/* M-1: a member who forgot the password and the recovery code gets a link from another member of the household. */}
                {x.canMakeLink && (
                  <Button
                    busy={passwordLink.isPending && passwordLink.variables === x.id}
                    onClick={() => passwordLink.mutate(x.id, { onSuccess: () => setLinkFor(x) })}
                  >
                    Password link<span className="sr-only"> for {x.name}</span>
                  </Button>
                )}
                {x.canRemove && (
                  <Button onClick={() => setRemoving(x)}>
                    Remove<span className="sr-only"> {x.name}</span>
                  </Button>
                )}
              </div>
            </li>
          ))}
        </RowList>
      </div>
      {invite.data && link && (
        <Dialog title="Invite a person" onClose={() => invite.reset()}>
          <div className="space-y-5">
            <p>
              Who opens this link can join {household.name}. It works once, until {time(invite.data.expiresAt)}, and only on this PC. We show it only now.
            </p>
            <CopyField label="Link" value={link} />
            <QrCode value={link} label="QR code of the invitation" className="mx-auto size-48" />
          </div>
        </Dialog>
      )}
      {linkFor && passwordLink.data && (
        <Dialog
          title={`A new password for ${linkFor.name}`}
          onClose={() => {
            setLinkFor(null)
            passwordLink.reset()
          }}
        >
          <div className="space-y-5">
            <p>
              Give this link to {linkFor.name}. It sets a new password once, until {time(passwordLink.data.expiresAt)}, and only on this PC. We show it only now.
            </p>
            <CopyField label="Link" value={window.location.origin + passwordLink.data.path} />
          </div>
        </Dialog>
      )}
      {removing && (
        <ConfirmDialog
          danger
          title={`Remove ${removing.name}?`}
          confirm={`Remove ${removing.name}`}
          busy={remove.isPending}
          error={remove.error}
          onConfirm={() => remove.mutate(removing.id, { onSuccess: () => setRemoving(null) })}
          onClose={() => setRemoving(null)}
        >
          <p>{removing.name} no longer sees this household. Wishes, subscriptions, orders and credit stay here.</p>
        </ConfirmDialog>
      )}
    </Section>
  )
}
