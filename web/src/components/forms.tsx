import { useEffect, useId, useRef, useState, type InputHTMLAttributes, type ReactNode, type SyntheticEvent } from 'react'
import { ApiError } from '../api/client'
import type { AddressInput, Amount, Money, Unit } from '../api/types'
import { amount, money, number, parseNumber, unitName } from '../lib/format'
import { buttonClass, IconButton } from './ui'

export const inputClass =
  'min-h-11 w-full rounded-lg border border-edge bg-surface px-3 py-2 text-base text-ink placeholder:text-muted disabled:bg-well disabled:text-muted aria-invalid:border-bad aria-invalid:ring-1 aria-invalid:ring-bad lg:text-[15px]'

/** The sentence of the server for one field, like "items[0].amount" (G-6). */
export const fieldError = (error: unknown, field: string) => (error instanceof ApiError ? error.problem?.errors?.[field]?.join(' ') : undefined)

export interface FieldProps {
  label: string
  hint?: ReactNode
  error?: string
  hideLabel?: boolean
}

export function FieldShell({
  id,
  label,
  hint,
  error,
  hideLabel,
  children,
}: FieldProps & { id: string; children: (describedBy: string | undefined) => ReactNode }) {
  return (
    <div className="min-w-0">
      <label htmlFor={id} className={hideLabel ? 'sr-only' : 'mb-1 block text-[15px] font-medium'}>
        {label}
      </label>
      {children(hint || error ? `${id}-note` : undefined)}
      {(error || hint) && (
        <p id={`${id}-note`} className={`mt-1 text-sm ${error ? 'text-bad' : 'text-muted'}`}>
          {error || hint}
        </p>
      )}
    </div>
  )
}

/**
 * Blocks the form with our own sentence. A wrong value is named when the person leaves the field, an empty one only
 * after a try to send: a message on leaving would move the button that is being tapped.
 */
export function useValidity<T extends HTMLInputElement | HTMLTextAreaElement>(message: string) {
  const ref = useRef<T>(null)
  const [touched, setTouched] = useState(false)
  useEffect(() => ref.current?.setCustomValidity(message), [message])
  return { ref, shown: touched ? message : '', onBlur: () => ref.current?.value.trim() && setTouched(true), onInvalid: (e: SyntheticEvent<T>) => showAtField(e, setTouched) }
}

/**
 * Only our sentence at the field: the browser's own bubble is cancelled, so a mistake is not said twice. The browser then moves no focus,
 * so the first invalid field of the form takes it (the events come in the order of the form).
 */
function showAtField(e: SyntheticEvent<HTMLElement>, setTouched: (touched: boolean) => void) {
  e.preventDefault()
  setTouched(true)
  if (!document.activeElement?.matches(':invalid')) e.currentTarget.focus()
}

const MISSING = 'Please fill this in.'

type TextProps = FieldProps &
  Pick<InputHTMLAttributes<HTMLInputElement>, 'name' | 'autoComplete' | 'placeholder' | 'min' | 'max' | 'disabled' | 'inputMode'> & {
    value: string
    onChange: (value: string) => void
    required?: boolean
    type?: 'text' | 'email' | 'password' | 'tel' | 'date' | 'search'
    /** As in TECHNICAL.md 11.2. */
    maxLength?: number
    /** What is wrong with the text, in our words. Empty = fine. */
    check?: (value: string) => string
  }

export function TextField({ label, hint, error: serverError, hideLabel, value, onChange, required = false, type = 'text', check, maxLength = 200, ...input }: TextProps) {
  const id = useId()
  const { ref, shown, ...events } = useValidity<HTMLInputElement>(value.trim() ? (check?.(value) ?? '') : required ? MISSING : '')
  const error = serverError || shown
  return (
    <FieldShell id={id} label={label} hint={hint} hideLabel={hideLabel} error={error}>
      {(describedBy) => (
        <input
          autoComplete="off"
          spellCheck={type === 'text' ? undefined : false}
          {...input}
          ref={ref}
          id={id}
          type={type}
          value={value}
          onChange={(e) => onChange(e.target.value)}
          maxLength={type === 'date' ? undefined : maxLength}
          aria-required={required || undefined}
          aria-invalid={Boolean(error) || undefined}
          aria-describedby={describedBy}
          className={inputClass}
          {...events}
        />
      )}
    </FieldShell>
  )
}

