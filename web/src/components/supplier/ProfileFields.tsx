import { useAreas } from '../../api/account'
import type { Category, SupplierProfileInput, Window } from '../../api/types'
import { CATEGORIES, categoryName } from '../../lib/labels'
import { Checkbox, ClockField, fieldError, TextField } from '../forms'
import { Button, IconButton } from '../ui'

export type ProfileDraft = SupplierProfileInput & { email: string }

export const emptyProfile: ProfileDraft = {
  companyName: '',
  contact: '',
  phone: '',
  email: '',
  categories: [],
  areaIds: [],
  door: null,
  pickupPoints: [],
}

const toggle = <T,>(list: T[], value: T, on: boolean) => (on ? [...list, value] : list.filter((x) => x !== value))

/** What is missing before the form can be sent, in words. Empty = ready. */
export function profileProblem(x: ProfileDraft) {
  if (x.categories.length === 0) return 'Choose at least one category.'
  if (x.areaIds.length === 0) return 'Choose at least one area.'
  if (!x.door && x.pickupPoints.length === 0) return 'Deliver to the door, or add a pickup point.'
  if (x.door && x.door.areaIds.length === 0) return 'Choose the areas where you deliver to the door.'
  if (x.door && x.door.window.from >= x.door.window.to) return 'The door window must end after it starts.'
  return ''
}

/**
 * S-1.1 and S-7.1: company, contact, categories, areas and delivery ways. The identification code, email and password are
 * asked by the sign-up only. `areaLimit`: Free allows only so many areas (P-15); the server refuses more with `planLimit`.
 */
