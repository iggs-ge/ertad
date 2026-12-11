import { act, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, expect, test, vi } from 'vitest'
import type { HomePage, OrderPage, PayPage, PlusPage, SubscriptionInput } from '../../src/api/types'
import { RecoveryCodeNotice } from '../../src/components/RecoveryCode'
import { icsOf } from '../../src/lib/calendar'
import { json, problem, renderApp, sessions, type Call } from '../app'
import { baskets, DAY, drops, groupCards, groups, home, household, orderPages, payPage, plus, savings, subscriptions, wishes } from './data'
import { group } from './fixtures'

// Version 3, cycle 5, member side (TECHNICAL.md 0 rows 2, 8 to 12; tests of chapter 19, web row). Made-up data of web/dev/member/data.ts.

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
})

const order = (id: number) => orderPages().find((x) => x.id === id)!
const pay = (): PayPage => payPage(wishes(groups()))
const gets = (calls: Call[], path: string) => calls.filter((x) => x.method === 'GET' && x.path.split('?')[0] === path).length
const posts = (calls: Call[], path: string) => calls.filter((x) => x.method === 'POST' && x.path === path)

// ---- each changed page: loading, empty, error, gone (G-1) ----

test.each([
  ['/orders', 'GET /member/orders'],
  ['/orders/22', 'GET /member/orders/22'],
  ['/pay', 'GET /member/pay'],
  ['/plus', 'GET /member/plus'],
  ['/household', 'GET /member/household'],
  ['/baskets/1', 'GET /member/baskets/1'],
])('%s shows a skeleton while loading and "Try again" after an error', async (path, call) => {
  let fail = true
  renderApp(path, sessions.member, {
    [call]: () => new Promise((done) => setTimeout(() => done(fail ? problem(500, 'invalid', 'Broken.') : json({})), 30)),
  })
  screen.getByText('Loading…')
  await screen.findByRole('button', { name: 'Try again' }, { timeout: 5000 })
  fail = false
})

test.each([
  ['/orders', 'GET /member/orders', { coming: [], waiting: [], months: [] }, 'No order yet'],
  ['/pay', 'GET /member/pay', { ...pay(), items: [], toPayTotal: 0, held: 0 }, 'Nothing to pay'],
  [
    '/',
    'GET /member/home',
    {
      ...home(groups(), []),
      isNew: false,
      toPay: null,
      collect: [],
      decide: [],
      deliveries: [],
    },
    'Nothing needs you today.',
  ],
])('%s with nothing in it says so', async (path, call, body, title) => {
  renderApp(path, sessions.member, {
    [call]: body,
    'GET /member/savings': savings(),
  })
  await screen.findByText(title)
})

test('an order that is not there (any more) says so, with the way back', async () => {
  renderApp('/orders/999', sessions.member, {
    'GET /member/orders/999': problem(404, 'notFound', 'This order does not exist.'),
  })
  await screen.findByText('This is not here, or not any more.')
  expect(screen.getByRole('link', { name: 'Back to Orders' }).getAttribute('href')).toBe('/orders')
})

// ---- decision 9: one card per drop, one Due ----

test('Home shows one card per drop and one Due; a part offered is among the things that need the household', async () => {
  const base = home(groups(), orderPages())
  renderApp('/', sessions.member, {
    'GET /member/home': base,
    'GET /member/savings': savings(),
  })
  // The Sunny Pantry drop holds rice and oil: one card, one code, both orders open from it.
  const sunny = (await screen.findByText(/^Sunny Pantry, Thu 24 Dec, 17–20: rice, sunflower oil, 17.30 ₾\. Code 681 173$/)).closest('li')!
  expect(
    within(sunny)
      .getAllByRole('link')
      .map((x) => x.getAttribute('href')),
  ).toEqual(['/orders/29', '/orders/30'])
  expect(screen.getAllByText(/^Sunny Pantry, /)).toHaveLength(1)
  expect(base.deliveries).toHaveLength(2)
  expect(screen.getAllByRole('button', { name: 'Add to my calendar' })).toHaveLength(base.deliveries.length + base.collect.length) // v5.2: the apples' last collect day has one too
  // One Due: the apples on their last collect day. The part offered and the milk to confirm are folded under "N more need you" (v5).
  expect(document.querySelectorAll('.border-accent.border-2')).toHaveLength(1)
  const part = screen.getByRole('link', {
    name: /^Onions: Kartli Fields offers 0.61 back/,
  })
  expect(part.getAttribute('href')).toBe('/orders/22')
  within(part).getByText('Answer')
})

