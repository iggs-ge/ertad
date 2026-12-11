import { useState } from 'react'
import { ApiError } from '../../api/client'
import { useChangeHousehold, useHousehold } from '../../api/member'
import { AddressFields, addressDraftOf, addressInputOf, fieldError, TextField } from '../forms'
import { Actions, Button, Notice } from '../ui'

/** True when the server refused because a service needs the household's street, number and flat (409 `addressNeeded`, TECHNICAL 8.11). */
export const isAddressNeeded = (error: unknown) => error instanceof ApiError && error.code === 'addressNeeded'

/**
 * A service groups by building or street, so its wish needs the address as fields (M-10.1). The web opens them in place (12.2):
 * the household is saved with the address, then `onSaved` sends the refused step again. Everything else of the household stays as it is.
 * A household whose way is the door (or its captain) needs a phone with an address (13, `invalid` otherwise), so a missing phone is asked here too.
 * No form of its own: it stands inside the Join dialog's and the list's forms (a form in a form is not allowed), so it saves by its button.
 */
export function AddressNeeded({ error, onSaved, busy = false }: { error: unknown; onSaved: () => void; busy?: boolean }) {
  const household = useHousehold().data
  const save = useChangeHousehold()
  const [address, setAddress] = useState(() => addressDraftOf(household?.address ?? null))
  const [phone, setPhone] = useState('')
  const [tried, setTried] = useState(false)
  const detail = error instanceof ApiError ? error.problem?.detail : null
  const askPhone = household !== undefined && household.phone === null && household.prefers !== 'pickup'
  const input = addressInputOf(address)
  // DESIGN 6: the button is never greyed out; a try with a field missing says so at the field.
  const missing = (field: string) =>
    tried && ((field === 'address.street' && !address.street.trim()) || (field === 'address.number' && !address.number.trim())) ? 'Write it here.' : undefined
  function send() {
    setTried(true)
    if (!household || input === null || (askPhone && !phone.trim())) return
    const { name, people, hasBaby, hasPets, prefers, company } = household
    save.mutate({ name, people, hasBaby, hasPets, prefers, company, phone: askPhone ? phone.trim() : household.phone, address: input }, { onSuccess: onSaved })
  }
  return (
    <Notice tone="warn" title="Where should the worker come?">
      <div className="mt-1 space-y-4">
        <p role="alert">{detail ?? 'Add your street, number and flat first.'} A service is bought together by the households of one building or street.</p>
        <AddressFields
          required
          value={address}
          onChange={setAddress}
          error={(field) => fieldError(save.error, field) ?? missing(field)}
          hint={`Saved as your ${household?.kind === 'business' ? 'business' : 'household'}’s address. Only the supplier of your order sees it.`}
        />
        {askPhone && (
          <div className="max-w-xs">
            <TextField
              label="Phone"
              required
              type="tel"
              autoComplete="tel"
              maxLength={30}
              value={phone}
              onChange={setPhone}
              hint={`Your ${household?.kind === 'business' ? 'business' : 'household'}’s delivery way needs it with the address.`}
              error={fieldError(save.error, 'phone') ?? (tried && !phone.trim() ? 'Write it here.' : undefined)}
            />
          </div>
        )}
        <Actions error={save.error}>
          <Button kind="primary" busy={save.isPending || busy} onClick={send}>
            Save and go on
          </Button>
        </Actions>
      </div>
    </Notice>
  )
}
