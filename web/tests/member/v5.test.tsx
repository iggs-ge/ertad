import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { afterEach, expect, test, vi } from 'vitest'
import type { Drawing, PayPage } from '../../src/api/types'
import { DRAWINGS, DrawingTile } from '../../src/components/drawings'
import { money } from '../../src/lib/format'
import { cardPng, CARD_HEIGHT, CARD_WIDTH } from '../../src/lib/shareCard'
import { captain, dato, eka, payerHome, payerHousehold, prices, receipt, share, byMonth } from '../../dev/member/data5'
import { json, problem, renderApp, sessions } from '../app'
import { groups, home as homePage, household, notifications, orderCard, orderPages, p, payPage, plus, wishes } from './data'
import { group } from './fixtures'

// Version 5 of the member, payer and public pages (PRODUCT 8, TECHNICAL 13–14). All data made up.

afterEach(() => vi.unstubAllGlobals())

const never = () => new Promise(() => {})
const pages = [
  ['/captain', eka, 'GET /member/captain', { page: captain(), text: null }],
  ['/payer', dato, 'GET /payer/home', { ...payerHome(0), households: [] }],
  ['/payer/h/1', dato, 'GET /payer/h/1', payerHousehold([])],
  ['/payer/h/1/orders', dato, 'GET /payer/h/1/orders', { coming: [], waiting: [], months: [] }],
  ['/payer/card', dato, 'GET /payer/home', payerHome(0)],
  ['/prices', sessions.visitor, 'GET /prices', prices(2)],
  ['/s/potatoes', sessions.visitor, 'GET /share/potatoes', share('potatoes', p.potatoes, 13)],
] as const

test.each(pages)('%s: loading, then its content', async (path, session, call) => {
  renderApp(path, session, { [call]: never })
  await screen.findAllByRole('status')
})

test.each(pages)('%s: an error offers Try again', async (path, session, call) => {
  renderApp(path, session, { [call]: problem(500, 'notFound', 'Broken.') })
  await screen.findByRole('button', { name: 'Try again' }, { timeout: 4000 })
})

test.each(pages.filter(([path]) => path !== '/s/potatoes' && path !== '/captain'))('%s: gone (404) says so', async (path, session, call) => {
  renderApp(path, session, { [call]: problem(404, 'notFound', 'Not here.') })
  await screen.findByText('This is not here, or not any more.', {}, { timeout: 4000 })
})

test('an unknown or ended share code says the group has ended, never the supplier text first', async () => {
  renderApp('/s/sf7gh382yp', sessions.member, {})
  await screen.findByRole('heading', { level: 1, name: 'This group has ended' })
  screen.getByRole('link', { name: 'See the groups' })
  expect(screen.queryByText(/Suppliers now sign in/)).toBeNull()
})

test.each([
  ['/payer/h/1/orders', 'No order yet'],
  ['/prices', 'No prices to show for last week'],
  ['/payer', 'You pay for no home yet'],
])('%s with nothing in it says so', async (path, title) => {
  renderApp(path, path === '/prices' ? sessions.visitor : dato, {
    'GET /payer/h/1/orders': { coming: [], waiting: [], months: [] },
    'GET /prices': prices(2),
    'GET /payer/home': { ...payerHome(0), households: [] },
  })
  await screen.findByText(title)
})

test('every drawing has its tile, and an unknown key gets the letter', () => {
  for (const drawing of DRAWINGS) {
    const { container, unmount } = render(<DrawingTile drawing={drawing} name="Thing" />)
    expect(container.querySelector(`[data-drawing="${drawing}"] svg`)).not.toBeNull()
    unmount()
  }
  const { container } = render(<DrawingTile drawing={'spaceship' as Drawing} name="Zebra cake" />)
  expect(container.querySelector('[data-drawing="letter"]')!.textContent).toBe('Z')
})

test('the share card is drawn on a 1200 × 630 canvas and saved as a PNG; its object URL is revoked', async () => {
  const revoke = vi.fn()
  vi.stubGlobal('fetch', async () => new Response('<svg xmlns="http://www.w3.org/2000/svg"/>', { status: 200 }))
  vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: () => 'blob:card', revokeObjectURL: revoke }))
  vi.stubGlobal(
    'Image',
    class {
      private load = () => {}
      addEventListener(kind: string, done: () => void) {
        if (kind === 'load') this.load = done
      }
      set src(_: string) {
        setTimeout(() => this.load())
      }
    },
  )
  const drawn: number[][] = []
  const canvas = document.createElement('canvas')
  vi.spyOn(document, 'createElement').mockImplementation(() => canvas)
  canvas.getContext = (() => ({ drawImage: (_: unknown, ...xy: number[]) => drawn.push(xy) })) as never
  canvas.toBlob = (done: BlobCallback, type?: string) => done(new Blob(['png'], { type }))
  const png = await cardPng('/api/share/potatoes/card.svg')
  expect(png.type).toBe('image/png')
  expect([canvas.width, canvas.height]).toEqual([CARD_WIDTH, CARD_HEIGHT])
  expect(drawn).toEqual([[0, 0, 1200, 630]])
  expect(revoke).toHaveBeenCalledWith('blob:card')
  vi.restoreAllMocks()
})

test('/receipt: the photo only through an object URL that is revoked; only the typed lines go out, as JSON', async () => {
  const revoke = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {})
  vi.spyOn(URL, 'createObjectURL').mockImplementation(() => 'blob:receipt')
  const { user, calls, unmount } = renderApp('/receipt', eka, {
    'GET /products': [{ product: p.potatoes, shopPrice: null, group: null, lastAmount: null, guess: false }],
    'POST /member/receipts/check': (call: { body: never }) => receipt(call.body, false),
  })
  const file = new File(['made-up photo'], 'receipt.jpg', { type: 'image/jpeg' })
  const input = (await screen.findByText('Choose a photo of the receipt')).closest('label')!.querySelector('input')!
  fireEvent.change(input, { target: { files: [file] } })
  await screen.findByRole('img', { name: 'Your receipt, only on this computer' })
  await user.type(screen.getByLabelText(/^Shop/), 'Made-up Market')
  await user.type(screen.getByLabelText(/^First line/), 'pot')
  await user.click(await screen.findByRole('option', { name: /Potatoes/ }))
  await user.type(screen.getByLabelText(/^Amount/), '3')
  await user.type(screen.getByLabelText(/^Line cost/), '5.40')
  await user.click(screen.getByRole('button', { name: 'See what it costs here' }))
  await screen.findByText(/you would have saved/)
  const sent = calls.find((x) => x.path === '/member/receipts/check')!
  expect(sent.body).toEqual({ shop: 'Made-up Market', seenOn: eka.today, lines: [{ productId: p.potatoes.id, amount: 3, paid: 5.4 }] })
  // Nothing was uploaded: no call carries the photo.
  expect(JSON.stringify(calls)).not.toContain('blob:')
  expect(calls.every((x) => x.body === undefined || typeof x.body === 'object')).toBe(true)
  unmount()
  expect(revoke).toHaveBeenCalledWith('blob:receipt')
  vi.restoreAllMocks()
})

