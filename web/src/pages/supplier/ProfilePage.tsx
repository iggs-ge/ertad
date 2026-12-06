import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { useSellTerms } from '../../api/account'
import { useConnectPayout, useOwnProfile, useSaveProfile } from '../../api/supplier'
import type { RecordView, SupplierOwnProfile } from '../../api/types'
import { ProfileFields, profileProblem, type ProfileDraft } from '../../components/supplier/ProfileFields'
import { useToast } from '../../components/toast'
import { Actions, Button, Facts, linkClass, Loaded, Notice, Page, Section, Tag } from '../../components/ui'
import { time } from '../../lib/format'
import { missedAndLate, planName, supplierState } from '../../lib/labels'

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
      <div className="grid grid-cols-[minmax(0,1fr)] gap-8 lg:grid-cols-[minmax(0,1fr)_22rem] lg:gap-10">
        <ProfileForm profile={profile} />
        <aside className="space-y-8">
          <Payout connected={profile.payoutConnected} />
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
                  value: profile.public.onTimePercent === null ? '–' : `${profile.public.onTimePercent} %`,
                },
                {
                  label: 'Rating',
                  value: profile.public.rating === null ? 'No rating yet' : `${profile.public.rating.toFixed(1)} of 5, ${profile.public.ratings} ratings`,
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
        {record.warning && (
          <Notice tone="warn" title="One step before a suspension">
            {record.warning}
          </Notice>
        )}
        <dl className="grid grid-cols-3 gap-3 tabular-nums">
          <Count label="Missed orders" value={String(record.missed)} />
          <Count label="Late orders" value={`${record.late} of ${record.lateOf}`} />
          <Count label="Rating" value={record.rating === null ? '–' : record.rating.toFixed(1)} note={`${record.ratings} ratings`} />
        </dl>
        <ul className="list-disc space-y-1 pl-5 text-[15px] text-muted">
          {[...record.thresholds, ...missedAndLate].map((x) => (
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
            text: 'Profile saved. Changes of areas and categories count for auctions that open later.',
          }),
      },
    )
  }
  return (
    <form onSubmit={submit}>
      <ProfileFields value={draft} onChange={setDraft} error={save.error} areaLimit={areaLimit} />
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

function Payout({ connected }: { connected: boolean }) {
  const connect = useConnectPayout()
  const navigate = useNavigate()
  return (
    <Section title="Payout account">
      {connected ? (
        <p>Connected with the test provider. Ertad keeps only its reference, never bank or card numbers.</p>
      ) : (
        <div className="space-y-3">
          <p>Needed before your first bid. Test payout account, no real money.</p>
          <Button kind="primary" busy={connect.isPending} onClick={() => connect.mutate({}, { onSuccess: (x) => void navigate(x.checkoutPath) })}>
            Connect payout account
          </Button>
        </div>
      )}
    </Section>
  )
}
