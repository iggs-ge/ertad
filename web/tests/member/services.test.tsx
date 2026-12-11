import { screen, waitFor, within } from '@testing-library/react'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { expect, test } from 'vitest'
import type { OrderPage, Session, SupplierOrderPage } from '../../src/api/types'
import { problem, renderApp, sessions } from '../app'
import { household, orderPages } from './data'
import { group, saved } from './fixtures'

// Owner feature 2: services per building or street with a visit window (PRODUCT S-9, TECHNICAL 8.11). All data made up.

const supplierSession: Session = JSON.parse(readFileSync(resolve('../tests/fixtures/session-supplier.json'), 'utf8'))
const window = { index: 0, day: '2026-12-19', from: '10:00', to: '14:00', visits: 6, left: 2, text: 'Sat 19 Dec, 10:00–14:00' }

const visitOrder = (more: Partial<OrderPage> = {}): OrderPage => {
  const base = orderPages()[0]
  return {
    ...base,
    product: { ...base.product, name: 'Boiler service', unit: 'visit', smallest: 1, most: 1, kind: 'service', groupsBy: 'building' },
    amount: 1,
    state: 'ordered',
    code: '482913',
    delivery: base.delivery && { ...base.delivery, way: 'visit', text: 'Sat 19 Dec, 10:00–14:00', point: null },
    visit: { window, worker: null, text: 'Have your code ready: the worker asks for it before starting.' },
    reportKinds: ['noOneCame', 'notFinished', 'doneBadly'],
    ...more,
  }
}

test('S-9, 12.2: joining a service without street and number opens the address in place, saves it, then joins', async () => {
  let refusedOnce = false
  const home = { ...household(), address: null, addressText: null }
  const { user, calls } = renderApp('/g/catfood?join=1', sessions.member, {
    'GET /groups/catfood': group('catfood', { suggestedAmount: 2 }),
    'GET /member/household': home,
    'PUT /member/household': { ...home, address: { street: 'Vine Street', number: '14', flat: '3' } },
    'POST /member/groups/catfood/join': () => {
      if (refusedOnce) return saved('You want 1 visit of Boiler service.')
      refusedOnce = true
      return problem(409, 'addressNeeded', 'Add your street, number and flat first.')
    },
  })
  const dialog = await screen.findByRole('dialog')
  await user.click(await within(dialog).findByRole('button', { name: /^Join for/ }))
  await within(dialog).findByText('Where should the worker come?')
  // Said once, in the address part; not again as an error above Join.
  expect(within(dialog).getAllByText(/Add your street, number and flat first\./)).toHaveLength(1)
  await user.type(within(dialog).getByLabelText(/^Street/), 'Vine Street')
  await user.type(within(dialog).getByLabelText(/^Number/), '14')
  await user.type(within(dialog).getByLabelText(/^Flat/), '3')
  await user.click(within(dialog).getByRole('button', { name: 'Save and go on' }))
  await waitFor(() => expect(calls.filter((x) => x.path.endsWith('/join'))).toHaveLength(2))
  const put = calls.find((x) => x.method === 'PUT' && x.path === '/member/household')!.body as Record<string, unknown>
  // Everything else of the household stays as it was.
  expect(put).toMatchObject({ name: home.name, people: home.people, prefers: home.prefers, address: { street: 'Vine Street', number: '14', flat: '3' } })
})

test('S-9.3: a visit shows the code for the worker, the window and what to have ready; the worker’s name once named', async () => {
  const order = visitOrder()
  renderApp(`/orders/${order.id}`, sessions.member, { [`GET /member/orders/${order.id}`]: order })
  await screen.findByText('482 913')
  screen.getByText('Your visit code')
  screen.getByText('Give it to the worker before the work starts.')
  screen.getByRole('heading', { name: 'Visit' })
  screen.getByText('Have your code ready: the worker asks for it before starting.')
  // Before the worker is named, the server's sentence says when the name comes; the web adds nothing.
  expect(screen.queryByText(/comes for the work/)).toBeNull()
  // One visit per drop: no "One code for all your … orders".
  expect(screen.queryByText(/One code for all your/)).toBeNull()
})

