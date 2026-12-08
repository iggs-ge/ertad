import { QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, expect, test, vi } from 'vitest'
import { handle } from '../../dev/member/mock'
import { createQueryClient } from '../../src/api/queryClient'
import type { GroupPage, OrderPage, Session, WishInput } from '../../src/api/types'
import { App } from '../../src/App'
import { ToastProvider } from '../../src/components/toast'
import { problem, renderApp, sessions, type Call } from '../app'
import { autoOffer, household, orderPages, p, plus, savings, savingsLines } from './data'
import { group, row, saved } from './fixtures'

// Version 3 of the member side (TECHNICAL.md 0.1, 0.2, 0.6, 0.9, 0.10, 0.11; tests of chapter 19, web row).

afterEach(() => sessionStorage.clear())

const text = () => document.body.textContent?.replaceAll(' ', ' ') ?? ''
const order = (id: number) => orderPages().find((x) => x.id === id)!
const noop = () => {}
const posts = (calls: Call[], path: string) => calls.filter((x) => x.method === 'POST' && x.path === path)

// ---- 0.11: "Check your list" ----

const keti: Session = { ...sessions.member, household: { ...sessions.member.household!, askDelivery: true } }
const noCard = { ...household(), address: null, phone: null, card: null }

async function checkList(answers: Record<string, unknown>, session = sessions.member) {
  const app = renderApp('/want', session, {
    'GET /products': [],
    'POST /member/wishes/parse': [row(p.potatoes, { amount: 10, shopPrice: null, auto: autoOffer(p.potatoes) }), row(p.honey, { amount: 1, auto: autoOffer(p.honey) })],
    ...answers,
  })
  await app.user.type(await screen.findByLabelText(/One thing, or your whole list/), 'potatoes 10 kg, honey')
  await app.user.click(screen.getByRole('button', { name: /^Check/ }))
  await screen.findByRole('heading', { level: 1, name: 'Check your list' })
  return app
}
const offerOf = (name: string) => within(screen.getByRole('group', { name })).getByRole('checkbox', { name: /^Buy automatically up to/ }) as HTMLInputElement
const rowsSent = (calls: Call[]) => (posts(calls, '/member/wishes')[0].body as { rows: WishInput[] }).rows

test('the list offers on each row to buy automatically, not ticked, with the line on what it binds', async () => {
  const { user, calls } = await checkList({ 'GET /member/household': household(), 'POST /member/wishes': saved('Saved.') })
  expect(offerOf('Potatoes').checked).toBe(false)
  expect(offerOf('Honey').checked).toBe(false)
  screen.getByText('Buy automatically up to 1.80 (shop price, 10 Dec)')
  screen.getByText('Buy automatically up to … per kg')
  screen.getByText(/^When the price is at or below your limit, we hold the money on your test card and tell you\./)
  // Saved without a tick: nothing buys automatically.
  await user.click(screen.getByRole('button', { name: 'Save 2 things' }))
  await screen.findByRole('heading', { level: 1, name: 'Saved' })
  expect(rowsSent(calls).map((x) => [x.autoBuy, x.maxPrice, x.limitFrom])).toEqual([
    [false, null, 'typed'],
    [false, null, 'typed'],
  ])
})

test('“Tick all” next to Save ticks every offer: the shop price is marked so, a typed limit is not', async () => {
  const { user, calls } = await checkList({ 'GET /member/household': household(), 'POST /member/wishes': saved('Saved.') })
  const save = screen.getByRole('button', { name: 'Save 2 things' })
  const all = screen.getByRole('button', { name: 'Tick all' })
  expect(all.parentElement).toBe(save.parentElement)
  await user.click(all)
  expect(offerOf('Potatoes').checked).toBe(true)
  expect(offerOf('Honey').checked).toBe(true)
  expect(screen.queryByRole('button', { name: 'Tick all' })).toBeNull()
  // Honey has no recent shop price: its limit is typed before saving.
  // DESIGN.md 6: Save stays usable, the line names what is missing, and a try puts the mistake at the field.
  screen.getByText('Before saving: Honey needs a highest price.')
  await user.click(save)
  within(screen.getByRole('group', { name: 'Honey' })).getByText('Please fill this in.')
  expect(posts(calls, '/member/wishes')).toEqual([])
  await user.type(within(screen.getByRole('group', { name: 'Honey' })).getByLabelText(/^Up to/), '12')
  await user.click(save)
  await screen.findByRole('heading', { level: 1, name: 'Saved' })
  expect(rowsSent(calls).map((x) => [x.autoBuy, x.maxPrice, x.limitFrom])).toEqual([
    [true, 1.8, 'shopPrice'],
    [true, 12, 'typed'],
  ])
})