test('the part offered is the Due when nothing comes earlier, with its button "Answer"', async () => {
  const base = home(groups(), orderPages())
  renderApp('/', sessions.member, {
    'GET /member/home': {
      ...base,
      collect: [],
      toPay: null,
      decide: base.decide.filter((x) => x.kind === 'part'),
    },
    'GET /member/savings': savings(),
  })
  await screen.findByText(/^Onions: Kartli Fields offers 0.61 back/)
  expect(screen.getByRole('link', { name: 'Answer' }).getAttribute('href')).toBe('/orders/22')
})

test('Orders: one card per drop for what is coming, the orders in no drop under it, then the past', async () => {
  const all = orderPages()
  const coming = drops(all)
  renderApp('/orders', sessions.member, {
    'GET /member/orders': {
      coming,
      waiting: [all.find((x) => x.id === 24)!],
      months: [{ month: 'December 2026', orders: [all.find((x) => x.id === 14)!] }],
    },
  })
  await screen.findByText(coming[1].text)
  // The card says its way, and a pickup drop that is ready says where and until when (R-7: after it nothing is refunded).
  expect(screen.getAllByText('To your door').length).toBeGreaterThan(0)
  screen.getByText('Pickup')
  screen.getByText(/ready at Kartli Fields shop, collect by Sat 19 Dec, 19:00/)
  screen.getByText(/^Sunny Pantry cannot deliver/)
  screen.getByRole('heading', { name: 'Past' })
})

test('after a handover that ticked only some orders, the order says what the code confirmed and the new code of the rest', async () => {
  renderApp('/orders/22', sessions.member, {
    'GET /member/orders/22': order(22),
  })
  await screen.findByText('Confirmed by your code at 18:10: onions 2 kg')
  screen.getByText('The rest has a new code')
  screen.getByText(/Not handed over: Carrots 1 kg/)
  screen.getByText('275 640')
  // A used code is never shown as the delivery code.
  expect(screen.queryByText('Your delivery code')).toBeNull()
})

test('an order of a drop shows the drop’s code once a supplier accepted it, for all orders of that drop', async () => {
  renderApp('/orders/29', sessions.member, {
    'GET /member/orders/29': order(29),
  })
  await screen.findByText('Your delivery code')
  screen.getByText('681 173')
  // v5.2: the day and window stand once, under Delivery; the code note does not repeat them.
  screen.getByText('One code for all your Sunny Pantry orders of this delivery.')
  expect(screen.getAllByText(/Thu 24 Dec, 17:00–20:00 at your door/)).toHaveLength(1)
})

test('an ended pickup order keeps the place as history, without opening hours or a day to collect', async () => {
  const ready = order(23)
  const first = renderApp('/orders/23', sessions.member, {
    'GET /member/orders/23': ready,
  })
  await screen.findByText('Collect by')
  screen.getByText('Opening hours')
  first.unmount()
  renderApp('/orders/23', sessions.member, {
    'GET /member/orders/23': {
      ...ready,
      state: 'refunded',
      code: null,
      status: { tone: 'neutral', text: 'Refunded in full: 6.15 ₾.' },
    },
  })
  await screen.findByText('Refunded in full: 6.15 ₾.')
  screen.getByText('Kartli Fields shop')
  screen.getByText(/^Planned: /)
  expect(screen.queryByText('Collect by')).toBeNull()
  expect(screen.queryByText('Opening hours')).toBeNull()
})

// ---- decision 11: part offered ----

