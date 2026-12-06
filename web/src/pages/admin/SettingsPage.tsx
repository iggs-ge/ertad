import { useState, type FormEvent } from 'react'
import { useSaveSettings, useSettings } from '../../api/admin'
import type { Rules, Settings } from '../../api/types'
import { CategoryRates } from '../../components/admin/CategoryRates'
import { PasswordLinkDialog } from '../../components/admin/PasswordLink'
import { Checkbox, fieldError, MoneyField, NumberField, TextField } from '../../components/forms'
import { useToast } from '../../components/toast'
import { Actions, Button, Loaded, Notice, Page, Section } from '../../components/ui'

/** /admin/settings: PRODUCT.md A-7 and A-8. A change counts for auctions that open and periods that start later. */
export default function SettingsPage() {
  const query = useSettings()
  return (
    <Page title="Settings" lead={query.data?.note}>
      <Loaded query={query}>{(x) => <Form settings={x} />}</Loaded>
    </Page>
  )
}

type NumberKey = {
  [K in keyof Rules]: Rules[K] extends number ? K : never
}[keyof Rules]

interface Field {
  key: NumberKey
  label: string
  unit?: string
  hint?: string
  decimals?: number
  money?: boolean
}

const auction: Field[] = [
  {
    key: 'closeDaysBefore',
    label: 'Group closes before the delivery day',
    unit: 'days',
  },
  {
    key: 'closeDaysBeforeHomeElectronics',
    label: 'Home and electronics close before',
    unit: 'days',
  },
  { key: 'auctionHours', label: 'Auction opens before closing', unit: 'hours' },
  {
    key: 'minStepPercent',
    label: 'Minimum step',
    unit: '%',
    decimals: 2,
    hint: 'Of the lowest price, rounded up to a tetri, at least 0.01.',
  },
  {
    key: 'antiSnipingMinutes',
    label: 'A bid in the last … moves the end',
    unit: 'minutes',
  },
  {
    key: 'antiSnipingMaxMinutes',
    label: 'The end moves at most',
    unit: 'minutes',
    hint: 'After the planned closing.',
  },
]

const deadlines: Field[] = [
  { key: 'answerHours', label: 'Households answer and pay', unit: 'hours' },
  { key: 'acceptHours', label: 'Supplier accepts the order', unit: 'hours' },
  { key: 'takeoverHours', label: 'Each next bid may take over', unit: 'hours' },
  { key: 'takeoverMax', label: 'Next bids offered at most' },
  {
    key: 'collectDays',
    label: 'Collect at a pickup point',
    unit: 'days',
    hint: 'After the delivery day.',
  },
  {
    key: 'confirmWithoutCodeHours',
    label: 'Confirmed without code after',
    unit: 'hours',
  },
  { key: 'reportHours', label: 'Report a problem within', unit: 'hours' },
  {
    key: 'supplierAnswerHours',
    label: 'Supplier answers a problem',
    unit: 'hours',
  },
  {
    key: 'decideDays',
    label: 'Admin decides a disputed problem',
    unit: 'days',
  },
  { key: 'rateDays', label: 'Rate an order within', unit: 'days' },
  {
    key: 'cancelAfterTakeoverHours',
    label: 'Cancel after a takeover',
    unit: 'hours',
  },
  { key: 'shopPriceDays', label: 'A shop price counts for', unit: 'days' },
  { key: 'wishDays', label: 'A wish without a date waits', unit: 'days' },
]

const suspension: Field[] = [
  { key: 'recordDays', label: 'Counted over the last', unit: 'days' },
  { key: 'suspendMissed', label: 'Missed orders that suspend' },
  { key: 'suspendLate', label: 'Late orders of the last 10 that suspend' },
  {
    key: 'suspendRatingBelow',
    label: 'Average rating that suspends, below',
    decimals: 1,
  },
  { key: 'suspendMinRatings', label: 'Ratings needed for that' },
  { key: 'warnRatingBelow', label: 'Warning at a rating below', decimals: 1 },
  { key: 'suspendDays', label: 'Suspension lasts', unit: 'days' },
]

const plans: Field[] = [
  { key: 'proFee', label: 'Pro fee per 30 days', money: true },
  {
    key: 'proReduction',
    label: 'Pro commission lower by',
    unit: 'points',
    decimals: 2,
  },
  { key: 'freeAuctions', label: 'Free: auctions with a bid per month' },
  { key: 'freeAreas', label: 'Free: areas' },
]

