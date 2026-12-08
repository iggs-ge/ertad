import { type Choice, ClockField, fieldError, NumberField, SelectField } from '../forms'
import { Button, IconButton } from '../ui'

/** One visit window as a form holds it; `day` is a Day on a bid and "0" / "1" / "2" (D, D − 1, D − 2) on a price-list row. */
export interface WindowDraft {
  day: string
  from: string
  to: string
  visits: number | null
}

/** S-9.1 and TECHNICAL BidInput.windows: 1 to 3 windows of at most 4 h, not overlapping. The server checks them again. */
export const MAX_WINDOWS = 3
const MAX_MINUTES = 4 * 60
const minutes = (clock: string) => Number(clock.slice(0, 2)) * 60 + Number(clock.slice(3, 5))

/** What is wrong with one window before it is sent, in the words of the contract; '' when nothing is. */
export function windowProblem(x: WindowDraft, others: WindowDraft[]) {
  const length = minutes(x.to) - minutes(x.from)
  if (length <= 0) return 'The end must be after the start.'
  if (length > MAX_MINUTES) return 'At most 4 hours'
  if (others.some((o) => o.day === x.day && minutes(o.from) < minutes(x.to) && minutes(x.from) < minutes(o.to))) return 'Windows must not overlap'
  return ''
}

export const windowsReady = (windows: WindowDraft[]) =>
  windows.length >= 1 && windows.length <= MAX_WINDOWS && windows.every((x, i) => x.visits !== null && windowProblem(x, windows.slice(0, i)) === '')

/**
 * The service windows of a bid or a price-list row (S-9.1): for each a day, from and to, and the most visits the supplier can do in it.
 * Households pick one at Yes; those beyond the visits wait for the next group.
 */
export function ServiceWindows({ days, value, onChange, error }: { days: Choice<string>[]; value: WindowDraft[]; onChange: (windows: WindowDraft[]) => void; error: unknown }) {
  const set = (i: number, x: WindowDraft) => onChange(value.map((w, j) => (j === i ? x : w)))
  return (
    <fieldset className="space-y-3">
      <legend className="text-[15px] font-medium">Visit windows</legend>
      <p className="text-sm text-muted">1 to 3 windows, each at most 4 hours, with the most homes your team can visit in it. Households choose one; the rest wait for the next group.</p>
      {fieldError(error, 'windows') && <p className="text-sm text-bad">{fieldError(error, 'windows')}</p>}
      <ol className="space-y-4">
        {value.map((x, i) => {
          const problem = windowProblem(x, value.slice(0, i))
          return (
            <li key={i} className="space-y-2 border-t border-line pt-3 first:border-t-0 first:pt-0">
              <div className="flex items-center justify-between gap-2">
                <p className="font-medium">Window {i + 1}</p>
                {value.length > 1 && <IconButton icon="remove" label={`Remove window ${i + 1}`} onClick={() => onChange(value.filter((_, j) => j !== i))} />}
              </div>
              <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
                <div className="col-span-2 sm:col-span-1">
                  <SelectField label="Day" value={x.day} onChange={(day) => set(i, { ...x, day })} options={days} error={fieldError(error, `windows[${i}].day`)} />
                </div>
                <ClockField label="From" value={x.from} onChange={(from) => set(i, { ...x, from })} error={fieldError(error, `windows[${i}].from`)} />
                <ClockField label="To" value={x.to} onChange={(to) => set(i, { ...x, to })} error={fieldError(error, `windows[${i}].to`) ?? (problem || undefined)} />
                <div className="col-span-2 sm:col-span-1">
                  <NumberField
                    label="Most visits"
                    decimals={0}
                    min={1}
                    max={500}
                    required
                    value={x.visits}
                    onChange={(visits) => set(i, { ...x, visits })}
                    error={fieldError(error, `windows[${i}].visits`)}
                  />
                </div>
              </div>
            </li>
          )
        })}
      </ol>
      {value.length < MAX_WINDOWS ? (
        <Button kind="plain" icon="plus" className="-ml-2" onClick={() => onChange([...value, { ...value[value.length - 1], visits: null }])}>
          Add a window
        </Button>
      ) : (
        <p className="text-sm text-muted">3 windows is the most.</p>
      )}
    </fieldset>
  )
}
