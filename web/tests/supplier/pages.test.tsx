import { act, screen, waitFor, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import { json, problem, renderApp } from '../app'
import * as d from './data'

const kartli = d.kartliSession
const common = { 'GET /areas': d.areas, 'GET /sell/terms': d.terms }

// Every page with something in it, with nothing in it, and when the server fails (G-1).
const pages: {
  path: string
  get: string
  full: unknown
  shows: RegExp
  empty?: unknown
  emptyShows?: RegExp
}[] = [
  {
    path: '/supplier',
    get: '/supplier/auctions',
    full: d.auctions,
    shows: /You won 3 auctions this month/,
    empty: { ...d.auctions, usage: null, live: [], coming: [], ended: [] },
    emptyShows: /No live auction/,
  },
  {
    path: '/supplier/auctions/11',
    get: '/supplier/auctions/11',
    full: d.auction,
    shows: /Lower your bid/,
  },
  {
    path: '/supplier/auctions/8',
    get: '/supplier/auctions/8',
    full: d.lostAuction,
    shows: /Another supplier won at 2.70/,
  },
  {
    path: '/supplier/orders',
    get: '/supplier/orders',
    full: d.orders,
    shows: /Offered to you/,
    empty: { toAccept: [], active: [], past: [], waitingForPayout: [] },
    emptyShows: /No orders yet/,
  },
  {
    path: '/supplier/orders/30',
    get: '/supplier/orders/30',
    full: d.activeOrderPage,
    shows: /Kapanadze family/,
  },
  {
    path: '/supplier/orders/33',
    get: '/supplier/orders/33',
    full: d.passedOnPage,
    shows: /We are asking other suppliers until/,
  },
  {
    path: '/supplier/orders/34',
    get: '/supplier/orders/34',
    full: d.takenOverPage,
    shows: /for the household to keep door delivery/,
  },
  {
    path: '/supplier/orders/32',
    get: '/supplier/orders/32',
    full: d.takeoverPage,
    shows: /17 kg keep their way/,
  },
  {
    path: '/supplier/problems',
    get: '/supplier/problems',
    full: d.problemsPage,
    shows: /soft and brown/,
    empty: { ...d.problemsPage, rows: [] },
    emptyShows: /No problems/,
  },
  {
    path: '/supplier/money',
    get: '/supplier/money',
    full: d.money,
    shows: /122.74/,
    empty: { ...d.money, orders: [] },
    emptyShows: /No money taken in these days/,
  },
  {
    path: '/supplier/profile',
    get: '/supplier/profile',
    full: d.ownProfile,
    shows: /000123456/,
  },
]

test.each(pages)('$path shows its data', async ({ path, get, full, shows }) => {
  renderApp(path, kartli, { ...common, [`GET ${get}`]: full })
  expect((await screen.findAllByText(shows)).length).toBeGreaterThan(0)
})

test.each(pages.filter((x) => x.empty))('$path says it when there is nothing', async ({ path, get, empty, emptyShows }) => {
  renderApp(path, kartli, { ...common, [`GET ${get}`]: empty })
  expect((await screen.findAllByText(emptyShows!)).length).toBeGreaterThan(0)
})

test.each(pages)('$path can be tried again after an error', async ({ path, get, full, shows }) => {
  let broken = true
  const { user } = renderApp(path, kartli, {
    ...common,
    [`GET ${get}`]: () => (broken ? problem(500, 'invalid', 'It broke.') : json(full)),
  })
  const again = await screen.findByRole('button', { name: 'Try again' })
  broken = false
  await user.click(again)
  expect((await screen.findAllByText(shows)).length).toBeGreaterThan(0)
})

test('an auction that is not there for this supplier', async () => {
  renderApp('/supplier/auctions/999', kartli)
  await screen.findByText('This is not here, or not any more.')
})

test('payouts still to come show whatever days are chosen (S-6)', async () => {
  const { user } = renderApp('/supplier/money', kartli, {
    ...common,
    'GET /supplier/money': d.money,
  })
  const open = (await screen.findByRole('heading', { name: 'Coming payouts' })).closest('section')!
  within(open).getByText('Mon 21 Dec, 20:00')
  await user.click(within(open).getByText('1 order: show'))
  within(open).getByText('Apples')
  within(open).getByText(/^5.84.₾ to you$/)
  expect(within(open).queryByText('Onions')).toBeNull()
  screen.getByText('Paid out for these orders')
  screen.getByRole('heading', { name: 'Paid out' })
  screen.getByText('Tue 1 Dec to Thu 31 Dec 2026')
  expect(screen.queryByText('Your payout')).toBeNull()
})

const text = (x: Element | null) => x?.textContent?.replace(/\s/g, ' ')

test('Together is one sum down to the payout, with the fees named and outside it (5.1 findings, web 2)', async () => {
  const money = {
    ...d.money,
    totals: {
      ...d.money.totals,
      taken: 632.85,
      refunds: 2.89,
      disputes: 0,
      notPaidOut: 94.68,
      commission: 21.49,
      payout: 513.79,
      fees: 3.53,
    },
  }
  renderApp('/supplier/money', kartli, {
    ...common,
    'GET /supplier/money': money,
  })
  const together = (await screen.findByRole('heading', { name: 'Together' })).closest('section')!
  const rows = within(together)
    .getAllByRole('term')
    .map((t) => [text(t), text(t.nextElementSibling)])
  expect(rows).toEqual([
    ['Taken from households', '632.85 ₾'],
    ['Refunds', '− 2.89 ₾'],
    ['Card disputes before payout', '0.00 ₾'],
    ['Not paid out yet', '− 94.68 ₾'],
    ['Commission on orders paid out', '− 21.49 ₾'],
    ['Paid out for these orders', '513.79 ₾'],
    ['Extra-win and early-payout fees, taken from your payouts', '3.53 ₾'],
  ])
  expect(within(together).queryByText('Extra-win fees')).toBeNull()
  within(together).getByText(/counts by payout night/)
})

test('Together names a captain-miss amount that went to Ertad, so the sum still adds up (5.1 findings, 8.10)', async () => {
  const money = {
    ...d.money,
    totals: {
      ...d.money.totals,
      taken: 45,
      refunds: 0,
      disputes: 0,
      notPaidOut: 0,
      back: 15,
      commission: 3,
      payout: 27,
      fees: 0,
    },
  }
  renderApp('/supplier/money', kartli, {
    ...common,
    'GET /supplier/money': money,
  })
  const together = (await screen.findByRole('heading', { name: 'Together' })).closest('section')!
  const rows = within(together)
    .getAllByRole('term')
    .map((t) => [text(t), text(t.nextElementSibling)])
  expect(rows).toEqual([
    ['Taken from households', '45.00 ₾'],
    ['Refunds', '0.00 ₾'],
    ['Card disputes before payout', '0.00 ₾'],
    ['Not paid out yet', '0.00 ₾'],
    ['To Ertad for captain misses', '− 15.00 ₾'],
    ['Commission on orders paid out', '− 3.00 ₾'],
    ['Paid out for these orders', '27.00 ₾'],
  ])
})

test('Together names money paid early apart from money not paid out yet (5.1 findings, backend 1)', async () => {
  const money = {
    ...d.money,
    totals: {
      ...d.money.totals,
      taken: 39.3,
      refunds: 0,
      disputes: 0,
      notPaidOut: 29.35,
      paidEarly: 9.95,
      back: 0,
      commission: 0,
      payout: 0,
      fees: 0,
    },
  }
  renderApp('/supplier/money', kartli, {
    ...common,
    'GET /supplier/money': money,
  })
  const together = (await screen.findByRole('heading', { name: 'Together' })).closest('section')!
  const rows = within(together)
    .getAllByRole('term')
    .map((t) => [text(t), text(t.nextElementSibling)])
  expect(rows).toEqual([
    ['Taken from households', '39.30 ₾'],
    ['Refunds', '0.00 ₾'],
    ['Card disputes before payout', '0.00 ₾'],
    ['Not paid out yet', '− 29.35 ₾'],
    ['Paid early, settled at the report time', '− 9.95 ₾'],
    ['Commission on orders paid out', '0.00 ₾'],
    ['Paid out for these orders', '0.00 ₾'],
  ])
})

test('door windows are written as everywhere in Ertad', async () => {
  renderApp('/supplier/orders/30', kartli, {
    'GET /supplier/orders/30': d.activeOrderPage,
  })
  expect((await screen.findAllByText(/17⁠–⁠20/)).length).toBeGreaterThan(0)
  expect(screen.queryByText(/17:00 to 20:00/)).toBeNull()
})

test('a member and the admin do not get the supplier pages', async () => {
  const { address } = renderApp(
    '/supplier/orders',
    {
      ...kartli,
      user: { id: 30, name: 'Admin', role: 'admin' },
      supplier: null,
    },
    { 'GET /admin/cases': [], 'GET /admin/overview': null },
  )
  await waitFor(() => expect(address()).toBe('/admin'))
})

test('the live auction shows the lowest price, never a name, and own bids as "you"', async () => {
  renderApp('/supplier/auctions/11', kartli, {
    'GET /supplier/auctions/11': d.auction,
  })
  await screen.findByText('You lead')
  const bids = screen.getByRole('heading', { name: 'Bids' }).closest('section')!
  expect(within(bids).getByText('you')).toBeTruthy()
  expect(within(bids).getAllByRole('listitem')).toHaveLength(2)
})

test('a bid binds, so a tap before its totals are shown asks for them and places nothing (DESIGN.md 9)', async () => {
  const waiting: ((x: unknown) => void)[] = []
  const { user, calls } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': d.firstBid,
    'POST /supplier/auctions/12/preview': () => new Promise((resolve) => waiting.push(resolve)),
    'POST /supplier/auctions/12/bid': d.firstBid,
  })
  await user.type(await screen.findByLabelText('Your price'), '1.30')
  await user.click(screen.getByLabelText('Sat 26 Dec'))
  // At once, before the server answered: the button asks for the totals, and a tap sends no bid.
  await user.click(screen.getByRole('button', { name: 'Check the totals' }))
  expect(calls.some((x) => x.path.endsWith('/bid'))).toBe(false)
  await waitFor(() => expect(waiting.length).toBeGreaterThan(0))
  await act(async () => waiting.forEach((x) => x(json(d.previewOk))))
  await screen.findByText(d.previewOk.totals)
  await user.click(screen.getByRole('button', { name: 'Place my bid' }))
  await waitFor(() => expect(calls.filter((x) => x.path.endsWith('/bid'))).toHaveLength(1))
})

