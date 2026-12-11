import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, describe, expect, test, vi } from 'vitest'
import type { Forecast, SupplierMoney } from '../../src/api/types'
import { MAX_WINDOWS, windowProblem, windowsReady } from '../../src/components/supplier/ServiceWindows'
import { problem, renderApp } from '../app'
import * as d from './data'

// Version 5, supplier side and its public pages (PRODUCT.md S-1, S-6, S-9, S-10, M-12 to M-14, P-22, G-15). Made-up data.

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
})

const kartli = d.kartliSession
const common = { 'GET /areas': d.areas, 'GET /sell/terms': d.terms, 'GET /sell/demand': d.demand }

// ---- S-10: the forecast ----

const proForecast: Forecast = {
  pro: true,
  upsell: null,
  note: 'From subscriptions and the last 4 rounds. Households can still change them.',
  rows: [
    {
      product: d.potatoes,
      areaName: 'Green Hill',
      place: null,
      weeks: [
        { week: '2026-12-21', low: 40, high: 55, subscriptions: 9, inGroup: false, text: '40–55 kg, from 9 subscriptions' },
        { week: '2026-12-28', low: 35, high: 50, subscriptions: 8, inGroup: false, text: '35–50 kg, from 8 subscriptions' },
        { week: '2027-01-04', low: 30, high: 52, subscriptions: 8, inGroup: false, text: '30–52 kg, from 8 subscriptions' },
        { week: '2027-01-11', low: null, high: null, subscriptions: 2, inGroup: false, text: 'Too few households to show' },
      ],
    },
  ],
}
const freeForecast: Forecast = {
  pro: false,
  upsell: 'Pro shows 4 weeks with a range',
  note: proForecast.note,
  rows: [{ ...proForecast.rows[0], weeks: [{ week: '2026-12-21', low: null, high: 55, subscriptions: 9, inGroup: false, text: 'up to 55 kg next week' }] }],
}

const fewHouseholds = (week: string) => ({ week, low: null, high: null, subscriptions: 1, inGroup: false, text: 'A few households' })

describe('/supplier/forecast', () => {
  test('Pro shows each of the 4 weeks as a range with its sentence', async () => {
    renderApp('/supplier/forecast', kartli, { 'GET /supplier/forecast': proForecast })
    const weeks = await screen.findByRole('list', { name: 'Weeks ahead, in kg' })
    expect(within(weeks).getAllByRole('listitem')).toHaveLength(4)
    within(weeks).getByText('40–55 kg, from 9 subscriptions')
    within(weeks).getByText('Too few households to show')
    expect(screen.queryByText('Pro shows 4 weeks with a range')).toBeNull()
  })

  test('a row with no number in any week ("A few households") draws no bars and no made-up scale', async () => {
    const rows = [{ ...proForecast.rows[0], weeks: ['2026-12-21', '2026-12-28', '2027-01-04', '2027-01-11'].map(fewHouseholds) }]
    renderApp('/supplier/forecast', kartli, { 'GET /supplier/forecast': { ...proForecast, rows } })
    const weeks = await screen.findByRole('list', { name: 'Weeks ahead, in kg' })
    expect(within(weeks).getAllByText('A few households')).toHaveLength(4)
    expect(screen.queryByText('1 kg')).toBeNull()
    expect(weeks.querySelectorAll('.bg-well')).toHaveLength(0)
  })

  test('Free shows one number for next week and the way to Pro', async () => {
    renderApp('/supplier/forecast', kartli, { 'GET /supplier/forecast': freeForecast })
    await screen.findByText('up to 55 kg next week')
    expect(screen.queryByRole('list', { name: /Weeks ahead/ })).toBeNull()
    screen.getByText('Pro shows 4 weeks with a range')
    expect(screen.getByRole('link', { name: 'See Pro' }).getAttribute('href')).toBe('/supplier/profile#plan')
  })

  test('never names a household', async () => {
    renderApp('/supplier/forecast', kartli, { 'GET /supplier/forecast': proForecast })
    await screen.findByText('Potatoes')
    expect(document.body.textContent).not.toMatch(/Lomidze|Beridze|Giorgi|Nino|Tamar|household’s home/)
  })

  test('loading, empty, error and gone', async () => {
    let fail = true
    const { user, unmount } = renderApp('/supplier/forecast', kartli, {
      'GET /supplier/forecast': () => (fail ? problem(500, 'invalid', 'Broken.') : new Response(JSON.stringify({ ...proForecast, rows: [] }), { headers: { 'Content-Type': 'application/json' } })),
    })
    screen.getByText('Loading…')
    const again = await screen.findByRole('button', { name: 'Try again' })
    fail = false
    await user.click(again)
    await screen.findByText('Nothing to forecast yet')
    unmount()
    renderApp('/supplier/forecast', kartli, { 'GET /supplier/forecast': problem(404, 'notFound', 'Not found.') })
    await screen.findByText('This is not here, or not any more.')
  })
})