test('S-9.2: a named worker is said once, also when the server’s sentence names it', async () => {
  const text = 'Giorgi from Warm Home Service comes Sat 19 Dec, 10:00–14:00.'
  const order = visitOrder({ visit: { window, worker: 'Giorgi', text } })
  renderApp(`/orders/${order.id}`, sessions.member, { [`GET /member/orders/${order.id}`]: order })
  await screen.findByText(text)
  expect(screen.queryByText('Giorgi comes for the work.')).toBeNull()
  expect(screen.queryByText(/first name here the day before/)).toBeNull()
})

test('S-9.3, S-9.4: after "Arrived without code" the household answers "No one came", which concerns the whole visit', async () => {
  const order = visitOrder({ state: 'handedOver', code: null, canGotIt: true, canReport: true, reportKinds: ['noOneCame', 'notFinished', 'doneBadly'] })
  const { user } = renderApp(`/orders/${order.id}`, sessions.member, { [`GET /member/orders/${order.id}`]: order })
  await screen.findByRole('button', { name: 'Yes, the worker came' })
  await user.click(screen.getByRole('button', { name: 'No one came' }))
  const dialog = await screen.findByRole('dialog')
  within(dialog).getByText(/This concerns all of it: 1.visit/)
  expect(within(dialog).queryByLabelText(/How much of it/)).toBeNull()
  // Only the kind of the button; the other service kinds are under "Report a problem".
  expect(within(dialog).queryByText('The work is not finished')).toBeNull()
})

test('S-9.1: a service group won says who does the work and when, not a delivery way', async () => {
  const base = group('catfood')
  const winner = { supplier: { id: 7, name: 'Warm Home Service (made up)', rating: 4.6, ratings: 6, isNew: false }, deliveryDay: '2026-12-19', ways: ['visit' as const], window: { from: '10:00', to: '14:00' }, point: null }
  renderApp('/g/catfood', sessions.member, {
    'GET /groups/catfood': {
      ...base,
      product: { ...base.product, name: 'Boiler service', unit: 'visit', kind: 'service', groupsBy: 'building' },
      place: '14 Vine Street',
      windows: 'Visit on Sat 19 Dec, 10:00–14:00',
      winner,
    },
  })
  await screen.findByRole('heading', { name: 'Visit' })
  screen.getByText(/^Done by .*\.$/)
  // The windows stand once, in the chip at the top.
  expect(screen.getAllByText('Visit on Sat 19 Dec, 10:00–14:00')).toHaveLength(1)
  expect(screen.queryByRole('heading', { name: 'Delivery' })).toBeNull()
  expect(screen.queryByText(/^Pickup/)).toBeNull()
})

test('the server’s visit order: the window leads the Visit part, the worker is said once, the code is for the worker', async () => {
  const order: OrderPage = JSON.parse(readFileSync(resolve('../tests/fixtures/order-page-service.json'), 'utf8'))
  renderApp(`/orders/${order.id}`, sessions.member, { [`GET /member/orders/${order.id}`]: order })
  await screen.findByText('Your visit code')
  const visit = screen.getByRole('heading', { name: 'Visit' }).closest('section')!
  expect(within(visit).getByText(order.visit!.window.text).className).toMatch(/font-semibold/)
  within(visit).getByText(order.visit!.text)
  expect(within(visit).queryByText(/comes for the work/)).toBeNull()
})

test('S-9: a door household without phone is asked its phone with the address, because the door needs both', async () => {
  const home = { ...household(), address: null, addressText: null, phone: null, prefers: 'door' as const }
  const { user, calls } = renderApp('/g/catfood?join=1', sessions.member, {
    'GET /groups/catfood': group('catfood', { suggestedAmount: 2 }),
    'GET /member/household': home,
    'PUT /member/household': { ...home, phone: '555 123 456', address: { street: 'Oak Street', number: '5', flat: null } },
    'POST /member/groups/catfood/join': problem(409, 'addressNeeded', 'Add your street, number and flat first.'),
  })
  const dialog = await screen.findByRole('dialog')
  await user.click(await within(dialog).findByRole('button', { name: /^Join for/ }))
  await within(dialog).findByText('Where should the worker come?')
  // Never greyed out: a try with nothing written says so at the fields and sends nothing.
  await user.click(within(dialog).getByRole('button', { name: 'Save and go on' }))
  expect(within(dialog).getAllByText('Write it here.')).toHaveLength(3)
  expect(calls.some((x) => x.method === 'PUT')).toBe(false)
  await user.type(within(dialog).getByLabelText(/^Street/), 'Oak Street')
  await user.type(within(dialog).getByLabelText(/^Number/), '5')
  await user.type(within(dialog).getByLabelText(/^Phone/), '555 123 456')
  await user.click(within(dialog).getByRole('button', { name: 'Save and go on' }))
  await waitFor(() => expect(calls.some((x) => x.method === 'PUT')).toBe(true))
  expect(calls.find((x) => x.method === 'PUT')!.body).toMatchObject({ phone: '555 123 456', prefers: 'door', address: { street: 'Oak Street', number: '5', flat: null } })
})

