import { useState } from 'react'
import { useChangeHousehold } from '../../../api/member'
import type { HouseholdPage, Way } from '../../../api/types'
import { Checkbox, fieldError, NumberField, Segmented, TextArea, TextField } from '../../forms'
import { useToast } from '../../toast'
import { Actions, Button, Section } from '../../ui'

/** M-10.1 */
export function HomeForm({ household }: { household: HouseholdPage }) {
  const save = useChangeHousehold()
  const toast = useToast()
  const [name, setName] = useState(household.name)
  const [people, setPeople] = useState<number | null>(household.people)
  const [hasBaby, setHasBaby] = useState(household.hasBaby)
  const [hasPets, setHasPets] = useState(household.hasPets)
  const [prefers, setPrefers] = useState<Way>(household.prefers)
  const [address, setAddress] = useState(household.address ?? '')
  const [phone, setPhone] = useState(household.phone ?? '')
  const home = prefers === 'door'
  return (
    <form
      className="space-y-8 lg:space-y-10"
      onSubmit={(e) => {
        e.preventDefault()
        if (people === null) return
        save.mutate(
          { name: name.trim(), people, hasBaby, hasPets, prefers, address: address.trim() || null, phone: phone.trim() || null },
          { onSuccess: () => toast({ text: 'Your household is saved.' }) },
        )
      }}
    >
      <Section title="Your home">
        <div className="max-w-md space-y-4">
          <TextField label="Name of the household" required maxLength={80} value={name} onChange={setName} error={fieldError(save.error, 'name')} />
          <div className="max-w-40">
            <NumberField label="People" required decimals={0} min={1} max={8} value={people} onChange={setPeople} error={fieldError(save.error, 'people')} />
          </div>
          <div>
            <Checkbox checked={hasBaby} onChange={setHasBaby}>
              A baby
            </Checkbox>
            <Checkbox checked={hasPets} onChange={setHasPets}>
              Pets
            </Checkbox>
          </div>
        </div>
      </Section>
      <Section title="How you like to get your orders" hint="Used when the supplier offers it. You can choose the other way when you pay.">
        <div className="max-w-md space-y-4">
          <Segmented
            label="How"
            value={prefers}
            onChange={setPrefers}
            options={[
              { value: 'door', label: 'To the door' },
              { value: 'pickup', label: 'Pickup at the supplier' },
            ]}
          />
          <p className="text-[15px] text-muted">{home ? 'The supplier brings it in the time window of its bid.' : 'You collect it at the pickup point that the winning supplier names.'}</p>
          <TextArea
            label={home ? 'Address' : 'Address (optional)'}
            rows={2}
            maxLength={300}
            required={home}
            value={address}
            onChange={setAddress}
            error={fieldError(save.error, 'address')}
            hint={home ? 'Only the supplier of your order sees it.' : 'Needed for delivery to the door.'}
          />
          <TextField
            label={home ? 'Phone' : 'Phone (optional)'}
            type="tel"
            autoComplete="tel"
            maxLength={30}
            required={home}
            value={phone}
            onChange={setPhone}
            error={fieldError(save.error, 'phone')}
          />
        </div>
        <Actions error={save.error}>
          <Button type="submit" kind="primary" busy={save.isPending}>
            Save
          </Button>
        </Actions>
      </Section>
    </form>
  )
}
