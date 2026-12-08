import { act, screen, waitFor, within } from '@testing-library/react'
import { afterEach, expect, test, vi } from 'vitest'
import { PENDING_MAX_MS } from '../../src/api/supplier'
import { json, problem, renderApp, type Call } from '../app'
import * as d from './data'

// Version 3, cycle 5, supplier side (TECHNICAL.md 0; chapters 12, 15, 17; PRODUCT.md 9, 10). Made-up data.

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
})

const kartli = d.kartliSession
const visitor = { ...kartli, user: null, supplier: null }
const common = { 'GET /areas': d.areas, 'GET /sell/terms': d.terms, 'GET /sell/demand': d.demand }
const gets = (calls: Call[], path: string) => calls.filter((x) => x.method === 'GET' && x.path.split('?')[0] === path).length

// ---- each changed page: loading, empty, error, gone (G-1) ----

const changed: [string, string, unknown][] = [
  ['/supplier/price-list', 'GET /supplier/price-list', d.priceList],
  ['/supplier/deliveries', 'GET /supplier/drops', d.drops],
  ['/supplier/problems', 'GET /supplier/problems', d.problemsPage],
  ['/supplier/money', 'GET /supplier/money', d.money],
  ['/supplier/profile', 'GET /supplier/profile', d.ownProfile],
  ['/supplier', 'GET /supplier/auctions', d.auctions],
]

test.each(changed)('%s shows a skeleton while loading, then "Try again" after an error, then its data', async (path, call, body) => {
  let fail = true
  const { user } = renderApp(path, kartli, { ...common, [call]: () => new Promise((done) => setTimeout(() => done(fail ? problem(500, 'invalid', 'Broken.') : json(body)), 30)) })
  screen.getByText('Loading…')
  const again = await screen.findByRole('button', { name: 'Try again' }, { timeout: 5000 })
  fail = false
  await user.click(again)
  await waitFor(() => expect(screen.queryByRole('button', { name: 'Try again' })).toBeNull())
})

test.each([
  ['/supplier/price-list', 'GET /supplier/price-list', { ...d.priceList, rows: [] }, 'No rows yet'],
  ['/supplier/deliveries', 'GET /supplier/drops', { ...d.drops, drops: [] }, 'Nothing to deliver on this day'],
  ['/supplier/problems', 'GET /supplier/problems', { ...d.problemsPage, rows: [] }, 'No problems'],
  ['/supplier/money', 'GET /supplier/money', { ...d.money, next: null, coming: [], payouts: [], paidDays: [], owed: [] }, /^Nothing waits for a payout/],
])('%s with nothing in it says so', async (path, call, body, title) => {
  renderApp(path, kartli, { ...common, [call]: body })
  await screen.findByText(title)
})

test.each([
  ['/supplier/price-list', 'GET /supplier/price-list'],
  ['/supplier/deliveries', 'GET /supplier/drops'],
  ['/supplier/orders/999', 'GET /supplier/orders/999'],
])('%s that is not there (any more) says so', async (path, call) => {
  renderApp(path, kartli, { ...common, [call]: problem(404, 'notFound', 'Not found.') })
  await screen.findByText('This is not here, or not any more.')
})

// ---- P-4: confirm far below, the bid floor, the same key ----

const preview = (x: object) => ({ 'POST /supplier/auctions/12/preview': { ...d.previewOk, ...x } })

async function typeBid(user: ReturnType<typeof renderApp>['user'], price: string) {
  await user.type(await screen.findByLabelText('Your price'), price)
  await user.click(screen.getByLabelText('Sat 26 Dec'))
}