test('without a saved card the ticks are kept through the test card checkout and come back on /list', async () => {
  const assign = vi.spyOn(window.location, 'assign').mockImplementation(() => {})
  const first = await checkList({ 'GET /member/household': noCard, 'POST /member/card': { checkoutPath: '/test-pay/t9' } })
  await first.user.click(offerOf('Potatoes'))
  await first.user.click(screen.getByRole('button', { name: 'Save a test card' }))
  await waitFor(() => expect(assign).toHaveBeenCalledWith('/test-pay/t9'))
  expect(posts(first.calls, '/member/card')[0].body).toEqual({ returnPath: '/list' })
  first.unmount()
  assign.mockRestore()

  // The provider comes back to /list: the list that was checked opens again, with its tick.
  const back = renderApp('/list', sessions.member, { 'GET /member/wishes': { needAnswer: [], active: [], ended: [] }, 'GET /member/household': household(), 'POST /member/wishes': saved('Saved.') })
  await screen.findByRole('heading', { level: 1, name: 'Check your list' })
  expect(back.address()).toBe('/want?restore=1')
  expect(offerOf('Potatoes').checked).toBe(true)
  expect(offerOf('Honey').checked).toBe(false)
  await back.user.click(screen.getByRole('button', { name: 'Save 2 things' }))
  await screen.findByRole('heading', { level: 1, name: 'Saved' })
  expect(rowsSent(back.calls)[0]).toMatchObject({ productId: p.potatoes.id, autoBuy: true, maxPrice: 1.8, limitFrom: 'shopPrice' })
  expect(sessionStorage.getItem('ertad.list')).toBeNull()
})

test('a tick by a household that prefers the door without address and phone asks for them, or pickup, and saves that first', async () => {
  const { user, calls } = await checkList(
    {
      'GET /member/household': { ...noCard, card: household().card },
      'POST /member/household/delivery': { ...household(), prefers: 'pickup' },
      'POST /member/wishes': saved('Saved.'),
    },
    keti,
  )
  expect(screen.queryByText(/^Door delivery needs your/)).toBeNull()
  await user.click(offerOf('Potatoes'))
  screen.getByText('Door delivery needs your address and phone')
  await user.click(screen.getByLabelText(/^I collect, if the winner has a pickup point/))
  await user.click(screen.getByRole('button', { name: 'Save 2 things' }))
  await screen.findByRole('heading', { level: 1, name: 'Saved' })
  const sent = calls.filter((x) => x.method === 'POST').map((x) => x.path)
  expect(sent.slice(-2)).toEqual(['/member/household/delivery', '/member/wishes'])
  expect(posts(calls, '/member/household/delivery')[0].body).toEqual({ prefers: 'pickup', address: null, phone: null })
})

// ---- 0.11: the Join dialog ----

const joinGroup = (more: Partial<GroupPage> = {}) => group('potatoes', more)

test('the Join dialog offers the shop price, not ticked; with a tick it sends the shop price marked so', async () => {
  const { user, calls } = renderApp('/g/potatoes?join=1', sessions.member, {
    'GET /groups/potatoes': joinGroup(),
    'GET /member/household': household(),
    'POST /member/groups/potatoes/join': saved('You want 10 kg of Potatoes.'),
  })
  const dialog = within(await screen.findByRole('dialog'))
  const offer = dialog.getByRole('checkbox', { name: 'Buy automatically up to 1.80 (shop price, 10 Dec)' }) as HTMLInputElement
  expect(offer.checked).toBe(false)
  dialog.getByText(/^When the price is at or below your limit/)
  // A household with address and phone is not asked for them.
  await user.click(offer)
  expect(dialog.queryByText(/^Door delivery needs your/)).toBeNull()
  await user.click(dialog.getByRole('button', { name: /^Join for 10.kg/ }))
  await screen.findByText('You are in the group')
  expect(posts(calls, '/member/groups/potatoes/join')[0].body).toEqual({ amount: 10, maxPrice: 1.8, autoBuy: true, limitFrom: 'shopPrice' })
  expect(posts(calls, '/member/household/delivery')).toHaveLength(0)
})

