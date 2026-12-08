import { act, screen, waitFor, within } from '@testing-library/react'
import { afterEach, expect, test, vi } from 'vitest'
import * as data from './data'
import { household, orderPages, plus } from './data'
import type { HomePage, OrderPage } from '../../src/api/types'
import { problem, renderApp, sessions } from '../app'
import { group } from './fixtures'

afterEach(() => vi.useRealTimers())

const empty: HomePage = {
  isNew: true,
  header: 'Green Hill: 21 households this week',
  firstDelivery: null,
  payer: null,
  captain: null,
  toPay: null,
  collect: [],
  decide: [],
  deliveries: [],
  savedThisMonth: 0,
  live: [],
  groups: [],
}

test.each([
  ['/', 'GET /member/home', empty, 'Choose a basket'],
  ['/list', 'GET /member/wishes', { needAnswer: [], active: [], ended: [] }, 'You want nothing now'],
  ['/orders', 'GET /member/orders', { coming: [], waiting: [], months: [] }, 'No order yet'],
  ['/notifications', 'GET /notifications', [], 'Nothing yet'],
])('%s with nothing in it says what comes here', async (path, call, body, title) => {
  renderApp(path, sessions.member, { [call]: body })
  await screen.findByText(title)
})

test('a page that could not be loaded can be tried again', async () => {
  let running = false
  const { user } = renderApp('/orders', sessions.member, {
    'GET /member/orders': () => (running ? { coming: [], waiting: [], months: [] } : problem(500, 'notFound', 'Broken.')),
  })
  const again = await screen.findByRole('button', { name: 'Try again' }, { timeout: 4000 })
  running = true
  await user.click(again)
  await screen.findByText('No order yet')
})

test('an order of another household does not exist: one sentence and the way back to the orders', async () => {
  renderApp('/orders/99', sessions.member)
  await screen.findByText('This is not here, or not any more.')
  expect(screen.queryByText('Not found.')).toBeNull()
  expect(screen.getByRole('link', { name: 'Back to Orders' }).getAttribute('href')).toBe('/orders')
})

test('an order id that is not a number is not there, and the server is not asked', async () => {
  const { calls } = renderApp('/orders/00000000-0000', sessions.member)
  await screen.findByRole('link', { name: 'Back to Orders' })
  expect(calls.filter((x) => x.path.startsWith('/member/orders/'))).toEqual([])
})

const order = (id: number) => orderPages().find((x) => x.id === id)!

test('an order to come shows the delivery code for the supplier, the day and how to reach the supplier', async () => {
  renderApp('/orders/21', sessions.member, {
    'GET /member/orders/21': order(21),
  })
  await screen.findByText('731 508')
  screen.getByText('Your delivery code')
  screen.getByText('Thu 24 Dec, 17:00–20:00 at your door')
  expect(screen.getByRole('link', { name: /\+995 555 40 40 40/ }).getAttribute('href')).toBe('tel:+995555404040')
  expect(screen.getByRole('link', { name: 'Bright Screen House' }).getAttribute('href')).toBe('/suppliers/9')
})

test('a handed-over order is confirmed with one tap', async () => {
  let now = order(15)
  const { user, calls } = renderApp('/orders/15', sessions.member, {
    'GET /member/orders/15': () => now,
    'POST /member/orders/15/got-it': () =>
      (now = {
        ...now,
        state: 'confirmed',
        canGotIt: false,
        status: { tone: 'good', text: 'Received.' },
      }),
  })
  await user.click(await screen.findByRole('button', { name: 'Yes, I got it' }))
  await screen.findByText('Received.')
  expect(calls.filter((x) => x.method === 'POST').map((x) => x.path)).toEqual(['/member/orders/15/got-it'])
})

test('a problem can be reported only up to what the server allows, and its sentence stands at the field', async () => {
  const { user, calls } = renderApp('/orders/22', sessions.member, {
    'GET /member/orders/22': order(22),
    'POST /member/orders/22/problem': problem(400, 'invalid', 'Too much.', {
      quantity: ['You can report at most 2 kg for this order.'],
    }),
  })
  await user.click(await screen.findByRole('button', { name: 'Report a problem' }))
  const dialog = within(await screen.findByRole('dialog'))
  await user.click(dialog.getByLabelText('Bad quality'))
  await user.type(dialog.getByLabelText('What happened'), 'Soft and old.')
  await user.click(dialog.getByRole('button', { name: 'Report the problem' }))
  await dialog.findAllByText('You can report at most 2 kg for this order.')
  expect(calls.find((x) => x.path === '/member/orders/22/problem')!.body).toMatchObject({ kind: 'badQuality', text: 'Soft and old.' })
})