test('a payer gets the payer shell and its menu, never a member page', async () => {
  const { address } = renderApp('/list', dato, { 'GET /payer/home': payerHome(1), 'GET /payer/h/1': payerHousehold(wishes(groups())) })
  await waitFor(() => expect(address()).toMatch(/^\/payer/))
  const nav = (await screen.findAllByRole('navigation')).at(-1)!
  expect(within(nav).getAllByRole('link').map((x) => x.textContent)).toEqual(['Home', 'Orders', 'Savings', 'Card'])
  expect(screen.queryByRole('link', { name: 'My list' })).toBeNull()
})

test('the payer’s order says "Confirmed by code", never the code or the address', async () => {
  const order = { ...orderPages().find((x) => x.code !== null)!, code: null, confirmedText: 'Confirmed by code at 18:10', paidBy: 'Paid by you' }
  renderApp(`/payer/h/1/orders/${order.id}`, dato, { [`GET /payer/h/1/orders/${order.id}`]: order })
  await screen.findByText('Confirmed by code at 18:10')
  expect(document.body.textContent).not.toMatch(/Pear Street|\d{3} \d{3}/)
})

const NOT_NOW = "You are not your building's captain now. Nothing is left with you to hand on or to answer for; orders go to each flat's own door."

test('v5.2: the last hand-on of an ended role answers null, and the page says nothing is left', async () => {
  const ended = { ...captain(), active: false }
  const { user } = renderApp('/captain', eka, { 'GET /member/captain': { page: ended, text: null }, 'POST /member/captain/hand-on': { page: null, text: NOT_NOW } })
  await screen.findByText('You are no longer your building’s captain')
  const flat = (await screen.findByText('Flat 12')).closest('li')!
  await user.click(within(flat).getByRole('button', { name: /^Hand on / }))
  await user.type(screen.getByLabelText(/^Neighbour’s code/), '1234567')
  await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Hand on' }))
  await screen.findByText(NOT_NOW)
})

test('v5.2: a flat with two orders in one drop is named once, each order with its own Hand on', async () => {
  const page = captain()
  const drop = page.drops.find((x) => x.orders.some((o) => o.until))!
  const twelve = drop.orders.find((o) => o.flat === 'flat 12')!
  const two = { ...page, drops: page.drops.map((x) => (x === drop ? { ...x, orders: [...x.orders, { ...twelve, id: 999, product: 'Yoghurt', amount: 1, unit: 'kg' as const }] } : x)) }
  renderApp('/captain', eka, { 'GET /member/captain': { page: two, text: null } })
  const flat = (await screen.findByText('Flat 12')).closest('li')!
  expect(screen.getAllByText('Flat 12')).toHaveLength(1)
  within(flat).getByText('Yoghurt: 1 kg')
  // each Hand on names its product and flat, so a screen reader can tell the two apart
  expect(within(flat).getAllByRole('button', { name: /^Hand on / }).map((b) => b.getAttribute('aria-label'))).toEqual([expect.stringMatching(/ to flat 12$/), 'Hand on yoghurt to flat 12'])
})

test('captain: a flat’s order is handed on by the neighbour’s code', async () => {
  let page = captain()
  const { user, calls } = renderApp('/captain', eka, {
    'GET /member/captain': () => ({ page, text: null }),
    'POST /member/captain/hand-on': () => {
      page = { ...page, drops: page.drops.map((x) => ({ ...x, orders: x.orders.map((o) => (o.id === 304 ? { ...o, handedOn: 'by code at 09:14', until: null, text: 'Handed on by code at 09:14' } : o)) })) }
      return { page, text: null }
    },
  })
  await screen.findByText('615 204')
  const flat = (await screen.findByText('Flat 12')).closest('li')!
  await user.click(within(flat).getByRole('button', { name: /^Hand on / }))
  await user.type(screen.getByLabelText(/^Neighbour’s code/), '123 4567')
  await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Hand on' }))
  await screen.findByText('Handed on by code at 09:14')
  // its Hand on is gone and its drop is now done: focus lands on that drop under Done, not on the page top
  await waitFor(() => expect(document.activeElement?.id).toBe('drop-box-2'))
  expect(calls.find((x) => x.path === '/member/captain/hand-on')!.body).toEqual({ orderId: 304, code: '1234567' })
})

test('M-13.5: once the role ended and nothing is left with the captain (null, v5.2), /captain says so and leads to Household', async () => {
  renderApp('/captain', eka, { 'GET /member/captain': { page: null, text: NOT_NOW } })
  await screen.findByText(NOT_NOW, {}, { timeout: 4000 })
  expect(screen.getByRole('link', { name: 'Go to Household' }).getAttribute('href')).toBe('/household')
  expect(screen.queryByText('This is not here, or not any more.')).toBeNull()
})

test('demo: the hand-on dialog shows the neighbour’s code the server sends, and types it in on request', async () => {
  const page = captain()
  const withCode = { ...page, drops: page.drops.map((x) => ({ ...x, orders: x.orders.map((o) => (o.id === 304 ? { ...o, demoCode: '482913' } : o)) })) }
  const { user, calls } = renderApp('/captain', eka, { 'GET /member/captain': { page: withCode, text: null }, 'POST /member/captain/hand-on': { page: withCode, text: null } })
  const flat = (await screen.findByText('Flat 12')).closest('li')!
  await user.click(within(flat).getByRole('button', { name: /^Hand on / }))
  const dialog = screen.getByRole('dialog')
  within(dialog).getByText('482 913')
  await user.click(within(dialog).getByRole('button', { name: 'Type it in' }))
  expect((within(dialog).getByLabelText(/^Neighbour’s code/) as HTMLInputElement).value).toBe('482913')
  await user.click(within(dialog).getByRole('button', { name: 'Hand on' }))
  await waitFor(() => expect(calls.find((x) => x.path === '/member/captain/hand-on')!.body).toEqual({ orderId: 304, code: '482913' }))
})

