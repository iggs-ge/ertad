import { act, screen, waitFor, within } from '@testing-library/react'
import { afterEach, expect, test, vi } from 'vitest'
import { json, problem, renderApp } from '../app'
import * as d from './data'

// Version 3 of the supplier side and the public seller pages (TECHNICAL.md 0.1 to 0.10, chapter 15, 13.2).

const kartli = d.kartliSession
const visitor = { ...kartli, user: null, supplier: null }
const common = { 'GET /areas': d.areas, 'GET /sell/terms': d.terms, 'GET /sell/demand': d.demand }

afterEach(() => {
  vi.useRealTimers()
})

// ---- 0.1, G-12: no rate on the public pages ----

test('/sell shows how commission works but no rate and no percent sign (G-12)', async () => {
  renderApp('/sell', visitor, common)
  await screen.findByText(/After sign-up you see the rate of each of your categories on your profile and on every bid form/)
  screen.getByText(/5 wins of 50.00 or more a month without a fee/)
  // The server's plan text has no name; the page puts it in front.
  expect(screen.getByText(/5 wins of 50.00 or more a month without a fee/).textContent).toMatch(/^Free: 0.00./)
  expect(document.body.textContent).not.toMatch(/%/)
  expect(document.body.textContent).not.toMatch(/commissionPercent|\d\s*per\s*cent/i)
})

test('/sell/sign-up shows no rate in either step, and sends automatic accept on (S-7.4)', async () => {
  const { user, calls } = renderApp('/sell/sign-up', visitor, {
    ...common,
    'POST /account/supplier-sign-up': kartli,
    'GET /supplier/auctions': d.auctions,
  })
  await user.type(await screen.findByLabelText('Company name'), 'New Farm')
  expect(document.body.textContent).not.toMatch(/%/)
  await user.type(screen.getByLabelText('Contact person'), 'Ana')
  await user.type(screen.getByLabelText('Phone'), '+995 555 1')
  await user.type(screen.getByLabelText('Email'), 'farm@example.invalid')
  await user.click(screen.getByLabelText('Fresh fruit and vegetables'))
  await user.click(await screen.findByLabelText('Green Hill'))
  await user.click(screen.getByLabelText(/^To the door/))
  await user.type(screen.getByLabelText('Identification code'), '000999888')
  await user.type(screen.getByLabelText('Password'), 'long enough password')
  await user.click(screen.getByRole('button', { name: 'See the terms' }))
  await screen.findByText(/only a bid binds you to it/)
  // Version 5, S-1.3: the terms show early payout (P-22) with its fee; still no commission rate.
  expect(document.body.textContent!.replace(d.terms.earlyText!, '')).not.toMatch(/%/)
  await user.click(screen.getByLabelText('I accept these terms'))
  await user.click(screen.getByRole('button', { name: 'Accept and start' }))
  await waitFor(() => expect(calls.find((x) => x.path === '/account/supplier-sign-up')?.body).toMatchObject({ autoAccept: true, acceptTerms: true, categories: ['freshProduce'] }))
})

test('/sell says so when commission is off, still without a percent sign', async () => {
  renderApp('/sell', visitor, { ...common, 'GET /sell/terms': { ...d.terms, commissionOn: false } })
  await screen.findByText('No commission at the moment.')
  expect(document.body.textContent).not.toMatch(/%/)
})

// ---- 15 SupplierOwnProfile: rates and automatic accept ----

