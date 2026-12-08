import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { useNewRecoveryCode, useSellTerms } from '../../api/account'
import { useConnectPayout, useOwnProfile, useSaveProfile, useSupplierMoney } from '../../api/supplier'
import type { RecordView, SupplierOwnProfile } from '../../api/types'
import { Checkbox } from '../../components/forms'
import { RecoveryCodeNotice } from '../../components/RecoveryCode'
import { useCategoryInfo } from '../../components/supplier/categories'
import { Plan } from '../../components/supplier/Plan'
import { ProfileFields, profileProblem, type ProfileDraft } from '../../components/supplier/ProfileFields'
import { useToast } from '../../components/toast'
import { ActionError, Actions, Button, Facts, linkClass, Loaded, Notice, Page, Section, Tag } from '../../components/ui'
import { rate } from '../../components/work'
import { time } from '../../lib/format'
import { planName, supplierState } from '../../lib/labels'

/** /supplier/profile: PRODUCT.md S-7. The record first when it says something (warning, suspended), then the profile to change. */
export default function ProfilePage() {
  const query = useOwnProfile()
  return (
    <Page title="Profile" lead={query.data && `${query.data.companyName}, identification code ${query.data.companyCode}`}>
      <Loaded query={query}>{(x) => <Content profile={x} />}</Loaded>
    </Page>
  )
}

function Content({ profile }: { profile: SupplierOwnProfile }) {
  return (
    <div className="space-y-8 lg:space-y-10">
      <Record record={profile.record} />
      <PlanPart />
      <div className="grid grid-cols-[minmax(0,1fr)] gap-8 lg:grid-cols-[minmax(0,1fr)_22rem] lg:gap-10">
        <ProfileForm profile={profile} />
        <aside className="space-y-8">
          <Payout connected={profile.payoutConnected} />
          <Rates profile={profile} />
          <Recovery at={profile.recoveryCodeAt} />
          <Section title="Public profile" hint="Members and visitors see this.">
            <Facts
              items={[
                { label: 'Plan', value: planName[profile.plan] },
                {
                  label: 'Delivered',
                  value: profile.public.isNew ? 'New supplier' : `${profile.public.delivered} orders`,
                },
                {
                  label: 'On time',
                  value: profile.public.onTimePercent === null ? 'No delivery yet' : `${profile.public.onTimePercent} %`,
                },
                {
                  // Two ratings on one page: say which is which (this one is of all orders, the record's only of the last rated ones).
                  label: 'Rating households see',
                  value: profile.public.rating === null ? 'No rating yet' : `${profile.public.rating.toFixed(1)} of 5 from all ${profile.public.ratings} ratings`,
                },
              ]}
            />
            <Link to={`/suppliers/${profile.public.id}`} className={`mt-3 inline-block ${linkClass}`}>
              See it as households do
            </Link>
          </Section>
        </aside>
      </div>
    </div>
  )
}

/** S-7.3: the counts against the thresholds, a warning one step before, and while suspended why, until when and what lifts it. */
function Record({ record }: { record: RecordView }) {
  const state = supplierState[record.state]
  return (
    <Section title="Your record" hint="Counted over the last 90 days." actions={<Tag tone={state.tone}>{state.label}</Tag>}>
      <div className="space-y-4">
        {record.suspended && (
          <Notice tone="bad" title={`Suspended until ${time(record.suspended.until)}`}>
            <p>{record.suspended.reason}</p>
            <p className="mt-1">{record.suspended.lifts}</p>
            {record.suspended.byAdmin && <p className="mt-1">Suspended by Ertad. Questions: see Help.</p>}
          </Notice>
        )}
        {record.debt && (
          <Notice tone="bad" title="You owe Ertad" actions={<Link to="/supplier/money" className={linkClass}>Money</Link>}>
            {record.debt}
          </Notice>
        )}
        {record.warning && (
          <Notice tone="warn" title="One step before a suspension">
            {record.warning}
          </Notice>
        )}
        <dl className="grid grid-cols-3 gap-3 tabular-nums">
          <Count label="Missed orders" value={String(record.missed)} note={record.missedText} />
          <Count label="Late orders" value={`${record.late} of ${record.lateOf}`} />
          <Count
            label="Rating counted"
            value={record.rating === null ? 'None yet' : record.rating.toFixed(1)}
            note={record.countedRatings === undefined ? `Your last ${record.ratings} rated orders` : `${record.countedRatings} of your last ${record.ratings} ratings counted`}
          />
        </dl>
        {/* R-6: households it lost disputes to. Never a household's own claim count. */}
        <p className="text-[15px]">Disputes lost to {record.lostTo === 1 ? '1 household' : `${record.lostTo} households`} in 90 days.</p>
        <ul className="list-disc space-y-1 pl-5 text-[15px] text-muted">
          {record.thresholds.map((x) => (
            <li key={x}>{x}</li>
          ))}
        </ul>
      </div>
    </Section>
  )
}

function Count({ label, value, note }: { label: string; value: string; note?: string }) {
  return (
    <div className="rounded-xl border border-line bg-surface px-3 py-3 sm:px-4">
      <dt className="text-sm text-muted">{label}</dt>
      <dd className="text-2xl font-semibold">{value}</dd>
      {note && <dd className="text-sm text-muted">{note}</dd>}
    </div>
  )
}

