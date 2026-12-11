import { expect, test } from 'vitest'
import { amount, clockOf, day, dayOf, dayWithYear, moment, money, month, parseNumber, percent, slot, time, timeFrom } from '../src/lib/format'

const plain = (text: string) => text.replaceAll('\u00a0', ' ').replaceAll('\u2060', '')

test('money has two decimals and a real minus', () => {
  expect(plain(money(1.3))).toBe('1.30 ₾')
  expect(plain(money(1249))).toBe('1,249.00 ₾')
  expect(plain(money(-2.62))).toBe('−2.62 ₾')
})

test('amounts have the unit in the right number', () => {
  expect(plain(amount(10, 'kg'))).toBe('10 kg')
  expect(plain(amount(0.5, 'l'))).toBe('0.5 l')
  expect(plain(amount(1, 'pack'))).toBe('1 pack')
  expect(plain(amount(14, 'm3'))).toBe('14 m³')
  expect(plain(amount(2, 'piece'))).toBe('2 pieces')
})

test('times are in Tbilisi, also over midnight', () => {
  expect(time('2026-12-20T16:00:00Z')).toBe('Sun 20 Dec, 20:00')
  expect(dayOf('2026-12-20T21:30:00Z')).toBe('2026-12-21')
  expect(clockOf('2026-12-20T20:00:00Z')).toBe('00:00')
  expect(moment('2026-12-20', '20:00')).toBe('2026-12-20T16:00:00Z')
})

test('days, months, slots and percent', () => {
  expect(day('2026-12-26')).toBe('Sat 26 Dec')
  expect(dayWithYear('2026-01-02')).toBe('2 Jan 2026')
  expect(month('2026-12')).toBe('Dec')
  expect(month('2026-12', true)).toBe('December 2026')
  expect(plain(slot({ from: '17:00', to: '19:00' }))).toBe('17–19')
  expect(plain(slot({ from: '09:30', to: '12:00' }))).toBe('09:30–12')
  expect(percent(0.05)).toBe('5%')
})

test.each([
  ['10 000', 10000],
  ['10,000', 10000],
  ['1,5', 1.5],
  ['1.5', 1.5],
  ['', null],
  ['two', Number.NaN],
  ['1.2.3', Number.NaN],
])('reads %j as people type it', (text, value) => {
  expect(parseNumber(text)).toEqual(value)
})

test('timeFrom says "today" on the day itself, so a deadline of hours does not read as days (Pay, review of cycle 5)', () => {
  expect(plain(timeFrom('2026-12-07T16:00:00Z', '2026-12-07'))).toBe('today, Mon 7 Dec, 20:00')
  expect(plain(timeFrom('2026-12-08T16:00:00Z', '2026-12-07'))).toBe('Tue 8 Dec, 20:00')
})