test('the profile shows the rate of each own category and the automatic accept switch, and saves it (S-7.1, S-7.4)', async () => {
  const { user, calls } = renderApp('/supplier/profile', kartli, {
    ...common,
    'GET /supplier/profile': d.ownProfile,
    'PUT /supplier/profile': { ...d.ownProfile, autoAccept: false },
  })
  const rates = (await screen.findByRole('heading', { name: 'Your commission' })).closest('section')!
  within(rates).getByText('Fresh fruit and vegetables')
  within(rates).getByText(/^5\s%$/)
  const auto = screen.getByLabelText(/^Accept my won orders automatically/) as HTMLInputElement
  expect(auto.checked).toBe(true)
  await user.click(auto)
  await user.click(screen.getByRole('button', { name: 'Save the profile' }))
  await waitFor(() => expect(calls.find((x) => x.method === 'PUT')?.body).toMatchObject({ autoAccept: false, email: 'kartli@example.invalid' }))
  await screen.findByText(/a notification lists the live auctions you can join now/)
})

test('the profile says when there is no commission', async () => {
  renderApp('/supplier/profile', kartli, { ...common, 'GET /supplier/profile': { ...d.ownProfile, rates: [] } })
  const rates = (await screen.findByRole('heading', { name: 'Your commission' })).closest('section')!
  within(rates).getByText('No commission at the moment.')
})

test('a refused profile change (409) says why and keeps what was typed', async () => {
  const { user } = renderApp('/supplier/profile', kartli, {
    ...common,
    'GET /supplier/profile': d.ownProfile,
    'PUT /supplier/profile': problem(409, 'emailInUse', 'This email is already used by another account.'),
  })
  const name = await screen.findByLabelText('Company name')
  await user.clear(name)
  await user.type(name, 'Kartli Fields Ltd')
  await user.click(screen.getByRole('button', { name: 'Save the profile' }))
  await screen.findByText('This email is already used by another account.')
  expect((screen.getByLabelText('Company name') as HTMLInputElement).value).toBe('Kartli Fields Ltd')
})

// ---- 15 BidForm, 0.5: rate on the form, refusals at the bid ----

test('the bid form shows the commission rate, and a refusal at the bid (notEligible) says why, keeps the input and links to the profile', async () => {
  const { user } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': d.firstBid,
    'POST /supplier/auctions/12/preview': { priceNow: 1.9, total: 34.2, commission: 1.71, payout: 32.49, removedSteps: [], refusal: null, totals: 'Nothing pays automatically yet.' },
    'POST /supplier/auctions/12/bid': problem(409, 'notEligible', 'You cannot bid here: you do not deliver fresh fruit and vegetables in Green Hill. Add them in your profile.'),
  })
  await screen.findByText(/the commission\. Your commission here is 5 %, at least 0.15\s₾ per household order/)
  expect(screen.queryByText(/Commission Your/)).toBeNull()
  await user.type(await screen.findByLabelText('Your price'), '1.90')
  await user.click(screen.getByLabelText('Sat 26 Dec'))
  await screen.findByText(/^Commission 5\s%, at least the minimum$/, {}, { timeout: 3000 })
  await user.click(screen.getByRole('button', { name: 'Place my bid' }))
  await screen.findByText(/you do not deliver fresh fruit and vegetables in Green Hill/)
  expect((screen.getByLabelText('Your price') as HTMLInputElement).value).toBe('1.90')
  expect(screen.getByRole('link', { name: 'Open your profile' }).getAttribute('href')).toBe('/supplier/profile')
})

test('the Free win limit at the bid links to Pro (S-2.2)', async () => {
  const { user } = renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': d.firstBid,
    'POST /supplier/auctions/12/preview': { priceNow: 1.9, total: 34.2, commission: 1.71, payout: 32.49, removedSteps: [], refusal: null, totals: 'Nothing pays automatically yet.' },
    'POST /supplier/auctions/12/bid': problem(409, 'planLimit', 'On Free, after 5 wins a month you cannot enter new auctions. Your bids in auctions you are already in stay.'),
  })
  await user.type(await screen.findByLabelText('Your price'), '1.90')
  await user.click(screen.getByLabelText('Sat 26 Dec'))
  await user.click(await screen.findByRole('button', { name: 'Place my bid' }))
  await screen.findByText(/after 5 wins a month you cannot enter new auctions/)
  // Version 5: the plan is on the profile (P-15, S-6).
  expect(screen.getByRole('link', { name: 'See Pro' }).getAttribute('href')).toBe('/supplier/profile#plan')
})