test('a part offered is accepted in one tap', async () => {
  const accepted: OrderPage = {
    ...order(22),
    problems: order(22).problems.map((x) => ({
      ...x,
      state: 'accepted' as const,
      refund: 0.61,
      part: { ...x.part!, canAnswer: false },
    })),
  }
  let page = order(22)
  const { user, calls } = renderApp('/orders/22', sessions.member, {
    'GET /member/orders/22': () => page,
    'POST /member/problems/9/part': () => (page = accepted),
  })
  await user.click(await screen.findByRole('button', { name: /^Accept 0.61.₾ back$/ }))
  await screen.findByText(/0.61.₾ back to your test card/)
  expect(posts(calls, '/member/problems/9/part').map((x) => x.body)).toEqual([{ accept: true }])
  expect(screen.queryByRole('button', { name: /^Accept/ })).toBeNull()
})

test('a part offered can be declined; the claim rule with the household’s own count stands under the disputed problem', async () => {
  const disputed: OrderPage = {
    ...order(22),
    problems: order(22).problems.map((x) => ({
      ...x,
      state: 'disputed' as const,
      part: { ...x.part!, canAnswer: false },
    })),
  }
  const { user, calls } = renderApp('/orders/22', sessions.member, {
    'GET /member/orders/22': order(22),
    'POST /member/problems/9/part': disputed,
  })
  await screen.findByText(/^Onions: Kartli Fields offers 0.61 back for 0.5 kg\./)
  await user.click(screen.getByRole('button', { name: /^No, I claim 1.kg$/ }))
  await screen.findByText(/you have 0\. Problems the supplier accepted/)
  expect(posts(calls, '/member/problems/9/part').map((x) => x.body)).toEqual([{ accept: false }])
})

test('a decision by the rule is shown as the server writes it', async () => {
  const decided: OrderPage = {
    ...order(22),
    problems: [
      {
        ...order(22).problems[0],
        state: 'decided',
        part: null,
        refund: 0.61,
        decision: 'Decided by the rule: you had 2 refunded disputes in 90 days, so half is refunded: 0.61.',
      },
    ],
  }
  renderApp('/orders/22', sessions.member, {
    'GET /member/orders/22': decided,
  })
  await screen.findByText('Decided by the rule: you had 2 refunded disputes in 90 days, so half is refunded: 0.61.')
})

test('a 409 shows what is true now and the page loads again', async () => {
  let page = order(22)
  const { user, calls } = renderApp('/orders/22', sessions.member, {
    'GET /member/orders/22': () => page,
    'POST /member/problems/9/part': () => {
      page = {
        ...page,
        problems: page.problems.map((x) => ({
          ...x,
          state: 'accepted' as const,
          refund: 0.61,
          part: { ...x.part!, canAnswer: false },
        })),
      }
      return problem(409, 'notPossibleNow', 'The time to answer this offer has ended. The part was accepted.')
    },
  })
  await user.click(await screen.findByRole('button', { name: /^No, I claim/ }))
  await screen.findByText('The time to answer this offer has ended. The part was accepted.')
  await waitFor(() => expect(gets(calls, '/member/orders/22')).toBeGreaterThan(1))
})

test('the same answer sent again keeps its Idempotency-Key', async () => {
  let tries = 0
  const { user, calls } = renderApp('/orders/22', sessions.member, {
    'GET /member/orders/22': order(22),
    'POST /member/problems/9/part': () => (++tries === 1 ? problem(500, 'invalid', 'Broken.') : order(22)),
  })
  const accept = await screen.findByRole('button', { name: /^Accept 0.61/ })
  await user.click(accept)
  await screen.findByRole('alert')
  await user.click(screen.getByRole('button', { name: /^Accept 0.61/ }))
  await waitFor(() => expect(posts(calls, '/member/problems/9/part')).toHaveLength(2))
  const [first, second] = posts(calls, '/member/problems/9/part')
  expect(first.key).toBeTruthy()
  expect(second.key).toBe(first.key)
})

test('the problem form says the claim rule with the household’s count', async () => {
  const { user } = renderApp('/orders/22', sessions.member, {
    'GET /member/orders/22': order(22),
  })
  await user.click(await screen.findByRole('button', { name: 'Report a problem' }))
  within(screen.getByRole('dialog')).getByText(/^If the supplier disputes it, it is decided by your refunded disputes and card disputes won in the last 90 days: you have 0\./)
})

// ---- decision 8 ----

