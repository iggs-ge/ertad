import { screen, waitFor, within } from '@testing-library/react'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { expect, test } from 'vitest'
import type { PossibleDay, Product, Wish } from '../../src/api/types'
import { problem, renderApp, sessions, type Call } from '../app'
import { p } from './data'
import { row } from './fixtures'

// Owner feature 3: seasonal events (PRODUCT 7.9, A-9, TECHNICAL 8.12). The lists are the server's own answer (tests/fixtures). All data made up.

type Lists = { needAnswer: Wish[]; active: Wish[]; ended: Wish[] }
const lists = (): Lists => JSON.parse(readFileSync(resolve('../tests/fixtures/wish-lists-season.json'), 'utf8'))
// sessions.member's today is 2026-12-19: an event in 2027 is named with its year.
const firewood: Product = { ...p.potatoes, id: 90, name: 'Firewood', unit: 'kg', drawing: 'fuel', season: { id: 1, name: 'Firewood and gas', open: false, opensOn: '2027-09-01' } }
const water: Product = { ...p.potatoes, id: 92, name: 'Bottled water', drawing: 'water', season: { id: 2, name: 'Bottled water', open: false, opensOn: '2027-06-01' } }
const feast: Product = { ...p.potatoes, id: 91, name: 'Churchkhela', drawing: 'feast', season: { id: 5, name: 'New Year feast', open: true, opensOn: null } }

test('My list: a wish waiting for its event says when it opens once, and carries the event’s mark', async () => {
  renderApp('/list', sessions.member, { 'GET /member/wishes': lists(), 'GET /member/household': undefined })
  const wish = (await screen.findByText('Opens on 1 Dec 2027. You are not bound.')).closest('li')!
  within(wish).getByText('Paska bread season')
  // The server's status says the opening; the mark does not say it again.
  expect(within(wish).getAllByText(/1 Dec 2027/)).toHaveLength(1)
})

test('“Keep it for next year” makes the new wish and says when the event opens', async () => {
  const data = lists()
  const ended = { ...data.ended[0], can: { ...data.ended[0].can, nextSeason: true } }
  const { user, calls } = renderApp('/list', sessions.member, {
    'GET /member/wishes': { ...data, active: [], ended: [ended] },
    'GET /member/household': undefined,
    [`POST /member/wishes/${ended.id}/next-season`]: data.active[0],
  })
  await user.click(await screen.findByRole('button', { name: /Keep it for next year/ }))
  await screen.findByText('Kept for next year. Paska bread opens on 1 Dec 2027.')
  expect(calls.filter((x) => x.method === 'POST')).toHaveLength(1)
})

test('“Keep it for next year” refused because the product is wanted again says so', async () => {
  const data = lists()
  const ended = { ...data.ended[0], can: { ...data.ended[0].can, nextSeason: true } }
  const { user } = renderApp('/list', sessions.member, {
    'GET /member/wishes': { ...data, active: [], ended: [ended] },
    'GET /member/household': undefined,
    [`POST /member/wishes/${ended.id}/next-season`]: problem(409, 'alreadyWanted', 'You already want Paska bread.'),
  })
  await user.click(await screen.findByRole('button', { name: /Keep it for next year/ }))
  await screen.findByText('You already want Paska bread.')
})

test('“I want”: a seasonal product says its event, and before it opens, the day it opens', async () => {
  const { user } = renderApp('/want', sessions.member, {
    'GET /products': [
      { product: firewood, shopPrice: null, group: null, lastAmount: null, guess: false },
      { product: feast, shopPrice: null, group: null, lastAmount: null, guess: false },
      { product: water, shopPrice: null, group: null, lastAmount: null, guess: false },
    ],
  })
  await user.type(await screen.findByLabelText('One thing, or your whole list'), 'fire')
  await screen.findByText('Firewood and gas: opens on 1 Sep 2027')
  screen.getByText('New Year feast')
  // An event named as the product is not named twice.
  screen.getByText('Opens on 1 Jun 2027')
})

test('checking a wish before the event: the wait is said, and no other date is offered', async () => {
  const { user } = renderApp('/want', sessions.member, {
    'GET /products': [],
    'POST /member/wishes/parse': [
      row(firewood, { possible: { day: null, closesAt: null, groupCode: null, firstDay: '2027-09-01', text: 'Opens on 1 Sep 2027. You are not bound.' } }),
    ],
  })
  await user.type(await screen.findByLabelText('One thing, or your whole list'), 'firewood 2 kg')
  await user.click(screen.getByRole('button', { name: /^Check/ }))
  const item = await screen.findByRole('group', { name: 'Firewood' })
  await within(item).findByText('Opens on 1 Sep 2027. You are not bound.')
  within(item).getByText('Firewood and gas')
  expect(within(item).queryByRole('button', { name: /Change it to/ })).toBeNull()
})

