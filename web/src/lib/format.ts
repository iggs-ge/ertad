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
  return { day: `${p.year}-${p.month}-${p.day}`, clock: `${p.hour}:${p.minute}` }
}

const digits = (value: number, min: number, max: number) =>
  (value < 0 ? '−' : '') + Math.abs(value).toLocaleString('en-US', { minimumFractionDigits: min, maximumFractionDigits: max })

/** "1.31 ₾". Always two decimals, as in a shop. */
export const money = (value: Money) => `${digits(value, 2, 2)}${NBSP}₾`

/** Without the sign, for columns with ₾ in their heading. */
export const plainMoney = (value: Money) => digits(value, 2, 2)

/** "10 kg", "0.5 l", "1 pack", "2 packs" */
export const amount = (value: Amount, unit: Unit) => `${digits(value, 0, 3)}${NBSP}${unitName(value, unit)}`

/** The unit after a number: "packs" after 2. */
export const unitName = (value: Amount, unit: Unit) => (unit === 'kg' || unit === 'l' || value === 1 ? unit : `${unit}s`)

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

/** "Sun 20 Dec, 20:00" */
export function time(value: Time) {
  const t = inTbilisi(value)
  return `${day(t.day)}, ${t.clock}`
}

/** "Mon 28 Dec": the last day of a pickup time, which ends at midnight. */
export const lastDay = (until: Time) => day(dayOf(new Date(Date.parse(until) - 60_000).toISOString()))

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