test('"Next time buy automatically up to 3.12 (this price)" is one tap', async () => {
  const items = pay().items.map((x) =>
    x.wishId === 1
      ? {
          ...x,
          answer: 'yes' as const,
          canPay: false,
          nextTime: {
            text: 'Next time buy automatically up to 3.12 (this price)',
          },
        }
      : x,
  )
  const after = {
    ...pay(),
    items: items.map((x) => ({ ...x, nextTime: null })),
  }
  const { user, calls } = renderApp('/pay', sessions.member, {
    'GET /member/pay': { ...pay(), items },
    'POST /member/pay/1/next-time': after,
  })
  const offer = await screen.findByRole('button', {
    name: 'Next time buy automatically up to 3.12 (this price)',
  })
  expect(offer.closest('details:not([open])')).toBeNull() // PRODUCT 13 step 2: the paid row offers it, not folded under "Change"
  await user.click(offer)
  await waitFor(() => expect(screen.queryByRole('button', { name: /^Next time/ })).toBeNull())
  expect(posts(calls, '/member/pay/1/next-time').map((x) => x.body)).toEqual([{}])
})

test('"Next time" without a saved card says so and offers to save one', async () => {
  const items = pay().items.map((x) =>
    x.wishId === 1
      ? {
          ...x,
          nextTime: {
            text: 'Next time buy automatically up to 3.12 (this price)',
          },
        }
      : x,
  )
  const { user } = renderApp('/pay', sessions.member, {
    'GET /member/pay': { ...pay(), items },
    'POST /member/pay/1/next-time': problem(409, 'noSavedCard', 'Buying automatically needs a saved test card.'),
  })
  await user.click(await screen.findByRole('button', { name: /^Next time/ }))
  await screen.findByText('Buying automatically needs a saved test card.')
  screen.getByRole('button', { name: 'Save a test card' })
})

test('M-4 (v5): household cards show no round history; the Join dialog shows the product’s record in the area', async () => {
  const { user } = renderApp('/groups', sessions.member, {
    'GET /member/groups': groupCards(),
    'GET /groups/nappies': group('nappies'),
  })
  await screen.findByRole('button', { name: 'Join for Nappies, pack of 60' })
  expect(screen.queryByText(/^Last d+ rounds?:/)).toBeNull()
  await user.click(screen.getByRole('button', { name: 'Join for Nappies, pack of 60' }))
  const dialog = within(await screen.findByRole('dialog'))
  await dialog.findByText('Last 3 rounds: 1 ordered, 2 had no bid')
})

test('starting a basket asks once, nothing chosen; "Yes" ticks the shop price on each row that has one, the others ask', async () => {
  const basket = { ...baskets()[0], alreadyIn: [] }
  const page = subscriptions(wishes(groups()))[1]
  const { user, calls } = renderApp('/baskets/1', sessions.member, {
    'GET /member/baskets/1': basket,
    'GET /member/subscriptions/first-days': {
      weekly: DAY,
      every2Weeks: DAY,
      every4Weeks: DAY,
    },
    'POST /member/subscriptions': page,
    [`GET /member/subscriptions/${page.id}`]: page,
  })
  const question = await screen.findByRole('group', {
    name: 'Buy each item automatically up to its shop price?',
  })
  for (const x of within(question).getAllByRole('button')) expect(x.getAttribute('aria-pressed')).toBe('false')
  await user.click(within(question).getByRole('button', { name: 'Yes' }))
  screen.getByText(/^Honey: no recent shop price, so we ask you for it\./)
  await user.click(screen.getByRole('button', { name: 'Start this subscription' }))
  await waitFor(() => expect(posts(calls, '/member/subscriptions')).toHaveLength(1))
  const sent = posts(calls, '/member/subscriptions')[0].body as SubscriptionInput
  expect(sent.buy).toBe('automatic')
  expect(sent.items.map((x) => [x.autoBuy, x.maxPrice, x.limitFrom])).toEqual([
    [true, 3.6, 'shopPrice'],
    [true, 4.2, 'shopPrice'],
    [true, 6.5, 'shopPrice'],
    [false, null, 'typed'],
  ])
})

// ---- decision 2: pending provider operations ----

