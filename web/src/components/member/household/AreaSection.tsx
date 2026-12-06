import { useState } from 'react'
import { useAreas } from '../../../api/account'
import { useAreaChange, useChangeArea } from '../../../api/member'
import type { AreaChange, HouseholdPage } from '../../../api/types'
import { day } from '../../../lib/format'
import { SelectField } from '../../forms'
import { useToast } from '../../toast'
import { Actions, Button, Dialog, Loaded, Notice, Section } from '../../ui'

export function AreaSection({ household }: { household: HouseholdPage }) {
  const [open, setOpen] = useState(false)
  return (
    <Section title="Area" actions={<Button onClick={() => setOpen(true)}>Change area</Button>}>
      <p>
        {household.areaName}. Deliveries come on the delivery day of the area, the next one is {day(household.area.nextDeliveryDay)}.
      </p>
      {open && <AreaDialog household={household} onClose={() => setOpen(false)} />}
    </Section>
  )
}

/** Before saving it says what happens (M-10.4). */
function AreaDialog({ household, onClose }: { household: HouseholdPage; onClose: () => void }) {
  const areas = useAreas()
  const [id, setId] = useState('')
  const areaId = id ? Number(id) : null
  const effect = useAreaChange(areaId)
  const change = useChangeArea()
  const toast = useToast()
  const chosen = areas.data?.find((x) => x.id === areaId)
  return (
    <Dialog title="Change area" onClose={onClose}>
      <div className="space-y-5">
        <Loaded query={areas} rows={1}>
          {(all) => {
            const others = all.filter((x) => x.id !== household.areaId)
            if (others.length === 0) return <p>Ertad works only in {household.areaName} now.</p>
            return (
              <SelectField
                label="New area"
                value={id}
                onChange={setId}
                options={[{ value: '', label: 'Please choose' }, ...others.map((x) => ({ value: String(x.id), label: x.name }))]}
              />
            )
          }}
        </Loaded>
        {areaId !== null && (
          <div aria-live="polite">
            <Loaded query={effect} rows={1}>
              {(x) => <ChangeEffect effect={x} />}
            </Loaded>
          </div>
        )}
      </div>
      <Actions error={change.error}>
        {areaId !== null && effect.data && !effect.data.refused && (
          <Button
            kind="primary"
            busy={change.isPending}
            onClick={() =>
              change.mutate(areaId, {
                onSuccess: (now) => {
                  toast({ text: `Your area is ${now.areaName}.` })
                  onClose()
                },
              })
            }
          >
            Change to {chosen?.name}
          </Button>
        )}
        <Button onClick={onClose}>Back</Button>
      </Actions>
    </Dialog>
  )
}

function ChangeEffect({ effect }: { effect: AreaChange }) {
  if (effect.refused) {
    return (
      <Notice tone="warn" title="Not possible now">
        {effect.refused}
      </Notice>
    )
  }
  return (
    <div className="space-y-4">
      <ul className="list-disc space-y-1 pl-5">
        {effect.texts.map((x) => (
          <li key={x}>{x}</li>
        ))}
      </ul>
      {effect.subscriptions.length > 0 && (
        <div>
          <p className="font-medium">Next delivery of your subscriptions</p>
          <ul className="mt-1 space-y-2">
            {effect.subscriptions.map((x) => (
              <li key={x.id}>
                {x.name}: {x.newDay ? day(x.newDay) : 'none now'}
                {x.oldDay && x.oldDay !== x.newDay && `, until now ${day(x.oldDay)}`}
                {x.ordered.length > 0 && <span className="block text-[15px] text-muted">Already ordered: {x.ordered.join(', ')}</span>}
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  )
}