test('a refund and an accepted problem show what came back, from the server', async () => {
  renderApp('/orders/14', sessions.member, {
    'GET /member/orders/14': order(14),
  })
  await screen.findByText(/Kartli Fields accepted your problem: 2 kg at 1.31/)
  screen.getByText(/Two kilos were rotten/)
})

test('the household can remove its saved test card', async () => {
  let now = household()
  const { user, calls } = renderApp('/household', sessions.member, {
    'GET /member/household': () => now,
    'DELETE /member/card': () => (now = { ...now, card: null }),
  })
  await user.click(await screen.findByRole('button', { name: 'Remove' }))
  const dialog = screen.queryByRole('dialog')
  if (dialog) await user.click(within(dialog).getByRole('button', { name: 'Remove the card' }))
  await screen.findByRole('button', { name: /Save a test card/ })
  expect(calls.filter((x) => x.method === 'DELETE')).toHaveLength(1)
})

test('Plus: a member sees what was paid and got back, and can stop it', async () => {
  const { user, calls } = renderApp('/plus', sessions.member, {
    'GET /member/plus': plus(),
    'POST /member/plus/cancel': {
      ...plus(),
      member: { ...plus().member!, renews: false },
    },
  })
  await screen.findByText('Paid 4.00, got back 1.30: 2.70 more paid than returned')
  // The membership's own button; the review's "Stop Plus" is tested in version3.test.tsx.
  const membership = screen.getByRole('heading', { name: 'Your membership' }).closest('section')!
  await user.click(within(membership).getByRole('button', { name: 'Stop Plus' }))
  await user.click(
    within(screen.getByRole('dialog')).getByRole('button', {
      name: 'Stop Plus',
    }),
  )
  await waitFor(() => expect(calls.some((x) => x.path === '/member/plus/cancel')).toBe(true))
})

test('Plus is not there while it is switched off', async () => {
  const { address } = renderApp('/plus', { ...sessions.member, plusOn: false }, { 'GET /member/household': household() })
  await waitFor(() => expect(address()).toBe('/household'))
})

const groupCalls = (calls: { path: string }[]) => calls.filter((x) => x.path === '/groups/powder').length

test('a live auction asks the server again every 3 seconds, and stops when the auction has ended', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true })
  let state: 'auction' | 'answering' = 'auction'
  const { calls } = renderApp('/g/powder', sessions.member, {
    'GET /groups/powder': () => group('powder', state === 'auction' ? {} : { state, price: { kind: 'final', price: 22.1 } }),
  })
  await screen.findByText('Live auction')
  const first = groupCalls(calls)
  await act(() => vi.advanceTimersByTimeAsync(3_100))
  await waitFor(() => expect(groupCalls(calls)).toBe(first + 1))
  state = 'answering'
  await act(() => vi.advanceTimersByTimeAsync(3_100))
  await screen.findByText('Final price')
  const after = groupCalls(calls)
  await act(() => vi.advanceTimersByTimeAsync(10_000))
  expect(groupCalls(calls)).toBe(after)
})

test('a group without a live auction is not asked again', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true })
  const { calls } = renderApp('/g/potatoes', sessions.member, {
    'GET /groups/potatoes': group('potatoes'),
  })
  await screen.findByRole('heading', { level: 1, name: 'Potatoes' })
  const first = calls.filter((x) => x.path === '/groups/potatoes').length
  await act(() => vi.advanceTimersByTimeAsync(10_000))
  expect(calls.filter((x) => x.path === '/groups/potatoes').length).toBe(first)
})

test('home shows what to pay, the next deliveries and live auctions of the household', async () => {
  const cards = data.groups()
  const orders: OrderPage[] = orderPages()
  renderApp('/', sessions.member, {
    'GET /member/home': data.home(cards, orders),
  })
  await screen.findByText('2 prices to pay by Sat 19 Dec, 20:00')
  expect(screen.getByRole('link', { name: /^Television, 55 inch, 1.piece$/ }).getAttribute('href')).toBe('/orders/21')
  // DESIGN.md 5: one Due and one primary button. The apples on their last collect day lead and stand once, not again among the deliveries;
  // the prices to pay are folded under "N more need you" (v5).
  expect(screen.getAllByText(/Apples/)).toHaveLength(1)
  expect(screen.getByRole('link', { name: 'See the order' }).getAttribute('href')).toBe('/orders/23')
  expect(screen.getByRole('link', { name: /^2 prices to pay by Sat 19 Dec, 20:00/ }).getAttribute('href')).toBe('/pay')
  expect(screen.queryByText('To collect')).toBeNull()
  expect(document.querySelectorAll('.border-accent.border-2')).toHaveLength(1)
})