test('a bid far below the lowest price asks first with "Place it" and "Change it"; "Place it" sends confirmed', async () => {
  const { user, calls } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': d.firstBid,
    ...preview({ priceNow: 1.04, confirm: d.previewFar.confirm }),
    'POST /supplier/auctions/12/bid': d.firstBid,
  })
  await typeBid(user, '1.04')
  await waitFor(() => expect(calls.some((x) => x.path === '/supplier/auctions/12/preview')).toBe(true), { timeout: 3000 })
  await user.click(screen.getByRole('button', { name: 'Place my bid' }))
  let dialog = await screen.findByRole('dialog')
  within(dialog).getByText(d.previewFar.confirm!)
  // "Change it" sends nothing and keeps the price.
  await user.click(within(dialog).getByRole('button', { name: 'Change it' }))
  expect(calls.some((x) => x.path === '/supplier/auctions/12/bid')).toBe(false)
  expect((screen.getByLabelText('Your price') as HTMLInputElement).value).toBe('1.04')
  await user.click(screen.getByRole('button', { name: 'Place my bid' }))
  dialog = await screen.findByRole('dialog')
  await user.click(within(dialog).getByRole('button', { name: 'Place it' }))
  await waitFor(() => expect(calls.find((x) => x.path === '/supplier/auctions/12/bid')?.body).toMatchObject({ price: 1.04, confirmed: true }))
})

test('a 409 confirmNeeded from the server opens the same question; "Place it" sends again with confirmed', async () => {
  const sentence = 'You bid 1.50, 23 % below the lowest price 1.95. You cannot take this back.'
  const { user, calls } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': d.firstBid,
    ...preview({ priceNow: 1.5 }),
    'POST /supplier/auctions/12/bid': (c: Call) => ((c.body as { confirmed: boolean }).confirmed ? json(d.firstBid) : problem(409, 'confirmNeeded', sentence)),
  })
  await typeBid(user, '1.50')
  await waitFor(() => expect(calls.some((x) => x.path === '/supplier/auctions/12/preview')).toBe(true), { timeout: 3000 })
  await user.click(screen.getByRole('button', { name: 'Place my bid' }))
  const dialog = await screen.findByRole('dialog')
  within(dialog).getByText(sentence)
  await user.click(within(dialog).getByRole('button', { name: 'Place it' }))
  await waitFor(() => expect(calls.filter((x) => x.path === '/supplier/auctions/12/bid').map((x) => (x.body as { confirmed: boolean }).confirmed)).toEqual([false, true]))
})

test('a price below the floor shows the server sentence and is not sent; a 409 belowFloor shows it too', async () => {
  const { user, calls } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': d.firstBid,
    ...preview({ priceNow: 0.5, refusal: d.floorSentence }),
  })
  await typeBid(user, '0.50')
  await waitFor(() => expect(calls.some((x) => x.path === '/supplier/auctions/12/preview')).toBe(true), { timeout: 3000 })
  await user.click(screen.getByRole('button', { name: 'Place my bid' }))
  expect((await screen.findAllByText(d.floorSentence)).length).toBeGreaterThan(0)
  expect(calls.some((x) => x.path === '/supplier/auctions/12/bid')).toBe(false)
})

test('a 409 belowFloor from the server is said in its words', async () => {
  const { user, calls } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': d.firstBid,
    ...preview({ priceNow: 1.2 }),
    'POST /supplier/auctions/12/bid': problem(409, 'belowFloor', d.floorSentence),
  })
  await typeBid(user, '1.20')
  await waitFor(() => expect(calls.some((x) => x.path === '/supplier/auctions/12/preview')).toBe(true), { timeout: 3000 })
  await user.click(screen.getByRole('button', { name: 'Place my bid' }))
  await screen.findByText(d.floorSentence)
})

