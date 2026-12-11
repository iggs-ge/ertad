import { useState, type ReactNode } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router'
import { useAreas, useSignUp } from '../../api/account'
import { ApiError } from '../../api/client'
import { useBaskets, useNewHousehold, useSaveOn } from '../../api/member'
import type { Category, HouseholdKind, NewHousehold } from '../../api/types'
import { CategoryTile } from '../../components/drawings'
import { Checkbox, ChoiceCards, fieldError, NumberField, Segmented, TextField } from '../../components/forms'
import { AccountFields, emptyAccount } from '../../components/member/AccountFields'
import { BasketRows } from '../../components/member/BasketRows'
import { wayBack } from '../../components/member/wayBack'
import { Actions, Button, ButtonLink, EmptyState, linkClass, Loaded, Notice, Page } from '../../components/ui'
import { homeOf, useMe } from '../../layouts/AppShell'
import { day } from '../../lib/format'
import { categoryNameIn } from '../../lib/labels'

/**
 * /start: account and the three steps, PRODUCT.md M-1.
 * Account and step 1 are saved together. Then the address says the step, so a reload does not lose the place.
 */
export default function SignUpPage() {
  const { user, household } = useMe()
  const [params] = useSearchParams()
  // Here and not in NewHome: the answer holds the recovery code, which is shown once after the account is made (M-1).
  const signUp = useSignUp()
  const to = wayBack(params)
  if (user && user.role !== 'member') return <Navigate replace to={homeOf(user.role)} />
  // v5 (M-1): the recovery code waits in memory until the first join or saved list (RecoveryDueNotice), so sign-up is one step shorter.
  if (!household) return <NewHome signedIn={user !== null} to={to} signUp={signUp} />
  // From a share link: only step 1, then back to the group.
  if (to) return <Navigate replace to={to} />
  return params.get('step') === 'baskets' ? <BasketStep /> : <SaveOnStep />
}

function NewHome({ signedIn, to, signUp }: { signedIn: boolean; to: string | null; signUp: ReturnType<typeof useSignUp> }) {
  const newHousehold = useNewHousehold()
  const [account, setAccount] = useState(emptyAccount)
  const [home, setHome] = useState<HomeInput>({ area: null, kind: 'home', people: null, hasBaby: false, hasPets: false, company: null })
  const [atHome, setAtHome] = useState(signedIn)
  const { error } = signedIn ? newHousehold : signUp
  const signInLink = to ? `/sign-in?to=${encodeURIComponent(to)}` : '/sign-in'

  if (!atHome) {
    return (
      <Page title="Make your account" lead={to ? 'Then where you live, and you are back at the group.' : 'Then where you live. It takes a minute.'} narrow>
        <div className="max-w-md space-y-6">
          <form
            className="space-y-4"
            onSubmit={(e) => {
              e.preventDefault()
              setAtHome(true)
            }}
          >
            <AccountFields value={account} onChange={setAccount} error={error} />
            <Actions error={error}>
              <Button type="submit" kind="primary">
                Next
              </Button>
            </Actions>
          </form>
          <p>
            You have an account?{' '}
            <Link to={signInLink} className={linkClass}>
              Sign in
            </Link>
          </p>
        </div>
      </Page>
    )
  }
  return (
    <HomeStep
      value={home}
      onChange={(values) => setHome({ ...home, ...values })}
      first={!signedIn}
      alone={to !== null}
      busy={signUp.isPending || newHousehold.isPending}
      error={error}
      onBack={signedIn ? undefined : () => setAtHome(false)}
      onSave={(household) => {
        if (signedIn) newHousehold.mutate(household)
        else {
          signUp.mutate(
            { ...account, name: account.name.trim(), email: account.email.trim(), household },
            {
              // What is wrong with the account is shown where it was written.
              onError: (problem) => {
                if (problem instanceof ApiError && (problem.code === 'emailInUse' || ['name', 'email', 'password'].some((x) => fieldError(problem, x)))) setAtHome(false)
              },
            },
          )
        }
      }}
    />
  )
}