test('an auction the supplier cannot enter says the Free sentence of the server and links to Pro', async () => {
  renderApp('/supplier/auctions/12', kartli, {
    'GET /supplier/auctions/12': { ...d.firstBid, form: null, cannotBid: 'On Free you bid in at most 2 areas a month (this month: Green Hill, River Side).' },
  })
  await screen.findByText(/this month: Green Hill, River Side/)
  screen.getByRole('link', { name: 'See Pro' })
})

test('the auction page writes the ceiling as the server says it (0.2)', async () => {
  renderApp('/supplier/auctions/12', kartli, { 'GET /supplier/auctions/12': d.firstBid })
  await screen.findByText('Never above 2.10, 5 % below the shop price')
})

// ---- 15 AuctionsPage.usage (0.3) ----

test('Auctions shows the wins of the month and the areas used, and Pro once the free wins are used (P-15)', async () => {
  // Version 5: one muted line under the Due, with a link to the plan once the free wins are used.
  const { unmount } = renderApp('/supplier', kartli, { ...common, 'GET /supplier/auctions': d.auctions })
  const line = await screen.findByText((_, el) => el?.tagName === 'P' && el.textContent!.startsWith(d.auctions.usage!.text))
  expect(line.textContent).toContain('Areas this month: Green Hill.')
  expect(screen.queryByRole('link', { name: 'Pro has no fee' })).toBeNull()
  unmount()
  renderApp('/supplier', kartli, {
    ...common,
    'GET /supplier/auctions': { ...d.auctions, usage: { counted: 6, free: 5, fees: 3, areas: ['Green Hill', 'River Side'], text: 'You won 6 auctions this month; 3.00 came off the payout of the 6th.' } },
  })
  const more = await screen.findByText((_, el) => el?.tagName === 'P' && el.textContent!.startsWith('You won 6 auctions this month; 3.00 came off'))
  expect(more.textContent).toContain('Areas this month: Green Hill, River Side.')
  expect(screen.getByRole('link', { name: 'Pro has no fee' }).getAttribute('href')).toBe('/supplier/profile#plan')
})

test('Auctions is asked again every 3 s only while one of its auctions is live (fake timers, TECHNICAL.md 17)', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true })
  let live = true
  const { calls } = renderApp('/supplier', kartli, {
    ...common,
    'GET /supplier/auctions': () => json(live ? d.auctions : { ...d.auctions, live: [] }),
  })
  await screen.findByText((_, el) => el?.tagName === 'P' && el.textContent!.startsWith(d.auctions.usage!.text))
  const asked = () => calls.filter((x) => x.path === '/supplier/auctions').length
  const first = asked()
  await act(() => vi.advanceTimersByTimeAsync(3_100))
  await waitFor(() => expect(asked()).toBe(first + 1))
  live = false
  await act(() => vi.advanceTimersByTimeAsync(3_100))
  await screen.findByText(/No live auction/)
  const after = asked()
  await act(() => vi.advanceTimersByTimeAsync(10_000))
  expect(asked()).toBe(after)
})

// ---- 0.4, 0.6: automatic accept, passing on, takeover ----

test('an order accepted automatically says so in the list', async () => {
  renderApp('/supplier/orders', kartli, { 'GET /supplier/orders': d.orders })
  await screen.findByText(/Accepted automatically on Mon 14 Dec, 20:02/)
})

