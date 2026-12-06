import { expect, test } from 'vitest'
import { savedMonth, sinceFirst } from '../../src/components/member/parts'

// The server leaves the Plus fee out of a month's `saved` and gives it as `plusFees` (TECHNICAL.md SavingsPage.months).
const months = [
  { month: '2026-10', saved: 0, plusFees: 0 },
  { month: '2026-11', saved: 12.5, plusFees: -4 },
  { month: '2026-12', saved: 0, plusFees: -4 },
]

test('a month that holds only the Plus fee so far does not lead; the last month with savings does (M-9)', () => {
  expect(savedMonth(0, months, '2026-12')).toEqual({
    month: '2026-11',
    saved: 12.5,
  })
})

test('this month leads once it has a saving, or when there is no earlier one', () => {
  expect(savedMonth(3.2, months, '2026-12')).toEqual({
    month: '2026-12',
    saved: 3.2,
  })
  expect(savedMonth(0, [{ month: '2026-12', saved: 0, plusFees: -4 }], '2026-12')).toEqual({ month: '2026-12', saved: 0 })
})

test('the month bars start at the first month with something in it, a Plus fee included', () => {
  expect(sinceFirst(months).map((x) => x.month)).toEqual(['2026-11', '2026-12'])
  expect(
    sinceFirst([
      { month: '2026-11', saved: 0, plusFees: -4 },
      { month: '2026-12', saved: 0, plusFees: 0 },
    ]).map((x) => x.month),
  ).toEqual(['2026-11', '2026-12'])
  expect(
    sinceFirst([
      { month: '2026-11', saved: 0, plusFees: 0 },
      { month: '2026-12', saved: 0, plusFees: 0 },
    ]).map((x) => x.month),
  ).toEqual(['2026-12'])
})