// ---- S-9.1: service windows ----

const w = (day: string, from: string, to: string) => ({ day, from, to, visits: 4 })

describe('service windows', () => {

  test('a window is at most 4 hours, ends after it starts and does not overlap', () => {
    expect(windowProblem(w('2026-12-19', '10:00', '14:00'), [])).toBe('')
    expect(windowProblem(w('2026-12-19', '10:00', '14:30'), [])).toBe('At most 4 hours')
    expect(windowProblem(w('2026-12-19', '14:00', '10:00'), [])).toBe('The end must be after the start.')
    expect(windowProblem(w('2026-12-19', '12:00', '15:00'), [w('2026-12-19', '10:00', '14:00')])).toBe('Windows must not overlap')
    expect(windowProblem(w('2026-12-20', '12:00', '15:00'), [w('2026-12-19', '10:00', '14:00')])).toBe('')
  })

  test('1 to 3 windows, each with its visits', () => {
    expect(MAX_WINDOWS).toBe(3)
    expect(windowsReady([])).toBe(false)
    expect(windowsReady([w('2026-12-19', '10:00', '14:00')])).toBe(true)
    expect(windowsReady([{ ...w('2026-12-19', '10:00', '14:00'), visits: null }])).toBe(false)
    expect(windowsReady([w('2026-12-19', '08:00', '10:00'), w('2026-12-19', '10:00', '12:00'), w('2026-12-19', '12:00', '14:00'), w('2026-12-19', '14:00', '16:00')])).toBe(false)
  })

  test('the bid form of a service asks for windows instead of a delivery day, and stops at 3', async () => {
    const page = { ...d.firstBid, product: d.boiler, form: { ...d.firstBid.form!, service: true } }
    const { user } = renderApp('/supplier/auctions/12', kartli, { 'GET /supplier/auctions/12': page })
    await screen.findByRole('group', { name: 'Visit windows' })
    expect(screen.queryByRole('group', { name: /Delivery day/ })).toBeNull()
    await user.click(screen.getByRole('button', { name: 'Add a window' }))
    await user.click(screen.getByRole('button', { name: 'Add a window' }))
    screen.getByText('3 windows is the most.')
    expect(screen.queryByRole('button', { name: 'Add a window' })).toBeNull()
  })
})

// ---- M-13: a captain drop ----

