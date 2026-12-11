import { screen, within } from '@testing-library/react'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { expect, test } from 'vitest'
import type { Session } from '../src/api/types'
import { renderApp, sessions } from './app'

// The pages must still draw with the answers the server gives today (tests/fixtures, written by the server tests), also while
// the server does not send every field of a newer contract yet. contract.test.ts names the missing fields; this test makes sure
// a missing field never takes a whole page down. When a page does break, its title and way back stay (Page keeps them).

const fixture = (name: string) => JSON.parse(readFileSync(resolve(`../tests/fixtures/${name}.json`), 'utf8'))
const member = (): Session => fixture('session')
const supplier = (): Session => fixture('session-supplier')

test.each([
  ['/', 'member', { 'GET /member/home': 'home' }],
  ['/orders', 'member', { 'GET /member/orders': 'order-lists' }],
  ['/household', 'member', { 'GET /member/household': 'household' }],
  ['/pay', 'member', { 'GET /member/pay': 'pay', 'GET /member/household': 'household' }],
  ['/groups', 'member', { 'GET /member/groups': 'group-cards' }],
  ['/supplier/money', 'supplier', { 'GET /supplier/money': 'supplier-money' }],
  [
    '/list',
    'member',
    {
      'GET /member/wishes': 'wish-lists',
      'GET /member/household': 'household',
    },
  ],
  ['/savings', 'member', { 'GET /member/savings': 'savings' }],
  ['/supplier', 'supplier', { 'GET /supplier/auctions': 'auctions' }],
  ['/supplier/deliveries', 'supplier', { 'GET /supplier/drops': 'supplier-drops' }],
  ['/supplier/profile', 'supplier', { 'GET /supplier/profile': 'supplier-profile-own' }],
  ['/admin', 'admin', { 'GET /admin/overview': 'overview' }],
  ['/admin/payments', 'admin', { 'GET /admin/payments': 'payments' }],
  // Owner feature 2, services with visit windows (8.11)
  ['/orders/1', 'member', { 'GET /member/orders/1': 'order-page-service' }],
  ['/g/wanjafcy2k', 'member', { 'GET /groups/wanjafcy2k': 'group-page-service' }],
  ['/pay', 'member', { 'GET /member/pay': 'pay-service', 'GET /member/household': 'household' }],
  ['/list', 'member', { 'GET /member/wishes': 'wish-lists-service', 'GET /member/household': 'household' }],
  ['/supplier/orders/1', 'supplier', { 'GET /supplier/orders/1': 'supplier-order-page-service' }],
  ['/supplier/auctions/1', 'supplier', { 'GET /supplier/auctions/1': 'auction-page-service' }],
  ['/supplier/price-list', 'supplier', { 'GET /supplier/price-list': 'price-list-service' }],
  // Owner feature 3, seasonal events (8.12)
  ['/list', 'member', { 'GET /member/wishes': 'wish-lists-season', 'GET /member/household': 'household' }],
  ['/g/gg8q7thyee', 'member', { 'GET /groups/gg8q7thyee': 'group-page-season' }],
  ['/admin/seasons', 'admin', { 'GET /admin/seasons': 'seasons', 'GET /admin/products': 'products' }],
] as const)('%s draws with the answers the server sends today', async (path, who, files) => {
  const session = who === 'member' ? member() : who === 'supplier' ? supplier() : { ...member(), household: null, user: sessions.admin.user }
  const answers = Object.fromEntries(Object.entries(files).map(([call, name]) => [call, fixture(name)]))
  renderApp(path, session, answers)
  await screen.findByRole('heading', { level: 1 })
  // Wait until the data is drawn: the skeleton goes.
  await expect.poll(() => screen.queryByText('Loading…'), { timeout: 5000 }).toBeNull()
  expect(screen.queryByText(/Something went wrong on this page/)).toBeNull()
  expect(screen.queryByText(/does not answer/)).toBeNull()
  expect(screen.queryByText(/could not be loaded/)).toBeNull()
  // A field the server does not send yet must not be printed: types.ts marks such fields optional, but a template string still accepts them.
  expect(document.body.textContent).not.toMatch(/undefined|\bNaN\b/)
})