export function TextArea({
  value,
  onChange,
  required = false,
  rows = 4,
  maxLength = 2000,
  placeholder,
  ...field
}: FieldProps & { value: string; onChange: (value: string) => void; required?: boolean; rows?: number; maxLength?: number; placeholder?: string }) {
  const id = useId()
  const { ref, shown, ...events } = useValidity<HTMLTextAreaElement>(required && !value.trim() ? MISSING : '')
  const error = field.error || shown
  return (
    <FieldShell id={id} {...field} error={error}>
      {(describedBy) => (
        <textarea
          ref={ref}
          id={id}
          rows={rows}
          value={value}
          onChange={(e) => onChange(e.target.value)}
          maxLength={maxLength}
          placeholder={placeholder}
          aria-required={required || undefined}
          aria-invalid={Boolean(error) || undefined}
          aria-describedby={describedBy}
          className={inputClass}
          {...events}
        />
      )}
    </FieldShell>
  )
}

/**
 * Accepts 10000, 10 000, 1.5 and 1,5. Gives null for an empty field and for everything that is wrong, so half a number is never used;
 * the form cannot be sent meanwhile.
 */
export function NumberField({
  value,
  onChange,
  min,
  max,
  tooHigh,
  decimals = 2,
  money: isMoney = false,
  required = false,
  unit,
  placeholder,
  disabled,
  ...field
}: FieldProps & {
  value: number | null
  onChange: (value: number | null) => void
  min?: number
  max?: number
  /** What is wrong above the maximum, when the number alone does not say it. */
  tooHigh?: string
  decimals?: number
  /** Shows 1.30, not 1.3. */
  money?: boolean
  required?: boolean
  unit?: string
  placeholder?: string
  disabled?: boolean
}) {
  const id = useId()
  const written = value === null ? '' : isMoney ? value.toFixed(2) : String(value)
  const [text, setText] = useState(written)
  const [sent, setSent] = useState(value)
  // Follow a value that changed outside this field, but never rewrite what is being typed.
  if (value !== sent) {
    setSent(value)
    setText(written)
  }

  function problemOf(typed: string) {
    const parsed = parseNumber(typed)
    if (parsed === null) return ''
    if (Number.isNaN(parsed)) return 'Please write a number, for example 1.50.'
    if (Number(parsed.toFixed(decimals)) !== parsed) return decimals === 0 ? 'Please write a whole number.' : `At most ${decimals} digits after the point.`
    if (min !== undefined && parsed < min) return `At least ${number(min, 3)}.`
    return max !== undefined && parsed > max ? (tooHigh ?? `At most ${number(max, 3)}.`) : ''
  }
  const { ref, shown, ...events } = useValidity<HTMLInputElement>(required && !text.trim() ? MISSING : problemOf(text))
  const error = field.error || shown

  return (
    <FieldShell id={id} {...field} error={error}>
      {(describedBy) => (
        <div className="relative">
          <input
            ref={ref}
            id={id}
            type="text"
            inputMode="decimal"
            autoComplete="off"
            value={text}
            placeholder={placeholder}
            disabled={disabled}
            onChange={(e) => {
              const typed = e.target.value
              const next = problemOf(typed) ? null : parseNumber(typed)
              setText(typed)
              setSent(next)
              if (next !== value) onChange(next)
            }}
            aria-required={required || undefined}
            aria-invalid={Boolean(error) || undefined}
            aria-describedby={describedBy}
            className={`${inputClass} tabular-nums ${unit ? 'pr-20' : ''}`}
            {...events}
          />
          {unit && <span className="pointer-events-none absolute inset-y-0 right-3 flex items-center text-sm text-muted">{unit}</span>}
        </div>
      )}
    </FieldShell>
  )
}

/** A highest price, a goods price, a delivery cost. `unit` gives "₾ per kg". */
export function MoneyField({ unit, min = 0.01, ...field }: Omit<Parameters<typeof NumberField>[0], 'unit' | 'decimals' | 'money'> & { unit?: Unit }) {
  return <NumberField money min={min} max={100_000} unit={unit ? `₾ per ${unitName(1, unit)}` : '₾'} {...field} />
}