export function ProfileFields({ value, onChange, error, areaLimit }: { value: ProfileDraft; onChange: (value: ProfileDraft) => void; error: unknown; areaLimit: number | null }) {
  const areas = useAreas().data ?? []
  const set = <K extends keyof ProfileDraft>(key: K, x: ProfileDraft[K]) => onChange({ ...value, [key]: x })
  const door = value.door
  const setAreas = (areaIds: number[]) =>
    onChange({
      ...value,
      areaIds,
      door: door && {
        ...door,
        areaIds: door.areaIds.filter((x) => areaIds.includes(x)),
      },
    })
  return (
    <div className="space-y-8">
      <fieldset className="grid gap-4 sm:grid-cols-2">
        <legend className="mb-3 text-xl font-semibold">Company</legend>
        <TextField
          label="Company name"
          required
          maxLength={80}
          value={value.companyName}
          onChange={(x) => set('companyName', x)}
          autoComplete="organization"
          error={fieldError(error, 'companyName')}
        />
        <TextField label="Contact person" required maxLength={80} value={value.contact} onChange={(x) => set('contact', x)} autoComplete="name" error={fieldError(error, 'contact')} />
        <TextField
          label="Phone"
          type="tel"
          required
          maxLength={30}
          value={value.phone}
          onChange={(x) => set('phone', x)}
          autoComplete="tel"
          hint="Households with door delivery see it."
          error={fieldError(error, 'phone')}
        />
        <TextField
          label="Email"
          type="email"
          required
          maxLength={254}
          value={value.email}
          onChange={(x) => set('email', x)}
          autoComplete="email"
          hint="You sign in with it."
          error={fieldError(error, 'email')}
        />
      </fieldset>

      <fieldset>
        <legend className="mb-1 text-xl font-semibold">What you sell</legend>
        <p className="mb-2 text-sm text-muted">You see the auctions of these categories. Changes count for auctions that open later.</p>
        <div className="grid sm:grid-cols-2">
          {CATEGORIES.map((c: Category) => (
            <Checkbox key={c} checked={value.categories.includes(c)} onChange={(on) => set('categories', toggle(value.categories, c, on))}>
              {categoryName[c]}
            </Checkbox>
          ))}
        </div>
        <FieldNote text={fieldError(error, 'categories')} />
      </fieldset>

      <fieldset>
        <legend className="mb-1 text-xl font-semibold">Areas you serve</legend>
        <p className="mb-2 text-sm text-muted">{areaLimit === null ? 'Any number of areas.' : `On the Free plan at most ${areaLimit}. Pro has no limit.`}</p>
        <div className="grid sm:grid-cols-2">
          {areas.map((a) => (
            <Checkbox
              key={a.id}
              checked={value.areaIds.includes(a.id)}
              disabled={!value.areaIds.includes(a.id) && areaLimit !== null && value.areaIds.length >= areaLimit}
              onChange={(on) => setAreas(toggle(value.areaIds, a.id, on))}
            >
              {a.name}
            </Checkbox>
          ))}
        </div>
        <FieldNote text={fieldError(error, 'areaIds')} />
      </fieldset>

      <fieldset className="space-y-3">
        <legend className="mb-1 text-xl font-semibold">How you deliver</legend>
        <p className="text-sm text-muted">At least one way. The costs of delivery are inside your bid; households pay the same for both.</p>
        <Checkbox
          checked={door !== null}
          onChange={(on) =>
            set(
              'door',
              on
                ? {
                    areaIds: [...value.areaIds],
                    window: { from: '17:00', to: '20:00' },
                  }
                : null,
            )
          }
          hint="To the household's address, in a usual time window."
        >
          To the door
        </Checkbox>
        {door && (
          <div className="space-y-3 pl-8">
            <div className="grid sm:grid-cols-2">
              {areas
                .filter((a) => value.areaIds.includes(a.id))
                .map((a) => (
                  <Checkbox
                    key={a.id}
                    checked={door.areaIds.includes(a.id)}
                    onChange={(on) =>
                      set('door', {
                        ...door,
                        areaIds: toggle(door.areaIds, a.id, on),
                      })
                    }
                  >
                    Door in {a.name}
                  </Checkbox>
                ))}
            </div>
            <WindowFields value={door.window} onChange={(window) => set('door', { ...door, window })} />
            <FieldNote text={fieldError(error, 'door')} />
          </div>
        )}

        <div className="space-y-3">
          <p className="font-medium">Pickup points</p>
          {value.pickupPoints.length === 0 && <p className="text-[15px] text-muted">None. Households collect at a point of yours only if you add one.</p>}
          <ul className="space-y-4">
            {value.pickupPoints.map((p, i) => {
              const setPoint = (x: Partial<typeof p>) =>
                set(
                  'pickupPoints',
                  value.pickupPoints.map((q, j) => (j === i ? { ...q, ...x } : q)),
                )
              return (
                <li key={i} className="grid gap-3 rounded-xl border border-line p-4 sm:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_auto]">
                  <TextField label="Name" required maxLength={80} value={p.name} onChange={(name) => setPoint({ name })} error={fieldError(error, `pickupPoints[${i}].name`)} />
                  <TextField label="Address" required maxLength={300} value={p.address} onChange={(address) => setPoint({ address })} error={fieldError(error, `pickupPoints[${i}].address`)} />
                  <IconButton
                    icon="remove"
                    label={`Remove pickup point ${p.name || i + 1}`}
                    className="sm:mt-6"
                    onClick={() =>
                      set(
                        'pickupPoints',
                        value.pickupPoints.filter((_, j) => j !== i),
                      )
                    }
                  />
                  <div className="sm:col-span-2">
                    <TextField
                      label="Opening hours"
                      required
                      maxLength={100}
                      value={p.hours}
                      onChange={(hours) => setPoint({ hours })}
                      placeholder="Mon to Sat 09:00 to 20:00"
                      error={fieldError(error, `pickupPoints[${i}].hours`)}
                    />
                  </div>
                </li>
              )
            })}
          </ul>
          <Button icon="plus" onClick={() => set('pickupPoints', [...value.pickupPoints, { id: null, name: '', address: '', hours: '' }])}>
            Add a pickup point
          </Button>
        </div>
      </fieldset>
    </div>
  )
}

function FieldNote({ text }: { text: string | undefined }) {
  return text ? <p className="mt-1 text-sm text-bad">{text}</p> : null
}

function WindowFields({ value, onChange }: { value: Window; onChange: (value: Window) => void }) {
  return (
    <fieldset className="grid max-w-xs grid-cols-2 gap-3">
      <legend className="mb-1 text-[15px] font-medium">Usual door window</legend>
      <ClockField label="From" value={value.from} onChange={(from) => onChange({ ...value, from })} />
      <ClockField label="To" value={value.to} onChange={(to) => onChange({ ...value, to })} />
    </fieldset>
  )
}