test('a pickup drop before its last collect day is a delivery card with the sentence of the server, no Due (M-2.2)', async () => {
  const base = data.home(data.groups(), orderPages())
  const apples = data.drops(orderPages()).find((x) => x.id === 3)!
  renderApp('/', sessions.member, { 'GET /member/home': { ...base, collect: [], deliveries: [apples] } })
  const card = (await screen.findByText(apples.text)).closest('li')!
  expect(within(card).getByRole('link', { name: /^Apples, 3.kg$/ }).getAttribute('href')).toBe('/orders/23')
  within(card).getByRole('button', { name: 'Add to my calendar' })
  expect(screen.queryByRole('link', { name: 'See the order' })).toBeNull()
})

test('before the auction a household in the group reads "No price yet" once, and the delivery day as the last one (M-5.2, G-11)', async () => {
  renderApp('/g/potatoes', sessions.member, {
    'GET /groups/potatoes': group('potatoes'),
  })
  await screen.findByRole('heading', { level: 1, name: 'Potatoes' })
  expect(screen.getAllByText(/No price yet/)).toHaveLength(1)
  screen.getByText('Suppliers bid from Wed 23 Dec, 20:00.')
  expect(screen.queryByText(/You can join until/)).toBeNull()
  screen.getByText('by Thu 31 Dec')
})

test('a visitor reads "No price yet" once and until when it can join once (M-5.2)', async () => {
  renderApp('/g/potatoes', sessions.visitor, {
    'GET /groups/potatoes': group('potatoes', {
      viewer: 'visitor',
      mine: null,
      myWishes: [],
    }),
  })
  await screen.findByRole('heading', { level: 1, name: 'Potatoes' })
  expect(screen.getAllByText(/No price yet/)).toHaveLength(1)
  expect(screen.getAllByText(/You can join until/)).toHaveLength(1)
})

test('before the payout the group page compares, but never says "saved" (P-17)', async () => {
  for (const code of ['potatoes', 'powder', 'tv']) {
    const { unmount } = renderApp(`/g/${code}`, sessions.member, {
      [`GET /groups/${code}`]: group(code),
    })
    await screen.findByRole('heading', {
      level: 2,
      name: 'Compared with the shop',
    })
    expect(screen.queryByText(/You save|saved/)).toBeNull()
    unmount()
  }
})

test('who is not in the group still reads until when it can join', async () => {
  renderApp('/g/potatoes', sessions.member, {
    'GET /groups/potatoes': group('potatoes', { mine: null, myWishes: [] }),
  })
  await screen.findByText(/You can join until/)
})

test('the live label stands on its own line above the price', async () => {
  renderApp('/g/powder', sessions.member, {
    'GET /groups/powder': group('powder'),
  })
  const label = await screen.findByText('Live auction')
  expect(label.tagName).toBe('P')
})

test('a coming order says its state once: no tag when the sentence of the server starts with it; a past one keeps its tag', async () => {
  const x = data.orderCard(order(21))
  const coming = {
    ...x,
    state: 'readyForPickup' as const,
    status: {
      tone: 'good' as const,
      text: 'Ready for pickup. Collect by Sat 26 Dec.',
    },
  }
  const other = {
    ...x,
    id: 22,
    state: 'ordered' as const,
    status: {
      tone: 'neutral' as const,
      text: 'The supplier brings it on Thu 24 Dec.',
    },
  }
  const past = {
    ...x,
    id: 23,
    state: 'paidOut' as const,
    status: { tone: 'good' as const, text: 'Done.' },
  }
  renderApp('/orders', sessions.member, {
    'GET /member/orders': { coming: [], waiting: [coming, other], months: [{ month: 'December 2026', orders: [past] }] },
  })
  await screen.findByText('Ready for pickup. Collect by Sat 26 Dec.')
  expect(screen.queryByText('Ready for pickup')).toBeNull()
  screen.getByText('Ordered')
  screen.getByText('Done')
})

test('savings: on the first day of Plus the bar of the month is not below zero, the Plus fee is its own row under it (M-9, P-19)', async () => {
  const months = data.savings().months.map((x) => ({
    ...x,
    saved: 0,
    plusFees: x.month === '2026-12' ? -4 : 0,
  }))
  renderApp('/savings', sessions.member, {
    'GET /member/savings': {
      ...data.savings(),
      thisMonth: 0,
      total: -4,
      months,
      categories: [],
      plusReturns: 0,
      plusFees: -4,
      costMore: 0,
      notCompared: 0,
    },
    'GET /member/savings/lines': [],
  })
  const row = (await screen.findByText(/Plus fee paid in .*, not in the bar/)).closest('p')!
  within(row).getByText(/−4.00|-4.00/)
})