/** "The normal shop price is 1.80 ₾. Use it": fills a field with one tap. */
export function SuggestPrice({ price, text, onUse }: { price: Money; text: string; onUse: (price: Money) => void }) {
  return (
    <span className="flex flex-wrap items-center gap-x-3 gap-y-1">
      <span>
        {text} {money(price)}.
      </span>
      <button type="button" onClick={() => onUse(price)} className={buttonClass()}>
        Use it
      </button>
    </span>
  )
}

/** Every half hour, written as Ertad writes times (17:00), whatever the browser's language. A time saved before stays in the list. */
const CLOCKS = Array.from({ length: 48 }, (_, i) => `${String(Math.floor(i / 2)).padStart(2, '0')}:${i % 2 ? '30' : '00'}`)
export function ClockField({ value, onChange, ...field }: FieldProps & { value: string; onChange: (value: string) => void }) {
  const clocks = CLOCKS.includes(value) ? CLOCKS : [...CLOCKS, value].toSorted()
  return <SelectField {...field} value={value} onChange={onChange} options={clocks.map((x) => ({ value: x, label: x }))} />
}

/** How much of a product: − 10 kg +. One tap is the smallest amount of the product. */
export function AmountField({
  value,
  onChange,
  unit,
  smallest,
  most,
  aboveMost = `The most for one household is ${amount(most, unit)}.`,
  disabled,
  ...field
}: FieldProps & { value: Amount | null; onChange: (value: Amount | null) => void; unit: Unit; smallest: Amount; most: Amount; aboveMost?: string; disabled?: boolean }) {
  const id = useId()
  const [text, setText] = useState(value === null ? '' : String(value))
  const [sent, setSent] = useState(value)
  if (value !== sent) {
    setSent(value)
    setText(value === null ? '' : String(value))
  }

  const parts = (x: number) => Math.round((x / smallest) * 1000) / 1000
  function problemOf(typed: string) {
    const parsed = parseNumber(typed)
    if (parsed === null) return MISSING
    if (Number.isNaN(parsed)) return 'Please write a number.'
    if (parsed < smallest) return `The smallest amount is ${amount(smallest, unit)}.`
    if (parsed > most) return aboveMost
    return Number.isInteger(parts(parsed)) ? '' : `In steps of ${amount(smallest, unit)}.`
  }
  const { ref, shown, ...events } = useValidity<HTMLInputElement>(problemOf(text))
  const error = field.error || shown

  function step(by: 1 | -1) {
    const from = parseNumber(text) || 0
    const count = by > 0 ? Math.floor(parts(from)) + 1 : Math.ceil(parts(from)) - 1
    onChange(Math.min(most, Math.max(smallest, Number((count * smallest).toFixed(3)))))
  }

  return (
    <FieldShell id={id} {...field} error={error}>
      {(describedBy) => (
        <div
          className={`flex w-full max-w-60 items-center rounded-lg border bg-surface has-[input:focus-visible]:outline-3 has-[input:focus-visible]:outline-offset-2 has-[input:focus-visible]:outline-accent ${error ? 'border-bad' : 'border-edge'}`}
        >
          <IconButton icon="minus" label={`Less: ${field.label}`} disabled={disabled || (value ?? 0) <= smallest} onClick={() => step(-1)} />
          <span className="flex min-w-0 flex-1 items-baseline justify-center gap-1.5">
            <input
              ref={ref}
              id={id}
              type="text"
              inputMode="decimal"
              autoComplete="off"
              value={text}
              disabled={disabled}
              onChange={(e) => {
                const typed = e.target.value
                const next = problemOf(typed) ? null : parseNumber(typed)
                setText(typed)
                setSent(next)
                if (next !== value) onChange(next)
              }}
              aria-invalid={Boolean(error) || undefined}
              aria-describedby={describedBy}
              style={{ width: `${Math.max(2, text.length) + 0.5}ch` }}
              className="max-w-[60%] bg-transparent text-right text-lg font-semibold tabular-nums outline-none"
              {...events}
            />
            <span className="text-muted">{unitName(value ?? 0, unit)}</span>
          </span>
          <IconButton icon="plus" label={`More: ${field.label}`} disabled={disabled || (value ?? 0) >= most} onClick={() => step(1)} />
        </div>
      )}
    </FieldShell>
  )
}