describe('captain drop', () => {
  test('the delivery list has one stop for the captain with each flat, never a neighbour’s name', async () => {
    renderApp('/supplier/deliveries', kartli, { 'GET /supplier/drops': d.drops })
    const stop = (await screen.findByText('Captain: 14 Vine Street, 3 households, 14 kg')).closest('li')!
    within(stop).getByText('Eka Beridze')
    within(stop).getByText(/^Flat 5:/)
    within(stop).getByText(/^Flat 9:/)
    within(stop).getByText('To the captain’s door', { exact: false })
    expect(stop.textContent).not.toMatch(/my building/)
  })

  test('a second "Nobody at home" at the captain says the neighbours are refunded by Ertad, not "no refund"', async () => {
    const drops = { ...d.drops, drops: d.drops.drops.map((x) => (x.dropId === 605 ? { ...x, orders: x.orders.map((o) => ({ ...o, state: 'nobodyHome' as const, secondTry: true })) } : x)) }
    const { user } = renderApp('/supplier/deliveries', kartli, { 'GET /supplier/drops': drops })
    const stop = (await screen.findByText('Captain: 14 Vine Street, 3 households, 14 kg')).closest('li')!
    await user.click(within(stop).getAllByRole('button', { name: 'Nobody at home' })[0])
    const dialog = within(await screen.findByRole('dialog'))
    dialog.getByText(/neighbours get their money back from Ertad/)
    expect(dialog.queryByText(/no refund/)).toBeNull()
  })

  test('"Nobody at home" stands once for the captain drop and counts for every flat; "without code" per flat names the flat', async () => {
    const { user, calls } = renderApp('/supplier/deliveries', kartli, {
      'GET /supplier/drops': d.drops,
      'POST /supplier/deliveries/150/nobody-home': {},
    })
    const stop = (await screen.findByText('Captain: 14 Vine Street, 3 households, 14 kg')).closest('li')!
    expect(within(stop).getAllByRole('button', { name: 'Nobody at home' })).toHaveLength(1)
    await user.click(within(stop).getAllByRole('button', { name: 'Handed over without code' })[0])
    const without = within(await screen.findByRole('dialog'))
    without.getByText(/flat 5/)
    without.getByText(/The captain is told, and the flat is asked to confirm/)
    await user.click(without.getByRole('button', { name: 'Back' }))
    await user.click(within(stop).getByRole('button', { name: 'Nobody at home' }))
    const nobody = within(await screen.findByRole('dialog'))
    nobody.getByText(/all 3 flats/)
    nobody.getByText(/This counts for every flat of the drop/)
    await user.click(nobody.getByRole('button', { name: 'Nobody was at home' }))
    await waitFor(() => expect(calls.some((x) => x.method === 'POST' && x.path === '/supplier/deliveries/150/nobody-home')).toBe(true))
  })

  test('the handover ticks per flat and the large print groups by flat', async () => {
    const { user, calls } = renderApp('/supplier/handover?code=731552', kartli, {
      'GET /supplier/codes/731552': d.captainHit,
      'POST /supplier/drops/605/handover': { text: 'You confirmed 3 orders for the captain.', left: { ...d.captainHit, dropId: 606, orders: [d.captainHit.orders[1]] } },
    })
    await user.click(await screen.findByRole('button', { name: 'Find the delivery' }))
    await screen.findByText('Captain: Eka Beridze')
    // each flat is a group, so a screen reader hears the flat with its amount fields too
    within(screen.getByRole('group', { name: 'Flat 5' })).getByLabelText('Flat 5: Onions, 2 kg')
    const five = screen.getByLabelText('Flat 5: Apples, 4 kg') as HTMLInputElement
    expect(five.checked).toBe(false)
    await user.click(five)
    await user.click(screen.getByLabelText('Flat 7: Apples, 6 kg'))
    await user.click(screen.getByRole('button', { name: 'Show the captain' }))
    const list = screen.getByRole('list', { name: 'You confirm' })
    expect(within(list).getAllByRole('listitem').map((x) => x.textContent!.replace(/\s/g, ' '))).toEqual(['Flat 5Apples 4 kg', 'Flat 7Apples 6 kg'])
    // two flats can both have apples, so what is left names its flat
    screen.getByText(/Not in this handover: Flat 5: onions 2 kg\./)
    await user.click(screen.getByRole('button', { name: 'Confirm the handover' }))
    await screen.findByText('You confirmed 3 orders for the captain.')
    screen.getByText(/^Flat 5: onions 2 kg: Sat 19 Dec, to the captain’s door/)
    screen.getByText(/^The captain got a new code for these\./)
    // the handover screen is gone: focus lands on the result, not on the page top
    expect(document.activeElement?.textContent).toMatch(/^Handed over/)
    expect(calls.find((x) => x.path === '/supplier/drops/605/handover')?.body).toEqual({ code: '731552', items: [{ orderId: 150, delivered: 4 }, { orderId: 151, delivered: 6 }] })
  })
})