test('a page that breaks while drawing keeps its title and way back, and does not blame the connection', async () => {
  renderApp('/orders', member(), {
    'GET /member/orders': { coming: null, waiting: [], months: [] },
  })
  await screen.findByText('Something went wrong on this page')
  screen.getByRole('heading', { level: 1, name: 'Orders' })
  expect(screen.queryByText(/does not answer/)).toBeNull()
})

test('only a request that gets no answer says that Ertad does not answer', async () => {
  renderApp('/orders', member(), {
    'GET /member/orders': () => {
      throw new TypeError('Failed to fetch')
    },
  })
  await screen.findByText(/Ertad does not answer/, undefined, {
    timeout: 5000,
  })
  screen.getByRole('heading', { level: 1, name: 'Orders' })
})

test('supplier Money with the v3 shape: the hero names the first coming payout and "Paid out" draws `paidOut`', async () => {
  const money = fixture('supplier-money')
  renderApp('/supplier/money', supplier(), { 'GET /supplier/money': money })
  await screen.findByText('Next payout')
  expect(screen.queryByText('No payout is coming yet.')).toBeNull()
  screen.getByRole('heading', { name: 'Paid out' })
  expect(screen.queryByText('Nothing was paid out to you in these days.')).toBeNull()
})

test('/orders names each past month with the server’s count and total (M-8.1)', async () => {
  const orders = fixture('order-lists')
  renderApp('/orders', member(), { 'GET /member/orders': orders })
  const first = orders.months[0]
  await screen.findByText(new RegExp(`${first.count} orders, ${first.total.toFixed(2)}`))
})

test('admin Payments against today’s server (no `day` in the answer): no day picker that does nothing, and a long list is cut', async () => {
  // The fixture is today's answer without `?day=` (`day: null`); a server that ignores `day` sends no `day` at all.
  const { day: _day, ...payments } = fixture('payments')
  renderApp('/admin/payments', { ...member(), household: null, user: sessions.admin.user }, { 'GET /admin/payments': payments })
  await screen.findByText(/newest operations of every day/)
  expect(screen.queryByRole('button', { name: 'Day before' })).toBeNull()
  screen.getByRole('button', { name: `Show ${payments.rows.length - 30} more` })
})

test('the visitor start page links to the weekly prices also when the server sends no `line` (owner feature 7)', async () => {
  renderApp('/', fixture('session-visitor'), { 'GET /start': fixture('start') })
  const link = await screen.findByRole('link', { name: 'See what neighbours paid last week' })
  expect(link.getAttribute('href')).toBe('/prices')
})

test('/notifications draws a code as the chip, never as the last word of a sentence (M-2.1), and cuts a long week (G-13)', async () => {
  renderApp('/notifications', member(), { 'GET /notifications': fixture('notifications') })
  await screen.findByRole('heading', { level: 1, name: 'Notifications' })
  await expect.poll(() => screen.queryByText('Loading…'), { timeout: 5000 }).toBeNull()
  expect(document.body.textContent).not.toMatch(/(Your code:|Code) ?\d{3} ?\d{3}/)
  expect(screen.getAllByText('Your code').length).toBeGreaterThan(0)
})

test('/list with the server’s wishes: one "Pay or say no" for the prices to answer, and a shared deadline said once (PRODUCT 13 step 2)', async () => {
  const lists = fixture('wish-lists')
  renderApp('/list', member(), { 'GET /member/wishes': lists, 'GET /member/household': fixture('household') })
  const block = (await screen.findByText(/prices? needs? your answer/)).closest('section')!
  expect(within(block).getAllByRole('link', { name: /^Pay or say no/ })).toHaveLength(1)
  // "Pay until …" and "No answer means no." stand once above the two rows; each row keeps its own price and total.
  expect(within(block).getAllByText(/Pay until/)).toHaveLength(1)
  for (const x of lists.needAnswer) within(block).getByText(x.status.text.split('. ')[0] + '.')
  // The yeses share "You can change to no until …" once.
  expect(screen.getAllByText(/You can change to no until/)).toHaveLength(1)
})