test('the hand-on dialog has no demo line without a demo code', async () => {
  const { user } = renderApp('/captain', eka, { 'GET /member/captain': { page: captain(), text: null } })
  const flat = (await screen.findByText('Flat 12')).closest('li')!
  await user.click(within(flat).getByRole('button', { name: /^Hand on / }))
  expect(within(screen.getByRole('dialog')).queryByRole('button', { name: 'Type it in' })).toBeNull()
})

test('/pay: a service asks for its window, and the choice goes with the payment', async () => {
  const base = payPage(wishes(groups()))
  const windows = [
    { index: 0, day: '2026-12-26', from: '10:00', to: '14:00', text: 'Sat 26 Dec, 10:00–14:00', visits: 4, left: 2 },
    { index: 1, day: '2026-12-27', from: '10:00', to: '14:00', text: 'Sun 27 Dec, 10:00–14:00', visits: 4, left: 0 },
  ]
  const page: PayPage = { ...base, items: [{ ...base.items[0], windows, ways: ['door'], way: 'door' }] }
  const { user, calls } = renderApp('/pay', sessions.member, { 'GET /member/pay': page, 'POST /member/pay': { checkoutPath: '/test-pay/t1' } })
  const pay = await screen.findByRole('button', { name: new RegExp(`^Pay ${money(page.items[0].total).replace(/\s/g, '.')}$`) })
  // DESIGN 6: not greyed out; a Pay without a window sends nothing and says what is missing at the item.
  expect((pay as HTMLButtonElement).disabled).toBe(false)
  expect((screen.getByLabelText(/^Sun 27 Dec/) as HTMLInputElement).disabled).toBe(true)
  await user.click(pay)
  expect((await screen.findByRole('alert')).textContent).toBe('Choose when the worker comes first.')
  expect(calls.some((x) => x.method === 'POST' && x.path === '/member/pay')).toBe(false)
  await user.click(screen.getByLabelText(/^Sat 26 Dec/))
  await user.click(pay)
  await waitFor(() => expect(calls.some((x) => x.method === 'POST' && x.path === '/member/pay')).toBe(true))
  expect((calls.find((x) => x.method === 'POST' && x.path === '/member/pay')!.body as { items: { windowIndex: number }[] }).items[0].windowIndex).toBe(0)
})

test('the household’s address is street, number and flat, sent as one object', async () => {
  const home = household()
  const { user, calls } = renderApp('/household', sessions.member, { 'GET /member/household': home, 'PUT /member/household': home })
  const street = await screen.findByLabelText(/^Street/)
  expect((street as HTMLInputElement).value).toBe('Pear Street')
  expect((screen.getByLabelText(/^Number/) as HTMLInputElement).value).toBe('7')
  await user.clear(screen.getByLabelText(/^Flat/))
  await user.type(screen.getByLabelText(/^Flat/), '4')
  await user.click(screen.getAllByRole('button', { name: 'Save' })[0])
  await waitFor(() => expect(calls.some((x) => x.method === 'PUT')).toBe(true))
  expect((calls.find((x) => x.method === 'PUT')!.body as { address: unknown }).address).toEqual({ street: 'Pear Street', number: '7', flat: '4' })
})

test('orders by month: the newest open, older ones folded', async () => {
  const past = orderPages().map(orderCard)
  const months = [
    { month: 'December 2026', orders: past.slice(0, 1) },
    { month: 'November 2026', orders: past.slice(1, 2) },
  ]
  renderApp('/orders', sessions.member, { 'GET /member/orders': { coming: [], waiting: [], months } })
  const december = (await screen.findByText('December 2026')).closest('details')!
  const november = screen.getByText('November 2026').closest('details')!
  expect(december.open).toBe(true)
  expect(november.open).toBe(false)
  expect(byMonth(past).length).toBeGreaterThan(0)
})

test('notifications older than 7 days are folded by week', async () => {
  const list = notifications()
  const old = { ...list[0], id: 999, at: '2026-12-02T08:00:00Z', title: 'An old made-up note' }
  renderApp('/notifications', sessions.member, { 'GET /notifications': [...list, old], 'POST /notifications/read': { unread: 0 } })
  const week = (await screen.findByText('Week of Mon 30 Nov')).closest('details')!
  expect(week.open).toBe(false)
  expect(within(week).getByText('An old made-up note')).toBeTruthy()
})

test('G-15: no hour literal in the web; the server says the time', () => {
  const files: string[] = []
  const walk = (dir: string) => {
    for (const name of readdirSync(dir)) {
      const path = join(dir, name)
      if (statSync(path).isDirectory()) walk(path)
      else if (/\.(ts|tsx)$/.test(name)) files.push(path)
    }
  }
  walk(join(__dirname, '../../src'))
  const found = files.filter((x) => /\b(24|48) hours\b/.test(readFileSync(x, 'utf8')))
  expect(found).toEqual([])
})

test('money texts carry ₾', () => {
  expect(money(12.5)).toMatch(/^12\.50.₾$/)
  expect(money(-3)).toMatch(/₾$/)
})

test('a 409 on the captain page shows what is true now, and the page loads again', async () => {
  let gets = 0
  const { user } = renderApp('/captain', eka, {
    'GET /member/captain': () => (++gets, { page: captain(), text: null }),
    'POST /member/captain/hand-on': problem(409, 'notPossibleNow', 'The supplier took this order back. It is no longer with you.'),
  })
  const flat = (await screen.findByText('Flat 12')).closest('li')!
  await user.click(within(flat).getByRole('button', { name: /^Hand on / }))
  await user.type(screen.getByLabelText(/^Neighbour’s code/), '1234567')
  await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Hand on' }))
  await screen.findByText('The supplier took this order back. It is no longer with you.')
  await waitFor(() => expect(gets).toBeGreaterThan(1))
})

const homeOf = () => ({ ...homePage(groups(), []), toPay: null, decide: [], deliveries: [] })

test('M-2.1: a collect code is a chip under the Due, never the end of its sentence', async () => {
  const home = { ...homeOf(), collect: [{ orderId: 23, text: 'Apples: last day to collect, today at Kartli Fields shop (hours: Mon to Sat 9:00–19:00).', code: '482913' }] }
  renderApp('/', sessions.member, { 'GET /member/home': home })
  await screen.findByText(/^Apples: last day to collect/)
  screen.getByText('482 913')
  screen.getByText('Your code')
})

