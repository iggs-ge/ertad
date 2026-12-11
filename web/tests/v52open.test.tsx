import { screen, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import { dato, payerHousehold } from '../dev/member/data5'
import { renderApp, sessions } from './app'
import * as a from './admin/data'
import { groups, home, payPage, savings, wishes } from './member/data'
import * as s from './supplier/data'

// Version 5.2, the open points of the 5.1 run, web. Made-up data.

// ---- one savings total, the same on Home and Savings (DESIGN 8: the web never works out a saving) ----

test('Home and Savings show the server’s one total under the same words; Plus fees paid are named, not subtracted again', async () => {
  // savings(): total 48.31 with Plus fees −8.00 in it.
  renderApp('/', sessions.member, { 'GET /member/home': home(groups(), []), 'GET /member/savings': savings() })
  await screen.findByText(/^48\.31.₾ in total, after Plus fees\.$/)
  expect(screen.queryByText(/56\.31/)).toBeNull()
})

test('/savings: “In total” is the same 48.31 and says the Plus fees it is after', async () => {
  renderApp('/savings', sessions.member, { 'GET /member/savings': savings(), 'GET /member/savings/lines': [] })
  const total = (await screen.findByText('In total')).parentElement!
  within(total).getByText(/^48\.31.₾$/)
  within(total).getByText(/^After Plus fees of −8\.00.₾$/)
})

test('/savings: the Plus fee of a month never wraps its ₾ onto a line of its own', async () => {
  renderApp('/savings', sessions.member, { 'GET /member/savings': savings(), 'GET /member/savings/lines': [] })
  const fee = (await screen.findByText(/^Plus fee paid in /)).parentElement!
  const amount = within(fee).getByText(/^−2\.00.₾$/)
  expect(amount.className).toContain('whitespace-nowrap')
  expect(amount.className).toContain('shrink-0')
})

// ---- /pay with every row answered says that nothing needs the person now ----

const answered = () => {
  const page = payPage(wishes(groups()))
  return { ...page, items: page.items.map((x) => ({ ...x, answer: 'yes' as const, canPay: false, canNo: false, canLower: false, nextTime: null })), toPayTotal: 0 }
}

test('/pay with nothing asked: “Nothing to pay now” first with the way on, the answers below, and no “Before you pay”', async () => {
  renderApp('/pay', sessions.member, { 'GET /member/pay': answered() })
  const nothing = await screen.findByText('Nothing to pay now')
  expect(screen.getByRole('link', { name: 'See the groups' }).getAttribute('href')).toBe('/groups')
  const list = screen.getByRole('heading', { name: 'Already answered' })
  expect(nothing.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  expect(screen.queryByText('Before you pay')).toBeNull()
  expect(screen.queryByText(/How the hold works/)).toBeNull()
  expect(screen.queryByRole('button', { name: /^Pay/ })).toBeNull()
  // The body breaks long words anywhere (index.css); an amount beside a label must not lose its ₾ to a line of its own.
  const list2 = within(list.closest('section')!)
  for (const x of list2.getAllByText(/^\d+\.\d\d.₾$/)) expect(x.className).toContain('whitespace-nowrap')
})

test('/payer/h/:id/pay with nothing asked: the same line, and the way back to the home', async () => {
  renderApp('/payer/h/1/pay', dato, { 'GET /payer/h/1/pay': answered(), 'GET /payer/h/1': payerHousehold([]) })
  await screen.findByText('Nothing to pay now')
  screen.getByRole('link', { name: /^Back to / })
  expect(screen.queryByText('Before you pay')).toBeNull()
})

test('/pay with a price asked keeps the terms and has no “Nothing to pay now”', async () => {
  renderApp('/pay', sessions.member, { 'GET /member/pay': payPage(wishes(groups())) })
  await screen.findByText('Before you pay')
  expect(screen.queryByText('Nothing to pay now')).toBeNull()
})

// ---- supplier record: each count once, with its limit ----

test('/supplier/profile: the record says each count once, as the server’s sentence with what suspends; no tiles', async () => {
  renderApp('/supplier/profile', s.kartliSession, { 'GET /supplier/profile': s.ownProfile })
  const record = (await screen.findByRole('heading', { name: 'Your record' })).closest('section')!
  for (const x of s.ownProfile.record.thresholds) within(record).getByText(x)
  expect(within(record).queryByText('Missed orders')).toBeNull()
  expect(within(record).queryByText('Rating counted')).toBeNull()
  expect(record.querySelector('dl')).toBeNull()
})

// ---- a coming auction: said once, and the one thing to do ----

test('/supplier/auctions/:id before the opening: “fixed” is said once, no Ceiling row, and “Bid by price list” is offered', async () => {
  renderApp(`/supplier/auctions/${s.comingAuction.groupId}`, s.kartliSession, { [`GET /supplier/auctions/${s.comingAuction.groupId}`]: s.comingAuction })
  const box = await screen.findByRole('region', { name: 'When bidding opens' })
  expect(within(box).getByRole('link', { name: 'Bid by price list' }).getAttribute('href')).toBe('/supplier/price-list')
  expect(screen.getAllByText(/fixed/)).toHaveLength(1)
  expect(screen.queryByText('Ceiling')).toBeNull()
})

// ---- admin payments: references at 14 px ----

test('/admin/payments: provider references are 14 px (DESIGN 3)', async () => {
  renderApp('/admin/payments', a.adminSession, { 'GET /admin/cases': a.cases, 'GET /admin/categories': a.categories, 'GET /admin/payments': a.paymentsPage })
  const ref = a.paymentsPage.rows.find((x) => x.reference)!.reference!
  const cell = await screen.findByText(ref)
  expect(cell.className).toMatch(/\btext-sm\b/)
  expect(cell.className).not.toMatch(/text-xs/)
})
