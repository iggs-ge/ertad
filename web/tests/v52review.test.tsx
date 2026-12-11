import { render, screen, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import { captain, dato, eka, payerHousehold } from '../dev/member/data5'
import { MonthBars } from '../src/components/charts'
import { renderApp } from './app'
import * as a from './admin/data'
import * as s from './supplier/data'

// Version 5.2, design review findings, web. Made-up data.

// ---- the admin overview leads with why groups stopped, beside revenue, and explains it with the bids ----

test('/admin: "Why groups stopped" stands beside revenue, before "Numbers", with count and share at each bar and the bids under it', async () => {
  renderApp('/admin', a.adminSession, { 'GET /admin/cases': a.cases, 'GET /admin/categories': a.categories, 'GET /admin/overview': a.overview })
  const stops = (await screen.findByRole('heading', { name: 'Why groups stopped' })).closest('section')!
  const numbers = screen.getByRole('heading', { name: 'Numbers' })
  expect(stops.compareDocumentPosition(numbers) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  // d.overview: 2 no valid bid, 2 no supplier, 1 nobody paid.
  expect(within(stops).getAllByText('2 · 40%')).toHaveLength(2)
  within(stops).getByText('1 · 20%')
  within(stops).getByText('Bids per auction')
  // Said once: the cause stands beside the stops, not among the other numbers too.
  const rest = numbers.closest('section')!
  expect(within(rest).queryByText('Bids per auction')).toBeNull()
})

test('/admin: stops by week are columns of the largest reason against the others, the table folded under them', async () => {
  renderApp('/admin', a.adminSession, { 'GET /admin/cases': a.cases, 'GET /admin/categories': a.categories, 'GET /admin/overview': a.overview })
  const weeks = (await screen.findByRole('heading', { name: 'Stops by week' })).closest('section')!
  within(weeks).getByText('Other reasons')
  within(weeks).getByText(/^Week from Mon 30 Nov: 2 stopped, 2 no valid bid$/)
  within(weeks).getByText(/^Week from Mon 7 Dec: 2 stopped, 0 no valid bid$/)
  expect(weeks.querySelector('details table')).not.toBeNull()
})

// ---- 14 px is the smallest text (DESIGN.md 3) ----

test('the supplier phone menu uses 14 px words, as the member menu does', async () => {
  renderApp('/supplier/orders', s.kartliSession, { 'GET /supplier/orders': { toAccept: [], active: [], waitingForPayout: [], past: [] } })
  const menu = await screen.findAllByRole('navigation', { name: 'Main' })
  const phone = menu.find((x) => x.className.includes('fixed'))!
  for (const link of within(phone).getAllByRole('link')) expect(link.className).toMatch(/\btext-sm\b/)
  expect(phone.innerHTML).not.toMatch(/text-xs|text-\[1[0-3]px\]/)
})

test('MonthBars keeps 14 px values and months on a phone; many months scroll sideways instead of shrinking', () => {
  const months = ['2026-01', '2026-02', '2026-03', '2026-04', '2026-05', '2026-06', '2026-07', '2026-08', '2026-09', '2026-10', '2026-11', '2026-12'].map((month, i) => ({ month, value: i * 10 }))
  const { container } = render(<MonthBars label="Saved each month" months={months} chosen="2026-12" onChoose={() => {}} />)
  expect(container.innerHTML).not.toMatch(/text-xs|text-\[1[0-3]px\]/)
  expect(container.querySelector('ul')!.className).toMatch(/max-sm:overflow-x-auto/)
})

// ---- the captain sees the outcome once both goals are met ----

test('/captain: both goals met shows the server’s outcome instead of the rule', async () => {
  const page = captain()
  const reached = { ...page, progress: { ...page.progress, neighbours: 4, sum: 316.68, text: 'Reached: Plus is free for your next period.' } }
  renderApp('/captain', eka, { 'GET /member/captain': { page: reached, text: null } })
  await screen.findByText('Reached: Plus is free for your next period.')
  expect(screen.queryByText(/When both are reached/)).toBeNull()
})

test('/captain: not yet met keeps the rule under the meters', async () => {
  renderApp('/captain', eka, { 'GET /member/captain': { page: captain(), text: null } })
  await screen.findByText(/When both are reached, Plus is free for your next period/)
})

// ---- the payer's household page names the home once ----

test('/payer/h/:id: the heading is the home, and the wall strip does not repeat its name', async () => {
  renderApp('/payer/h/1', dato, { 'GET /payer/h/1': payerHousehold([]) })
  await screen.findByRole('heading', { level: 1, name: 'Lomidze family’s home' })
  expect(screen.getAllByText(/Lomidze family/)).toHaveLength(1)
  screen.getByText('Green Hill')
})