/** The fields of step 1 that show their own error. */
const homeFields = ['household.areaId', 'areaId', 'household.people', 'people', 'household.company.name', 'company.name', 'household.company.code', 'company.code', 'household.company.usualOrder', 'company.usualOrder']

interface HomeInput extends Omit<NewHousehold, 'areaId' | 'people'> {
  /** '' = "My area is not here". */
  area: string | null
  people: number | null
}

function HomeStep({
  value: { area, kind, people, hasBaby, hasPets, company },
  onChange,
  first,
  alone,
  busy,
  error,
  onBack,
  onSave,
}: {
  value: HomeInput
  onChange: (values: Partial<HomeInput>) => void
  first: boolean
  alone: boolean
  busy: boolean
  error: unknown
  onBack?: () => void
  onSave: (home: NewHousehold) => void
}) {
  const areas = useAreas()
  // A company ID in use is said at its field, as a wrong one is; the line above the button only says what no field of this step shows.
  const codeInUse = error instanceof ApiError && error.code === 'companyCodeInUse' ? (error.problem?.detail ?? undefined) : undefined
  const fields = error instanceof ApiError ? Object.keys(error.problem?.errors ?? {}) : []
  const atField = codeInUse !== undefined || (fields.length > 0 && fields.every((x) => homeFields.includes(x)))
  return (
    <Page title={kind === 'business' ? 'Your business' : 'Your home'} lead={alone ? 'So we know which groups and delivery day are yours.' : `Step 1 of 3. ${first ? 'So we know which groups and delivery day are yours.' : 'You are not in a household now. Tell us about your new one.'}`} narrow>
      <Loaded query={areas}>
        {(list) => (
          <form
            className="space-y-6"
            onSubmit={(e) => {
              e.preventDefault()
              if (!area) return
              if (kind === 'business' && company) onSave({ areaId: Number(area), kind, people: 1, hasBaby: false, hasPets: false, company })
              else if (people) onSave({ areaId: Number(area), kind: 'home', people, hasBaby, hasPets, company: null })
            }}
          >
            <Segmented<HouseholdKind>
              label="Who buys"
              showLabel
              value={kind}
              onChange={(x) => onChange({ kind: x, company: x === 'business' ? (company ?? { name: '', code: '', usualOrder: '' }) : null })}
              options={[
                { value: 'home', label: 'A home' },
                { value: 'business', label: 'A small business' },
              ]}
            />
            <ChoiceCards
              label="Your area"
              required
              value={area}
              onChange={(x) => onChange({ area: x })}
              error={fieldError(error, 'household.areaId') ?? fieldError(error, 'areaId')}
              options={[
                ...list.map((x) => ({
                  value: String(x.id),
                  label: x.name,
                  text: `Next delivery ${day(x.nextDeliveryDay)}, then every week.`,
                })),
                { value: '', label: 'My area is not here' },
              ]}
            />
            {area === '' ? (
              <Notice title={`Ertad works now in ${list.map((x) => x.name).join(' and ')}`}>
                Nothing is saved. Please come back later.
              </Notice>
            ) : kind === 'business' && company ? (
              <div className="max-w-md space-y-4">
                <TextField label="Company name" required maxLength={80} value={company.name} onChange={(x) => onChange({ company: { ...company, name: x } })} error={fieldError(error, 'household.company.name') ?? fieldError(error, 'company.name')} />
                <TextField
                  label="Company ID"
                  required
                  inputMode="numeric"
                  maxLength={9}
                  value={company.code}
                  onChange={(x) => onChange({ company: { ...company, code: x } })}
                  error={codeInUse ?? fieldError(error, 'household.company.code') ?? fieldError(error, 'company.code')}
                  hint="9 digits. Suppliers write it on your invoice; Ertad makes no tax documents."
                />
                <TextField
                  label="Usual order"
                  maxLength={200}
                  value={company.usualOrder}
                  onChange={(x) => onChange({ company: { ...company, usualOrder: x } })}
                  error={fieldError(error, 'household.company.usualOrder') ?? fieldError(error, 'company.usualOrder')}
                  hint="For example: about 20 l milk and 25 kg flour a week."
                />
              </div>
            ) : (
              <>
                <div className="max-w-60">
                  <NumberField
                    label="How many people live with you, you included?"
                    required
                    decimals={0}
                    min={1}
                    max={8}
                    value={people}
                    onChange={(x) => onChange({ people: x })}
                    error={fieldError(error, 'household.people') ?? fieldError(error, 'people')}
                    hint="1 to 8. We suggest amounts for this size."
                  />
                </div>
                <fieldset>
                  <legend className="mb-1 font-medium">Who else is at home?</legend>
                  <Checkbox checked={hasBaby} onChange={(x) => onChange({ hasBaby: x })}>
                    A baby
                  </Checkbox>
                  <Checkbox checked={hasPets} onChange={(x) => onChange({ hasPets: x })}>
                    Pets
                  </Checkbox>
                </fieldset>
              </>
            )}
            <Actions error={area === '' || atField ? null : error}>
              {area !== '' && (
                <Button type="submit" kind="primary" busy={busy}>
                  {first ? 'Make my account' : 'Save'}
                </Button>
              )}
              {onBack && <Button onClick={onBack}>Back</Button>}
            </Actions>
          </form>
        )}
      </Loaded>
    </Page>
  )
}