test('a first join of a household without address or phone is one tap: no delivery question without a tick', async () => {
  const { user, calls } = renderApp('/g/potatoes?join=1', keti, {
    'GET /groups/potatoes': joinGroup(),
    'GET /member/household': { ...noCard, card: household().card },
    'POST /member/groups/potatoes/join': saved('You want 10 kg of Potatoes.'),
  })
  const dialog = within(await screen.findByRole('dialog'))
  expect(dialog.queryByText(/^Door delivery needs your/)).toBeNull()
  await user.click(dialog.getByRole('button', { name: /^Join for 10.kg/ }))
  await screen.findByText('You are in the group')
  expect(calls.filter((x) => x.method === 'POST').map((x) => x.path)).toEqual(['/member/groups/potatoes/join'])
})

test('with a tick the Join dialog asks door or pickup with nothing chosen, says what is missing at the field, and saves the way first', async () => {
  const { user, calls } = renderApp('/g/potatoes?join=1', keti, {
    'GET /groups/potatoes': joinGroup(),
    'GET /member/household': { ...noCard, card: household().card },
    'POST /member/household/delivery': household(),
    'POST /member/groups/potatoes/join': saved('You want 10 kg of Potatoes.'),
  })
  const dialog = within(await screen.findByRole('dialog'))
  await user.click(dialog.getByRole('checkbox', { name: /^Buy automatically up to 1.80/ }))
  dialog.getByText('Door delivery needs your address and phone')
  // DESIGN.md 1: nothing is chosen in advance.
  expect((dialog.getByLabelText('To my door') as HTMLInputElement).checked).toBe(false)
  expect((dialog.getByLabelText(/^I collect, if the winner has a pickup point/) as HTMLInputElement).checked).toBe(false)
  await user.click(dialog.getByRole('button', { name: /^Join for 10.kg/ }))
  dialog.getByText('Please choose one.')
  expect(calls.filter((x) => x.method === 'POST')).toEqual([])
  await user.click(dialog.getByLabelText('To my door'))
  await user.click(dialog.getByRole('button', { name: /^Join for 10.kg/ }))
  expect(dialog.getAllByText('Please fill this in.')).toHaveLength(3) // street, number and phone (v5 address fields)
  await user.type(dialog.getByLabelText(/^Street/), 'Oak Lane')
  await user.type(dialog.getByLabelText(/^Number/), '9')
  await user.type(dialog.getByLabelText(/^Phone/), '+995 555 98 76 54')
  await user.click(dialog.getByRole('button', { name: /^Join for 10.kg/ }))
  await screen.findByText('You are in the group')
  expect(calls.filter((x) => x.method === 'POST').map((x) => x.path)).toEqual(['/member/household/delivery', '/member/groups/potatoes/join'])
  expect(posts(calls, '/member/household/delivery')[0].body).toEqual({ prefers: 'door', address: { street: 'Oak Lane', number: '9', flat: null }, phone: '+995 555 98 76 54' })
})

test('the Join dialog without a saved card keeps amount and tick through the card checkout and opens again on the group', async () => {
  const assign = vi.spyOn(window.location, 'assign').mockImplementation(() => {})
  const first = renderApp('/g/potatoes?join=1', sessions.member, {
    'GET /groups/potatoes': joinGroup(),
    'GET /member/household': { ...household(), card: null },
    'POST /member/card': { checkoutPath: '/test-pay/t3' },
  })
  const dialog = within(await screen.findByRole('dialog'))
  await first.user.click(dialog.getByRole('checkbox', { name: /^Buy automatically up to 1.80/ }))
  await first.user.click(dialog.getByRole('button', { name: 'Save a test card' }))
  await waitFor(() => expect(assign).toHaveBeenCalledWith('/test-pay/t3'))
  expect(posts(first.calls, '/member/card')[0].body).toEqual({ returnPath: '/g/potatoes' })
  first.unmount()
  assign.mockRestore()

  renderApp('/g/potatoes', sessions.member, { 'GET /groups/potatoes': joinGroup(), 'GET /member/household': household() })
  const again = within(await screen.findByRole('dialog'))
  expect((again.getByRole('checkbox', { name: /^Buy automatically up to 1.80/ }) as HTMLInputElement).checked).toBe(true)
  expect(sessionStorage.getItem('ertad.join.potatoes')).toBeNull()
})