test('while a hold is pending the pay page asks again every second, and stops after 30 s; the text still says what is pending', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true })
  const holding = {
    ...pay(),
    items: pay().items.map((x) =>
      x.wishId === 3
        ? {
            ...x,
            pending: true,
            status: {
              tone: 'neutral' as const,
              text: 'Holding 7.40 on your test card…',
            },
          }
        : x,
    ),
  }
  const { calls } = renderApp('/pay', sessions.member, {
    'GET /member/pay': holding,
  })
  await screen.findByText('Holding 7.40 on your test card…')
  const first = gets(calls, '/member/pay')
  await act(() => vi.advanceTimersByTimeAsync(5_000))
  expect(gets(calls, '/member/pay') - first).toBeGreaterThanOrEqual(4)
  await act(() => vi.advanceTimersByTimeAsync(30_000))
  const stopped = gets(calls, '/member/pay')
  expect(stopped - first).toBeLessThanOrEqual(31)
  await act(() => vi.advanceTimersByTimeAsync(10_000))
  expect(gets(calls, '/member/pay')).toBe(stopped)
  screen.getByText('Holding 7.40 on your test card…')
})

test('the pay page stops asking as soon as nothing is pending', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true })
  let pending = true
  const { calls } = renderApp('/pay', sessions.member, {
    'GET /member/pay': () => ({
      ...pay(),
      items: pay().items.map((x) => (x.wishId === 3 ? { ...x, pending } : x)),
    }),
  })
  await screen.findAllByText(/Pay for all/)
  await act(() => vi.advanceTimersByTimeAsync(2_100))
  pending = false
  await act(() => vi.advanceTimersByTimeAsync(1_100))
  const after = gets(calls, '/member/pay')
  await act(() => vi.advanceTimersByTimeAsync(10_000))
  expect(gets(calls, '/member/pay')).toBe(after)
})

test('back from the test provider the pay page asks again every second while the checkout is open', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true })
  const { calls } = renderApp('/pay?checkout=t1', sessions.member, {
    'GET /member/pay': {
      ...pay(),
      checkout: { state: 'open', text: 'Waiting for the test provider.', held: false },
    },
  })
  await screen.findByText('Waiting for the test provider.')
  const first = gets(calls, '/member/pay')
  await act(() => vi.advanceTimersByTimeAsync(3_100))
  expect(gets(calls, '/member/pay') - first).toBeGreaterThanOrEqual(2)
})

test('Plus asks again every second while its charge is pending, and stops after 30 s', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true })
  const charging: PlusPage = {
    ...plus(),
    member: null,
    canJoin: false,
    charging: true,
  }
  const { calls } = renderApp('/plus', sessions.member, {
    'GET /member/plus': charging,
  })
  await screen.findByText('Charging your test card…')
  const first = gets(calls, '/member/plus')
  await act(() => vi.advanceTimersByTimeAsync(3_100))
  expect(gets(calls, '/member/plus') - first).toBeGreaterThanOrEqual(2)
  await act(() => vi.advanceTimersByTimeAsync(40_000))
  const stopped = gets(calls, '/member/plus')
  await act(() => vi.advanceTimersByTimeAsync(5_000))
  expect(gets(calls, '/member/plus')).toBe(stopped)
})

test('an order asks again while a refund is on its way, and not when all refunds are done', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true })
  const { calls, unmount } = renderApp('/orders/22', sessions.member, {
    'GET /member/orders/22': order(22),
  })
  await screen.findByText('Refund on its way')
  const first = gets(calls, '/member/orders/22')
  await act(() => vi.advanceTimersByTimeAsync(2_100))
  expect(gets(calls, '/member/orders/22')).toBeGreaterThan(first)
  unmount()
  const done = renderApp('/orders/14', sessions.member, {
    'GET /member/orders/14': order(14),
  })
  await screen.findByText(/^Done\. Kartli Fields was paid/)
  const once = gets(done.calls, '/member/orders/14')
  await act(() => vi.advanceTimersByTimeAsync(5_000))
  expect(gets(done.calls, '/member/orders/14')).toBe(once)
})

// ---- decision 10: Add to my calendar ----