test('Your bid says its money, not only the rate', async () => {
  renderApp('/supplier/auctions/11', kartli, {
    'GET /supplier/auctions/11': d.auction,
  })
  await screen.findByText(d.auction.myBid!.totals!)
})

test('a refused bid says why and keeps what was typed (S-3.3)', async () => {
  const { user, calls } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': d.firstBid,
    'POST /supplier/auctions/12/preview': {
      priceNow: 1.9,
      total: 34.2,
      commission: 1.71,
      payout: 32.49,
      fee: null,
      removedSteps: [],
      refusal: null,
      confirm: null,
      extraWinText: null,
      totals: 'Nothing pays automatically yet. At 18 kg, if every interested household pays: 34.20, commission 1.71, you get 32.49.',
    },
    'POST /supplier/auctions/12/bid': problem(409, 'bidTooHigh', 'Someone bid 1.91 first. Your bid must be 1.89 or lower.'),
  })
  await user.type(await screen.findByLabelText('Your price'), '1.90')
  await user.click(screen.getByLabelText('Sat 26 Dec'))
  // The server's numbers for the present quantity, before anything is sent.
  await screen.findByText('32.49 ₾', {}, { timeout: 3000 })
  await user.click(screen.getByRole('button', { name: 'Place my bid' }))
  await screen.findByText('Someone bid 1.91 first. Your bid must be 1.89 or lower.')
  expect((screen.getByLabelText('Your price') as HTMLInputElement).value).toBe('1.90')
  const bid = calls.find((x) => x.path === '/supplier/auctions/12/bid')!
  expect(bid.key).toBeTruthy()
  expect(bid.body).toEqual({
    price: 1.9,
    steps: [],
    minimum: null,
    deliveryDay: '2026-12-26',
    door: { from: '17:00', to: '20:00' },
    pickupPointId: 7,
    confirmed: false,
    windows: null,
  })
})

