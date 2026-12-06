import { useState, type ReactNode } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router'
import { useAreas, useSignUp } from '../../api/account'
import { ApiError } from '../../api/client'
import { useBaskets, useNewHousehold, useSaveOn } from '../../api/member'
import type { Category, NewHousehold } from '../../api/types'
import { CategoryTile } from '../../components/drawings'
import { Checkbox, ChoiceCards, fieldError, NumberField } from '../../components/forms'
import { AccountFields, emptyAccount } from '../../components/member/AccountFields'
import { BasketRows } from '../../components/member/BasketRows'
import { wayBack } from '../../components/member/wayBack'
import { Actions, Button, ButtonLink, EmptyState, linkClass, Loaded, Notice, Page } from '../../components/ui'
import { homeOf, useMe } from '../../layouts/AppShell'
import { day } from '../../lib/format'
import { CATEGORIES, categoryName } from '../../lib/labels'

/**
 * /start: account and the three steps, PRODUCT.md M-1.
 * Account and step 1 are saved together. Then the address says the step, so a reload does not lose the place.
 */
export default function SignUpPage() {
  const { user, household } = useMe()
  const [params] = useSearchParams()
  const to = wayBack(params)
  if (user && user.role !== 'member') return <Navigate replace to={homeOf(user.role)} />
  if (!household) return <NewHome signedIn={user !== null} to={to} />
  // From a share link: only step 1, then back to the group.
  if (to) return <Navigate replace to={to} />
  return params.get('step') === 'baskets' ? <BasketStep /> : <SaveOnStep />
}

function NewHome({ signedIn, to }: { signedIn: boolean; to: string | null }) {
  const signUp = useSignUp()
  const newHousehold = useNewHousehold()
  const [account, setAccount] = useState(emptyAccount)
  const [home, setHome] = useState<HomeInput>({ area: null, people: null, hasBaby: false, hasPets: false })
  const [atHome, setAtHome] = useState(signedIn)
  const { error } = signedIn ? newHousehold : signUp
  const signInLink = to ? `/sign-in?to=${encodeURIComponent(to)}` : '/sign-in'

  if (!atHome) {
    return (
      <Page title="Make your account" lead={to ? 'Then one short step about your home, and you are back at the group.' : 'Then three short steps about your home.'} narrow>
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

interface HomeInput extends Omit<NewHousehold, 'areaId' | 'people'> {
  /** '' = "My area is not here". */
  area: string | null
  people: number | null
}

function HomeStep({
  value: { area, people, hasBaby, hasPets },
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
  return (
    <Page title="Your home" lead={alone ? 'So we know where you collect.' : `Step 1 of 3. ${first ? 'So we know where you collect, and how much you may need.' : 'You are not in a household now. Tell us about your new one.'}`} narrow>
      <Loaded query={areas}>
        {(list) => (
          <form
            className="space-y-6"
            onSubmit={(e) => {
              e.preventDefault()
              if (area && people) onSave({ areaId: Number(area), people, hasBaby, hasPets })
            }}
          >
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
            <Actions error={area === '' ? null : error}>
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
            {CATEGORIES.map((x) => (
              <CategoryChoice key={x} checked={chosen.includes(x)} onChange={(on) => setChosen(on ? [...chosen, x] : chosen.filter((y) => y !== x))} picture={<CategoryTile category={x} className="size-12" />}>
                {categoryName[x]}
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