test('S-9.4: once "No one came" is reported, the button is not offered again; "Yes, the worker came" stays', async () => {
  const order = visitOrder({ state: 'handedOver', code: null, canGotIt: true, canReport: true, reportKinds: ['notFinished', 'doneBadly'] })
  renderApp(`/orders/${order.id}`, sessions.member, { [`GET /member/orders/${order.id}`]: order })
  await screen.findByRole('button', { name: 'Yes, the worker came' })
  expect(screen.queryByRole('button', { name: 'No one came' })).toBeNull()
})

test('S-9.2: the supplier’s visit row says the state of the worker; the button says the action', async () => {
  const page: SupplierOrderPage = JSON.parse(readFileSync(resolve('../tests/fixtures/supplier-order-page-service.json'), 'utf8'))
  const row = page.deliveries[1]
  const late = { ...page, deliveries: [{ ...row, worker: null, workerUntil: null, can: { ...row.can, nameWorker: true } }] }
  renderApp(`/supplier/orders/${page.id}`, supplierSession, { [`GET /supplier/orders/${page.id}`]: late })
  await screen.findByText('No worker named yet')
  expect(screen.getAllByText('Name the worker')).toHaveLength(1)
})

test('S-9.2: a visit that started or ended keeps the worker’s name as history, with no button (the server refuses it)', async () => {
  const page: SupplierOrderPage = JSON.parse(readFileSync(resolve('../tests/fixtures/supplier-order-page-service.json'), 'utf8'))
  const row = page.deliveries[0]
  const done = {
    ...page,
    deliveries: [
      { ...row, orderId: 901, state: 'confirmed' as const, worker: 'Nika', workerUntil: null, can: { ...row.can, nameWorker: false } },
      { ...row, orderId: 902, state: 'notCollected' as const, worker: null, workerUntil: null, can: { ...row.can, nameWorker: false } },
    ],
  }
  renderApp(`/supplier/orders/${page.id}`, supplierSession, { [`GET /supplier/orders/${page.id}`]: done })
  await screen.findByText('Worker: Nika')
  expect(screen.queryByText('No worker named yet')).toBeNull()
  expect(screen.queryByRole('button', { name: /Name the worker|^Change$/ })).toBeNull()
})

test('8.11: before a time is chosen, /pay does not name the winner’s first day (it may be full)', async () => {
  const page = JSON.parse(readFileSync(resolve('../tests/fixtures/pay-service.json'), 'utf8'))
  const item = page.items[0]
  const full = { ...window, index: 0, left: 0, text: 'Sat 19 Dec, 10:00–14:00' }
  const free = { ...window, index: 1, day: '2026-12-20', left: 3, text: 'Sun 20 Dec, 10:00–14:00' }
  const asked = { ...item, answer: 'asked', canPay: true, canNo: true, deliveryDay: '2026-12-19', windows: [full, free], chosenWindow: null }
  const { user } = renderApp('/pay', sessions.member, { 'GET /member/pay': { ...page, items: [asked], toPayTotal: asked.total } })
  await screen.findByText(/Visit at a time you choose below/)
  expect(screen.queryByText(/Visit Sat 19 Dec/)).toBeNull()
  await user.click(screen.getByRole('radio', { name: /Sun 20 Dec/ }))
  await screen.findByText(/Visit Sun 20 Dec, 10:00–14:00/)
})