test('v5.2: a captain drop lists flat 5 before flat 12 and names each flat once', async () => {
  const hit = { ...d.captainHit, orders: [{ ...d.captainHit.orders[2], orderId: 160, flat: 'flat 12' }, ...d.captainHit.orders] }
  const { user } = renderApp('/supplier/handover?code=731552', kartli, { 'GET /supplier/codes/731552': hit })
  await user.click(await screen.findByRole('button', { name: 'Find the delivery' }))
  await screen.findByText('Captain: Eka Beridze')
  const heads = screen.getAllByText(/^Flat \d+$/).map((x) => x.textContent)
  expect(heads).toEqual(['Flat 5', 'Flat 7', 'Flat 12'])
  // The box keeps the flat for a screen reader, but on screen the flat stands once, above its rows.
  const box = screen.getByLabelText('Flat 12: Apples, 6 kg').closest('label')!
  const shown = [...box.querySelectorAll('*')].filter((x) => x.classList.contains('sr-only')).map((x) => x.textContent)
  expect(shown).toEqual(['Flat 12: '])
})

test('the captain’s "I was at home" is one problem for its flats, and accepting says the money goes to Ertad, not to a household', async () => {
  const row = {
    ...d.problems[0],
    id: 77,
    kind: 'wasAtHome' as const,
    household: 'The building’s captain',
    refundIfAccepted: 17.04,
    canOfferPart: false,
    captainDrop: {
      day: '2026-12-13',
      flats: [3, 5, 12].map((n, i) => ({ orderId: 270 + i, flat: i === 0 ? `flat ${n}` : String(n), product: 'Milk', amount: 2, unit: 'l' as const, toErtad: 5.68 })),
      acceptText: 'Your neighbours were refunded by Ertad already. If you accept, 17.04 of your payout goes to Ertad; nobody gets money back.',
    },
  }
  const { user, calls } = renderApp('/supplier/problems', kartli, {
    'GET /supplier/problems': { ...d.problemsPage, rows: [row] },
    'POST /supplier/problems/77/answer': { ...row, state: 'accepted', canAnswer: false },
  })
  const flats = await screen.findByRole('list', { name: 'Flats of this drop' })
  expect(within(flats).getAllByRole('listitem')).toHaveLength(3)
  within(flats).getByText('Flat 5')
  within(flats).getByText('flat 3')
  within(flats).getAllByText(/5.68.₾ to Ertad/)
  screen.getByText(/^Captain drop of .*13 Dec: “I was at home”$/)
  expect(document.body.textContent).not.toMatch(/The household gets/)
  screen.getByText(/17.04.₾ if you accept/)
  await user.click(screen.getByRole('button', { name: 'Accept' }))
  const dialog = within(await screen.findByRole('dialog'))
  dialog.getByText(/nobody gets money back/)
  expect(dialog.queryByText(/The household gets/)).toBeNull()
  await user.click(dialog.getByRole('button', { name: /to Ertad/ }))
  await waitFor(() => expect(calls.some((x) => x.method === 'POST' && x.path === '/supplier/problems/77/answer')).toBe(true))
})

const dropFlat = (orderId: number, flat: string, product: string, amount: number, unit: 'l' | 'kg') => ({ orderId, flat, product, amount, unit, toErtad: 4 })