export interface Choice<T extends string> {
  value: T
  label: string
}

export function SelectField<T extends string>({
  value,
  onChange,
  options,
  disabled,
  ...field
}: FieldProps & { value: T; onChange: (value: T) => void; options: Choice<T>[]; disabled?: boolean }) {
  const id = useId()
  return (
    <FieldShell id={id} {...field}>
      {(describedBy) => (
        <select
          id={id}
          value={value}
          disabled={disabled}
          onChange={(e) => onChange(e.target.value as T)}
          aria-invalid={Boolean(field.error) || undefined}
          aria-describedby={describedBy}
          className={inputClass}
        >
          {options.map((o) => (
            <option key={o.value} value={o.value}>
              {o.label}
            </option>
          ))}
        </select>
      )}
    </FieldShell>
  )
}

/** One choice out of a few short words, all visible: how often, sort, a filter. Native radio buttons, so arrow keys work. */
export function Segmented<T extends string>({
  label,
  showLabel = false,
  value,
  onChange,
  options,
  error,
}: {
  label: string
  showLabel?: boolean
  value: T
  onChange: (value: T) => void
  options: Choice<T>[]
  /** What is missing or wrong, at the choice itself (DESIGN.md 6). */
  error?: string
}) {
  const name = useId()
  return (
    <fieldset aria-describedby={error ? `${name}-note` : undefined}>
      <legend className={showLabel ? 'mb-1 text-[15px] font-medium' : 'sr-only'}>{label}</legend>
      <div className="flex flex-wrap gap-2">
        {options.map((o) => (
          <label
            key={o.value}
            className="relative inline-flex min-h-11 items-center rounded-lg border border-edge bg-surface px-3.5 text-[15px] transition-colors duration-150 hover:bg-well has-checked:border-accent has-checked:bg-accent has-checked:font-medium has-checked:text-on-accent has-focus-visible:outline-3 has-focus-visible:outline-offset-2 has-focus-visible:outline-accent"
          >
            <input type="radio" name={name} value={o.value} checked={o.value === value} onChange={() => onChange(o.value)} className="absolute inset-0 opacity-0" />
            {o.label}
          </label>
        ))}
      </div>
      {error && (
        <p id={`${name}-note`} className="mt-1.5 text-sm text-bad">
          {error}
        </p>
      )}
    </fieldset>
  )
}

/** One choice where each option needs an explanation. `value: null` = nothing chosen yet, for choices that must have no default (M-7.4). */
export function ChoiceCards<T extends string>({
  label,
  value,
  onChange,
  options,
  error,
  required = false,
}: {
  label: string
  value: T | null
  onChange: (value: T) => void
  options: (Choice<T> & { text?: ReactNode; disabled?: boolean })[]
  error?: string
  required?: boolean
}) {
  const name = useId()
  const { ref, shown, onInvalid } = useValidity<HTMLInputElement>(required && value === null ? 'Please choose one.' : '')
  const note = error || shown
  return (
    <fieldset aria-describedby={note ? `${name}-note` : undefined}>
      <legend className="mb-2 font-medium">{label}</legend>
      <div className="space-y-2">
        {options.map((o, i) => (
          <label
            key={o.value}
            className="flex gap-3 rounded-xl border border-edge bg-surface p-4 transition-colors duration-150 hover:bg-well has-checked:border-accent has-checked:bg-accent-soft has-checked:ring-1 has-checked:ring-accent has-disabled:opacity-60 has-focus-visible:outline-3 has-focus-visible:outline-offset-2 has-focus-visible:outline-accent"
          >
            <input
              ref={i === 0 ? ref : undefined}
              type="radio"
              name={name}
              value={o.value}
              checked={o.value === value}
              disabled={o.disabled}
              onChange={() => onChange(o.value)}
              onInvalid={i === 0 ? onInvalid : undefined}
              className="mt-0.5 size-5 shrink-0 outline-none"
            />
            <span className="min-w-0">
              <span className="block font-medium">{o.label}</span>
              {o.text && <span className="mt-0.5 block text-[15px] text-muted">{o.text}</span>}
            </span>
          </label>
        ))}
      </div>
      {note && (
        <p id={`${name}-note`} className="mt-1.5 text-sm text-bad">
          {note}
        </p>
      )}
    </fieldset>
  )
}

