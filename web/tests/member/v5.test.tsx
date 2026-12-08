import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { afterEach, expect, test, vi } from 'vitest'
import type { Drawing, PayPage } from '../../src/api/types'
import { DRAWINGS, DrawingTile } from '../../src/components/drawings'
import { money } from '../../src/lib/format'
import { cardPng, CARD_HEIGHT, CARD_WIDTH } from '../../src/lib/shareCard'
import { captain, dato, eka, payerHome, payerHousehold, prices, receipt, share, byMonth } from '../../dev/member/data5'
import { problem, renderApp, sessions } from '../app'
import { groups, home as homePage, household, notifications, orderCard, orderPages, p, payPage, wishes } from './data'

// Version 5 of the member, payer and public pages (PRODUCT 8, TECHNICAL 13–14). All data made up.

afterEach(() => vi.unstubAllGlobals())

const never = () => new Promise(() => {})
const pages = [
  ['/captain', eka, 'GET /member/captain', captain()],
  ['/payer', dato, 'GET /payer/home', { ...payerHome(0), households: [] }],
  ['/payer/h/1', dato, 'GET /payer/h/1', payerHousehold([])],
  ['/payer/h/1/orders', dato, 'GET /payer/h/1/orders', { coming: [], months: [] }],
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

test.each(pages.filter(([path]) => path !== '/s/potatoes'))('%s: gone (404) says so', async (path, session, call) => {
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
    'GET /payer/h/1/orders': { coming: [], months: [] },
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

test('captain: a flat’s order is handed on by the neighbour’s code', async () => {
  let page = captain()
  const { user, calls } = renderApp('/captain', eka, {
    'GET /member/captain': () => page,
    'POST /member/captain/hand-on': () => {
      page = { ...page, drops: page.drops.map((x) => ({ ...x, orders: x.orders.map((o) => (o.id === 304 ? { ...o, handedOn: 'Code 09:14' } : o)) })) }
      return page
    },
  })
  await screen.findByText('615 204')
  const flat = (await screen.findByText('Flat 12')).closest('li')!
  await user.click(within(flat).getByRole('button', { name: 'Hand on' }))
  await user.type(screen.getByLabelText(/^Neighbour’s code/), '123 4567')
  await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Hand on' }))
  await screen.findByText('Handed on: Code 09:14')
  expect(calls.find((x) => x.path === '/member/captain/hand-on')!.body).toEqual({ orderId: 304, code: '1234567' })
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
    'GET /member/captain': () => (++gets, captain()),
    'POST /member/captain/hand-on': problem(409, 'notPossibleNow', 'The supplier took this order back. It is no longer with you.'),
  })
  const flat = (await screen.findByText('Flat 12')).closest('li')!
  await user.click(within(flat).getByRole('button', { name: 'Hand on' }))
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

test('Home leaves the area strip out when the server sends no header', async () => {
  renderApp('/', sessions.member, { 'GET /member/home': { ...homeOf(), header: undefined } })
  await screen.findByRole('heading', { level: 1 })
  await screen.findByText(/Nothing needs you today|Choose a basket/)
  expect(document.querySelector('main p.bg-wall')).toBeNull()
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