test('a bid sent again after a failure keeps its Idempotency-Key', async () => {
  let fail = true
  const { user, calls } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': d.firstBid,
    ...preview({ priceNow: 1.5 }),
    'POST /supplier/auctions/12/bid': () => (fail ? problem(500, 'invalid', 'Broken.') : json(d.firstBid)),
  })
  await typeBid(user, '1.50')
  await waitFor(() => expect(calls.some((x) => x.path === '/supplier/auctions/12/preview')).toBe(true), { timeout: 3000 })
  await user.click(screen.getByRole('button', { name: 'Place my bid' }))
  await screen.findByText('Broken.')
  fail = false
  await user.click(screen.getByRole('button', { name: 'Place my bid' }))
  await waitFor(() => expect(calls.filter((x) => x.path === '/supplier/auctions/12/bid')).toHaveLength(2))
  const [a, b] = calls.filter((x) => x.path === '/supplier/auctions/12/bid')
  expect(a.key).toBeTruthy()
  expect(b.key).toBe(a.key)
})

test('on Free the bid form says the extra-win fee in the server words, and the payout before the fee', async () => {
  const { user } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': { ...d.firstBid, form: { ...d.firstBid.form!, extraWinText: d.extraWinText } },
    ...preview({ priceNow: 1.5, fee: 3, extraWinText: d.extraWinText }),
  })
  await typeBid(user, '1.50')
  expect((await screen.findAllByText(d.extraWinText, {}, { timeout: 3000 })).length).toBeGreaterThan(0)
  await screen.findByText(/Extra-win fee, if this win counts as one/, {}, { timeout: 3000 })
})

test('the live auction page is asked again every 3 s (fake timers)', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true })
  const { calls } = renderApp('/supplier/auctions/11', kartli, { 'GET /supplier/auctions/11': d.auction })
  await screen.findByText(/Lower your bid/)
  const first = gets(calls, '/supplier/auctions/11')
  await act(() => vi.advanceTimersByTimeAsync(3_100))
  await waitFor(() => expect(gets(calls, '/supplier/auctions/11')).toBe(first + 1))
  await act(() => vi.advanceTimersByTimeAsync(3_000))
  await waitFor(() => expect(gets(calls, '/supplier/auctions/11')).toBe(first + 2))
})

// ---- S-8: price list ----

test('price-list rows show limit, day, ways, the live auction and lead; a switched-off row says so', async () => {
  renderApp('/supplier/price-list', kartli, { ...common, 'GET /supplier/price-list': d.priceList })
  const potatoes = (await screen.findByText('Potatoes')).closest('div.rounded-xl') as HTMLElement
  within(potatoes).getByText('1.25 ₾ per kg')
  within(potatoes).getByText('On the delivery day')
  within(potatoes).getByText('You lead')
  within(potatoes).getByRole('link', { name: 'Green Hill' })
  const carrots = screen.getByText('Carrots').closest('div.rounded-xl') as HTMLElement
  within(carrots).getByText(/your minimum 10 kg is above/)
  within(carrots).getByText('Off')
})

test('a new price-list row is sent with its fields, and the row form shows the extra-win line', async () => {
  const { user, calls } = renderApp('/supplier/price-list', kartli, {
    ...common,
    'GET /supplier/price-list': d.priceList,
    'GET /supplier/profile': d.ownProfile,
    'POST /supplier/price-list': d.priceList,
  })
  await user.click(await screen.findByRole('button', { name: 'Add a row' }))
  const dialog = await screen.findByRole('dialog')
  await within(dialog).findByText(d.extraWinText)
  await user.selectOptions(within(dialog).getByLabelText('Product'), String(d.tomatoes.id))
  await user.click(within(dialog).getByLabelText('Green Hill'))
  await user.type(within(dialog).getByLabelText('My limit'), '2.10')
  await user.click(within(dialog).getByRole('checkbox', { name: /^To the door/ }))
  await user.click(within(dialog).getByRole('radio', { name: 'The day before' }))
  await user.click(within(dialog).getByRole('button', { name: 'Save the row' }))
  await waitFor(() =>
    expect(calls.find((x) => x.method === 'POST' && x.path === '/supplier/price-list')?.body).toEqual({
      productId: d.tomatoes.id,
      areaIds: [1],
      limit: 2.1,
      door: true,
      pickupPointId: null,
      dayOffset: 1,
      minimum: null,
      on: true,
      windows: null,
    }),
  )
})