test('v5.2: the captain’s "I was at home" names a flat with two orders once', async () => {
  const row = {
    ...d.problems[0],
    id: 78,
    kind: 'wasAtHome' as const,
    household: 'The building’s captain (2 flats)',
    captainDrop: {
      day: '2026-12-22',
      flats: [dropFlat(1, '5', 'Milk', 2, 'l'), dropFlat(2, '5', 'Yoghurt', 1, 'kg'), dropFlat(3, '12', 'Milk', 2, 'l')],
      acceptText: 'You agree the captain was at home.',
    },
  }
  renderApp('/supplier/problems', kartli, { 'GET /supplier/problems': { ...d.problemsPage, rows: [row] } })
  const flats = await screen.findByRole('list', { name: 'Flats of this drop' })
  const items = within(flats).getAllByRole('listitem')
  expect(items.map((x) => x.firstElementChild!.textContent)).toEqual(['Flat 5', 'Flat 12'])
  within(items[0]).getByText('Milk, 2 l')
  within(items[0]).getByText('Yoghurt, 1 kg')
  expect(within(flats).getAllByText(/^Flat 5/)).toHaveLength(1)
})

// ---- M-12, M-14: who pays ----

test('a business order shows whom to invoice, and a payer’s order only "Paid from abroad"', async () => {
  renderApp('/supplier/deliveries', kartli, { 'GET /supplier/drops': d.drops })
  await screen.findByText('Issue your invoice to: Corner Cafe, ID 400000001')
  expect(screen.getAllByText('Paid from abroad').length).toBeGreaterThan(0)
  expect(document.body.textContent).not.toMatch(/Dato/)
})

// ---- P-22: early payout ----

describe('early payout', () => {
  test('the fee is shown before switching on, and switching on asks first', async () => {
    const { user, calls } = renderApp('/supplier/money', kartli, {
      ...common,
      'GET /supplier/money': d.money,
      'POST /supplier/early-payout': { ...d.money, early: { ...d.money.early, on: true } },
    })
    const early = (await screen.findByRole('heading', { name: 'Early payout' })).closest('section')!
    within(early).getByText(d.money.early!.text)
    const sw = within(early).getByRole('switch', { name: 'Pay me early' })
    expect(sw.getAttribute('aria-checked')).toBe('false')
    await user.click(sw)
    const dialog = await screen.findByRole('dialog', { name: 'Switch on early payout?' })
    within(dialog).getByText(d.money.early!.text)
    expect(calls.some((x) => x.path === '/supplier/early-payout')).toBe(false)
    await user.click(within(dialog).getByRole('button', { name: 'Switch it on' }))
    await waitFor(() => expect(calls.find((x) => x.path === '/supplier/early-payout')?.body).toEqual({ on: true }))
  })

  test('not allowed: the switch rests and the reason is given', async () => {
    const money: SupplierMoney = { ...d.money, early: { ...d.money.early!, allowed: false, why: '3 of 5 delivered supplier orders so far' } }
    renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': money })
    await screen.findByText('Not available yet: 3 of 5 delivered supplier orders so far.')
    expect((screen.getByRole('switch', { name: 'Pay me early' }) as HTMLButtonElement).disabled).toBe(true)
    expect(screen.queryByText(d.money.early!.text)).toBeNull()
  })

  test('an order the cover rule keeps back says so on its line', async () => {
    const cover = 'Paid at the normal time: not enough other orders held to cover early payouts.'
    const day = d.money.coming[0]
    const money: SupplierMoney = { ...d.money, early: { ...d.money.early!, on: true }, coming: [{ ...day, orders: [{ ...day.orders[0], earlyText: cover }] }] }
    renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': money })
    await screen.findByText(cover)
  })

  test('an order paid early is marked until it settles, and a refund after it is explained while on', async () => {
    const text = 'Sat 19 Dec, 20:00: 4.67 ₾ paid early. 1.08 ₾ less the fee at the normal time.'
    const day = d.money.coming[0]
    const early = { amount: 4.67, fee: 0.09, rest: null, settledAt: null, text }
    const money: SupplierMoney = { ...d.money, early: { ...d.money.early!, on: true }, coming: [{ ...day, orders: [{ ...day.orders[0], early }] }] }
    renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': money })
    const coming = (await screen.findByRole('heading', { name: 'Coming payouts' })).closest('section')!
    within(coming).getByText(text)
    within(coming).getByText('Paid early')
    screen.getByText(/A refund after an early payout reaches the household in full at once/)
  })

  test('a settled early order is no longer marked "Paid early"', async () => {
    const paid = d.money.paidDays![0]
    const early = { amount: 3.34, fee: 0.06, rest: 0.78, settledAt: '2026-12-14T16:00:00Z', text: 'Paid early 3.34 ₾; 0.78 ₾ on Mon 14 Dec (fee 0.06 ₾).' }
    const money: SupplierMoney = { ...d.money, paidDays: [{ ...paid, orders: [{ ...paid.orders[0], early }] }] }
    renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': money })
    await screen.findByText(early.text)
    expect(screen.queryByText('Paid early')).toBeNull()
  })
})

