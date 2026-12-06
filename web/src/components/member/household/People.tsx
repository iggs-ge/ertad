import { useState } from 'react'
import { useInvite, useRemovePerson } from '../../../api/member'
import type { HouseholdPage } from '../../../api/types'
import { dayWithYear, time } from '../../../lib/format'
import { CopyField, QrCode } from '../../share'
import { ActionError, Button, ConfirmDialog, Dialog, RowList, rowClass, Section } from '../../ui'

/** M-10.2 */
export function People({ household }: { household: HouseholdPage }) {
  const invite = useInvite()
  const remove = useRemovePerson()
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
        <RowList>
          {household.persons.map((x) => (
            <li key={x.id} className={`flex items-center justify-between gap-4 ${rowClass}`}>
              <div className="min-w-0">
                <p className="font-semibold break-words">
                  {x.name}
                  {x.isMe && ' (you)'}
                </p>
                <p className="text-[15px] text-muted">
                  Since {dayWithYear(x.since)}
                  {x.isOwner && '. Owner, can remove others'}
                </p>
              </div>
              {x.canRemove && (
                <Button onClick={() => setRemoving(x)}>
                  Remove<span className="sr-only"> {x.name}</span>
                </Button>
              )}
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