test('"I cannot deliver" passes the order on and the page then says what really happened (S-4.4)', async () => {
  let page = d.acceptedPage
  const { user, calls } = renderApp('/supplier/orders/31', kartli, {
    'GET /supplier/orders/31': () => json(page),
    'POST /supplier/orders/31/cannot-deliver': () => ((page = { ...d.passedOnPage, id: 31 }), json(page)),
  })
  await user.click(await screen.findByRole('button', { name: 'I cannot deliver' }))
  const dialog = await screen.findByRole('dialog')
  within(dialog).getByText(/offered to the next bids at the same price/)
  within(dialog).getByText(/counts as a missed order/)
  await user.type(within(dialog).getByLabelText('Reason'), 'Our truck broke down.')
  await user.click(within(dialog).getByRole('button', { name: 'Pass the order on' }))
  await screen.findByText('You passed this order on')
  screen.getByText('Given up on Tue 22 Dec, 09:00. We are asking other suppliers until Tue 22 Dec, 21:00.')
  expect(calls.find((x) => x.path === '/supplier/orders/31/cannot-deliver')?.body).toEqual({ reason: 'Our truck broke down.' })
  expect(screen.queryByRole('button', { name: 'I cannot deliver' })).toBeNull()
})

test('a passed-on order is under Past, tagged Passed on, with the server sentence', async () => {
  renderApp('/supplier/orders', kartli, { 'GET /supplier/orders': d.orders })
  const past = (await screen.findByRole('heading', { name: 'Past' })).closest('section')!
  within(past).getByText('Passed on')
  within(past).getByText(/We are asking other suppliers until Tue 22 Dec, 21:00/)
  expect(within(past).queryByText('Waiting to accept')).toBeNull()
})

test('a passed-on order whose takeover ended says it without naming the other supplier', async () => {
  const text = 'Given up on Tue 22 Dec, 09:00. Another supplier took over.'
  renderApp('/supplier/orders/33', kartli, { 'GET /supplier/orders/33': { ...d.passedOnPage, passedOn: { ...d.passedOnPage.passedOn!, text } } })
  await screen.findByText(text)
  screen.getByText('Passed on')
})

test('a takeover offer says which orders keep their way and which stay only if the households keep the new way (S-4.1)', async () => {
  renderApp('/supplier/orders/32', kartli, { 'GET /supplier/orders/32': d.takeoverPage })
  await screen.findByText('17 kg keep their way, 3 kg stay only if the households keep the new way. Households may cancel because the day or window changed.')
  screen.getByRole('button', { name: 'Take this order' })
  screen.getByRole('button', { name: 'No, thanks' })
})

test('after a takeover an order waiting for "Keep it" says until when and offers no step; before the delivery day there is no "without code" (0.6, 0.8)', async () => {
  renderApp('/supplier/orders/34', kartli, { 'GET /supplier/orders/34': d.takenOverPage })
  const waiting = (await screen.findByText('Waiting until Tue 22 Dec, 23:00 for the household to keep door delivery.')).closest('li')!
  expect(within(waiting).queryAllByRole('button')).toHaveLength(0)
  expect(within(waiting).queryAllByRole('link')).toHaveLength(0)
  const other = screen.getByText('Lomidze family').closest('li')!
  within(other).getByRole('link', { name: 'Hand over with the code' })
  expect(within(other).queryByRole('button', { name: 'Handed over without code' })).toBeNull()
})

test('accepting an order that changed meanwhile (409) says what is true now and loads again', async () => {
  let accepted = false
  const { user } = renderApp('/supplier/orders/31', kartli, {
    'GET /supplier/orders/31': () => json(accepted ? { ...d.toAcceptPage, can: { accept: false, decline: false, cannotDeliver: false }, acceptUntil: null } : d.toAcceptPage),
    'POST /supplier/orders/31/accept': () => ((accepted = true), problem(409, 'notPossibleNow', 'The time to accept has passed. The order went to the next bid.')),
  })
  await user.click(await screen.findByRole('button', { name: 'Accept' }))
  await screen.findByText('The time to accept has passed. The order went to the next bid.')
  await waitFor(() => expect(screen.queryByRole('button', { name: 'Accept' })).toBeNull())
})

// ---- 0.10: failed payouts ----