// ---- S-6, G-14: Money ----

describe('Money', () => {
  test('the next payout leads in one large number with ₾', async () => {
    renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': d.money })
    const next = await screen.findByRole('region', { name: 'Next payout' })
    expect(within(next).getByText(/^5.84.₾$/).className).toContain('text-[2.5rem]')
  })

  test('paid out by payout day, and every order with its card disputes column', async () => {
    const disputed = { ...d.money.orders[0], disputes: 2.5 }
    renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': { ...d.money, orders: [disputed, ...d.money.orders.slice(1)] } })
    const paid = (await screen.findByRole('heading', { name: 'Paid out' })).closest('section')!
    expect(within(paid).getAllByText(/orders?: show$/).length).toBe(d.money.paidDays!.length)
    const table = screen.getByRole('region', { name: 'Every order of these days' })
    within(table).getByRole('columnheader', { name: 'Card disputes' })
    within(table).getByText(/^2.50.₾$/)
  })

  test('a paid-out day is what that night sent: its early lines and what it covered are said under it', async () => {
    const paid = d.money.paidDays![0]
    const money: SupplierMoney = { ...d.money, paidDays: [{ ...paid, total: 56.84, early: 53.27, covered: 0 }, { ...paid, day: '2026-12-11', total: 0, early: 0, covered: 2.1 }], paidOutTotal: 56.84 }
    renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': money })
    const section = (await screen.findByRole('heading', { name: 'Paid out' })).closest('section')!
    within(section).getByText(/^56.84.₾$/, { selector: 'summary span' })
    within(section).getByText(/Of it 53.27.₾ paid early/)
    within(section).getByText(/Before it was sent, 2.10.₾ covered what you owed/)
  })

  test('"What you owe" states what is still owed once part of it is covered', async () => {
    const owed = [{ at: '2026-12-10T16:00:00Z', kind: 'earlySettle' as const, amount: 16.93, covered: 2.1, text: 'Early payout settled, Milk, Wed 9 Dec: −16.93' }]
    renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': { ...d.money, owed } })
    const section = (await screen.findByRole('heading', { name: 'What you owe' })).closest('section')!
    within(section).getByText(/^14.83.₾ still owed$/)
    within(section).getByText(/16.93.₾, covered so far 2.10.₾/)
  })

  test('an early settlement owed shows "Pay now" once it stops bidding', async () => {
    const debt = { chargeId: 8, amount: 2.3, since: '2026-11-10T16:00:00Z', text: 'Early payout settled, Potatoes: −2.30 ₾. Pay it to bid again.' }
    const { user, address } = renderApp('/supplier/money', kartli, {
      ...common,
      'GET /supplier/money': { ...d.money, debt },
      'POST /supplier/debts/8/pay': { checkoutPath: '/test-pay/debt8' },
      'GET /test-provider/checkouts/debt8': null,
    })
    await user.click(await screen.findByRole('button', { name: 'Pay now' }))
    await waitFor(() => expect(address()).toBe('/test-pay/debt8'))
  })
})