test('"Add to my calendar" makes an .ics with the product, the time and the place, and nothing of another household', async () => {
  const blobs: Blob[] = []
  vi.spyOn(URL, 'createObjectURL').mockImplementation((blob) => (blobs.push(blob as Blob), 'blob:x'))
  vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {})
  vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
  const { user } = renderApp('/orders/29', sessions.member, {
    'GET /member/orders/29': order(29),
  })
  await user.click(await screen.findByRole('button', { name: 'Add to my calendar' }))
  const file = await blobs[0].text()
  expect(file).toMatch(/^BEGIN:VCALENDAR\r\n/)
  expect(file).toContain('SUMMARY:Ertad delivery: rice\\, sunflower oil')
  expect(file).toContain('DTSTART:20261224T130000Z')
  expect(file).toContain('DTEND:20261224T160000Z')
  expect(file).toContain('LOCATION:7 Pear Street\\, flat 3 (your door)')
  expect(file).toContain('Ertad (made-up demo data)')
  // Only the fields of the event: no name, phone or order of anybody.
  for (const other of ['Nino', 'Levan', 'Lomidze', '+995', 'Keti', 'Maisuradze']) expect(file).not.toContain(other)
  const keys = file
    .trim()
    .split('\r\n')
    .filter((x) => !x.startsWith(' '))
    .map((x) => x.split(':')[0])
  expect(keys).toEqual(['BEGIN', 'VERSION', 'PRODID', 'CALSCALE', 'BEGIN', 'UID', 'DTSTAMP', 'DTSTART', 'DTEND', 'SUMMARY', 'LOCATION', 'DESCRIPTION', 'END', 'END'])
})

test('the .ics escapes text and folds long lines; without a place there is no LOCATION', () => {
  const file = icsOf(
    {
      title: 'Pay; milk, eggs',
      start: '2026-12-19T15:30:00Z',
      end: '2026-12-19T16:00:00Z',
      place: null,
      note: 'x'.repeat(200),
    },
    '2026-12-19T06:00:00Z',
  )
  expect(file).toContain('SUMMARY:Pay\\; milk\\, eggs')
  expect(file).toContain('DTSTAMP:20261219T060000Z')
  expect(file).not.toContain('LOCATION')
  for (const line of file.split('\r\n')) expect(line.length).toBeLessThanOrEqual(75)
})

test('the pay deadline of an asked price can go to the calendar', async () => {
  renderApp('/pay', sessions.member, { 'GET /member/pay': pay() })
  await screen.findAllByText(/Pay for all/)
  // Milk and eggs are asked, rice is a yes.
  expect(screen.getAllByRole('button', { name: 'Add to my calendar' })).toHaveLength(2)
})

// ---- decision 12: recovery code ----

test('the recovery code is shown with "Print" and "I saved it"', async () => {
  const print = vi.fn()
  window.print = print
  const saved = vi.fn()
  render(<RecoveryCodeNotice code="k7Qm-2xTp-9bWe" onSaved={saved} />)
  screen.getByText('k7Qm-2xTp-9bWe')
  screen.getByText(/We show it only now/)
  screen.getByRole('button', { name: 'Print' }).click()
  expect(print).toHaveBeenCalledTimes(1)
  screen.getByRole('button', { name: 'I saved it' }).click()
  expect(saved).toHaveBeenCalledTimes(1)
})

test('Household makes a new recovery code after one question, shows it once, and forgets it after "I saved it"', async () => {
  const { user, calls } = renderApp('/household', sessions.member, {
    'GET /member/household': household(),
    'POST /account/recovery-code': { code: 'Hn3v-7Kd9-Rw2x' },
  })
  await screen.findByText('Your code was made on 14 Aug 2026.')
  await user.click(screen.getByRole('button', { name: 'Make a new recovery code' }))
  await user.click(
    within(screen.getByRole('dialog')).getByRole('button', {
      name: 'Make a new code',
    }),
  )
  await screen.findByText('Hn3v-7Kd9-Rw2x')
  expect(posts(calls, '/account/recovery-code')).toHaveLength(1)
  await user.click(screen.getByRole('button', { name: 'I saved it' }))
  expect(screen.queryByText('Hn3v-7Kd9-Rw2x')).toBeNull()
})