const plus: Field[] = [
  { key: 'plusFee', label: 'Plus fee per 30 days', money: true },
  {
    key: 'plusReturnPercent',
    label: 'Share of the commission returned',
    unit: '%',
    decimals: 2,
  },
]

function Form({ settings }: { settings: Settings }) {
  const save = useSaveSettings()
  const toast = useToast()
  const [rules, setRules] = useState<Record<string, number | boolean | null>>({
    ...settings.rules,
  })
  const [phone, setPhone] = useState(settings.phone)
  const [email, setEmail] = useState(settings.email)
  const [linking, setLinking] = useState(false)
  const complete = Object.values(rules).every((x) => x !== null)

  function submit(e: FormEvent) {
    e.preventDefault()
    if (!complete) return
    save.mutate(
      {
        rules: rules as unknown as Rules,
        phone: phone.trim(),
        email: email.trim(),
      },
      { onSuccess: () => toast({ text: 'Settings saved' }) },
    )
  }

  const fields = (list: Field[]) => (
    <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
      {list.map((f) =>
        f.money ? (
          <MoneyField
            key={f.key}
            label={f.label}
            min={0}
            required
            value={rules[f.key] as number | null}
            onChange={(x) => setRules({ ...rules, [f.key]: x })}
            hint={f.hint}
            error={fieldError(save.error, `rules.${f.key}`)}
          />
        ) : (
          <NumberField
            key={f.key}
            label={f.label}
            unit={f.unit}
            decimals={f.decimals ?? 0}
            min={0}
            required
            value={rules[f.key] as number | null}
            onChange={(x) => setRules({ ...rules, [f.key]: x })}
            hint={f.hint}
            error={fieldError(save.error, `rules.${f.key}`)}
          />
        ),
      )}
    </div>
  )
  const flag = (key: 'commissionOn' | 'plansOn' | 'plusOn', label: string, hint: string) => (
    <Checkbox checked={rules[key] === true} onChange={(on) => setRules({ ...rules, [key]: on })} hint={hint}>
      {label}
    </Checkbox>
  )

  return (
    <div className="space-y-8 lg:space-y-10">
      <Section title="Commission per category" hint="Saved one by one. Counts for auctions that open later.">
        <CategoryRates commissionOn={rules.commissionOn === true} />
      </Section>

      <form onSubmit={submit} className="space-y-8 lg:space-y-10">
        <Section title="Revenue" hint="Each can be switched off.">
          <div className="space-y-4">
            {flag('commissionOn', 'Commission', 'Off: suppliers keep the whole price.')}
            {flag('plansOn', 'Supplier plans', 'Off: everyone has the limits of Pro at the price of Free, with the category commission.')}
            {rules.plansOn === true && fields(plans)}
            {flag('plusOn', 'Plus for households', 'Off: nobody can join; running periods end at their end.')}
            {rules.plusOn === true && fields(plus)}
          </div>
        </Section>
        <Section title="Auctions">{fields(auction)}</Section>
        <Section title="Deadlines">{fields(deadlines)}</Section>
        <Section title="Suspension">{fields(suspension)}</Section>
        <Section title="Contact for Help">
          <div className="grid gap-4 sm:grid-cols-2">
            <TextField label="Phone" type="tel" required maxLength={30} value={phone} onChange={setPhone} hint="Members and suppliers see it." error={fieldError(save.error, 'phone')} />
            <TextField label="Email" type="email" required maxLength={254} value={email} onChange={setEmail} error={fieldError(save.error, 'email')} />
          </div>
        </Section>
        <div className="sticky bottom-0 z-10 -mx-4 border-t border-line bg-canvas px-4 pb-4 sm:-mx-6 sm:px-6 lg:-mx-10 lg:px-10">
          <Actions error={save.error}>
            <Button type="submit" kind="primary" busy={save.isPending} disabled={!complete}>
              Save the settings
            </Button>
          </Actions>
        </div>
      </form>

      <Section title="Email to suppliers">
        {settings.emailSetUp ? (
          <Notice tone="good" title="Set up">
            Notifications to suppliers also go out by email. With demo data nothing is ever sent.
          </Notice>
        ) : (
          <Notice tone="warn" title="Not set up">
            Notifications to suppliers stay in the app; their email copies are kept as “not sent”. Email is set up in the configuration of this PC, not here.
          </Notice>
        )}
      </Section>
      <Section title="Password link" hint="For a member or supplier who cannot sign in. It works once, on this PC.">
        <Button onClick={() => setLinking(true)}>Make a password link</Button>
        {linking && <PasswordLinkDialog onClose={() => setLinking(false)} />}
      </Section>
    </div>
  )
}
