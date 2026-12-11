import { useState } from 'react'
import { ApiError } from '../../../api/client'
import { useChangeHousehold } from '../../../api/member'
import type { HouseholdPage, Way } from '../../../api/types'
import { AddressFields, addressDraftOf, addressInputOf, Checkbox, fieldError, NumberField, Segmented, TextField } from '../../forms'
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
  const [address, setAddress] = useState(addressDraftOf(household.address))
  const [phone, setPhone] = useState(household.phone ?? '')
  const [company, setCompany] = useState(household.company ?? { name: '', code: '', usualOrder: '' })
  const business = household.kind === 'business'
  const home = prefers === 'door' || prefers === 'captain'
  // `?.`: an older server sends no captain box (v5).
  const captain = household.captain?.captainOfBuilding ?? null
  // A company ID in use or a wrong company field is said once, under its field, not again above Save.
  const codeInUse = save.error instanceof ApiError && save.error.code === 'companyCodeInUse' ? (save.error.problem?.detail ?? undefined) : undefined
  const errorFields = save.error instanceof ApiError ? Object.keys(save.error.problem?.errors ?? {}) : []
  const atCompany = codeInUse !== undefined || (errorFields.length > 0 && errorFields.every((x) => x.startsWith('company.')))
  return (
    <form
      className="space-y-8 lg:space-y-10"
      onSubmit={(e) => {
        e.preventDefault()
        if (people === null) return
        save.mutate(
          {
            name: name.trim(),
            people: business ? 1 : people,
            hasBaby,
            hasPets,
            prefers,
            address: addressInputOf(address),
            phone: phone.trim() || null,
            company: business ? { name: company.name.trim(), code: company.code.trim(), usualOrder: company.usualOrder.trim() } : null,
          },
          { onSuccess: () => toast({ text: business ? 'Your business is saved.' : 'Your household is saved.' }) },
        )
      }}
    >
      <Section title={business ? 'Your business' : 'Your home'}>
        <div className="max-w-md space-y-4">
          <TextField label={business ? 'Name in Ertad' : 'Name of the household'} required maxLength={80} value={name} onChange={setName} error={fieldError(save.error, 'name')} />
          {business ? (
            <>
              <TextField label="Company name" required maxLength={80} value={company.name} onChange={(x) => setCompany({ ...company, name: x })} error={fieldError(save.error, 'company.name')} />
              <TextField
                label="Company ID"
                required
                inputMode="numeric"
                maxLength={9}
                value={company.code}
                onChange={(x) => setCompany({ ...company, code: x })}
                error={codeInUse ?? fieldError(save.error, 'company.code')}
                hint="9 digits. Suppliers write it on your invoice."
              />
              <TextField
                label="Usual order"
                maxLength={200}
                value={company.usualOrder}
                onChange={(x) => setCompany({ ...company, usualOrder: x })}
                error={fieldError(save.error, 'company.usualOrder')}
                hint="For example: about 20 l milk and 25 kg flour a week."
              />
            </>
          ) : (
            <>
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
            </>
          )}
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
              { value: 'pickup', label: 'Pickup' },
              ...(captain && !household.isCaptain ? [{ value: 'captain' as const, label: 'From my captain' }] : []),
            ]}
          />
          <p className="text-[15px] text-muted">
            {prefers === 'captain'
              ? `${captain} collects for the building; you get it from them with your own code.`
              : home
                ? 'The supplier brings it in the time window of its bid.'
                : 'You collect it at the pickup point that the winning supplier names.'}
          </p>
          <AddressFields
            required={home}
            value={address}
            onChange={setAddress}
            error={(field) => fieldError(save.error, field)}
            hint={household.addressText && !household.address ? `Saved before as: ${household.addressText}. Add street and number.` : 'Only the supplier of your order sees it. Services and captains need the flat.'}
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
        <Actions error={atCompany ? null : save.error}>
          <Button type="submit" kind="primary" busy={save.isPending}>
            Save
          </Button>
        </Actions>
      </Section>
    </form>
  )
}