test('the form refuses a price above the highest allowed now before sending', async () => {
  const { user, calls } = renderApp('/supplier/auctions/11', kartli, {
    'GET /supplier/auctions/11': d.auction,
  })
  const field = await screen.findByLabelText('Your new price')
  await user.type(field, '1.39')
  await user.tab()
  await screen.findByText('Your price must be 1.38 ₾ or lower.')
  // The button stays usable; a try keeps the mistake at the field and sends nothing.
  await user.click(screen.getByRole('button', { name: 'Lower my bid' }))
  expect(calls.some((x) => x.path.endsWith('/bid'))).toBe(false)
})

test('S-3.3: with no bid yet, a price above the ceiling says so in the words of the server', async () => {
  const noBid = {
    ...d.firstBid,
    bids: 0,
    lowest: null,
    history: [],
    form: { ...d.firstBid.form!, maxPrice: d.firstBid.ceiling! },
  }
  const { user } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': noBid,
  })
  await user.type(await screen.findByLabelText('Your price'), String(d.firstBid.ceiling! + 0.1))
  await user.tab()
  await screen.findByText(/^Above the ceiling /)
})

test('“Use it” is a whole button, and the door window is written in 24 hours (DESIGN.md)', async () => {
  const { user } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': d.firstBid,
  })
  const use = await screen.findByRole('button', { name: 'Use it' })
  expect(use.className).toContain('min-h-11')
  await user.click(use)
  expect((screen.getByLabelText('Your price') as HTMLInputElement).value).toBe('1.93')
  const from = screen.getByLabelText('From') as HTMLSelectElement
  expect(from.tagName).toBe('SELECT')
  expect(from.value).toBe('17:00')
  expect([...from.options].map((x) => x.text)).toContain('20:30')
})