test('PRODUCT 13 step 2 (v5.2): the last day to collect on Home has "Add to my calendar" beside "See the order"', async () => {
  const calendar = { title: 'Ertad pickup: Apples', start: '2026-12-06T05:00:00Z', end: '2026-12-08T15:00:00Z', place: 'Kartli Fields shop, 5 Market Street', note: 'Apples.' }
  const line = { orderId: 23, text: 'Apples: last day to collect, today at Kartli Fields shop.', code: '482913', calendar }
  renderApp('/', sessions.member, { 'GET /member/home': { ...homeOf(), collect: [line] } })
  await screen.findByText(/^Apples: last day to collect/)
  screen.getByRole('link', { name: 'See the order' })
  screen.getByRole('button', { name: 'Add to my calendar' })
})

test('Home leaves the area strip out when the server sends no header', async () => {
  renderApp('/', sessions.member, { 'GET /member/home': { ...homeOf(), header: undefined } })
  await screen.findByRole('heading', { level: 1 })
  await screen.findByText(/Nothing needs you today|Choose a basket/)
  expect(document.querySelector('main p.bg-wall')).toBeNull()
})

/** Types one potatoes line of 3 kg for 5.40 and checks it. */
async function checkPotatoes(extra: Record<string, unknown> = {}) {
  const app = renderApp('/receipt', eka, {
    'GET /products': [{ product: p.potatoes, shopPrice: null, group: null, lastAmount: null, guess: false }],
    'POST /member/receipts/check': (call: { body: never }) => receipt(call.body, false),
    'POST /member/receipts': (call: { body: never }) => receipt(call.body, true),
    ...extra,
  })
  const { user } = app
  await user.type(await screen.findByLabelText(/^Shop/), 'Made-up Market')
  await user.type(screen.getByLabelText(/^First line/), 'pot')
  await user.click(await screen.findByRole('option', { name: /Potatoes/ }))
  await user.type(screen.getByLabelText(/^Amount/), '3')
  await user.type(screen.getByLabelText(/^Line cost/), '5.40')
  await user.click(screen.getByRole('button', { name: 'See what it costs here' }))
  await screen.findByText(/you would have saved/)
  return app
}

test('/receipt: "Add to my subscription" asks how often and adds the amount to that own list', async () => {
  const saved = { things: [{ text: 'It comes with the delivery of Sat 19 Dec.', wish: null, subscriptionId: 7, addedTo: 'My 2-week list' }], note: '' }
  const { user, calls } = await checkPotatoes({ 'POST /member/wishes': saved })
  await user.click(screen.getByRole('button', { name: 'Add to my subscription' }))
  const dialog = await screen.findByRole('dialog', { name: 'Add Potatoes to a subscription' })
  await user.click(within(dialog).getByRole('radio', { name: 'Every 2 weeks' }))
  within(dialog).getByText(/goes to “My 2-week list”/)
  await user.click(within(dialog).getByRole('button', { name: 'Add every 2 weeks' }))
  await screen.findByText('It comes with the delivery of Sat 19 Dec.')
  expect(screen.getByRole('link', { name: 'Open My 2-week list' }).getAttribute('href')).toBe('/subscriptions/7')
  expect(calls.find((x) => x.path === '/member/wishes')!.body).toMatchObject({ rows: [{ productId: p.potatoes.id, amount: 3, howOften: 'every2Weeks', autoBuy: false }] })
  expect(screen.queryByRole('button', { name: 'Wish for it' })).toBeNull()
})

test('/receipt: a product in another subscription gets the server sentence and the way to that subscription', async () => {
  const there = { productId: p.potatoes.id, productName: 'Potatoes', amount: 10, unit: 'kg', wishId: null, day: null, subscriptionId: 4, subscriptionName: 'My 2-week list' }
  const detail = 'Potatoes is already in "My 2-week list": 10 kg. You can change it there.'
  const refusedAnswer = () => json({ status: 409, title: detail, detail, code: 'inSubscription', errors: null, retryAt: null, wish: there }, 409)
  const { user } = await checkPotatoes({ 'POST /member/wishes': refusedAnswer })
  await user.click(screen.getByRole('button', { name: 'Add to my subscription' }))
  const dialog = await screen.findByRole('dialog')
  await user.click(within(dialog).getByRole('button', { name: 'Add every week' }))
  await within(dialog).findByText(/already in "My 2-week list"/)
  expect(within(dialog).getByRole('link', { name: 'Change it in My 2-week list' }).getAttribute('href')).toBe('/subscriptions/4')
})

test('/receipt: a product already wished for once is not wished for twice', async () => {
  const existing = {
    productId: p.potatoes.id,
    productName: 'Potatoes',
    amount: 3,
    unit: 'kg' as const,
    wishId: 409,
    day: '2026-12-22',
    subscriptionId: null,
    subscriptionName: null,
  }
  await checkPotatoes({
    'POST /member/receipts/check': (call: { body: never }) => {
      const answer = receipt(call.body, false)
      return { ...answer, lines: answer.lines.map((x) => ({ ...x, row: { ...x.row, existing } })) }
    },
  })
  screen.getByText(/You already want 3 kg for Tue 22 Dec/)
  expect(screen.getByRole('link', { name: 'See my list' }).getAttribute('href')).toBe('/list')
  expect(screen.queryByRole('button', { name: 'Wish for it' })).toBeNull()
  screen.getByRole('button', { name: 'Add to my subscription' })
})

test('/receipt: a change after the check takes the result away, so only the prices shown are shared', async () => {
  const { user, calls } = await checkPotatoes()
  await user.clear(screen.getByLabelText(/^Line cost/))
  await user.type(screen.getByLabelText(/^Line cost/), '6')
  expect(screen.queryByRole('heading', { name: 'Here instead' })).toBeNull()
  await user.click(screen.getByRole('button', { name: 'See what it costs here' }))
  await user.click(await screen.findByRole('button', { name: 'Share these prices, without my name' }))
  await screen.findByText(/Thank you/)
  expect(calls.find((x) => x.path === '/member/receipts')!.body).toMatchObject({ lines: [{ productId: p.potatoes.id, amount: 3, paid: 6 }] })
})