test('S-9, 8.11: "Change the time" on My list chooses another time in place; a full one cannot be chosen', async () => {
  const lists = JSON.parse(readFileSync(resolve('../tests/fixtures/wish-lists-service.json'), 'utf8'))
  const wish = lists.active[0]
  const booked = { ...window, index: 0, left: 0, text: 'Sat 19 Dec, 10:00–14:00' }
  const free = { ...window, index: 1, day: '2026-12-20', left: 3, text: 'Sun 20 Dec, 10:00–14:00' }
  const full = { ...window, index: 2, day: '2026-12-20', from: '15:00', to: '18:00', left: 0, text: 'Sun 20 Dec, 15:00–18:00' }
  const yes = { ...wish, window: booked, windows: [booked, free, full], can: { ...wish.can, changeWindow: true } }
  const { user, calls } = renderApp('/list', sessions.member, {
    'GET /member/wishes': { needAnswer: [], active: [yes], ended: [] },
    [`POST /member/wishes/${wish.id}/window`]: { ...yes, window: free },
  })
  await user.click(await screen.findByRole('button', { name: /^Change the time/ }))
  const dialog = await screen.findByRole('dialog')
  expect((within(dialog).getByRole('radio', { name: /Sun 20 Dec, 15:00–18:00/ }) as HTMLInputElement).disabled).toBe(true)
  expect((within(dialog).getByRole('radio', { name: /Sat 19 Dec/ }) as HTMLInputElement).checked).toBe(true)
  await user.click(within(dialog).getByRole('radio', { name: /Sun 20 Dec, 10:00–14:00/ }))
  await user.click(within(dialog).getByRole('button', { name: 'Move the visit' }))
  await waitFor(() => expect(calls.some((x) => x.method === 'POST' && x.path.endsWith('/window'))).toBe(true))
  expect(calls.find((x) => x.path.endsWith('/window'))!.body).toEqual({ index: 1 })
  expect(screen.queryByRole('link', { name: 'See the times' })).toBeNull()
})

test('a decided problem says the rule and the money once, also when the server writes them as the last step', async () => {
  const rule = 'Decided by the rule: you had 0 refunded disputes in 90 days, so what you claimed is refunded: 57.00. 57.00 refunded to your card.'
  const order = visitOrder({
    state: 'refunded',
    code: null,
    problems: [
      {
        id: 3,
        kind: 'doneBadly',
        quantity: 1,
        text: 'Made-up demo text.',
        state: 'decided',
        steps: ['You reported 1 visit. The supplier answers by Sun 20 Dec, 11:04.', rule],
        refund: 57,
        part: null,
        decision: rule,
        byTime: false,
      },
    ],
  })
  renderApp(`/orders/${order.id}`, sessions.member, { [`GET /member/orders/${order.id}`]: order })
  expect(await screen.findAllByText(/Decided by the rule/)).toHaveLength(1)
  expect(screen.queryByText(/back to your test card/)).toBeNull()
})

test('8.11: a supplier of service categories only needs neither door nor pickup; goods still need one way', async () => {
  const { profileProblem, visitsOnly, emptyProfile } = await import('../../src/components/supplier/ProfileFields')
  const list = [
    { key: 'homeServices', name: 'Home services', kind: 'service' as const, drawing: 'service' },
    { key: 'foodBasics', name: 'Food basics', kind: 'goods' as const, drawing: 'bread' },
  ] as Session['categories']
  const services = { ...emptyProfile, categories: ['homeServices'], areaIds: [1] }
  expect(visitsOnly(services, list)).toBe(true)
  expect(profileProblem(services, list)).toBe('')
  expect(profileProblem({ ...services, categories: ['homeServices', 'foodBasics'] }, list)).toBe('Deliver to the door, or add a pickup point.')
})

test('8.11, DECISIONS web #1: on /pay the booked time reads "Booked now", never "Full"; another full time is shown but cannot be chosen', async () => {
  const page = JSON.parse(readFileSync(resolve('../tests/fixtures/pay-service.json'), 'utf8'))
  const item = page.items[0]
  const booked = { ...window, index: 0, left: 0, text: 'Sat 19 Dec, 10:00–14:00' }
  const free = { ...window, index: 1, day: '2026-12-20', left: 3, text: 'Sun 20 Dec, 10:00–14:00' }
  const full = { ...window, index: 2, day: '2026-12-20', from: '15:00', to: '18:00', left: 0, text: 'Sun 20 Dec, 15:00–18:00' }
  const yes = { ...item, answer: 'yes', canPay: false, canNo: true, windows: [booked, free, full], chosenWindow: booked }
  renderApp('/pay', sessions.member, { 'GET /member/pay': { ...page, items: [yes] } })
  const own = (await screen.findByRole('radio', { name: /Sat 19 Dec/ })) as HTMLInputElement
  expect(own.checked).toBe(true)
  expect(own.disabled).toBe(false)
  expect(screen.queryByText('Booked now')).not.toBeNull()
  expect((screen.getByRole('radio', { name: /Sun 20 Dec, 15:00–18:00/ }) as HTMLInputElement).disabled).toBe(true)
  expect(screen.getAllByText('Full')).toHaveLength(1)
})

