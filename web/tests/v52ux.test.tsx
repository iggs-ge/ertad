import { screen, waitFor, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import { dato, payerHome, payerHousehold } from '../dev/member/data5'
import { json, renderApp, sessions } from './app'
import * as a from './admin/data'
import { plus, savings } from './member/data'
import * as s from './supplier/data'

// Version 5.2, the UX walk of the built app, web. Made-up data.

const after = (first: Node, second: Node) => Boolean(first.compareDocumentPosition(second) & Node.DOCUMENT_POSITION_FOLLOWING)

// ---- /plus when Plus is not offered: the reason first, the offer once ----

const withPayer = { ...sessions.member, household: { ...sessions.member.household!, hasPayer: true } }
const allText = 'Orders your payer pays get no Plus return. Every order of your last 30 days was paid by Dato, so Plus would return nothing on them.'
const closed = {
  ...plus(),
  member: null,
  canJoin: false,
  needsCard: false,
  charging: false,
  review: null,
  period: null,
  last30Days: 0,
  paid: 0,
  gotBack: 0,
  netText: 'Paid 0.00, got back 0.00',
  payerText: allText,
}

test('/plus not offered: the server’s reason leads, the offer is said once as facts, no test mark, no zeros, no selling lead', async () => {
  renderApp('/plus', withPayer, { 'GET /member/plus': closed })
  const reason = await screen.findByText(allText)
  const offer = screen.getByRole('heading', { name: 'What Plus is' })
  expect(after(reason, offer)).toBe(true)
  expect(after(screen.getByRole('heading', { level: 1, name: 'Plus' }), reason)).toBe(true)
  screen.getByText(/offered again once your household pays an order with its own card/)
  within(offer.closest('section')!).getByText('Fee')
  // The offer once: no sentence saying the facts again, no “pays off”, no test mark, no “So far” of zeros, no ending section.
  expect(screen.queryByText(closed.text)).toBeNull()
  expect(screen.queryByText(/Pays off/)).toBeNull()
  expect(screen.queryByText(/Test payment/)).toBeNull()
  expect(screen.queryByRole('heading', { name: 'So far' })).toBeNull()
  expect(screen.queryByRole('heading', { name: 'Not for now' })).toBeNull()
  expect(screen.queryByText(/one tap/)).toBeNull()
})

test('/plus offered to a member: the offer, the test mark and “So far” stay', async () => {
  renderApp('/plus', sessions.member, { 'GET /member/plus': plus() })
  await screen.findByText(plus().text)
  screen.getByText(/Test payment/)
  screen.getByRole('heading', { name: 'So far' })
  screen.getByRole('heading', { name: 'Your membership' })
})

// ---- a payer without a recovery code is told on its home page and makes one there ----

test('/payer/h/:id without a recovery code: a notice says so, and making one shows the code once', async () => {
  let made = false
  const { user } = renderApp('/payer/h/1', dato, {
    'GET /payer/h/1': payerHousehold([]),
    'GET /payer/home': () => json({ ...payerHome(0), recoveryAt: made ? '2026-12-11T10:00:00Z' : null }),
    'POST /account/recovery-code': () => {
      made = true
      return json({ code: 'Pq7m-2xTp-9bWe' })
    },
  })
  const notice = (await screen.findByText('You have no recovery code')).parentElement!.parentElement!
  within(notice).getByText(/cannot get back in if you forget your password/)
  await user.click(within(notice).getByRole('button', { name: 'Make a recovery code' }))
  await screen.findByText('Pq7m-2xTp-9bWe')
  await waitFor(() => expect(screen.queryByText('You have no recovery code')).toBeNull())
})

test('/payer/h/:id with a recovery code: no notice', async () => {
  renderApp('/payer/h/1', dato, { 'GET /payer/h/1': payerHousehold([]), 'GET /payer/home': { ...payerHome(0), recoveryAt: '2026-11-02T10:00:00Z' } })
  await screen.findByText(/34\.20.₾ left/)
  expect(screen.queryByText('You have no recovery code')).toBeNull()
})

test('/payer/card without a code says “Make a recovery code” and nothing about an old one; with a code it offers a new one', async () => {
  const first = renderApp('/payer/card', dato, { 'GET /payer/home': { ...payerHome(0), recoveryAt: null } })
  const section = (await screen.findByRole('heading', { name: 'Recovery code' })).closest('section')!
  within(section).getByRole('button', { name: 'Make a recovery code' })
  expect(within(section).queryByText(/Lost it|old one/)).toBeNull()
  first.unmount()
  renderApp('/payer/card', dato, { 'GET /payer/home': { ...payerHome(0), recoveryAt: '2026-11-02T10:00:00Z' } })
  const again = (await screen.findByRole('heading', { name: 'Recovery code' })).closest('section')!
  within(again).getByRole('button', { name: 'Make a new recovery code' })
  within(again).getByText(/old one stops working at once/)
})

// ---- a price always with its unit ----

test('/supplier/orders: the row’s price says its unit', async () => {
  renderApp('/supplier/orders', s.kartliSession, { 'GET /supplier/orders': { toAccept: [], active: [s.activeOrder], past: [], waitingForPayout: [] } })
  await screen.findByText(/at 2\.05.₾ per kg\./)
})

test('/savings: a line’s price says its unit', async () => {
  const line = { date: '2026-12-12', name: 'Potatoes', groupId: 1, amount: 10, unit: 'kg' as const, price: 1.4, saved: 4, kind: 'order' as const }
  renderApp('/savings', sessions.member, { 'GET /member/savings': savings(), 'GET /member/savings/lines': [line] })
  await screen.findByText(/10.kg at 1\.40.₾ per kg/)
})

// ---- the ceiling rule once on /supplier ----

test('/supplier: “Coming” says once that the ceiling is fixed when bidding opens; its cards do not repeat it', async () => {
  const coming = s.comingRows.map((x) => ({ ...x, automaticAtLowest: 43 }))
  renderApp('/supplier', s.kartliSession, { 'GET /supplier/auctions': { ...s.auctions, coming } })
  const section = (await screen.findByRole('heading', { name: 'Coming' })).closest('section')!
  within(section).getByText(/43.kg would buy automatically at the ceiling$/)
  expect(within(section).getAllByText(/fixed/)).toHaveLength(1)
})

// ---- count bubbles at 14 px (DESIGN 3) ----

test('the bell and the admin Cases count are 14 px, not smaller', async () => {
  const first = renderApp('/notifications', { ...sessions.member, unread: 7 }, { 'GET /notifications': [] })
  const bell = await screen.findByRole('link', { name: 'Notifications, 7 new' })
  const bubble = within(bell).getByText('7')
  expect(bubble.className).toMatch(/\btext-sm\b/)
  expect(bubble.className).not.toMatch(/text-xs/)
  first.unmount()
  renderApp('/admin', a.adminSession, { 'GET /admin/cases': a.cases, 'GET /admin/overview': a.overview })
  // The rail is a desk-only aside; the count bubble sits in its Cases link.
  await screen.findByRole('heading', { name: 'Stops by week' })
  const link = document.querySelector('aside a[href="/admin/cases"]') as HTMLElement
  const count = within(link).getByText(/^\d+$/)
  expect(count.className).toMatch(/\btext-sm\b/)
  expect(count.className).not.toMatch(/text-xs/)
})

// ---- Stops by week: a solid second step, 2 px apart ----

test('/admin “Stops by week”: “Other reasons” is the solid accent-mid, not an alpha, with a 2 px gap', async () => {
  renderApp('/admin', a.adminSession, { 'GET /admin/cases': a.cases, 'GET /admin/overview': a.overview })
  const weeks = (await screen.findByRole('heading', { name: 'Stops by week' })).closest('section')!
  expect(weeks.innerHTML).not.toMatch(/bg-accent\/\d+/)
  expect(weeks.querySelectorAll('.bg-accent-mid').length).toBeGreaterThan(0)
  for (const x of weeks.querySelectorAll('ul .bg-accent-mid')) expect(x.parentElement!.className).toMatch(/\bgap-0\.5\b/)
})