test('/receipt: a day the server refuses on saving stands at the day field', async () => {
  const { user } = await checkPotatoes({ 'POST /member/receipts': problem(400, 'invalid', 'The receipt is too old.', { seenOn: ['Only receipts of the last 45 days.'] }) })
  await user.click(screen.getByRole('button', { name: 'Share these prices, without my name' }))
  await screen.findAllByText('Only receipts of the last 45 days.')
})

test('/receipt: a day the server refuses on check stands once, at the day field', async () => {
  const { user } = renderApp('/receipt', eka, {
    'GET /products': [{ product: p.potatoes, shopPrice: null, group: null, lastAmount: null, guess: false }],
    'POST /member/receipts/check': problem(400, 'invalid', 'Check the receipt.', { seenOn: ['Only receipts of the last 45 days.'] }),
  })
  await user.type(await screen.findByLabelText(/^Shop/), 'Made-up Market')
  await user.type(screen.getByLabelText(/^First line/), 'pot')
  await user.click(await screen.findByRole('option', { name: /Potatoes/ }))
  await user.type(screen.getByLabelText(/^Amount/), '3')
  await user.type(screen.getByLabelText(/^Line cost/), '5.40')
  await user.click(screen.getByRole('button', { name: 'See what it costs here' }))
  await screen.findByText('Only receipts of the last 45 days.')
  expect(screen.getAllByText('Only receipts of the last 45 days.')).toHaveLength(1)
  expect(screen.getByLabelText(/^Day on the receipt/).getAttribute('aria-invalid')).toBe('true')
})

test('/receipt: a product the server does not take on a receipt says so at its line', async () => {
  const { user } = renderApp('/receipt', eka, {
    'GET /products': [{ product: p.potatoes, shopPrice: null, group: null, lastAmount: null, guess: false }],
    'POST /member/receipts/check': problem(400, 'invalid', 'Check the lines.', { 'lines[0].productId': ['Receipts are for goods.'] }),
  })
  await user.type(await screen.findByLabelText(/^Shop/), 'Made-up Market')
  await user.type(screen.getByLabelText(/^First line/), 'pot')
  await user.click(await screen.findByRole('option', { name: /Potatoes/ }))
  await user.type(screen.getByLabelText(/^Amount/), '3')
  await user.type(screen.getByLabelText(/^Line cost/), '5.40')
  await user.click(screen.getByRole('button', { name: 'See what it costs here' }))
  const alerts = await screen.findAllByText('Receipts are for goods.')
  expect(alerts.some((x) => x.closest('div.rounded-xl'))).toBe(true)
})

test('the receipt check is never greyed out: without a line it says so at the first line', async () => {
  const { user, calls } = renderApp('/receipt', sessions.member)
  const check = await screen.findByRole('button', { name: 'See what it costs here' })
  expect((check as HTMLButtonElement).disabled).toBe(false)
  await user.type(screen.getByLabelText(/^Shop/), 'Corner shop')
  await user.click(check)
  await screen.findByText('Add at least one line.')
  expect(calls.some((x) => x.method === 'POST')).toBe(false)
})

// ---- M-13: building captains, the neighbour's and the household's side ----

test('captain page: the period’s way to free Plus, and no hand-on before the supplier’s handover', async () => {
  renderApp('/captain', eka, { 'GET /member/captain': { page: captain(), text: null } })
  await screen.findByText('Free Plus this period')
  screen.getByText('3 of 4')
  screen.getByText((_, node) => node?.tagName === 'SPAN' && node.textContent === `${money(214)} of ${money(300)}`)
  const flat = (await screen.findByText('Flat 7')).closest('li')!
  expect(within(flat).queryByRole('button', { name: 'Hand on' })).toBeNull()
  within(flat).getByText('Coming')
  expect(document.body.textContent).not.toMatch(/\+995|Lomidze/)
})

test('M-13.1: becoming the captain says the duties first, then starts', async () => {
  const { user, calls } = renderApp('/household', sessions.member, {
    'GET /member/household': household(),
    'POST /member/captain/start': { ...household(), isCaptain: true, captain: { isCaptain: true, captainOfBuilding: null, canStart: false, why: null } },
  })
  await user.click(await screen.findByRole('button', { name: 'Be the captain of 7 Pear Street' }))
  const dialog = screen.getByRole('dialog')
  within(dialog).getByText(/counts on your record, not the supplier’s/)
  expect(calls.some((x) => x.path === '/member/captain/start')).toBe(false)
  await user.click(within(dialog).getByRole('button', { name: 'Start' }))
  await screen.findByText('You are the captain of 7 Pear Street.')
  expect(calls.find((x) => x.path === '/member/captain/start')!.body).toEqual({})
})

test('M-13.3: a neighbour’s captain order shows its own code for the captain, without a QR', async () => {
  const base = orderPages()[0]
  const order = {
    ...base,
    status: { tone: 'neutral' as const, text: 'With your captain.' },
    code: '615204',
    captain: { name: 'Eka, flat 3', handOnCode: '615204', text: 'With your captain', canOwnDoor: false },
  }
  renderApp(`/orders/${order.id}`, sessions.member, { [`GET /member/orders/${order.id}`]: order })
  await screen.findByText('615 204')
  screen.getByText('Your code for the captain')
  screen.getByText('Give it to Eka, flat 3 when you collect your order.')
  expect(screen.queryByRole('img', { name: /QR code/ })).toBeNull()
})

test('M-13.6: the captain was not at home, and the neighbour takes the order to its own door', async () => {
  const base = orderPages()[0]
  const order = {
    ...base,
    state: 'nobodyHome' as const,
    captain: { name: 'Eka, flat 3', handOnCode: '615204', text: 'Your captain was not at home. Second try tomorrow, 17–20.', canOwnDoor: true },
  }
  const moved = { ...order, captain: null, code: '904417' }
  const { user, calls } = renderApp(`/orders/${order.id}`, sessions.member, {
    [`GET /member/orders/${order.id}`]: order,
    'GET /member/household': household(),
    [`POST /member/orders/${order.id}/own-door`]: moved,
  })
  await screen.findByText('Want it at your own door instead?')
  await user.click(screen.getByRole('button', { name: 'Bring it to my door' }))
  await screen.findByText('904 417')
  expect(calls.find((x) => x.path === `/member/orders/${order.id}/own-door`)!.body).toEqual({ address: null, phone: null })
})