test('Money says a payout failed, when it is tried again, and reconnecting opens the test provider (S-6, R-8)', async () => {
  const { user, address } = renderApp('/supplier/money', kartli, {
    ...common,
    'GET /supplier/money': d.failedMoney,
    'POST /supplier/payout-account': { checkoutPath: '/test-pay/payout1' },
    'GET /test-provider/checkouts/payout1': null,
  })
  await screen.findByText('Payout failed: connect your payout account again. We try again by ourselves on Mon 21 Dec, 12:15.')
  const open = screen.getByRole('heading', { name: 'Coming payouts' }).closest('section')!
  within(open).getByText(/The payout failed. Tried again by itself on Mon 21 Dec, 12:15/)
  await user.click(screen.getByRole('button', { name: 'Connect payout account again' }))
  await waitFor(() => expect(address()).toBe('/test-pay/payout1'))
})

test('Money without a failed payout shows no such notice', async () => {
  renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': d.money })
  await screen.findByRole('heading', { name: 'Coming payouts' })
  expect(screen.queryByText('A payout failed')).toBeNull()
})

// ---- UX findings of version 3 ----

test('a live bid with a price but no day stays sendable and says at the day buttons what is missing', async () => {
  const { user, calls } = renderApp('/supplier/auctions/12', kartli, { 'GET /supplier/auctions/12': d.firstBid })
  await user.type(await screen.findByLabelText('Your price'), '1.90')
  const place = screen.getByRole('button', { name: 'Place my bid' }) as HTMLButtonElement
  expect(place.disabled).toBe(false)
  await user.click(place)
  screen.getByText('Choose a delivery day.')
  expect(calls.some((x) => x.path.endsWith('/bid'))).toBe(false)
  await user.click(screen.getByLabelText('Sat 26 Dec'))
  expect(screen.queryByText('Choose a delivery day.')).toBeNull()
})

test('auction cards: no own bid reads "You have not bid", and a coming auction shows when bidding opens instead of empty numbers', async () => {
  renderApp('/supplier', kartli, { ...common, 'GET /supplier/auctions': d.auctions })
  const carrots = (await screen.findByText('Carrots')).closest('a')!
  within(carrots).getByText('You have not bid')
  expect(screen.queryByText('No bid yet')).toBeNull()
  const onions = screen.getByText('Onions').closest('a')!
  within(onions).getByText('Bidding opens Fri 25 Dec, 20:00')
  expect(within(onions).queryByText('–')).toBeNull()
  expect(within(onions).queryByText('Lowest price')).toBeNull()
})

test('a live auction page says the lowest price and the end once', async () => {
  renderApp('/supplier/auctions/11', kartli, { 'GET /supplier/auctions/11': d.auction })
  await screen.findByText(/^Ends/)
  expect(screen.queryByText(d.auction.stateText)).toBeNull()
  expect(screen.getAllByText(/Sun 20 Dec, 20:00/)).toHaveLength(1)
})

test('the plan on the profile names each plan before its text (moved from Money in version 5)', async () => {
  renderApp('/supplier/profile', kartli, { ...common, 'GET /supplier/profile': d.ownProfile, 'GET /supplier/money': d.money })
  const free = await screen.findByText(/^: 0.00. 5 wins of 50.00/)
  expect(free.closest('li')!.textContent).toBe(`Free: ${d.terms.plans![0].text}`)
  expect(screen.getByText(/^: 49.00 per 30 days/).closest('li')!.textContent).toMatch(/^Pro: 49.00 per 30 days/)
})

test('/sell shows the open demand per area and category and the groups that found no bid, without prices', async () => {
  renderApp('/sell', visitor, common)
  const table = await screen.findByRole('region', { name: 'Demand per area and category' })
  within(table).getByText('No bid, last 30 days')
  const row = within(table).getByText('Fresh fruit and vegetables').closest('tr')!
  expect(row.textContent).toBe('Green HillFresh fruit and vegetables91421')
  expect(document.body.textContent).not.toMatch(/%|₾/)
})