test('the group page of a seasonal product carries the event’s mark', async () => {
  const group = JSON.parse(readFileSync(resolve('../tests/fixtures/group-page-season.json'), 'utf8'))
  renderApp(`/g/${group.code}`, sessions.member, { [`GET /groups/${group.code}`]: group })
  await waitFor(() => expect(screen.getAllByText('Churchkhela season').length).toBeGreaterThan(0))
})

test('checking a wish near the end of an open event with no day left: it waits, and no past date is offered', async () => {
  const { user } = renderApp('/want', sessions.member, {
    'GET /products': [],
    'POST /member/wishes/parse': [row(feast, { possible: { day: null, closesAt: null, groupCode: null, firstDay: '2026-12-07', text: 'Waiting for a group. You are not bound.' } })],
  })
  await user.type(await screen.findByLabelText('One thing, or your whole list'), 'churchkhela 1 kg')
  await user.click(screen.getByRole('button', { name: /^Check/ }))
  const item = await screen.findByRole('group', { name: 'Churchkhela' })
  await within(item).findByText('Waiting for a group. You are not bound.')
  expect(within(item).queryByRole('button', { name: /Change it to/ })).toBeNull()
})

// Tester, Sun 13 Dec: Baby soap of an event ending today offered "Change it to Mon 6 Dec": the server's first day was in next year's event.
const nextYear: PossibleDay = JSON.parse(readFileSync(resolve('../tests/fixtures/possible-day-season.json'), 'utf8'))

test('checking a wish on the last day of an open event: no date of next year’s event is offered', async () => {
  const { user } = renderApp('/want', sessions.member, { 'GET /products': [], 'POST /member/wishes/parse': [row(feast, { possible: nextYear })] })
  await user.type(await screen.findByLabelText('One thing, or your whole list'), 'churchkhela 1 kg')
  await user.click(screen.getByRole('button', { name: /^Check/ }))
  const item = await screen.findByRole('group', { name: 'Churchkhela' })
  await within(item).findByText(nextYear.text)
  expect(within(item).queryByText(/Change your date/)).toBeNull()
  expect(within(item).queryByRole('button', { name: /Change it to/ })).toBeNull()
})

const early = { day: null, closesAt: null, groupCode: null, firstDay: '2026-12-24', text: 'The first possible delivery day is Thu 24 Dec. Change your date?' }
const inReach = { day: '2026-12-24', closesAt: '2026-12-22T16:00:00Z', groupCode: null, firstDay: '2026-12-24', text: 'We start a group for Thu 24 Dec.' }

async function checkWithDate(left: boolean) {
  const { user } = renderApp('/want', sessions.member, {
    'GET /products': [],
    'POST /member/wishes/parse': [row(feast)],
    // Asked with the date: too early (or nothing left); asked without: a day of this event, or none.
    'GET /member/wishes/day': (call: Call) => (call.path.includes('neededBy=') ? (left ? early : nextYear) : left ? inReach : nextYear),
  })
  await user.type(await screen.findByLabelText('One thing, or your whole list'), 'churchkhela 1 kg')
  await user.click(screen.getByRole('button', { name: /^Check/ }))
  const item = await screen.findByRole('group', { name: 'Churchkhela' })
  await user.click(within(item).getByRole('button', { name: /^Change/ }))
  await user.type(within(item).getByLabelText('Needed by (optional)'), '2026-12-20')
  return item
}

test('a "needed by" too early inside an open event with days left: the first day of this event is offered', async () => {
  const item = await checkWithDate(true)
  await within(item).findByRole('button', { name: 'Change it to Thu 24 Dec' })
})

test('a "needed by" inside an open event with no day left: no date of next year’s event is offered', async () => {
  const item = await checkWithDate(false)
  await within(item).findByText(nextYear.text)
  expect(within(item).queryByRole('button', { name: /Change it to/ })).toBeNull()
})

test('an ended seasonal wish that still asks “Keep it for next year?” stands first among the ended, not under “Show all”', async () => {
  const data = lists()
  const ended = data.ended[0]
  const others = [1, 2, 3].map((n) => ({ ...ended, id: 9100 + n, endReason: 'cancelled' as const, can: { ...ended.can, nextSeason: false }, status: { ...ended.status, text: `Cancelled ${n}.` } }))
  const asks = { ...ended, id: 9002, can: { ...ended.can, nextSeason: true }, status: { ...ended.status, text: 'The season is over. Keep your wish for next year?' } }
  renderApp('/list', sessions.member, { 'GET /member/wishes': { ...data, active: [], ended: [...others, asks] }, 'GET /member/household': undefined })
  await screen.findByText('The season is over. Keep your wish for next year?')
  screen.getByRole('button', { name: /Keep it for next year/ })
  expect(screen.queryByText('Cancelled 3.')).toBeNull() // the fourth is under "Show all"
})