test('R-10: on a captain-confirmed order, "missing" says before sending that it is a captain claim; damage goes to the supplier', async () => {
  const base = orderPages().find((x) => x.id === 22)!
  const text = 'Your captain confirmed this at 18:10. It counts on the captain’s record; Ertad cannot refund it.'
  const order = {
    ...base,
    captain: { name: 'Eka, flat 3', handOnCode: null, text: 'Handed on by your code at 19:02', canOwnDoor: false },
    captainClaim: { kinds: ['missing' as const, 'didNotGet' as const], text },
  }
  const { user } = renderApp('/orders/22', sessions.member, { 'GET /member/orders/22': order })
  await user.click(await screen.findByRole('button', { name: 'Report a problem' }))
  const dialog = within(await screen.findByRole('dialog'))
  await user.click(dialog.getByLabelText('Something is missing'))
  dialog.getByText(text)
  expect(dialog.queryByText(/The supplier accepts it/)).toBeNull()
  expect(dialog.queryByText(base.claimRule)).toBeNull()
  await user.click(dialog.getByLabelText('Damaged'))
  dialog.getByText(/The supplier accepts it/)
  expect(dialog.queryByText(text)).toBeNull()
})

test('R-10: a captain claim decided with no refund shows no "0.00 back to your test card"', async () => {
  const base = orderPages().find((x) => x.id === 22)!
  const step = 'Your bank decided the card dispute for you: 5.68 ₾ went back to your card. Ertad paid it from its own money, not the supplier.'
  const order = {
    ...base,
    problems: [{ id: 3, kind: 'didNotGet' as const, quantity: 2, text: null, state: 'decided' as const, steps: [step], refund: 0, part: null, decision: null, byTime: false }],
  }
  renderApp('/orders/22', sessions.member, { 'GET /member/orders/22': order })
  await screen.findByText(step)
  expect(screen.queryByText(/back to your test card/)).toBeNull()
})

test('M-13.5, P-14: after the captain’s role ended, the order asks to keep it and no longer shows the captain code', async () => {
  const base = orderPages().find((x) => x.id === 22)!
  const order = {
    ...base,
    state: 'ordered' as const,
    status: { tone: 'warn' as const, text: 'Your captain’s role ended. Keep it until Thu 17 Dec, 12:00, or 4.14 ₾ comes back to your card.' },
    captain: { name: 'Eka, flat 3', handOnCode: '417359', text: 'Comes to your captain’s door; collect it there with your code.', canOwnDoor: false },
    keep: { text: 'Keep it: door, Mon 21 Dec, 17–20', until: '2026-12-17T08:00:00Z', refund: 4.14, needs: [] },
  }
  renderApp('/orders/22', sessions.member, { 'GET /member/orders/22': order })
  await screen.findByRole('button', { name: 'Keep it: door, Mon 21 Dec, 17–20' })
  screen.getByText('Your delivery way changed')
  expect(screen.queryByText('417 359')).toBeNull()
  expect(screen.queryByText(/Your supplier changed/)).toBeNull()
})

test('M-13.4: a captain’s earned period says Plus is free before joining', async () => {
  const freeText = 'Your next 30 days of Plus are free: you earned them as your building’s captain. Nothing is charged when you join.'
  renderApp('/plus', sessions.member, { 'GET /member/plus': { ...plus(), member: null, canJoin: true, needsCard: false, charging: false, freeText } })
  await screen.findByText(freeText)
  screen.getByRole('button', { name: 'Join Plus free' })
  expect(screen.queryByText(/is charged to your saved test card now/)).toBeNull()
})

test('M-13.6: the captain page says a drop missed twice and the report sent, never "Not collected"', async () => {
  const page = captain()
  const missed = {
    ...page,
    drops: [
      {
        ...page.drops[1],
        captainCode: null,
        text: 'You said you were at home. The supplier answers by Mon 21 Dec, 18:10.',
        orders: page.drops[1].orders.map((o) => ({ ...o, state: 'notCollected' as const, handedOn: null, until: null, text: 'Refunded by Ertad: not at home twice' })),
      },
    ],
  }
  renderApp('/captain', eka, { 'GET /member/captain': { page: missed, text: null } })
  await screen.findByText('You said you were at home. The supplier answers by Mon 21 Dec, 18:10.')
  expect(screen.getAllByText('Refunded by Ertad: not at home twice')).toHaveLength(2)
  expect(document.body.textContent).not.toMatch(/Not collected|Received with your captain code/)
})

test('a foreign test card is approved only with the 3-D Secure (test) tick, and the tick goes to the server', async () => {
  const checkout = {
    id: 't7',
    purpose: 'payerCard',
    title: 'Save a foreign test card',
    lines: [],
    total: null,
    canSaveCard: false,
    state: 'open',
    returnPath: '/payer/card',
    foreign: true,
  }
  const { user, calls, address } = renderApp('/test-pay/t7', dato, {
    'GET /test-provider/checkouts/t7': checkout,
    'POST /test-provider/checkouts/t7/approve': { returnPath: '/payer/card' },
    'GET /payer/home': payerHome(1),
  })
  await screen.findByText('Foreign test card')
  const approve = screen.getByRole('button', { name: 'Approve (test)' })
  expect((approve as HTMLButtonElement).disabled).toBe(true)
  await user.click(screen.getByLabelText(/3-D Secure \(test\)/))
  await user.click(approve)
  await waitFor(() => expect(address()).toBe('/payer/card'))
  expect(calls.find((x) => x.path.endsWith('/approve'))!.body).toEqual({ saveCard: false, threeDs: true })
})

test('a signed-in payer accepts a household’s link and lands on its homes', async () => {
  const { user, calls, address } = renderApp('/send-home/tok123', dato, {
    'GET /payer-invitations/tok123': { householdName: 'Lomidze family', areaName: 'Green Hill', invitedBy: 'Tamar', expiresAt: '2026-12-26T20:00:00+04:00' },
    'POST /payer/accept': payerHome(1),
    'GET /payer/home': payerHome(1),
    'GET /payer/h/1': payerHousehold([]),
  })
  await user.click(await screen.findByRole('button', { name: 'Pay for Lomidze family' }))
  await waitFor(() => expect(address()).toMatch(/^\/payer/))
  expect(calls.find((x) => x.path === '/payer/accept')!.body).toEqual({ token: 'tok123' })
})