function ProfileForm({ profile }: { profile: SupplierOwnProfile }) {
  const save = useSaveProfile()
  const toast = useToast()
  const terms = useSellTerms().data
  const free = terms?.plans?.find((x) => x.plan === 'free')
  const areaLimit = profile.plan === 'free' && free ? free.areas : null
  const [draft, setDraft] = useState<ProfileDraft>({
    companyName: profile.companyName,
    contact: profile.contact,
    phone: profile.phone,
    email: profile.email,
    categories: profile.categories,
    areaIds: profile.areaIds,
    door: profile.door,
    pickupPoints: profile.pickupPoints,
    autoAccept: profile.autoAccept,
  })
  const problem = profileProblem(draft)
  function submit(e: FormEvent) {
    e.preventDefault()
    if (problem) return
    save.mutate(
      {
        ...draft,
        companyName: draft.companyName.trim(),
        contact: draft.contact.trim(),
        phone: draft.phone.trim(),
        email: draft.email.trim(),
      },
      {
        onSuccess: () =>
          toast({
            text: 'Profile saved. New areas and categories count at once for new bids; a notification lists the live auctions you can join now.',
          }),
      },
    )
  }
  return (
    <form onSubmit={submit}>
      {/* S-7.1: until the profile is saved, converted open days are marked; saving checks them all. */}
      {profile.daysToCheck.length > 0 && (
        <div className="mb-6">
          <Notice tone="warn" title="Check your open days">
            We read the open days of your pickup point from your old hours text. Check the ticks below and save the profile; households lose their money if they come on a closed day.
          </Notice>
        </div>
      )}
      <ProfileFields value={draft} onChange={setDraft} error={save.error} areaLimit={areaLimit} daysToCheck={profile.daysToCheck} />
      <fieldset className="mt-8">
        <legend className="mb-1 text-xl font-semibold">Orders you win</legend>
        <Checkbox
          checked={draft.autoAccept}
          onChange={(autoAccept) => setDraft({ ...draft, autoAccept })}
          hint="A won order is accepted when it is placed, with the day, way and window of your bid. Off: you accept each order by hand in time, or it goes to the next bid and counts as missed. Takeover offers are always answered by hand."
        >
          Accept my won orders automatically
        </Checkbox>
      </fieldset>
      <Actions error={save.error}>
        <Button type="submit" kind="primary" busy={save.isPending} disabled={Boolean(problem)}>
          Save the profile
        </Button>
      </Actions>
      {problem && <p className="mt-2 text-sm text-muted">{problem}</p>}
      <p className="mt-4 text-sm text-muted">The password is changed with a link: sign out, then “Forgot password” on the sign-in page.</p>
    </form>
  )
}

/** S-7.1: the rate of each own category at the present plan. Only here and on the bid form, never on a public page (G-12). */
function Rates({ profile }: { profile: SupplierOwnProfile }) {
  const { name } = useCategoryInfo()
  return (
    <Section title="Your commission" hint={`At your plan ${planName[profile.plan]}. A bid keeps the rate of its auction, shown on the bid form.`}>
      {profile.rates.length > 0 ? (
        <ul className="divide-y divide-line rounded-xl border border-line bg-surface">
          {profile.rates.map((x) => (
            <li key={x.category} className="flex justify-between gap-4 px-4 py-2.5">
              <span>{name(x.category)}</span>
              <span className="tabular-nums">{rate(x.commissionPercent)}</span>
            </li>
          ))}
        </ul>
      ) : (
        <p>No commission at the moment.</p>
      )}
    </Section>
  )
}

/** P-15, S-6: the plan moved here from Money; its money part (charges, the Pro comparison) is Money's answer. */
function PlanPart() {
  const money = useSupplierMoney()
  return (
    <div id="plan" className="scroll-mt-24">
      <Loaded query={money} rows={2}>
        {(x) => <Plan money={x} />}
      </Loaded>
    </div>
  )
}

/** M-1, S-1.1: a new recovery code, shown once. The old one stops working. */
function Recovery({ at }: { at: string | null }) {
  const make = useNewRecoveryCode('supplier')
  const [code, setCode] = useState<string | null>(null)
  return (
    <Section title="Recovery code" hint="With it and your email you set a new password yourself.">
      {code ? (
        <RecoveryCodeNotice code={code} onSaved={() => setCode(null)} />
      ) : (
        <div className="space-y-3">
          <p>{at ? `Your code was made on ${time(at)}.` : 'You have no recovery code yet.'}</p>
          <Button busy={make.isPending} onClick={() => make.mutate(undefined, { onSuccess: (x) => setCode(x.code) })}>
            Make a new recovery code
          </Button>
          <p className="text-sm text-muted">The old code stops working at once.</p>
          <ActionError error={make.error} />
        </div>
      )}
    </Section>
  )
}

function Payout({ connected }: { connected: boolean }) {
  const connect = useConnectPayout()
  const navigate = useNavigate()
  return (
    <Section title="Payout account">
      {connected ? (
        <div className="space-y-3">
          <p>Connected with the test provider. Ertad keeps only its reference, never bank or card numbers.</p>
          <p className="text-sm text-muted">Your taken money waits in this held account at the provider until payout, not with Ertad.</p>
        </div>
      ) : (
        <div className="space-y-3">
          <p>Needed before your first bid. Test payout account, no real money.</p>
          <Button kind="primary" busy={connect.isPending} onClick={() => connect.mutate({}, { onSuccess: (x) => void navigate(x.checkoutPath) })}>
            Connect payout account
          </Button>
          <ActionError error={connect.error} />
        </div>
      )}
    </Section>
  )
}