test('a member makes a password link for another member of the household; it is shown once', async () => {
  const { user, calls } = renderApp('/household', sessions.member, {
    'GET /member/household': household(),
    'POST /member/household/people/4/password-link': {
      path: '/password/made-up',
      expiresAt: '2026-12-20T06:00:00Z',
    },
  })
  await screen.findByRole('button', { name: 'Password link for Levan' })
  // Not for oneself.
  expect(screen.getAllByRole('button', { name: /^Password link/ })).toHaveLength(1)
  await user.click(screen.getByRole('button', { name: 'Password link for Levan' }))
  const dialog = within(await screen.findByRole('dialog'))
  expect((dialog.getByLabelText('Link') as HTMLInputElement).value).toMatch(/\/password\/made-up$/)
  expect(posts(calls, '/member/household/people/4/password-link')).toHaveLength(1)
})

test('joining a household with a new account shows the recovery code once on Home', async () => {
  const invitation = {
    invitedBy: 'Nino',
    householdName: 'Lomidze family',
    shared: [],
    expiresAt: '2026-12-26T06:00:00Z',
    alreadyMember: false,
    leaving: null,
  }
  let now = sessions.visitor
  const { user } = renderApp('/join/abc', sessions.visitor, {
    'GET /session': () => now,
    'GET /invitations/abc': invitation,
    'POST /account/join': () => ((now = sessions.member), { session: sessions.member, recoveryCode: 'Jq8s-3Mn5-Tb7c' }),
    'GET /member/home': home(groups(), orderPages()),
    'GET /member/savings': savings(),
  })
  await user.type(await screen.findByLabelText('Your first name'), 'Levan')
  await user.type(screen.getByLabelText('Email'), 'levan@example.com')
  await user.type(screen.getByLabelText('Password'), 'long enough 1')
  await user.click(screen.getByRole('button', { name: 'Join this household' }))
  await screen.findByText('Jq8s-3Mn5-Tb7c')
  await user.click(screen.getByRole('button', { name: 'I saved it' }))
  expect(screen.queryByText('Jq8s-3Mn5-Tb7c')).toBeNull()
})

test('/recover: email, recovery code and a new password sign in and show the new code once', async () => {
  let now = sessions.visitor
  const { user, calls, address } = renderApp('/recover', sessions.visitor, {
    'GET /session': () => now,
    'POST /account/recover': () => ((now = sessions.member), { session: sessions.member, recoveryCode: 'Zp4r-8Lw2-Qe6n' }),
    'GET /member/home': home(groups(), orderPages()),
    'GET /member/savings': savings(),
  })
  await user.type(await screen.findByLabelText('Email'), 'nino@example.com')
  await user.type(screen.getByLabelText('Recovery code'), ' k7Qm-2xTp-9bWe ')
  await user.type(screen.getByLabelText('New password'), 'a new long one')
  await user.click(screen.getByRole('button', { name: 'Save and sign in' }))
  await screen.findByText('Zp4r-8Lw2-Qe6n')
  expect(posts(calls, '/account/recover')[0].body).toEqual({
    email: 'nino@example.com',
    code: 'k7Qm-2xTp-9bWe',
    password: 'a new long one',
  })
  await user.click(screen.getByRole('button', { name: 'I saved it' }))
  await waitFor(() => expect(address()).toBe('/'))
})

test('/recover: a wrong pair says so, and too many tries say until when', async () => {
  let tries = 0
  const { user } = renderApp('/recover', sessions.visitor, {
    'POST /account/recover': () =>
      ++tries === 1
        ? problem(401, 'wrongSignIn', 'Email or recovery code is not right.')
        : json(
            {
              status: 429,
              title: 'Too many tries',
              detail: 'Too many tries.',
              code: 'tooManyTries',
              errors: null,
              retryAt: '2026-12-19T06:15:00Z',
              wish: null,
            },
            429,
          ),
  })
  await user.type(await screen.findByLabelText('Email'), 'nobody@example.com')
  await user.type(screen.getByLabelText('Recovery code'), 'xxxx')
  await user.type(screen.getByLabelText('New password'), 'a new long one')
  await user.click(screen.getByRole('button', { name: 'Save and sign in' }))
  await screen.findByText('Email or recovery code is not right.')
  await user.click(screen.getByRole('button', { name: 'Save and sign in' }))
  await screen.findByText(/You can try again from Sat 19 Dec, 10:15 on\./)
})

