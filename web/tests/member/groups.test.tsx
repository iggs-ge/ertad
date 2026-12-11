import { screen, waitFor, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import * as data from './data'
import { areas, groupCards } from './data'
import { problem, renderApp, sessions, type Call } from '../app'
import { group, refused, saved } from './fixtures'

const joinOf = (calls: Call[]) => calls.filter((x) => x.path.endsWith('/join'))

test('join from the list: the amount and the limit are sent, and the group says that you are in', async () => {
  const { user, calls, address } = renderApp('/groups', sessions.member, {
    'GET /member/groups': groupCards(),
    'GET /groups/catfood': group('catfood', { suggestedAmount: 2 }),
    'POST /member/groups/catfood/join': saved('You want 2 kg of Cat food, dry.'),
  })
  await user.click(await screen.findByRole('button', { name: 'Join for Cat food, dry' }))
  const dialog = await screen.findByRole('dialog')
  await user.click(await within(dialog).findByRole('button', { name: /^Join for 2.kg/ }))
  await waitFor(() => expect(address()).toBe('/g/catfood'))
  await screen.findByText('You are in the group')
  expect(joinOf(calls).map((x) => x.body)).toEqual([{ amount: 2, maxPrice: null, autoBuy: false, limitFrom: 'typed' }])
})

test('who is in another group is asked before the wish moves', async () => {
  let first = true
  const { user, calls } = renderApp('/g/catfood?join=1', sessions.member, {
    'GET /groups/catfood': group('catfood', { suggestedAmount: 2 }),
    'POST /member/groups/catfood/join': () => {
      if (!first) return saved('Moved.')
      first = false
      return refused('inOtherGroup', 'You are in another group.', { amount: 1, day: '2027-01-07', wishId: 9 })
    },
  })
  await user.click(await screen.findByRole('button', { name: /^Join for 2.kg/ }))
  await screen.findByText(/^You already want 1.kg for Thu.7.Jan. Move it to Thu.31.Dec/)
  await user.click(screen.getByRole('button', { name: 'Move it' }))
  await screen.findByText('You are in the group')
  expect(joinOf(calls).map((x) => (x.body as { move?: boolean }).move)).toEqual([undefined, true])
})

test('too late: the sentence of the server stays, and the page shows what is true now', async () => {
  let closed = false
  const { user, calls } = renderApp('/g/catfood?join=1', sessions.member, {
    'GET /groups/catfood': () => group('catfood', closed ? { state: 'answering' as const, canJoin: false, stateText: 'We are working on the price.' } : {}),
    'POST /member/groups/catfood/join': () => {
      closed = true
      return problem(409, 'groupClosed', 'This group has closed. We put you in the next one if you wish.')
    },
  })
  await user.click(await screen.findByRole('button', { name: /^Join for/ }))
  await screen.findByText(/This group has closed/)
  await waitFor(() => expect(calls.filter((x) => x.path === '/groups/catfood').length).toBeGreaterThan(1))
  await screen.findByText('We are working on the price.')
  const dialog = within(screen.getByRole('dialog'))
  dialog.getByText(/This group has closed/)
  dialog.getByRole('link', { name: 'Wish for this' })
  expect(dialog.queryByRole('button', { name: /^Join/ })).toBeNull()
})

test('without an answer of the server the same action is sent with the same key', async () => {
  let online = false
  const { user, calls } = renderApp('/g/catfood?join=1', sessions.member, {
    'GET /groups/catfood': group('catfood', { suggestedAmount: 2 }),
    'POST /member/groups/catfood/join': () => {
      if (!online) throw new TypeError('offline')
      return saved('You are in.')
    },
  })
  await user.click(await screen.findByRole('button', { name: /^Join for 2.kg/ }))
  await screen.findByRole('alert')
  online = true
  await user.click(screen.getByRole('button', { name: /^Join for 2.kg/ }))
  await screen.findByText('You are in the group')
  const keys = joinOf(calls).map((x) => x.key)
  expect(keys.length).toBeGreaterThan(1)
  expect(keys[0]).toBeTruthy()
  expect(new Set(keys).size).toBe(1)
})

test('a visitor goes to the sign-up and comes back to join', async () => {
  renderApp('/g/catfood', sessions.visitor, { 'GET /groups/catfood': group('catfood', { viewer: 'visitor' }) })
  const join = await screen.findByRole('link', { name: 'Join' })
  expect(join.getAttribute('href')).toBe('/start?to=%2Fg%2Fcatfood%3Fjoin%3D1')
})

test('no group, and no group that fits', async () => {
  const { user } = renderApp('/groups', sessions.member, { 'GET /member/groups': [] })
  await screen.findByText('No group is open in Green Hill')
  await user.type(screen.getByLabelText('Search'), 'bread')
  await screen.findByText('No open group fits')
  expect(screen.getByRole('link', { name: 'Say what you want' }).getAttribute('href')).toBe('/want?text=bread')
})

test('a group that does not exist', async () => {
  renderApp('/g/nothing', sessions.member)
  await screen.findByText('This is not here, or not any more.')
})

test.each([
  ['powder', /^Live price 22.40.* per pack, everything included. It can still fall.$/],
  ['catfood', /^Live auction, waiting for the first bid. Never above 10.50.$/],
  ['honey', /^No price yet\./],
])('the join dialog says what it costs: %s', async (code, text) => {
  renderApp(`/g/${code}?join=1`, sessions.member, { [`GET /groups/${code}`]: group(code) })
  within(await screen.findByRole('dialog')).getByText(text)
})

test('the start page names the area on each card when the groups come from more than one area', async () => {
  const [a, b] = groupCards()
  renderApp('/', sessions.visitor, { 'GET /start': { areas: areas, groups: [a, { ...b, areaName: 'River Side' }] } })
  const cards = await screen.findAllByRole('article')
  within(cards[0]).getByText('Green Hill')
  within(cards[1]).getByText('River Side')
})

test('the start page names the area also when the best groups all come from one area', async () => {
  const [a, b] = groupCards()
  renderApp('/', sessions.visitor, { 'GET /start': { areas: areas, groups: [a, b] } })
  const cards = await screen.findAllByRole('article')
  expect(cards.filter((x) => within(x).queryByText('Green Hill'))).toHaveLength(2)
})

test('the list of groups does not skip a heading level', async () => {
  renderApp('/groups', sessions.member, { 'GET /member/groups': groupCards() })
  await screen.findAllByRole('article')
  const levels = screen.getAllByRole('heading').map((x) => Number(x.tagName[1]))
  expect(levels.every((x, i) => i === 0 || x <= levels[i - 1] + 1)).toBe(true)
})

test('cards of one area do not repeat the area', async () => {
  renderApp('/groups', sessions.member, { 'GET /member/groups': groupCards() })
  const cards = await screen.findAllByRole('article')
  expect(cards.filter((x) => within(x).queryByText(/Green Hill/))).toHaveLength(0)
  // M-4: the delivery day stands only on the group page, not on each card.
  expect(screen.queryByText(/Delivery between/)).toBeNull()
})

test('an automatic wish on the group page shows the highest price that its sentence speaks of', async () => {
  const mine = data.wishes(data.groups()).find((x) => x.id === 4)!
  renderApp('/g/potatoes', sessions.member, { 'GET /groups/potatoes': group('potatoes', { myWishes: [{ ...mine, status: { ...mine.status, text: 'You are not bound yet. Above your highest price we ask you.' } }] }) })
  await screen.findByText(/^You want 10.kg for My 2-week list/)
  screen.getByText('Your highest price 1.60 ₾ per kg, automatic')
})

const waiting = 'Waiting for more households. Suppliers bid once the group is big enough for a trip, about 18 kg more. Share it?'

test('a group too small to happen says so on its card, not only on its page (7.2)', async () => {
  const cards = groupCards().map((x) =>
    x.code === 'potatoes' ? { ...x, waitingFor: 'moreHouseholds' as const, price: { kind: 'none' as const, opensAt: x.closesAt, text: waiting, lastRound: null } } : x,
  )
  renderApp('/groups', sessions.member, { 'GET /member/groups': cards })
  await screen.findByText(waiting)
  // A group that will run keeps its plain card.
  expect(screen.getAllByText(/^Waiting for more households/)).toHaveLength(1)
})

test('a joined group that waits for more households says it once, in the price block', async () => {
  const wish = data.wishes(data.groups()).find((x) => x.state === 'inGroup')!
  renderApp('/g/potatoes', sessions.member, {
    'GET /groups/potatoes': group('potatoes', {
      waitingFor: 'moreHouseholds',
      price: { kind: 'none', opensAt: '2026-12-23T16:00:00Z', text: waiting, lastRound: null },
      myWishes: [{ ...wish, status: { tone: 'warn', text: waiting } }],
    }),
  })
  await screen.findByText(/^You want/)
  expect(screen.getAllByText(waiting)).toHaveLength(1)
})

test('G-13: a long list shows 8 groups, then "Show more" brings the rest in place', async () => {
  const many = Array.from({ length: 11 }, (_, i) => ({ ...groupCards()[0], code: `g${i}` }))
  const { user } = renderApp('/groups', sessions.member, { 'GET /member/groups': many })
  const more = await screen.findByRole('button', { name: 'Show 3 more' })
  expect(screen.getAllByRole('article')).toHaveLength(8)
  await user.click(more)
  expect(screen.getAllByRole('article')).toHaveLength(11)
  expect(screen.queryByRole('button', { name: /^Show \d+ more$/ })).toBeNull()
})

// M-5.7: right after joining, "Add to my calendar" (the pay deadline) is the main action.
test('after joining, Add to my calendar is the main button', async () => {
  const { user } = renderApp('/g/catfood?join=1', sessions.member, {
    'GET /groups/catfood': group('catfood', { suggestedAmount: 2 }),
    'POST /member/groups/catfood/join': saved('You want 2 kg of Cat food, dry.'),
  })
  await user.click(await screen.findByRole('button', { name: /^Join for 2.kg/ }))
  await screen.findByText('You are in the group')
  expect(screen.getByRole('button', { name: 'Add to my calendar' }).dataset.kind).toBe('primary')
})