test('switching a row off sends on: false', async () => {
  const { user, calls } = renderApp('/supplier/price-list', kartli, {
    ...common,
    'GET /supplier/price-list': d.priceList,
    'POST /supplier/price-list/1/on': d.priceList,
  })
  const potatoes = (await screen.findByText('Potatoes')).closest('div.rounded-xl') as HTMLElement
  await user.click(within(potatoes).getByRole('switch'))
  await waitFor(() => expect(calls.find((x) => x.path === '/supplier/price-list/1/on')?.body).toEqual({ on: false }))
})

// ---- S-4.2, S-4.3: delivery list per drop and handover ----

test('the delivery list shows one block per drop with its orders; a second try hides the address until its day', async () => {
  renderApp('/supplier/deliveries', kartli, { ...common, 'GET /supplier/drops': d.drops })
  const lomidze = (await screen.findByText('Lomidze family')).closest('li')!
  within(lomidze).getByText('Apples, 4 kg')
  within(lomidze).getByText('Onions, 2 kg')
  within(lomidze).getByText('12 Vine Street, flat 3')
  const gelashvili = screen.getByText('Gelashvili family').closest('li')!
  within(gelashvili).getByText(/Kartli Fields shop, 5 Market Street/)
  const kapanadze = screen.getByText('Kapanadze family').closest('li')!
  within(kapanadze).getByText('Second try')
  within(kapanadze).getByText(/^Address and phone from /)
  screen.getByRole('heading', { name: 'Sat 19 Dec' })
})

test('handover: nothing is ticked, the ticked orders are shown in large print, and what is left gets a new code', async () => {
  const left = { ...d.codeHit, dropId: 701, orders: [d.codeHit.orders[1]] }
  const { user, calls } = renderApp('/supplier/handover?code=482913', kartli, {
    'GET /supplier/codes/482913': d.codeHit,
    'POST /supplier/drops/601/handover': { text: 'You confirmed apples 4 kg.', left },
  })
  await user.click(await screen.findByRole('button', { name: 'Find the delivery' }))
  const apples = await screen.findByLabelText('Apples, 4 kg')
  expect((apples as HTMLInputElement).checked).toBe(false)
  expect((screen.getByLabelText('Onions, 2 kg') as HTMLInputElement).checked).toBe(false)
  // No hint before the supplier has tapped anything; a tap with nothing ticked gives it and shows nothing to the household.
  expect(screen.queryByText('Tick at least one order.')).toBeNull()
  await user.click(screen.getByRole('button', { name: 'Show the household' }))
  expect(screen.getByRole('alert').textContent).toBe('Tick at least one order.')
  expect(screen.queryByRole('list', { name: 'You confirm' })).toBeNull()
  // Once found, the delivery card leads: no second "Find the delivery".
  expect(screen.queryByRole('button', { name: 'Find the delivery' })).toBeNull()
  await user.click(apples)
  // The full amount is no "less than ordered"; a smaller one says so.
  expect(screen.queryByText(/Less than ordered/)).toBeNull()
  const handed = screen.getByLabelText('Apples handed over')
  await user.clear(handed)
  await user.type(handed, '3')
  screen.getByText(/Less than ordered/)
  await user.clear(handed)
  await user.type(handed, '4')
  await user.click(screen.getByRole('button', { name: 'Show the household' }))
  const list = screen.getByRole('list', { name: 'You confirm' })
  expect(within(list).getAllByRole('listitem').map((x) => x.textContent!.replace(/\s/g, ' '))).toEqual(['Apples 4 kg'])
  await user.click(screen.getByRole('button', { name: 'Confirm the handover' }))
  await screen.findByText('You confirmed apples 4 kg.')
  expect(calls.find((x) => x.path === '/supplier/drops/601/handover')?.body).toEqual({ code: '482913', items: [{ orderId: 101, delivered: 4 }] })
  const still = screen.getByText('Still to hand over').closest('[role="status"], div')!.parentElement!
  within(still).getByText(/Onions 2 kg/)
  within(still).getByText(/The household got a new code for these/)
})

