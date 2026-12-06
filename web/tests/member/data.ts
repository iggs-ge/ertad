// The made-up data of the member tests is the data of the member mock (web/dev/member/data.ts), so tests and the pages in the
// browser show the same households, groups and prices.
export * from '../../dev/member/data'
export const DAY = '2026-12-31'
export const groups = () => [...groupCards(), ...ownGroups()]
import { groupCards, ownGroups } from '../../dev/member/data'
