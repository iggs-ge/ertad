import type { Amount, Clock, Day, Money, Time, Unit, Window } from '../api/types'

// Times are in Tbilisi, like in the texts of the server: "Sun 20 Dec, 20:00", "Sat 26 Dec", "10 kg", "2 packs".

const WEEKDAYS = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat']
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
const LONG_MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December']
const NBSP = '\u00a0'

const tbilisi = new Intl.DateTimeFormat('en-GB', {
  timeZone: 'Asia/Tbilisi',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
})

function inTbilisi(value: Time) {
  const p = Object.fromEntries(tbilisi.formatToParts(new Date(value)).map((x) => [x.type, x.value]))
  return {
    day: `${p.year}-${p.month}-${p.day}`,
    clock: `${p.hour}:${p.minute}`,
  }
}

const digits = (value: number, min: number, max: number) =>
  (value < 0 ? '−' : '') +
  Math.abs(value).toLocaleString('en-US', {
    minimumFractionDigits: min,
    maximumFractionDigits: max,
  })

/** "1.31 ₾". Always two decimals, as in a shop. */
export const money = (value: Money) => `${digits(value, 2, 2)}${NBSP}₾`

/** Without the sign, for columns with ₾ in their heading. */
export const plainMoney = (value: Money) => digits(value, 2, 2)

/** "10 kg", "0.5 l", "1 pack", "2 packs" */
export const amount = (value: Amount, unit: Unit) => `${digits(value, 0, 3)}${NBSP}${unitName(value, unit)}`

/** The unit after a number: "packs" after 2; m3 is "m³". */
export const unitName = (value: Amount, unit: Unit) =>
  unit === 'm3' ? 'm³' : unit === 'kg' || unit === 'l' || value === 1 ? unit : `${unit}s`

export const number = (value: number, maxDigits = 0) => digits(value, 0, maxDigits)

/** 0.05 -> "5%" */
export const percent = (share: number) => `${digits(share * 100, 0, 1)}%`

/** "Sat 26 Dec" */
export function day(value: Day) {
  const [y, m, d] = value.split('-').map(Number)
  return `${WEEKDAYS[new Date(Date.UTC(y, m - 1, d)).getUTCDay()]} ${d} ${MONTHS[m - 1]}`
}

/** "26 Dec 2026", for things that can be long ago: when a price was seen, past orders. */
export function dayWithYear(value: Day) {
  const [y, m, d] = value.split('-').map(Number)
  return `${d} ${MONTHS[m - 1]} ${y}`
}

/** "1 Sep" in today's year, "1 Sep 2027" in another: when a seasonal event opens (7.9). */
export function opensDay(value: Day, today: Day | undefined) {
  const [y, m, d] = value.split('-').map(Number)
  return `${d} ${MONTHS[m - 1]}${today?.slice(0, 4) === String(y) ? '' : ` ${y}`}`
}

/** "Sun 20 Dec, 20:00" */
export function time(value: Time) {
  const t = inTbilisi(value)
  return `${day(t.day)}, ${t.clock}`
}

/** "today, Mon 7 Dec, 20:00" on the day itself, else "Tue 8 Dec, 20:00": a deadline of hours, not days, reads so (as Home's last collect day). */
export const timeFrom = (value: Time, today: Day) => `${dayOf(value) === today ? 'today, ' : ''}${time(value)}`

/** The Tbilisi day of a moment, as YYYY-MM-DD. */
export const dayOf = (value: Time): Day => inTbilisi(value).day

/** The Tbilisi time of a moment: "20:00". */
export const clockOf = (value: Time): Clock => inTbilisi(value).clock

/** The moment of a Tbilisi day and clock time. Georgia is at UTC+4 the whole year. */
export const moment = (value: Day, clock: Clock): Time => new Date(`${value}T${clock}:00+04:00`).toISOString().replace('.000Z', 'Z')

/** "17–19", and "17:30–19" when a half hour is needed. */
// The word joiners (U+2060) keep it on one line.
export const slot = ({ from, to }: Window) => `${short(from)}⁠–⁠${short(to)}`
const short = (clock: Clock) => (clock.endsWith(':00') ? String(Number(clock.slice(0, 2))) : clock)

/** "2026-12" -> "Dec", or with `long` "December 2026" */
export function month(value: string, long = false) {
  const index = Number(value.slice(5, 7)) - 1
  return long ? `${LONG_MONTHS[index]} ${value.slice(0, 4)}` : MONTHS[index]
}

/** Reads what people type: "10 000", "10,000", "1.5" and "1,5". Null when empty, NaN when it is not a number. */
export function parseNumber(text: string): number | null {
  let value = text.replace(/\s/g, '')
  if (value === '') return null
  value = /^-?\d{1,3}(,\d{3})+(\.\d+)?$/.test(value) ? value.replaceAll(',', '') : value.replace(',', '.')
  return /^-?(\d+\.?\d*|\.\d+)$/.test(value) ? Number(value) : Number.NaN
}

/** The Monday of the week of a day (G-14: notifications by week). */
export function weekOf(value: Day): Day {
  const [y, m, d] = value.split('-').map(Number)
  const date = new Date(Date.UTC(y, m - 1, d))
  date.setUTCDate(date.getUTCDate() - ((date.getUTCDay() + 6) % 7))
  return date.toISOString().slice(0, 10)
}

/** Whole days from one day to another (both YYYY-MM-DD). */
export const daysBetween = (from: Day, to: Day) => Math.round((Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000)

/** G-15: a span of hours from the session's terms, never a literal in the web. */
export const hours = (n: number) => `${n} hour${n === 1 ? '' : 's'}`