// ---- S-1.3: sign-up terms ----

test('the sign-up terms include early payout and "No direct deals"', async () => {
  const { user } = renderApp('/sell/sign-up', { ...kartli, user: null, supplier: null }, common)
  await user.type(await screen.findByLabelText('Company name'), 'New Farm')
  await user.type(screen.getByLabelText('Contact person'), 'Ana')
  await user.type(screen.getByLabelText('Phone'), '+995 555 1')
  await user.type(screen.getByLabelText('Email'), 'farm@example.invalid')
  await user.click(screen.getByLabelText('Fresh fruit and vegetables'))
  await user.click(await screen.findByLabelText('Green Hill'))
  await user.click(screen.getByLabelText(/^To the door/))
  await user.type(screen.getByLabelText('Identification code'), '000999888')
  await user.type(screen.getByLabelText('Password'), 'long enough password')
  await user.click(screen.getByRole('button', { name: 'See the terms' }))
  await screen.findByText(d.terms.noDirectDeals!)
  screen.getByText(d.terms.earlyText!)
})

test('/sell lists the categories of the session, services as visits', async () => {
  renderApp('/sell', { ...kartli, user: null, supplier: null }, common)
  await screen.findByText(/Home services \(visits by building or street\)/)
})

// ---- G-15: no fixed hours in the supplier and admin files ----

test('no "24 hours" or "48 hours" literal in the supplier and admin files', () => {
  const root = join(__dirname, '../../src')
  const mine = ['pages/supplier', 'pages/admin', 'components/supplier', 'components/admin', 'layouts/SupplierShell.tsx', 'layouts/AdminShell.tsx', 'api/supplier.ts', 'api/admin.ts', 'pages/public/SellPage.tsx', 'pages/public/SellSignUpPage.tsx', 'pages/public/SupplierProfilePage.tsx']
  const files = mine.flatMap((p) => {
    const full = join(root, p)
    return statSync(full).isDirectory() ? readdirSync(full).map((f) => join(full, f)) : [full]
  })
  const found = files.filter((f) => /\b(24|48) hours\b/.test(readFileSync(f, 'utf8')))
  expect(found).toEqual([])
})

test('money on the supplier pages carries ₾', async () => {
  renderApp('/supplier/money', kartli, { ...common, 'GET /supplier/money': d.money })
  const coming = (await screen.findByRole('heading', { name: 'Coming payouts' })).closest('section')!
  for (const amount of within(coming).getAllByText(/^\d[\d,]*\.\d\d/)) expect(amount.textContent).toMatch(/^[\d,]+\.\d\d\s₾/)
})

const done = (id: number, deliveryDay: string) => ({ ...d.pastOrder, id, deliveryDay, status: { tone: 'neutral' as const, text: 'Done.' } })

test('G-14: past orders fold by month, the newest open, and a plain “Done.” is not repeated under Past', async () => {
  renderApp('/supplier/orders', kartli, {
    'GET /supplier/orders': { ...d.orders, toAccept: [], active: [], past: [d.passedOnOrder, done(91, '2026-11-29'), done(92, '2026-11-15'), done(93, '2026-10-04')] },
  })
  const december = (await screen.findByText('December 2026')).closest('details')!
  expect(december.open).toBe(true)
  const november = screen.getByText('November 2026').closest('details')!
  expect(november.open).toBe(false)
  expect(november.querySelectorAll('li')).toHaveLength(2)
  expect(screen.queryByText('Done.')).toBeNull()
  // Another end is still said.
  screen.getByText(d.passedOnOrder.status.text)
})