test('S-9.1: the own service bid shows its windows, and lowering it starts from them instead of an empty window', async () => {
  const auction = JSON.parse(readFileSync(resolve('../tests/fixtures/auction-page-service.json'), 'utf8'))
  renderApp(`/supplier/auctions/${auction.groupId}`, supplierSession, { [`GET /supplier/auctions/${auction.groupId}`]: auction })
  await screen.findByText(/^Thu 24 Dec, 10.*14, up to 2 visits; Fri 25 Dec, 10.*14, up to 6 visits$/)
  const most = screen.getAllByLabelText(/^Most visits/) as HTMLInputElement[]
  expect(most.map((x) => x.value)).toEqual(['2', '6'])
})

test('S-9: a visit reads in visit words: "Arrived", "Done", "Nobody home twice" (never "Missed", which reads as the supplier\'s missed mark)', async () => {
  const page: SupplierOrderPage = JSON.parse(readFileSync(resolve('../tests/fixtures/supplier-order-page-service.json'), 'utf8'))
  const row = page.deliveries[0]
  const rows = { ...page, deliveries: [{ ...row, orderId: 903, state: 'notCollected' as const, worker: null, workerUntil: null, can: { ...row.can, nameWorker: false } }] }
  renderApp(`/supplier/orders/${page.id}`, supplierSession, { [`GET /supplier/orders/${page.id}`]: rows })
  await screen.findByText('Nobody home twice')
  expect(screen.queryByText('Not collected')).toBeNull()
  expect(screen.queryByText('Missed')).toBeNull()
})

test('S-9.3: after the worker arrived, the order page no longer says the worker comes', async () => {
  const order = visitOrder({ state: 'handedOver', code: null, canGotIt: true, visit: { window, worker: 'Giorgi', text: 'Warm Home Service says the worker came.' } })
  renderApp(`/orders/${order.id}`, sessions.member, { [`GET /member/orders/${order.id}`]: order })
  await screen.findByRole('button', { name: 'Yes, the worker came' })
  expect(screen.queryByText('Giorgi comes for the work.')).toBeNull()
})

// Version 5.2, services with visit windows: the open points of the 5.1 walk (DECISIONS "Version 5.2, services with visit windows, web").

const reason = 'This supplier can visit 7 homes. Your wish waits for the next group.'

test('S-9.1 (blocker): every window full ends the asked row as No with the reason, and no Pay is offered', async () => {
  const page = JSON.parse(readFileSync(resolve('../tests/fixtures/pay-service.json'), 'utf8'))
  const item = page.items[0]
  const full = [
    { ...window, index: 0, left: 0 },
    { ...window, index: 1, day: '2026-12-20', left: 0, text: 'Sun 20 Dec, 10:00–14:00' },
  ]
  const no = { ...item, answer: 'no', canPay: false, canNo: false, canLower: false, windows: full, chosenWindow: null, status: { tone: 'neutral', text: reason } }
  renderApp('/pay', sessions.member, { 'GET /member/pay': { ...page, items: [no], toPayTotal: 0, held: 0 } })
  await screen.findByText(reason)
  screen.getByText(/· No/)
  expect(screen.queryByRole('button', { name: /^Pay/ })).toBeNull()
  expect(screen.queryByText(/Visit in the window you choose/)).toBeNull()
})

test('S-9.1 (blocker), the server’s answer: the full row reads as No with its reason; nothing to pay, no "Details" fold', async () => {
  const page = JSON.parse(readFileSync(resolve('../tests/fixtures/pay-service-full.json'), 'utf8'))
  renderApp('/pay', sessions.member, { 'GET /member/pay': page })
  await screen.findByText(page.items[0].status.text)
  expect(screen.queryByRole('button', { name: /^Pay/ })).toBeNull()
  expect(screen.queryByText('Details')).toBeNull()
  expect(screen.queryByText(/No answer means no/)).toBeNull()
})