// ---- S-7: pickup point days and hours ----

test('a pickup point has ticks per day and opening hours, and they are sent', async () => {
  const { user, calls } = renderApp('/supplier/profile', kartli, {
    ...common,
    'GET /supplier/profile': d.ownProfile,
    'PUT /supplier/profile': d.ownProfile,
  })
  const sun = await screen.findByLabelText('Kartli Fields shop: Sun')
  expect((sun as HTMLInputElement).checked).toBe(false)
  expect((screen.getByLabelText('Kartli Fields shop: Mon') as HTMLInputElement).checked).toBe(true)
  await user.click(sun)
  await user.click(screen.getByRole('button', { name: 'Save the profile' }))
  await waitFor(() =>
    expect((calls.find((x) => x.method === 'PUT')!.body as { pickupPoints: unknown[] }).pickupPoints[0]).toMatchObject({
      name: 'Kartli Fields shop',
      openDays: ['mon', 'tue', 'wed', 'thu', 'fri', 'sat', 'sun'],
      opens: '09:00',
      closes: '20:00',
    }),
  )
})

test('converted points say to check the open days', async () => {
  renderApp('/supplier/profile', kartli, { ...common, 'GET /supplier/profile': { ...d.ownProfile, daysToCheck: [7] } })
  expect((await screen.findAllByText(/Check your open days/)).length).toBeGreaterThan(0)
})

// ---- S-6, P-13, P-15, 6.6: money ----

test('Money shows the coming payouts per day and what is owed; Pro charges are with the plan on the profile', async () => {
  const { unmount } = renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': d.proMoney })
  const coming = (await screen.findByRole('heading', { name: 'Coming payouts' })).closest('section')!
  within(coming).getByText('Mon 21 Dec, 20:00')
  const owed = screen.getByRole('heading', { name: 'What you owe' }).closest('section')!
  within(owed).getByText('Extra-win fee, Onions, Sat 12 Dec: −3.00')
  expect(within(owed).queryByText(/49.00/)).toBeNull()
  expect(screen.queryByRole('heading', { name: 'Pro charges' })).toBeNull()
  unmount()
  renderApp('/supplier/profile', kartli, { ...common, 'GET /supplier/profile': d.ownProfile, 'GET /supplier/money': d.proMoney })
  const charges = (await screen.findByRole('heading', { name: 'Pro charges' })).parentElement!
  expect(within(charges).queryByText(/Extra-win fee/)).toBeNull()
  within(charges).getAllByText(/49.00/)
})

test('a debt older than 30 days: "Pay now" opens the test provider', async () => {
  const debt = { chargeId: 7, amount: 9.96, since: '2026-11-16T16:00:00Z', text: 'Pay 9.96 now' }
  const { user, calls, address } = renderApp('/supplier/money', kartli, {
    ...common,
    'GET /supplier/money': { ...d.money, debt },
    'POST /supplier/debts/7/pay': { checkoutPath: '/test-pay/debt7' },
    'GET /test-provider/checkouts/debt7': null,
  })
  await screen.findByText('Pay what you owe to bid again')
  await user.click(screen.getByRole('button', { name: 'Pay now' }))
  await waitFor(() => expect(address()).toBe('/test-pay/debt7'))
  expect(calls.find((x) => x.path === '/supplier/debts/7/pay')?.key).toBeTruthy()
})

test('the auctions page links "Pay now" to Money while a debt stops bids', async () => {
  renderApp('/supplier', kartli, { ...common, 'GET /supplier/auctions': { ...d.auctions, debt: 'You owe 9.96 for a card dispute for more than 30 days.' } })
  await screen.findByText('You owe 9.96 for a card dispute for more than 30 days.')
  expect(screen.getByRole('link', { name: 'Pay now' }).getAttribute('href')).toBe('/supplier/money')
})