// ---- 0.2: the ceiling sentence of the server ----

test('a live group shows the ceiling as the server says it', async () => {
  renderApp('/g/powder', sessions.member, { 'GET /groups/powder': group('powder') })
  await screen.findByText(/Never above 25.55, 5 % below the shop price\./)
})

// ---- 0.6 and 0.10: the order page ----

test('a passed-on order says that other suppliers are asked, and shows no code, day or supplier phone', async () => {
  renderApp('/orders/24', sessions.member, { 'GET /member/orders/24': order(24) })
  await screen.findByText(/^Sunny Pantry cannot deliver\. We are asking other suppliers at the same price until Sun 20 Dec, 21:00\./)
  expect(screen.queryByText('Your delivery code')).toBeNull()
  expect(screen.queryByRole('link', { name: /^Call/ })).toBeNull()
  expect(screen.queryByRole('heading', { name: 'Delivery' })).toBeNull()
})

test('“Keep it” keeps the new way with its own text; the needed phone is asked in place', async () => {
  const keep = { ...order(25), keep: { ...order(25).keep!, needs: ['phone' as const] } }
  let now: OrderPage = keep
  const { user, calls } = renderApp('/orders/25', sessions.member, {
    'GET /member/orders/25': () => now,
    'POST /member/orders/25/keep': () => (now = { ...keep, keep: null, status: { tone: 'good', text: 'Ordered. 5.10 paid. Valley Harvest brings it on Thu 24 Dec, 17–20.' } }),
  })
  await screen.findByText(/^Keep the order this way until Sat 19 Dec, 23:00\. Without it, 5\.10.₾ comes back to your card\./)
  expect(screen.queryByLabelText(/^Street/)).toBeNull()
  await user.type(screen.getByLabelText(/^Phone/), '+995 555 98 76 54')
  await user.click(screen.getByRole('button', { name: 'Keep it: door, Thu 24 Dec, 17–20' }))
  await screen.findByText('Ordered. 5.10 paid. Valley Harvest brings it on Thu 24 Dec, 17–20.')
  expect(posts(calls, '/member/orders/25/keep')[0].body).toEqual({ address: null, phone: '+995 555 98 76 54' })
  expect(screen.queryByRole('button', { name: /^Keep it/ })).toBeNull()
})

test('“Keep it” too late: the sentence of the server, and the page loads again', async () => {
  let late = false
  const { user, calls } = renderApp('/orders/25', sessions.member, {
    'GET /member/orders/25': () => (late ? order(26) : order(25)),
    'POST /member/orders/25/keep': () => {
      late = true
      return problem(409, 'notPossibleNow', 'The time to keep it ended on Sat 19 Dec, 23:00. 5.10 comes back to your card.')
    },
  })
  await user.click(await screen.findByRole('button', { name: 'Keep it: door, Thu 24 Dec, 17–20' }))
  await screen.findByText('The time to keep it ended on Sat 19 Dec, 23:00. 5.10 comes back to your card.')
  await waitFor(() => expect(calls.filter((x) => x.path === '/member/orders/25').length).toBeGreaterThan(1))
})

test.each([
  [26, 'done', /19\.60 refunded to your card\. Valley Harvest took over with another delivery way, and you did not keep it\./, null],
  [22, 'onItsWay', /0\.61 is on its way back to your card, usually within a day\./, 'Refund on its way'],
  [28, 'delayed', /Your refund of 29\.90 is delayed\. We are on it; you do not need to do anything\./, 'Refund delayed'],
])('order %i: a refund %s says so', async (id, _state, sentence, tag) => {
  renderApp(`/orders/${id}`, sessions.member, { [`GET /member/orders/${id}`]: order(id) })
  await screen.findByText(sentence)
  if (tag) screen.getByText(tag)
  else expect(screen.queryByText(/Refund on its way|Refund delayed/)).toBeNull()
})

test('the way not kept has its own reason', async () => {
  renderApp('/orders/26', sessions.member, { 'GET /member/orders/26': order(26) })
  await screen.findByText('The new supplier delivers another way, and you did not keep it')
})

// ---- 0.9: not collected ----