test('S-9.1: an asked service row whose windows all filled meanwhile offers no Pay that cannot work; it says the server status and keeps No', async () => {
  const page = JSON.parse(readFileSync(resolve('../tests/fixtures/pay-service.json'), 'utf8'))
  const item = page.items[0]
  const full = [{ ...window, index: 0, left: 0 }]
  const asked = { ...item, answer: 'asked', canPay: true, canNo: true, windows: full, chosenWindow: null, status: { tone: 'warn', text: reason } }
  const { calls } = renderApp('/pay', sessions.member, { 'GET /member/pay': { ...page, items: [asked], toPayTotal: asked.total, held: 0 } })
  await screen.findByText(reason)
  expect(screen.queryByRole('button', { name: /^Pay/ })).toBeNull()
  screen.getByRole('button', { name: 'No' })
  expect(calls.some((x) => x.method === 'POST')).toBe(false)
})

test('8.11: an ended visit keeps the worker’s name as history (the server’s visit text), not only the planned window', async () => {
  for (const state of ['confirmed', 'paidOut', 'notCollected'] as const) {
    const text = 'Visit on Sat 19 Dec, 10:00–14:00. Worker: Giorgi.'
    const order = visitOrder({ state, code: null, visit: { window, worker: 'Giorgi', text } })
    const { unmount } = renderApp(`/orders/${order.id}`, sessions.member, { [`GET /member/orders/${order.id}`]: order })
    const visit = (await screen.findByRole('heading', { name: 'Visit' })).closest('section')!
    within(visit).getByText(text)
    expect(within(visit).queryByText(/^Planned:/)).toBeNull()
    unmount()
  }
})

test('M-8.1, S-9: a coming visit on /orders stands under a visit heading, not "To your door"', async () => {
  const all = orderPages()
  const drop = {
    id: 77,
    supplierName: 'Warm Home Service (made up)',
    day: '2026-12-19',
    delivery: { way: 'visit' as const, text: 'Sat 19 Dec, 10:00–14:00 at your home', window: null, point: null, collectBy: null },
    orders: [{ id: all[0].id, product: { ...all[0].product, name: 'Boiler service', unit: 'visit' as const, kind: 'service' as const }, amount: 1 }],
    total: 57,
    code: '482913',
    codeFor: 'Give the worker this code before the work starts',
    text: 'Warm Home Service, Sat 19 Dec, 10:00–14:00 at your home',
    calendar: { title: 'Ertad visit: Boiler service', start: '2026-12-19T06:00:00Z', end: '2026-12-19T10:00:00Z', place: null, note: 'Boiler service' },
  }
  renderApp('/orders', sessions.member, { 'GET /member/orders': { coming: [drop], waiting: [], months: [] } })
  await screen.findByText(drop.text)
  screen.getByText('Visit at your home')
  expect(screen.queryByText('To your door')).toBeNull()
  screen.getByRole('list', { name: 'Orders of this visit from Warm Home Service (made up)' })
})

test('S-9.3: after "Arrived without code" the household reports "No one came" in the window: the report is sent as noOneCame for the whole visit', async () => {
  const order = visitOrder({ state: 'handedOver', code: null, canGotIt: true, canReport: true, reportKinds: ['noOneCame', 'notFinished', 'doneBadly'] })
  const { user, calls } = renderApp(`/orders/${order.id}`, sessions.member, {
    [`GET /member/orders/${order.id}`]: order,
    [`POST /member/orders/${order.id}/problem`]: { ...order, canGotIt: false, reportKinds: ['notFinished', 'doneBadly'] },
  })
  await user.click(await screen.findByRole('button', { name: 'No one came' }))
  const dialog = await screen.findByRole('dialog')
  await user.type(within(dialog).getByLabelText(/^What happened/), 'Made-up demo text: nobody came between 10 and 14.')
  await user.click(within(dialog).getByRole('button', { name: 'Report the problem' }))
  await waitFor(() => expect(calls.some((x) => x.method === 'POST')).toBe(true))
  const post = calls.find((x) => x.method === 'POST')!
  expect(post.body).toMatchObject({ kind: 'noOneCame', quantity: 1 })
})

test('8.11: after "Arrived without code" the Visit part says the window once, in the server’s history text with the worker', async () => {
  const text = 'Visit on Sat 19 Dec, 10:00–14:00. Worker: Giorgi.'
  const order = visitOrder({ state: 'handedOver', code: null, canGotIt: true, visit: { window, worker: 'Giorgi', text } })
  renderApp(`/orders/${order.id}`, sessions.member, { [`GET /member/orders/${order.id}`]: order })
  const visit = (await screen.findByRole('heading', { name: 'Visit' })).closest('section')!
  expect(within(visit).getByText(text).className).toMatch(/font-semibold/)
  expect(within(visit).queryByText(window.text)).toBeNull()
})