function SaveOnStep() {
  const save = useSaveOn()
  const navigate = useNavigate()
  const [chosen, setChosen] = useState<Category[]>([])
  const { categories } = useMe()
  const next = '/start?step=baskets'
  return (
    <Page title="What do you want to save on?" lead="Step 2 of 3. We show you these groups first." narrow>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          save.mutate(chosen, { onSuccess: () => void navigate(next) })
        }}
      >
        <fieldset>
          <legend className="sr-only">Categories</legend>
          <div className="grid gap-2 sm:grid-cols-2">
            {categories.map((x) => (
              <CategoryChoice
                key={x.key}
                checked={chosen.includes(x.key)}
                onChange={(on) => setChosen(on ? [...chosen, x.key] : chosen.filter((y) => y !== x.key))}
                picture={<CategoryTile category={x.key} name={x.name} className="size-12" />}
              >
                {categoryNameIn(categories, x.key)}
              </CategoryChoice>
            ))}
          </div>
        </fieldset>
        <Actions error={save.error}>
          <Button type="submit" kind="primary" busy={save.isPending} disabled={chosen.length === 0}>
            Next
          </Button>
          <ButtonLink to={next}>Skip</ButtonLink>
        </Actions>
      </form>
    </Page>
  )
}

function CategoryChoice({ checked, onChange, picture, children }: { checked: boolean; onChange: (checked: boolean) => void; picture: ReactNode; children: ReactNode }) {
  return (
    <label className="flex items-center gap-3 rounded-xl border border-edge bg-surface p-3 transition-colors duration-150 hover:bg-well has-checked:border-accent has-checked:bg-accent-soft has-checked:ring-1 has-checked:ring-accent">
      {picture}
      <span className="min-w-0 flex-1 font-medium">{children}</span>
      <input type="checkbox" checked={checked} onChange={(e) => onChange(e.target.checked)} className="size-5 shrink-0" />
    </label>
  )
}

function BasketStep() {
  const baskets = useBaskets()
  return (
    <Page title="Things you need again and again" lead="Step 3 of 3. A basket is a ready list with amounts for your home. You change it before it starts, and nothing is chosen for you." narrow>
      <Loaded query={baskets}>
        {(list) => {
          const suggested = list.filter((x) => x.suggested)
          return (
            <div className="space-y-5">
              {suggested.length > 0 ? <BasketRows baskets={suggested} /> : <EmptyState title="No basket fits now">You find all baskets in My list.</EmptyState>}
              <div className="flex flex-wrap gap-2">
                <ButtonLink kind="primary" to="/" className="max-sm:w-full">
                  Go to Home
                </ButtonLink>
                <ButtonLink to="/list/subscriptions" className="max-sm:w-full">
                  See all baskets
                </ButtonLink>
              </div>
            </div>
          )
        }}
      </Loaded>
    </Page>
  )
}