export function Checkbox({ checked, onChange, disabled, hint, children }: { checked: boolean; onChange: (checked: boolean) => void; disabled?: boolean; hint?: ReactNode; children: ReactNode }) {
  return (
    <label className="flex min-h-11 items-start gap-3 py-2">
      <input type="checkbox" checked={checked} disabled={disabled} onChange={(e) => onChange(e.target.checked)} className="mt-0.5 size-5 shrink-0" />
      <span className="min-w-0">
        {children}
        {hint && <span className="block text-sm text-muted">{hint}</span>}
      </span>
    </label>
  )
}

/** Works at once, without "Save". In a form use a Checkbox. */
export function Switch({ checked, onChange, disabled, children }: { checked: boolean; onChange: (checked: boolean) => void; disabled?: boolean; children: ReactNode }) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      disabled={disabled}
      onClick={() => onChange(!checked)}
      className="inline-flex min-h-11 items-center gap-3 rounded-lg text-left disabled:opacity-50"
    >
      <span className={`relative h-7 w-12 shrink-0 rounded-full transition-colors duration-150 ${checked ? 'bg-accent' : 'bg-edge'}`}>
        <span className={`absolute top-1 left-1 size-5 rounded-full bg-surface transition-transform duration-150 ${checked ? 'translate-x-5' : ''}`} />
      </span>
      {children}
    </button>
  )
}

// ---- address (v5, M-10.1): street, number and flat, never one free text ----

export interface AddressDraft {
  street: string
  number: string
  flat: string
}
export const noAddress: AddressDraft = { street: '', number: '', flat: '' }
export const addressDraftOf = (address: AddressInput | null): AddressDraft =>
  address ? { street: address.street, number: address.number, flat: address.flat ?? '' } : noAddress
/** What is sent: null while street or number is missing. */
export const addressInputOf = (draft: AddressDraft): AddressInput | null =>
  draft.street.trim() && draft.number.trim() ? { street: draft.street.trim(), number: draft.number.trim(), flat: draft.flat.trim() || null } : null
export const addressReady = (draft: AddressDraft, flatNeeded = false) => addressInputOf(draft) !== null && (!flatNeeded || draft.flat.trim() !== '')

/**
 * Street, number and flat in one group. `flatNeeded` for captains and buildings (a house may leave the flat out).
 * `error(field)` gives the server's sentence of `address.street`, `address.number`, `address.flat`, or `address` for the whole address (shown in place of the hint).
 */
export function AddressFields({
  value,
  onChange,
  required = false,
  flatNeeded = false,
  error,
  hint = 'Only the supplier of your order sees it.',
}: {
  value: AddressDraft
  onChange: (value: AddressDraft) => void
  required?: boolean
  flatNeeded?: boolean
  error?: (field: string) => string | undefined
  hint?: string
}) {
  const note = useId()
  const whole = error?.('address')
  return (
    <fieldset className="space-y-3" aria-describedby={whole ? note : undefined}>
      <legend className="mb-1 text-[15px] font-medium">Address</legend>
      <div className="grid grid-cols-[minmax(0,1fr)_6.5rem] gap-3">
        <TextField label="Street" required={required} autoComplete="address-line1" maxLength={100} value={value.street} onChange={(street) => onChange({ ...value, street })} error={error?.('address.street')} />
        <TextField label="Number" required={required} maxLength={20} value={value.number} onChange={(x) => onChange({ ...value, number: x })} error={error?.('address.number')} />
      </div>
      <div className="max-w-48">
        <TextField
          label={flatNeeded ? 'Flat' : 'Flat (if any)'}
          required={required && flatNeeded}
          autoComplete="address-line2"
          maxLength={20}
          value={value.flat}
          onChange={(flat) => onChange({ ...value, flat })}
          error={error?.('address.flat')}
        />
      </div>
      <p id={note} className={`text-sm ${whole ? 'text-bad' : 'text-muted'}`}>
        {whole || hint}
      </p>
    </fieldset>
  )
}