test('a payer pays the asked prices; the household’s own answers are only listed, never changed', async () => {
  renderApp('/payer/h/1/pay', dato, { 'GET /payer/h/1/pay': payPage(wishes(groups())), 'GET /payer/h/1': payerHousehold([]) })
  await screen.findByRole('heading', { level: 2, name: 'Already answered' })
  expect(screen.queryByText('Change')).toBeNull()
  screen.getByText('Already held, not taken')
})

test('a payer paying for its household with a card already saved is not offered to save one again', async () => {
  const checkout = {
    id: 't8',
    purpose: 'pay',
    title: 'Hold on your foreign test card',
    lines: [],
    total: 5.68,
    canSaveCard: true,
    state: 'open',
    returnPath: '/payer/h/1/pay',
    foreign: true,
  }
  const { user, calls } = renderApp('/test-pay/t8', dato, {
    'GET /test-provider/checkouts/t8': checkout,
    'POST /test-provider/checkouts/t8/approve': { returnPath: '/payer/h/1/pay' },
    'GET /payer/h/1/pay': payPage(wishes(groups())),
    'GET /payer/h/1': payerHousehold([]),
  })
  await screen.findByText('Foreign test card')
  expect(screen.queryByText(/Save this test card/)).toBeNull()
  await user.click(screen.getByLabelText(/3-D Secure \(test\)/))
  await user.click(screen.getByRole('button', { name: 'Approve (test)' }))
  await waitFor(() => expect(calls.find((x) => x.path.endsWith('/approve'))!.body).toEqual({ saveCard: false, threeDs: true }))
})

test('what a payer adds carries its highest price, so suppliers can bid for it', async () => {
  const { user, calls } = renderApp('/payer/h/1', dato, {
    'GET /payer/h/1': payerHousehold([]),
    'GET /payer/home': payerHome(1),
    'GET /products': [{ product: p.potatoes, shopPrice: null, group: null, lastAmount: null, guess: false }],
    'POST /payer/h/1/wishes': { saved: [] },
  })
  await user.type(await screen.findByLabelText(/^What should they get/), 'pot')
  await user.click(await screen.findByRole('option', { name: /Potatoes/ }))
  await user.type(screen.getByLabelText(/^Highest price/), '1.40')
  await user.click(screen.getByRole('button', { name: `Add ${p.potatoes.name}` }))
  await waitFor(() => expect(calls.find((x) => x.path === '/payer/h/1/wishes')).toBeDefined())
  const row = (calls.find((x) => x.path === '/payer/h/1/wishes')!.body as { rows: { maxPrice: number; autoBuy: boolean }[] }).rows[0]
  expect(row).toMatchObject({ maxPrice: 1.4, autoBuy: true })
})

test('after the payer’s link ended, the household reads that it ended above the form for a new link', async () => {
  const ended = 'Dato no longer pays for you since Mon 21 Dec, 10:00.'
  renderApp('/household', sessions.member, { 'GET /member/household': { ...household(), hasPayer: false, payer: { link: null, canInvite: true, ended } } })
  await screen.findByText(ended)
  screen.getByRole('button', { name: 'Make a link for the payer' })
})

test('with an Active payer the Payment box says where the server holds the automatic yeses, not "every price is asked"', async () => {
  const link = { state: 'active' as const, payerName: 'Levan', limit: 150, text: 'Levan pays for your orders.', canAccept: false, canEnd: true, id: 1 }
  const holds = 'Levan has not saved a card yet, so every price is asked: Levan or you can pay it on Pay.'
  renderApp('/household', sessions.member, { 'GET /member/household': { ...household(), card: null, hasPayer: true, payer: { link, canInvite: false, ended: null, holds } } })
  await screen.findByText(`No saved test card of your own. ${holds}`)
  expect(screen.queryByText(/No saved test card. Without one/)).toBeNull()
})

test('the household’s held line and problem form take the server’s card words; the join line names the payer’s card', async () => {
  const { binding } = await import('../../src/components/member/autoBuy')
  expect(binding(true)).toMatch(/payer’s card/)
  expect(binding(false)).toMatch(/your test card/)
  renderApp('/pay', sessions.member, { 'GET /member/pay': { ...payPage(wishes(groups())), held: 16.2, heldText: 'Held on Levan’s card now, not taken' } })
  await screen.findByText('Held on Levan’s card now, not taken')
  expect(screen.queryByText('Held on your test card now, not taken')).toBeNull()
})

test('the problem form on an order the payer paid says the money goes back to the payer’s card', async () => {
  const order = { ...orderPages().find((x) => x.id === 22)!, paidBy: 'Paid by Levan', refundTo: 'Money back goes to Levan’s card.' }
  const { user } = renderApp('/orders/22', sessions.member, { 'GET /member/orders/22': order })
  await user.click(await screen.findByRole('button', { name: 'Report a problem' }))
  const dialog = within(await screen.findByRole('dialog'))
  dialog.getByText(/Money back goes to Levan’s card./)
  expect(dialog.queryByText(/Money back goes to your test card/)).toBeNull()
})

test('after the link ended the payer reads only the orders on its card', async () => {
  const ended = 'You no longer pay for Tamar since Wed 9 Dec, 10:03. Orders already placed go on with your card, and their refunds come back to it.'
  renderApp('/payer/h/1', dato, { 'GET /payer/h/1': { ...payerHousehold([]), ended }, 'GET /payer/home': payerHome(1) })
  await screen.findByText(ended)
  expect(screen.getByRole('link', { name: 'See the orders on your card' }).getAttribute('href')).toBe('/payer/h/1/orders')
  expect(screen.queryByText('Add to their list')).toBeNull()
})

// ---- M-14, P-10: business households ----

test('M-14: a business order has its statement to print, with the company that the supplier invoices', async () => {
  const base = orderPages().find((x) => x.id === 22)!
  const statement = {
    day: '2026-12-21',
    product: 'Milk',
    amount: 20,
    unit: 'l' as const,
    unitPrice: 2.15,
    total: 43,
    supplier: 'White Cow Dairy',
    company: 'Corner Cafe',
    companyCode: '400000001',
  }
  const { user } = renderApp('/orders/22', sessions.member, { 'GET /member/orders/22': { ...base, statement } })
  await user.click(await screen.findByText('Statement of this order'))
  screen.getByText('Corner Cafe, ID 400000001')
  const print = vi.fn()
  vi.stubGlobal('print', print)
  await user.click(screen.getByRole('button', { name: 'Print' }))
  expect(print).toHaveBeenCalledOnce()
})

