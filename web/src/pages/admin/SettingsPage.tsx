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
  /** The contract's range (TECHNICAL 7); without it 0 and up. Shown in the hint, checked by the field and again by the server. */
  min?: number
  max?: number
}

/** "1 to 90" or "from 2", the range of a field as the admin reads it. */
const rangeText = (f: Field) => (f.max !== undefined ? `${f.min ?? 0} to ${f.max}` : f.min ? `From ${f.min}` : '')
const hintOf = (f: Field) => [f.hint, rangeText(f)].filter(Boolean).join(' ') || undefined

const auction: Field[] = [
  {
    key: 'closeDaysBefore',
    label: 'Group closes before the delivery day',
    unit: 'days',
  },
  {
    key: 'closeDaysBeforeLongLead',
    label: 'Long lead categories close before',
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
    key: 'ceilingMarginPercent',
    label: 'Ceiling below the shop price',
    unit: '%',
    decimals: 2,
    hint: 'The ceiling is never above the shop price less this, rounded down (P-3).',
  },
  {
    key: 'minGroupValue',
    label: 'An auction opens from a group worth',
    money: true,
    hint: 'Quantity times the ceiling. Below it the group waits for more households.',
  },
  {
    key: 'bidFloorPercent',
    label: 'Bid floor',
    unit: '% of the ceiling',
    decimals: 2,
    min: 1,
    max: 90,
    hint: 'No price, also of a step, below this (P-4).',
  },
  {
    key: 'confirmBelowPercent',
    label: 'Ask to confirm a bid this far below',
    unit: '%',
    decimals: 2,
    min: 1,
    max: 90,
    hint: 'Below the lowest price, or the ceiling without a bid (P-4).',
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
    key: 'partAnswerHours',
    label: 'Household answers an offered part',
    unit: 'hours',
    hint: 'Without an answer the part counts as accepted (R-4).',
  },
  {
    key: 'decideDays',
    label: 'A disputed problem is decided by rule after',
    unit: 'days',
    hint: 'Unless the admin decides first (R-6).',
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

/** R-6: the household's claim record and the supplier's record decide a disputed problem. */
const claims: Field[] = [
  { key: 'claimHalfFrom', label: 'Half refunded from', unit: 'refunded claims', hint: 'In the last 90 days. Below it the claim is refunded in full.' },
  { key: 'claimRefuseFrom', label: 'Refused from', unit: 'refunded claims', hint: 'Not below the number for half.' },
  { key: 'supplierLostHouseholds', label: "Supplier's disputes refunded in full from", unit: 'households', hint: 'Lost disputes to this many households in 90 days.' },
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
  { key: 'newSupplierDeliveries', label: 'A supplier is new until', unit: 'deliveries', hint: 'Of 50.00 or more. The limit per category is under Commission per category (P-4a).' },
]

const plans: Field[] = [
  { key: 'proFee', label: 'Pro fee per 30 days', money: true },
  {
    key: 'proReduction',
    label: 'Pro commission lower by',
    unit: 'points',
    decimals: 2,
  },
  { key: 'freeWins', label: 'Free: counted wins per month without a fee', hint: 'Free has no lockout: each further counted win pays the extra-win fee.' },
  { key: 'freeExtraWinFee', label: 'Free: extra-win fee', money: true, hint: 'Off the payout of each counted win after these.' },
  { key: 'freeWinFrom', label: 'Free: a win counts from', money: true, hint: 'Smaller wins are free and do not count.' },
  { key: 'freeAreas', label: 'Free: areas per month' },
]

// Version 5 (TECHNICAL 7): every new key with its range.
const commission: Field[] = [
  { key: 'minCommission', label: 'Commission at least per household order', money: true, hint: '0 switches the minimum off (P-12).' },
]

const early: Field[] = [
  { key: 'earlyPayoutPercent', label: 'Early payout pays', unit: '% of the payout', decimals: 2, min: 1, max: 90 },
  { key: 'earlyFeePercent', label: 'Early payout fee, Free', unit: '%', decimals: 2, min: 0, max: 10 },
  { key: 'earlyFeeProPercent', label: 'Early payout fee, Pro', unit: '%', decimals: 2, min: 0, max: 10 },
  { key: 'earlyMinDone', label: 'Done orders before early payout', unit: 'orders' },
]

const households: Field[] = [
  { key: 'businessMostTimes', label: 'A business may order up to', unit: '× the most per household' },
  { key: 'businessPlusFee', label: 'Plus fee for a business per 30 days', money: true },
  { key: 'newPayerLimit', label: 'A new payer pays at most', money: true, hint: 'Per 30 days while new.' },
  { key: 'newPayerConfirmed', label: 'A payer is new until', unit: 'orders confirmed by code' },
  { key: 'payerDisputesStop', label: 'Card disputes that stop a payer', unit: 'in 90 days' },
  { key: 'captainMinNeighbours', label: 'Free Plus for a captain from', unit: 'neighbours' },
  { key: 'captainMinOrders', label: "Captain's neighbours order at least", money: true, hint: 'In the period, for Free Plus.' },
  { key: 'handOnHours', label: 'A captain hands on within', unit: 'hours' },
  { key: 'serviceMinHouseholds', label: 'A service group needs', unit: 'households' },
  { key: 'publicMinHouseholds', label: 'Numbers are shown from', unit: 'households', min: 2, hint: 'Fewer, and no count is shown anywhere (G-18).' },
]

const prices: Field[] = [
  { key: 'referenceDays', label: 'A service reference price counts for', unit: 'days' },
  { key: 'receiptDays', label: 'Receipts count for', unit: 'days' },
  { key: 'receiptMinHouseholds', label: 'Receipts count from', unit: 'households' },
  { key: 'receiptOutlierPercent', label: 'A receipt is an outlier beyond', unit: '%', decimals: 2 },
  { key: 'receiptBandPercent', label: 'Receipts count within', unit: '% of the admin price', decimals: 2 },
]

const record: Field[] = [
  { key: 'suspendMissedFrom', label: 'From this many orders, missed counts as a share', unit: 'supplier orders' },
  { key: 'suspendMissedPercent', label: 'Missed share that suspends', unit: '%', decimals: 2 },
  { key: 'suspendMinRatedOrders', label: 'Ratings count from', unit: 'rated orders' },
]

const fees: Field[] = [
  { key: 'feeTakePercent', label: 'Provider fee per payment', unit: '%', decimals: 2, min: 0, max: 10, hint: 'A guess, not the provider’s price.' },
  { key: 'feeForeignPercent', label: 'Extra for a foreign card', unit: '%', decimals: 2, min: 0, max: 10, hint: 'A guess.' },
  { key: 'feeOperation', label: 'Provider fee per operation', money: true, hint: 'A guess.' },
]

const plus: Field[] = [
  { key: 'plusFee', label: 'Plus fee per 30 days', money: true },
  {
    key: 'plusReturnPercent',
    label: 'Returned to the household',
    unit: '%',
    decimals: 2,
    hint: 'Of what it pays, rounded down. Every category rate less the Pro reduction must be at least this.',
  },
  {
    key: 'plusCapFees',
    label: 'Returns per period at most',
    unit: 'fees',
    decimals: 2,
    hint: 'So one large order cannot return many fees.',
  },
]

function FieldNote({ text }: { text: string | undefined }) {
  return text ? <p className="-mt-2 text-sm text-bad">{text}</p> : null
}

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
            min={f.min ?? 0}
            required
            value={rules[f.key] as number | null}
            onChange={(x) => setRules({ ...rules, [f.key]: x })}
            hint={hintOf(f)}
            error={fieldError(save.error, `rules.${f.key}`)}
          />
        ) : (
          <NumberField
            key={f.key}
            label={f.label}
            unit={f.unit}
            decimals={f.decimals ?? 0}
            min={f.min ?? 0}
            max={f.max}
            required
            value={rules[f.key] as number | null}
            onChange={(x) => setRules({ ...rules, [f.key]: x })}
            hint={hintOf(f)}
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
      <Section title="Categories" hint="Saved one by one. A change counts for auctions that open later.">
        <CategoryRates commissionOn={rules.commissionOn === true} />
      </Section>

      <form onSubmit={submit} className="space-y-8 lg:space-y-10">
        <Section title="Revenue" hint="Each can be switched off.">
          <div className="space-y-4">
            {flag('commissionOn', 'Commission', 'Off: suppliers keep the whole price.')}
            {rules.commissionOn === true && fields(commission)}
            {flag('plansOn', 'Supplier plans', 'Off: everyone has the limits of Pro at the price of Free, with the category commission.')}
            {rules.plansOn === true && fields(plans)}
            {flag('plusOn', 'Plus for households', 'Needs commission on. Off: nobody can join; running periods end at their end.')}
            <FieldNote text={fieldError(save.error, 'rules.plusOn')} />
            {rules.plusOn === true && fields(plus)}
          </div>
        </Section>
        <Section title="Auctions">{fields(auction)}</Section>
        <Section title="Deadlines">{fields(deadlines)}</Section>
        <Section title="Disputed problems" hint="Decided by these rules after the time above; no admin needed.">
          {fields(claims)}
        </Section>
        <Section title="Suspension">
          <div className="space-y-4">
            {fields(suspension)}
            {fields(record)}
          </div>
        </Section>
        <Section title="Early payout" hint="Paid from the provider's held money; settled at the report time.">
          {fields(early)}
        </Section>
        <Section title="Households, payers and captains">{fields(households)}</Section>
        <Section title="Reference prices and receipts">{fields(prices)}</Section>
        <Section title="Provider fees" hint="Guesses of the test provider, used only for the Overview after fees.">
          {fields(fees)}
        </Section>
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