test('S-7.3: the record says what counts as missed and as late', async () => {
  renderApp('/supplier/profile', kartli, {
    ...common,
    'GET /supplier/profile': d.suspendedProfile,
  })
  await screen.findByText(/counts as missed if you passed it on/)
  screen.getByText(/counts as late if/)
  screen.getByText(/A late mark is never cleared/)
})

test('the live auction asks again every 3 seconds, an ended one does not (TECHNICAL.md 17)', async () => {
  let live = 0
  let ended = 0
  renderApp('/supplier/auctions/11', kartli, {
    'GET /supplier/auctions/11': () => (live++, json(d.auction)),
  })
  await waitFor(() => expect(live).toBeGreaterThanOrEqual(2), {
    timeout: 4500,
  })
  renderApp('/supplier/auctions/8', kartli, {
    'GET /supplier/auctions/8': () => (ended++, json(d.lostAuction)),
  })
  await screen.findByText(/Another supplier won/)
  await new Promise((r) => setTimeout(r, 3500))
  expect(ended).toBe(1)
})

test('a new end is said in words when a late bid moved it', async () => {
  let page = d.auction
  renderApp('/supplier/auctions/11', kartli, {
    'GET /supplier/auctions/11': () => json(page),
  })
  await screen.findByText('You lead')
  page = { ...d.auction, endsAt: '2026-12-20T16:02:00Z' }
  await screen.findByText(/moved by a bid near the end/, {}, { timeout: 4500 })
})

test('accepting an order sends it once and shows the new state', async () => {
  const { user, calls } = renderApp('/supplier/orders/31', kartli, {
    'GET /supplier/orders/31': d.toAcceptPage,
    'POST /supplier/orders/31/accept': d.acceptedPage,
  })
  await user.click(await screen.findByRole('button', { name: 'Accept' }))
  await screen.findByText('Accepted. Deliver on Sat 26 Dec.')
  expect(calls.filter((x) => x.path === '/supplier/orders/31/accept')).toHaveLength(1)
})

test('declining says it counts as missed; a takeover says it does not', async () => {
  const { user, unmount } = renderApp('/supplier/orders/31', kartli, {
    'GET /supplier/orders/31': d.toAcceptPage,
  })
  await user.click(await screen.findByRole('button', { name: 'Decline' }))
  await screen.findByText(/counts as a missed order/)
  unmount()
  const second = renderApp('/supplier/orders/32', kartli, {
    'GET /supplier/orders/32': d.takeoverPage,
  })
  await second.user.click(await screen.findByRole('button', { name: 'No, thanks' }))
  await screen.findByText(/does not count against you/)
})