test('M-14: a home order has no statement', async () => {
  const base = orderPages().find((x) => x.id === 22)!
  renderApp('/orders/22', sessions.member, { 'GET /member/orders/22': { ...base, statement: null } })
  await screen.findByRole('heading', { level: 1 })
  await screen.findByText(/everything included/)
  expect(screen.queryByText('Statement of this order')).toBeNull()
})

test('P-10: the join form of a business says that its amount binds once bidding ends', async () => {
  const text = 'Your 100 kg counts for the price. When bidding ends and your card holds it, you cannot lower it or say no.'
  renderApp('/g/catfood?join=1', sessions.member, { 'GET /groups/catfood': group('catfood', { joinText: text, suggestedAmount: 100 }) })
  within(await screen.findByRole('dialog')).getByText(/^Your 100.kg counts for the price\. When bidding ends/)
})

test('M-14, P-10: a business joining reads the amount it types, and is not told that joining does not bind it or that it can say no', async () => {
  const base = group('catfood')
  const unit = base.product.unit
  const text = `Your 2 ${unit} counts for the price when you buy automatically. When bidding ends and your card holds it, you cannot lower it or say no.`
  const business = { ...sessions.member, household: { ...sessions.member.household!, kind: 'business' as const } }
  const { user } = renderApp('/g/catfood?join=1', business, {
    'GET /groups/catfood': { ...base, product: { ...base.product, smallest: 1, most: 100 }, joinText: text, suggestedAmount: 2 },
  })
  const dialog = await screen.findByRole('dialog')
  within(dialog).getByText(new RegExp(`^Your 2.${unit} counts for the price when you buy automatically`))
  const field = within(dialog).getByLabelText(/^Amount/)
  await user.clear(field)
  await user.type(field, '30')
  within(dialog).getByText(new RegExp(`^Your 30.${unit} counts for the price when you buy automatically\\. When bidding ends`))
  expect(within(dialog).queryByText(/Joining does not bind you/)).toBeNull()
  expect(within(dialog).queryByText(/You can say no until the pay deadline/)).toBeNull()
})

test('M-14: a business adding to its amount in the group keeps the sentence of the amount already there', async () => {
  const base = group('catfood')
  const unit = base.product.unit
  const text = `Your 20 ${unit} counts for the price when you buy automatically. When bidding ends and your card holds it, you cannot lower it or say no.`
  const business = { ...sessions.member, household: { ...sessions.member.household!, kind: 'business' as const } }
  const { user } = renderApp('/g/catfood?join=1', business, {
    'GET /groups/catfood': { ...base, product: { ...base.product, smallest: 1, most: 100 }, mine: 20, joinText: text, suggestedAmount: 20 },
  })
  const dialog = await screen.findByRole('dialog')
  const field = within(dialog).getByLabelText(/^Amount/)
  await user.clear(field)
  await user.type(field, '5')
  within(dialog).getByText(text)
})

test('M-14: the groups list does not tell a business that joining does not bind it; a home reads it', async () => {
  const business = { ...sessions.member, household: { ...sessions.member.household!, kind: 'business' as const } }
  const first = renderApp('/groups', business)
  await screen.findByRole('heading', { level: 1, name: 'Groups' })
  expect(screen.queryByText(/Joining does not bind you/)).toBeNull()
  first.unmount()
  renderApp('/groups', { ...sessions.member, household: { ...sessions.member.household!, kind: 'home' as const } })
  await screen.findByText(/Joining does not bind you\./)
})

test('M-14: a business already in the group keeps reading when its amount binds; a home does not get that sentence', async () => {
  const text = 'Your 20 l counts for the price when you buy automatically. When bidding ends and your card holds it, you cannot lower it or say no.'
  const mine = { ...wishes(groups()).find((x) => x.id === 4)!, state: 'inGroup' as const }
  const answers = { 'GET /groups/potatoes': group('potatoes', { myWishes: [mine], joinText: text }) }
  const business = { ...sessions.member, household: { ...sessions.member.household!, kind: 'business' as const } }
  const first = renderApp('/g/potatoes', business, answers)
  await screen.findByText(text)
  first.unmount()
  renderApp('/g/potatoes', { ...sessions.member, household: { ...sessions.member.household!, kind: 'home' as const } }, answers)
  await screen.findByText(/^You want 10.kg/)
  expect(screen.queryByText(text)).toBeNull()
})

test('M-14: Business Plus says it is the business’s membership, a home’s says its household (5.1 findings)', async () => {
  const business = { ...sessions.member, household: { ...sessions.member.household!, kind: 'business' as const } }
  const first = renderApp('/plus', business, { 'GET /member/plus': plus() })
  await screen.findByText('Membership for your business.')
  expect(screen.queryByText(/your household/)).toBeNull()
  first.unmount()
  renderApp('/plus', { ...sessions.member, household: { ...sessions.member.household!, kind: 'home' as const } }, { 'GET /member/plus': plus() })
  await screen.findByText('Membership for your household.')
})

test('Copy text copies the server’s one line, which already ends with the link (TECHNICAL SharePage.text)', async () => {
  const s = share('potatoes', p.potatoes, 13)
  const line = `Potatoes, Green Hill · 110 kg · 13 households · bidding ends Wed 16 Dec, 20:00 · last time 1.53, shop 1.80 · ${s.link}`
  const { user } = renderApp('/s/potatoes', sessions.visitor, { 'GET /share/potatoes': { ...s, text: line } })
  await user.click(await screen.findByRole('button', { name: 'Copy text' }))
  await screen.findByRole('button', { name: 'Text copied' })
  expect(await navigator.clipboard.readText()).toBe(line)
})

test('v5.2: free Plus says which flats do not count (one flat or one card), in the server’s words', async () => {
  const text = 'Flat 5 does not count toward free Plus: two households on one flat, or one card used by two households, count for neither.'
  const page = captain()
  renderApp('/captain', eka, { 'GET /member/captain': { page: { ...page, progress: { ...page.progress, neighbours: 3, notCounted: text } }, text: null } })
  await screen.findByText(text)
  screen.getByText('3 of 4')
})

test('v5.2: no line about flats that do not count when every flat counts', async () => {
  renderApp('/captain', eka, { 'GET /member/captain': { page: captain(), text: null } })
  await screen.findByText('Free Plus this period')
  expect(screen.queryByText(/does not count toward free Plus/)).toBeNull()
})