test('"I cannot deliver" names the missed-order limit from the record, not a fixed number', async () => {
  const { user } = renderApp('/supplier/orders/31', kartli, {
    'GET /supplier/orders/31': d.acceptedPage,
    'GET /supplier/profile': { ...d.ownProfile, record: { ...d.ownProfile.record, thresholds: ['Missed: 1 in 60 days; 3 suspend you.'] } },
  })
  await user.click(await screen.findByRole('button', { name: 'I cannot deliver' }))
  const dialog = within(await screen.findByRole('dialog'))
  await dialog.findByText(/Missed: 1 in 60 days; 3 suspend you./)
  expect(dialog.queryByText(/2 missed orders in 90 days/)).toBeNull()
})

test('/sell on a phone lists the demand as lines, so households and groups without a bid are not cut off', async () => {
  renderApp('/sell', visitor, {
    ...common,
    'GET /sell/demand': {
      rows: [
        { area: 'Green Hill', category: 'freshProduce', groups: 3, households: 14, noBid: 3 },
        { area: 'Green Hill', category: 'baby', groups: 0, households: 0, noBid: 2 },
      ],
      noBidDays: 30,
    },
  })
  await screen.findByText('14 households in 3 open groups')
  screen.getByText('3 groups stopped without a bid in the last 30 days')
  screen.getByText('2 groups stopped without a bid in the last 30 days')
  expect(screen.queryByText(/0 households/)).toBeNull()
})

// ---- 7.2: a small group rides along with its trip, and the supplier is told ----

const tomatoes2 = { ...d.liveRows[1], groupId: 14, product: d.tomatoes, quantity: 2, households: 1 }
const potatoesTrip = { ...d.liveRows[0], trip: [{ groupId: 14, product: d.tomatoes, quantity: 2, state: 'auction' as const }] }
const tomatoesTrip = { ...tomatoes2, trip: [{ groupId: 11, product: d.potatoes, quantity: 120, state: 'auction' as const }] }

test('auctions of one trip stand together and each card names the rest of the trip (7.2)', async () => {
  renderApp('/supplier', kartli, { 'GET /supplier/auctions': { ...d.auctions, live: [potatoesTrip, d.liveRows[1], tomatoesTrip] } })
  // Version 5: a trip is a section with a line over its cards, not a box in a box.
  const trip = (await screen.findByText('One trip:')).closest('section')!
  expect(trip.textContent).toMatch(/Green Hill, delivery by Sat 26 Dec/)
  expect(within(trip).getAllByRole('link').map((x) => x.getAttribute('href'))).toEqual(['/supplier/auctions/11', '/supplier/auctions/14'])
  expect(within(trip).getByRole('link', { name: /^Tomatoes/ }).textContent).toMatch(/Same trip: Potatoes 120.kg/)
  expect(screen.getAllByText('One trip:')).toHaveLength(1) // Carrots ride alone
})

test('the auction page links the other auctions of its trip (7.2)', async () => {
  renderApp('/supplier/auctions/11', kartli, { 'GET /supplier/auctions/11': { ...d.auction, trip: potatoesTrip.trip } })
  const link = await screen.findByRole('link', { name: /^Tomatoes, 2.kg$/ })
  expect(link.getAttribute('href')).toBe('/supplier/auctions/14')
  screen.getByText(/Win them together and bring them in one delivery/)
})

test('/sell keeps the space between Commission and Plans (DESIGN.md 2)', async () => {
  renderApp('/sell', visitor, common)
  const plans = await screen.findByRole('heading', { name: 'Plans' })
  const commission = screen.getByRole('heading', { name: 'Commission' })
  const parent = plans.closest('section')!.parentElement!
  expect(commission.closest('section')!.parentElement).toBe(parent)
  expect(parent.className).toContain('space-y-8')
})