test('handover: a wrong code says so, the right one hands over less and says the difference goes back', async () => {
  const { user, calls } = renderApp('/supplier/handover?code=482913', kartli, {
    'GET /supplier/codes/111111': problem(409, 'wrongCode', 'This code belongs to no delivery of yours that waits for a handover.'),
    'GET /supplier/codes/482913': d.codeHit,
    'POST /supplier/drops/601/handover': {
      text: 'You confirmed apples 3 kg.',
      left: null,
    },
  })
  const code = await screen.findByLabelText('Delivery code')
  await user.clear(code)
  await user.type(code, '111111')
  await user.click(screen.getByRole('button', { name: 'Find the delivery' }))
  await screen.findByText('This code belongs to no delivery of yours that waits for a handover.')
  await user.clear(code)
  await user.type(code, '482913')
  await user.click(screen.getByRole('button', { name: 'Find the delivery' }))
  await user.click(await screen.findByLabelText('Apples, 4 kg'))
  const delivered = screen.getByLabelText('Apples handed over')
  await user.clear(delivered)
  await user.type(delivered, '3')
  await user.click(screen.getByRole('button', { name: 'Show the household' }))
  await user.click(screen.getByRole('button', { name: 'Confirm the handover' }))
  await waitFor(() => expect(calls.find((x) => x.path === '/supplier/drops/601/handover')?.body).toEqual({ code: '482913', items: [{ orderId: 101, delivered: 3 }] }))
  await screen.findByText('You confirmed apples 3 kg.')
})

test('a problem can be disputed only with a reason', async () => {
  const { user, calls } = renderApp('/supplier/problems', kartli, {
    'GET /supplier/problems': d.problemsPage,
    'POST /supplier/problems/41/answer': {
      ...d.problems[0],
      state: 'disputed',
      canAnswer: false,
      reason: 'It was fine.',
    },
  })
  await user.click(await screen.findByRole('button', { name: 'Dispute' }))
  const dialog = await screen.findByRole('dialog')
  await user.click(within(dialog).getByRole('button', { name: 'Dispute' }))
  expect(calls.some((x) => x.method === 'POST')).toBe(false)
  await user.type(within(dialog).getByLabelText('Why you do not agree'), 'It was fine.')
  await user.click(within(dialog).getByRole('button', { name: 'Dispute' }))
  await waitFor(() =>
    expect(calls.find((x) => x.method === 'POST')?.body).toEqual({
      answer: 'dispute',
      quantity: null,
      reason: 'It was fine.',
    }),
  )
})

test('switching to Pro goes to the test provider, from the plan on the profile (version 5)', async () => {
  const { user, address } = renderApp('/supplier/profile', kartli, {
    ...common,
    'GET /supplier/profile': d.ownProfile,
    'GET /supplier/money': d.money,
    'POST /supplier/plan': {
      checkout: { checkoutPath: '/test-pay/abc' },
      money: d.money,
    },
    'GET /test-provider/checkouts/abc': null,
  })
  await user.click(await screen.findByRole('button', { name: /^Switch to Pro for 49.00/ }))
  await waitFor(() => expect(address()).toBe('/test-pay/abc'))
})

test('a suspended supplier reads why and what lifts it', async () => {
  renderApp('/supplier/profile', { ...kartli, supplier: { ...kartli.supplier!, state: 'suspended' } }, { ...common, 'GET /supplier/profile': d.suspendedProfile })
  await screen.findByText(/Lifted by itself on Wed 6 Jan/)
  expect((await screen.findAllByText(/2 missed orders in 90 days/)).length).toBeGreaterThan(0)
})

test('without a payout account the auctions page asks for one first', async () => {
  renderApp('/supplier', { ...kartli, supplier: { ...kartli.supplier!, payoutConnected: false } }, { 'GET /supplier/auctions': d.auctions })
  await screen.findByText('Connect a payout account before your first bid')
})