test('a Not collected order stays so after payout and shows no saving', async () => {
  renderApp('/orders/27', sessions.member, { 'GET /member/orders/27': order(27) })
  await screen.findByText('Not collected. The money was not refunded.')
  expect(text()).not.toMatch(/below the shop|saved/i)
  // The supplier's phone is there for pickup orders too.
  screen.getByRole('link', { name: /^Call \+995 555 12 34 56/ })
})

test('savings list a Not collected order as not collected, never with a saving', async () => {
  const { user } = renderApp('/savings', sessions.member, { 'GET /member/savings': savings(), 'GET /member/savings/lines': savingsLines() })
  await screen.findByText('1 order was not collected. It counts no saving.')
  const all = screen.queryByRole('button', { name: /all/i })
  if (all) await user.click(all)
  const tomatoes = (await screen.findByRole('link', { name: 'Tomatoes' })).closest('div')!.parentElement!
  within(tomatoes).getByText('Not collected')
})

test('Home shows the last day to collect first, before the prices to pay', async () => {
  const { home, groupCards, orderPages: all } = await import('./data')
  renderApp('/', sessions.member, { 'GET /member/home': home(groupCards(), all()), 'GET /member/savings': savings() })
  const collect = await screen.findByText(/^Apples: last day to collect, today at Kartli Fields shop/)
  const pay = screen.getByText('2 prices to pay by Sat 19 Dec, 20:00')
  expect(collect.compareDocumentPosition(pay) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  expect(screen.getByRole('link', { name: 'See the order' }).getAttribute('href')).toBe('/orders/23')
  expect(screen.queryByText('Nothing needs you today.')).toBeNull()
})

// ---- 0.1: Plus ----

test('the Plus page says when it pays off, the last 30 days, the period and the net, never a commission', async () => {
  renderApp('/plus', sessions.member, { 'GET /member/plus': plus() })
  await screen.findByText('Pays off from about 134 ₾ of orders per 30 days. Your last 30 days: 96.40 ₾')
  screen.getByText('2.00 ₾ per 30 days')
  screen.getByText('1.5 % of what you pay for orders, to your card')
  screen.getByText('1.10 returned, 0.20 coming after delivery')
  screen.getByText('Paid 4.00, got back 1.30: 2.70 more paid than returned')
  expect(text()).not.toMatch(/commission|Ertad.s share/i)
})

test('“Stop Plus?” of a reviewed period stands once and stops Plus with one tap', async () => {
  let now = plus()
  const { user, calls } = renderApp('/plus', sessions.member, {
    'GET /member/plus': () => now,
    'POST /member/plus/cancel': () => (now = { ...plus(), review: null, member: { ...plus().member!, renews: false } }),
  })
  await screen.findByText('Your Plus period 20 Oct to 18 Nov returned 0.20 for a fee of 2.00. Stop Plus?')
  expect(screen.getAllByText(/Stop Plus\?/)).toHaveLength(1)
  const review = screen.getByText(/^Your Plus period 20 Oct/).closest('[class*="rounded"]') as HTMLElement
  await user.click(within(review).getByRole('button', { name: 'Stop Plus' }))
  await waitFor(() => expect(posts(calls, '/member/plus/cancel')).toHaveLength(1))
  await screen.findByText(/^Plus runs until/)
  expect(screen.queryByText(/Stop Plus\?/)).toBeNull()
})

test('no review is shown once Plus does not renew', async () => {
  renderApp('/plus', sessions.member, { 'GET /member/plus': { ...plus(), member: { ...plus().member!, renews: false } } })
  await screen.findByText(/^Plus runs until/)
  expect(screen.queryByText(/Stop Plus\?/)).toBeNull()
})

// ---- loading, empty, error and 409 of the changed pages ----

test.each([
  ['/plus', 'GET /member/plus'],
  ['/orders/25', 'GET /member/orders/25'],
  ['/pay', 'GET /member/pay'],
  ['/', 'GET /member/home'],
  ['/savings', 'GET /member/savings'],
])('%s shows that it loads, and an error with “Try again”', async (path, call) => {
  let fail = false
  let open: () => void = noop
  renderApp(path, sessions.member, {
    [call]: () =>
      fail
        ? problem(500, 'notFound', 'Broken.')
        : new Promise<Response>((done) => {
            open = () => done(problem(500, 'notFound', 'Broken.'))
          }),
  })
  await screen.findByText('Loading…')
  fail = true
  open()
  await screen.findByRole('button', { name: 'Try again' }, { timeout: 6000 })
})

test('Home with nothing to collect and nothing to pay says so', async () => {
  const { home, groupCards } = await import('./data')
  renderApp('/', sessions.member, { 'GET /member/home': { ...home(groupCards(), []), toPay: null, collect: [] }, 'GET /member/savings': savings() })
  await screen.findByText('Nothing needs you today.')
})

test('Plus that is switched off meanwhile is gone: 404 says so', async () => {
  renderApp('/plus', sessions.member, { 'GET /member/plus': problem(404, 'notFound', 'Plus is off.') })
  await screen.findByText('This is not here, or not any more.')
})

test('Plus: a 409 at “Stop Plus” shows what is true now and loads again', async () => {
  const { user, calls } = renderApp('/plus', sessions.member, {
    'GET /member/plus': plus(),
    'POST /member/plus/cancel': problem(409, 'notPossibleNow', 'Plus already ends on Sat 19 Dec, 12:00.'),
  })
  const review = (await screen.findByText(/^Your Plus period 20 Oct/)).closest('[class*="rounded"]') as HTMLElement
  await user.click(within(review).getByRole('button', { name: 'Stop Plus' }))
  await screen.findByText('Plus already ends on Sat 19 Dec, 12:00.')
  await waitFor(() => expect(calls.filter((x) => x.path === '/member/plus').length).toBeGreaterThan(1))
})

test('the address asked in place: a 400 of the server stands at its field', async () => {
  const { user } = renderApp('/g/potatoes?join=1', keti, {
    'GET /groups/potatoes': joinGroup(),
    'GET /member/household': { ...noCard, card: household().card },
    'POST /member/household/delivery': problem(400, 'invalid', 'Something is missing.', { phone: ['Add your phone for door delivery.'] }),
  })
  const dialog = within(await screen.findByRole('dialog'))
  await user.click(dialog.getByRole('checkbox', { name: /^Buy automatically up to 1.80/ }))
  await user.click(dialog.getByLabelText('To my door'))
  await user.type(dialog.getByLabelText(/^Street/), 'Oak Lane')
  await user.type(dialog.getByLabelText(/^Number/), '9')
  await user.type(dialog.getByLabelText(/^Phone/), '1')
  await user.click(dialog.getByRole('button', { name: /^Join for 10.kg/ }))
  await dialog.findAllByText('Add your phone for door delivery.')
})

// ---- 0.1 and G-12: no member or visitor page names the commission or Ertad's share ----

/** The whole app against the member mock (web/dev/member/mock.ts), as in the browser. */
function renderWithMock(path: string) {
  let open = 0
  vi.stubGlobal('fetch', async (url: string, init: RequestInit = {}) => {
    open++
    try {
      const answer = handle(init.method ?? 'GET', url.replace(/^\/api/, ''), typeof init.body === 'string' ? JSON.parse(init.body) : {})
      return new Response(answer.status === 204 ? null : JSON.stringify(answer.body), { status: answer.status })
    } finally {
      setTimeout(() => open--)
    }
  })
  render(
    <QueryClientProvider client={createQueryClient()}>
      <ToastProvider>
        <MemoryRouter initialEntries={[path]}>
          <App />
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  )
  return { user: userEvent.setup(), settled: () => open === 0 && screen.queryByText('Loading…') === null }
}

const memberPaths = [
  '/',
  '/groups',
  '/g/powder',
  '/g/potatoes',
  '/g/milk',
  '/g/tv',
  '/want',
  '/list',
  '/list/subscriptions',
  '/subscriptions/1',
  '/baskets/1',
  '/pay',
  '/orders',
  ...orderPages().map((x) => `/orders/${x.id}`),
  '/savings',
  '/household',
  '/plus',
  '/notifications',
  '/how',
  '/help',
]
const visitorPaths = ['/start', '/sign-in', '/recover', '/g/powder', '/how', '/help']

async function scan(path: string, as: 'nino' | 'keti' | null) {
  handle('POST', '/mock/reset')
  if (as) handle('POST', '/account/demo', { as })
  const { settled } = renderWithMock(path)
  await screen.findByRole('heading', { level: 1 })
  await waitFor(() => expect(settled()).toBe(true))
  await new Promise((done) => setTimeout(done, 20))
  await waitFor(() => expect(settled()).toBe(true))
  expect(screen.queryByText('This could not be loaded')).toBeNull()
  return text()
}

test.each(memberPaths)('G-12: the member page %s names no commission and no share of Ertad', async (path) => {
  const page = await scan(path, 'nino')
  expect(page).not.toMatch(/commission/i)
  expect(page).not.toMatch(/Ertad.s share/i)
  // Members are not told where each part of the money ends up: the commission reaches Ertad at payout (review of cycle 5).
  expect(page).not.toMatch(/Ertad.s account|never to Ertad/i)
})

test.each(visitorPaths)('G-12: the visitor page %s names no commission and no share of Ertad', async (path) => {
  const page = await scan(path, null)
  expect(page).not.toMatch(/commission/i)
  expect(page).not.toMatch(/Ertad.s share/i)
  // Members are not told where each part of the money ends up: the commission reaches Ertad at payout (review of cycle 5).
  expect(page).not.toMatch(/Ertad.s account|never to Ertad/i)
})

test('G-12: the test provider page names no commission, and has no card field', async () => {
  handle('POST', '/mock/reset')
  handle('POST', '/account/demo', { as: 'nino' })
  const { checkoutPath } = handle('POST', '/member/card', { returnPath: '/plus' }).body as { checkoutPath: string }
  const { settled } = renderWithMock(checkoutPath)
  await screen.findByText('Save a test card')
  await waitFor(() => expect(settled()).toBe(true))
  expect(text()).not.toMatch(/commission|Ertad.s share/i)
  expect(document.querySelectorAll('input[type="text"], input[inputmode="numeric"], input[autocomplete^="cc-"]')).toHaveLength(0)
})

test('How it works says the rule of R-6 for a disputed problem, with no admin and no 7 days', async () => {
  const page = await scan('/how', 'nino')
  expect(page).toContain('your claim record decides after 3 days')
  expect(page).toContain('half with 2, and nothing with 3 or more')
  expect(page).not.toMatch(/Ertad decides|7 days/)
})

test('the G-12 scan reads the loaded page, not a skeleton', async () => {
  expect(await scan('/plus', 'nino')).toContain('Pays off from about 134 ₾')
  expect(await scan('/orders/25', 'nino')).toContain('Keep it: door, Thu 24 Dec, 17–20')
})

// ---- UX findings of version 3: Home answers first, last round prices ----

test('Home leads with an order to keep by its deadline, and the old delivery of that order is not shown', async () => {
  const { home, groupCards, orderPages: all } = await import('./data')
  const base = home(groupCards(), all())
  // The server leaves an order in decide out of the deliveries (TECHNICAL.md HomePage.deliveries).
  const kept = base.deliveries[0].orders[0]
  renderApp('/', sessions.member, {
    'GET /member/home': {
      ...base,
      deliveries: base.deliveries.slice(1),
      collect: [],
      decide: [
        {
          orderId: kept.id,
          kind: 'keep',
          text: 'Potatoes: Mountain Root only delivers to the door. Keep it until Mon 14 Dec, 12:00, or 13.10 ₾ comes back to your card.',
          until: '2026-12-14T08:00:00Z',
        },
      ],
    },
    'GET /member/savings': savings(),
  })
  await screen.findByText(/^Potatoes: Mountain Root only delivers to the door/)
  expect(screen.getByRole('link', { name: 'Keep it or not' }).getAttribute('href')).toBe(`/orders/${kept.id}`)
  expect(screen.queryByText('Nothing needs you today.')).toBeNull()
  // The prices to pay come later (Sat 19 Dec): a row, not a second Due.
  screen.getByRole('link', { name: /^2 prices to pay/ })
  expect(screen.queryByRole('link', { name: 'Pay or say no' })).toBeNull()
  expect(screen.queryAllByRole('link').some((x) => x.getAttribute('href') === `/orders/${kept.id}` && x.textContent?.startsWith('Next delivery'))).toBe(false)
})

test('a group before its auction shows the price of the last round under "No price yet"', async () => {
  renderApp('/g/potatoes', sessions.member, { 'GET /groups/potatoes': group('potatoes') })
  await screen.findByText('Last price: 1.53 ₾ per kg (Fri 27 Nov)')
})