test('sign-in leads to /recover for a forgotten password', async () => {
  renderApp('/sign-in', sessions.visitor)
  expect(
    (
      await screen.findByRole('link', {
        name: 'Set a new password with your recovery code',
        hidden: true,
      })
    ).getAttribute('href'),
  ).toBe('/recover')
})

test('every one-tap demo person the server sends has a named button', async () => {
  // Contract/Shared.cs DemoPerson, in its order
  const people = ['nino', 'keti', 'eka', 'dato', 'tamar', 'kartli', 'whiteCow', 'admin', 'cafe', 'office', 'warmHome', 'mountainRoot'] as const
  renderApp('/sign-in', { ...sessions.visitor, demo: { people: [...people] } })
  const section = (await screen.findByText('Look around in the demo')).closest('section')!
  const buttons = within(section).getAllByRole('button')
  expect(buttons).toHaveLength(people.length)
  for (const b of buttons) expect(b.textContent?.trim()).not.toBe('')
  within(section).getByRole('button', {
    name: 'Mountain Root, Pro supplier: demand ahead',
  })
})

// ---- 14.4 ----

test('the test provider shows what the checkout is for and has no card field', async () => {
  renderApp('/test-pay/t7', sessions.member, {
    'GET /test-provider/checkouts/t7': {
      id: 't7',
      purpose: 'debt',
      title: 'Pay what you owe',
      lines: [{ text: 'Card dispute, order 41', amount: 12.4 }],
      total: 12.4,
      canSaveCard: false,
      state: 'open',
      returnPath: '/supplier/money',
    },
  })
  await screen.findByText('Ertad asks for: pay what you owe')
  screen.getByText('Test payment: no real money')
  expect(document.querySelectorAll('input:not([type="checkbox"])')).toHaveLength(0)
})

// ---- Plus (decision 1) and G-12 ----

test('Plus shows the server’s numbers only: no fee of a supplier, no commission, no extra-win line', async () => {
  renderApp('/plus', sessions.member, { 'GET /member/plus': plus() })
  await screen.findByText('1.10 returned, 0.20 coming after delivery')
  const page = document.body.textContent ?? ''
  expect(page).not.toMatch(/commission|Ertad.s share|extra.win|payout/i)
})

test('Home, Orders and an order hold no commission, fee of a supplier or card-dispute share', async () => {
  const pages: [string, Record<string, unknown>][] = [
    [
      '/',
      {
        'GET /member/home': home(groups(), orderPages()) as HomePage,
        'GET /member/savings': savings(),
      },
    ],
    [
      '/orders',
      {
        'GET /member/orders': {
          coming: drops(orderPages()),
          waiting: [],
          months: [],
        },
      },
    ],
    ['/orders/22', { 'GET /member/orders/22': order(22) }],
    ['/pay', { 'GET /member/pay': pay() }],
  ]
  for (const [path, answers] of pages) {
    const { unmount } = renderApp(path, sessions.member, answers)
    await screen.findByRole('heading', { level: 1 })
    await waitFor(() => expect(screen.queryByText('Loading…')).toBeNull())
    expect(document.body.textContent).not.toMatch(/commission|Ertad.s share|extra.win|win fee|\bfee\b/i)
    unmount()
  }
})

test('v5.2: a past order with a claim shows the server’s status in the list; a plain "Received." does not', async () => {
  const all = orderPages()
  const base = all.find((x) => x.id === 14)!
  const claim = {
    ...base,
    id: 329,
    state: 'confirmed' as const,
    status: {
      tone: 'warn' as const,
      text: 'You said you did not get it from your captain. It counts on your captain’s record; Ertad cannot refund it.',
    },
  }
  const plain = {
    ...base,
    id: 330,
    state: 'confirmed' as const,
    status: { tone: 'good' as const, text: 'Received.' },
  }
  renderApp('/orders', sessions.member, {
    'GET /member/orders': {
      coming: [],
      waiting: [],
      months: [{ month: 'December 2026', orders: [claim, plain] }],
    },
  })
  await screen.findByText(/^You said you did not get it from your captain/)
  expect(screen.queryByText('Received.')).toBeNull()
})