test('sign-up: a used identification code brings the person back to its field', async () => {
  const visitor = { ...kartli, user: null, supplier: null }
  const { user } = renderApp('/sell/sign-up', visitor, {
    ...common,
    'POST /account/supplier-sign-up': problem(409, 'companyCodeInUse', 'This identification code is already signed up.'),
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
  // G-12, S-1.3: how commission works, without a rate.
  await screen.findByText(/only a bid binds you to it/)
  // Version 5, S-1.3: early payout and its fee are part of the terms; still no commission rate.
  expect(document.body.textContent!.replace(d.terms.earlyText!, '')).not.toMatch(/%/)
  screen.getByText(/counts as missed if you passed it on/)
  await user.click(screen.getByLabelText('I accept these terms'))
  await user.click(screen.getByRole('button', { name: 'Accept and start' }))
  await screen.findByText('This identification code is already signed up.')
  expect((screen.getByLabelText('Company name') as HTMLInputElement).value).toBe('New Farm')
})

test('an old supplier link leads to sign-in', async () => {
  renderApp('/s/abc', { ...kartli, user: null, supplier: null })
  await screen.findByRole('heading', { name: 'This group has ended' })
  screen.getByText(/old price-request link/)
})

test('the public profile of a supplier shows its record and texts, never who wrote them', async () => {
  renderApp('/suppliers/1', { ...kartli, user: null, supplier: null }, { 'GET /suppliers/1': d.publicProfile })
  await screen.findByRole('heading', { name: 'Kartli Fields' })
  await screen.findByText('What households wrote')
})

test('after the end the auction page no longer says households are not yet bound', async () => {
  renderApp('/supplier/auctions/9', kartli, {
    'GET /supplier/auctions/9': { ...d.lostAuction, state: 'ordered' },
  })
  await screen.findByText('Ordered')
  expect(screen.queryByText(/not yet bound/)).toBeNull()
  expect(screen.queryByText(/buy automatically/)).toBeNull()
})

test('orders with everything handed over wait for payout, not under To deliver', async () => {
  renderApp('/supplier/orders', kartli, {
    'GET /supplier/orders': {
      toAccept: [],
      active: [],
      past: [],
      waitingForPayout: [d.activeOrder],
    },
  })
  const waiting = (await screen.findByRole('heading', { name: 'Waiting for payout' })).closest('section')!
  within(waiting).getByText(d.activeOrder.product.name)
  screen.getByText('Nothing to deliver now.')
})

test('a handed-over order waiting for payout has no tag: the heading and the sentence say it; a state the sentence already says is not tagged again', async () => {
  const waiting = {
    ...d.activeOrder,
    state: 'delivering' as const,
    status: {
      tone: 'good' as const,
      text: 'All delivered. A payout of 17.53 ₾ comes by Mon 21 Dec, 10:00.',
    },
  }
  renderApp('/supplier/orders', kartli, {
    'GET /supplier/orders': {
      toAccept: [],
      active: [],
      past: [d.pastOrder],
      waitingForPayout: [waiting],
    },
  })
  const section = (await screen.findByRole('heading', { name: 'Waiting for payout' })).closest('section')!
  within(section).getByText(/^All delivered\./)
  expect(within(section).queryByText('Delivered')).toBeNull()
  expect(within(section).getAllByText('Waiting for payout')).toHaveLength(1) // the heading only
  expect(screen.queryByText('Delivering')).toBeNull()
  screen.getByText('Done. Every order is paid out.')
  expect(screen.queryByText('Done')).toBeNull()
})

test('payouts to come: one line per day with the sentence of the server, its orders under it (S-6, P-13)', async () => {
  const day = d.money.coming[0]
  const second = { ...day.orders[0], orderId: 106, payout: 4.2 }
  const { user } = renderApp('/supplier/money', kartli, {
    ...common,
    'GET /supplier/money': {
      ...d.money,
      coming: [
        {
          ...day,
          amount: 10.04,
          text: 'Mon 21 Dec, 20:00',
          orders: [day.orders[0], second],
        },
      ],
    },
  })
  const open = (await screen.findByRole('heading', { name: 'Coming payouts' })).closest('section')!
  within(open).getByText('Mon 21 Dec, 20:00')
  await user.click(within(open).getByText('2 orders: show'))
  expect(within(open).getAllByRole('link', { name: 'Apples' })).toHaveLength(2)
  within(open).getByText(/^4.20.₾ to you$/)
})

test('before the start the card says the automatic quantity at the ceiling; the Coming section above says once that it is fixed at the opening (DESIGN 8)', async () => {
  const coming = { ...d.comingRows[0], automaticAtLowest: 43 }
  renderApp('/supplier', kartli, {
    ...common,
    'GET /supplier/auctions': { ...d.auctions, coming: [coming] },
  })
  const card = (await screen.findByText(/^43.kg would buy automatically at the ceiling$/)).closest('a')!
  within(card).getByText('Onions')
  screen.getByText(/The ceiling is fixed when bidding opens/)
  expect(screen.queryByText(/which is fixed when the auction opens/)).toBeNull()
})

test('the auction page before the start says the card’s sentence, without the “fixed” clause its top box already says (DESIGN 8)', async () => {
  renderApp('/supplier/auctions/13', kartli, {
    'GET /supplier/auctions/13': { ...d.comingAuction, automaticAtLowest: 43 },
  })
  await screen.findByText(/^43.kg would buy automatically at the ceiling$/)
  expect(screen.queryByText(/at the lowest price/)).toBeNull()
  expect(screen.queryByText(/which is fixed when the auction opens/)).toBeNull()
})

test('a payout held by a problem says so instead of a time, and what was paid out in the chosen days is listed (S-6)', async () => {
  const held = 'Held: Giorgi’s home reported a problem. Ertad decides by Fri 11 Dec, 13:00. A refund lowers the payout.'
  const { user } = renderApp('/supplier/money', kartli, {
    ...common,
    'GET /supplier/money': {
      ...d.money,
      coming: [
        {
          ...d.money.coming[0],
          at: null,
          text: 'Waits until the problem ends',
          orders: [
            {
              ...d.money.coming[0].orders[0],
              state: 'held',
              until: null,
              held,
            },
          ],
        },
      ],
    },
  })
  const open = (await screen.findByRole('heading', { name: 'Coming payouts' })).closest('section')!
  within(open).getByText('Waits until the problem ends')
  await user.click(within(open).getByText('1 order: show'))
  within(open).getByText(held, { exact: false })
  within(open).getByText(/at most 5.84.₾ to you/)
  // G-14: paid out by payout day, its orders under it.
  const paid = screen.getByRole('heading', { name: 'Paid out' }).closest('section')!
  within(paid).getByText(/Before it was sent, 3.00.₾ covered what you owed/)
  await user.click(within(paid).getAllByText(/orders?: show$/)[0])
  within(paid).getByText('Onions')
})

test('the order page tags a fully handed-over order "Waiting for payout", with the clock of waiting', async () => {
  const page = {
    ...d.activeOrderPage,
    state: 'delivering' as const,
    waitingForPayout: true,
    status: {
      tone: 'good' as const,
      text: 'All delivered. A payout of 17.53 ₾ comes by Mon 21 Dec, 10:00.',
    },
  }
  renderApp(`/supplier/orders/${page.id}`, kartli, {
    [`GET /supplier/orders/${page.id}`]: page,
  })
  const order = (await screen.findByRole('heading', { name: 'The order' })).closest('section')!
  within(order).getByText('Waiting for payout')
  expect(screen.queryByText('Delivering')).toBeNull()
})

test('payouts to come show the total of the server beside the heading (S-6)', async () => {
  renderApp('/supplier/money', kartli, {
    ...common,
    'GET /supplier/money': {
      ...d.money,
      totals: { ...d.money.totals, waiting: 23.45 },
    },
  })
  const open = (await screen.findByRole('heading', { name: 'Coming payouts' })).closest('section')!
  within(open).getByText(/^23.45.₾$/)
})

test('a card names the own price once, also for a screen reader', async () => {
  renderApp('/supplier', kartli, {
    ...common,
    'GET /supplier/auctions': d.auctions,
  })
  const terms = await screen.findAllByRole('term')
  const own = terms.filter((t) => t.textContent === 'Your price')
  expect(own.length).toBeGreaterThan(0)
  for (const t of own) expect(t.nextElementSibling!.textContent).not.toMatch(/Your price/)
})

test('a double tap on Lower my bid sends one bid and does not then ask to fill in the emptied price', async () => {
  const { user, calls } = renderApp('/supplier/auctions/11', kartli, {
    'GET /supplier/auctions/11': d.auction,
    'POST /supplier/auctions/11/preview': d.previewOk,
    // A new bid has a new time, so the page starts a new, empty form.
    'POST /supplier/auctions/11/bid': {
      ...d.auction,
      myBid: {
        ...d.auction.myBid!,
        price: 1.31,
        placedAt: '2026-12-19T06:01:00Z',
      },
    },
  })
  await user.type(await screen.findByLabelText('Your new price'), '1.31')
  await screen.findByText(d.previewOk.totals)
  const button = screen.getByRole('button', { name: 'Lower my bid' })
  await user.click(button)
  await screen.findByText(/is placed/)
  await user.click(screen.getByRole('button', { name: 'Lower my bid' }))
  expect(screen.queryByText('Please fill this in.')).toBeNull()
  expect(calls.filter((x) => x.path.endsWith('/bid'))).toHaveLength(1)
})