test('while Pro is charging, Money is asked again every second and stops after 30 s (fake timers)', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true })
  const { calls } = renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': { ...d.money, proCharging: true } })
  await screen.findByText('Charging Pro')
  const first = gets(calls, '/supplier/money')
  await act(() => vi.advanceTimersByTimeAsync(1_050))
  await waitFor(() => expect(gets(calls, '/supplier/money')).toBe(first + 1))
  await act(() => vi.advanceTimersByTimeAsync(PENDING_MAX_MS + 2_000))
  const after = gets(calls, '/supplier/money')
  expect(after).toBeGreaterThan(first + 20)
  await act(() => vi.advanceTimersByTimeAsync(10_000))
  expect(gets(calls, '/supplier/money')).toBe(after)
  screen.getByText('Charging Pro')
})

// ---- G-12, R-6 ----

test('/sell shows payout, new-supplier and refund texts without a percent sign', async () => {
  renderApp('/sell', visitor, common)
  await screen.findByText(d.terms.newSupplierText)
  screen.getByText(d.terms.payoutText)
  expect(document.body.textContent).not.toMatch(/%/)
})

test('supplier pages never show a household claim count', async () => {
  renderApp('/supplier/problems', kartli, { ...common, 'GET /supplier/problems': d.problemsPage })
  await screen.findByText(d.problemsPage.rule)
  screen.getByText(d.problemsPage.lostText)
  expect(document.body.textContent).not.toMatch(/claims? (in|of the last) 90 days|refunded claims|claim count/i)
})

test('the supplier makes a new recovery code on its profile and sees it once', async () => {
  const { user, calls } = renderApp('/supplier/profile', kartli, {
    ...common,
    'GET /supplier/profile': d.ownProfile,
    'POST /account/recovery-code': { code: 'Zr4n-8wQe-3tLp' },
  })
  await user.click(await screen.findByRole('button', { name: 'Make a new recovery code' }))
  await screen.findByText('Zr4n-8wQe-3tLp')
  expect(calls.find((x) => x.path === '/account/recovery-code')?.key).toBeTruthy()
})

test('a new supplier sees its recovery code once on Auctions, after the shell changed to the supplier one (M-1)', async () => {
  let signedUp = false
  const { user } = renderApp('/sell/sign-up', visitor, {
    ...common,
    'GET /session': () => json(signedUp ? kartli : visitor),
    'GET /supplier/auctions': d.auctions,
    'POST /account/supplier-sign-up': () => {
      signedUp = true
      return json({ session: kartli, recoveryCode: 'Hq7m-2xTp-9bWe' })
    },
  })
  await user.type(await screen.findByLabelText('Company name'), 'New Farm')
  await user.type(screen.getByLabelText('Contact person'), 'Ana')
  await user.type(screen.getByLabelText('Phone'), '+995 555 1')
  await user.type(screen.getByLabelText('Email'), 'farm@example.invalid')
  await user.click(screen.getByLabelText('Fresh fruit and vegetables'))
  await user.click(await screen.findByLabelText('Green Hill'))
  await user.click(screen.getByLabelText(/^To the door/))
  await user.type(screen.getByLabelText('Identification code'), '000123456')
  await user.type(screen.getByLabelText('Password'), 'long enough password')
  await user.click(screen.getByRole('button', { name: 'See the terms' }))
  await user.click(await screen.findByLabelText('I accept these terms'))
  await user.click(screen.getByRole('button', { name: 'Accept and start' }))
  await screen.findByText('Hq7m-2xTp-9bWe')
  await screen.findByRole('heading', { name: 'Auctions' })
  await user.click(screen.getByRole('button', { name: 'I saved it' }))
  await waitFor(() => expect(screen.queryByText('Hq7m-2xTp-9bWe')).toBeNull())
})
