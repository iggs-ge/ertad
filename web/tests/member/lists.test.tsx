import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import { baskets, DAY, p, subscriptions, wishes, groups } from './data'
import type { SubscriptionInput, WishInput } from '../../src/api/types'
import { renderApp, sessions, type Answers } from '../app'
import { refused, row, saved } from './fixtures'

const inBasics = { productId: p.milk.id, productName: 'Milk', amount: 4, unit: 'l' as const, wishId: null, day: null, subscriptionId: 2, subscriptionName: 'Family basics' }

async function check(text: string, answers: Answers) {
  const app = renderApp('/want', sessions.member, { 'GET /products': [], ...answers })
  await app.user.type(await screen.findByLabelText('One thing, or your whole list'), text)
  await app.user.click(screen.getByRole('button', { name: /^Check/ }))
  return app
}

test('a pasted list is checked first; each conflict and each unknown thing needs a decision', async () => {
  const { user, calls } = await check('rice 2 kg, milk weekly, gluten free flour 2 kg', {
    'POST /member/wishes/parse': [
      row(p.rice, { written: 'rice 2 kg' }),
      row(p.milk, { written: 'milk weekly', howOften: 'weekly', existing: inBasics }),
      row(null, { written: 'gluten free flour 2 kg', freeText: 'gluten free flour', freeAmount: '2 kg', near: [{ product: p.honey, amount: 1, notes: [], shopPrice: null }] }),
    ],
    'POST /member/wishes': saved('Rice, 2 kg', 'gluten free flour'),
  })
  // DESIGN.md 6: Save stays usable; the line under it names what is missing, and a try saves nothing.
  await screen.findByText('Before saving: Milk: choose what happens with the one you already have; gluten free flour: choose a product or keep it as you wrote it.')
  await user.click(screen.getByRole('button', { name: 'Save 3 things' }))
  expect(calls.some((x) => x.path === '/member/wishes')).toBe(false)
  const milk = screen.getByRole('group', { name: 'Milk' })
  within(milk).getByText('Already in Family basics, 4 l')
  await user.click(within(milk).getByRole('button', { name: 'Take it off this list' }))
  await user.click(screen.getByRole('button', { name: 'Keep as I wrote it' }))
  await user.click(screen.getByRole('button', { name: 'Save 2 things' }))
  await screen.findByRole('heading', { level: 1, name: 'Saved' })
  const { rows } = calls.find((x) => x.path === '/member/wishes')!.body as { rows: WishInput[] }
  expect(rows).toEqual([
    { productId: p.rice.id, freeText: null, freeAmount: null, amount: 2, howOften: 'once', maxPrice: null, autoBuy: false, limitFrom: 'typed', neededBy: null },
    { productId: null, freeText: 'gluten free flour', freeAmount: '2 kg', amount: null, howOften: 'once', maxPrice: null, autoBuy: false, limitFrom: 'typed', neededBy: null },
  ])
})

test('somebody of the household was faster: the list stays and shows the conflict', async () => {
  const { user } = await check('milk weekly, rice', {
    'POST /member/wishes/parse': [row(p.milk, { howOften: 'weekly' }), row(p.rice)],
    'POST /member/wishes': refused('inSubscription', 'Milk is in Family basics already.', inBasics),
  })
  await user.click(await screen.findByRole('button', { name: 'Save 2 things' }))
  await screen.findByText('Milk is in Family basics already.')
  within(screen.getByRole('group', { name: 'Milk' })).getByText('Already in Family basics, 4 l')
  screen.getByText('Before saving: Milk: choose what happens with the one you already have.')
})

test('a basket starts only after the person answered “Buy each item automatically up to its shop price?”, asked once with nothing chosen', async () => {
  const basket = { ...baskets()[0], alreadyIn: [] }
  const page = subscriptions(wishes(groups()))[0]
  const { user, calls, address } = renderApp('/baskets/1', sessions.member, {
    'GET /member/baskets/1': basket,
    'GET /member/subscriptions/first-days': { weekly: DAY, every2Weeks: DAY, every4Weeks: DAY },
    'POST /member/subscriptions': page,
    [`GET /member/subscriptions/${page.id}`]: page,
  })
  const start = await screen.findByRole('button', { name: 'Start this subscription' })
  const question = screen.getByRole('group', { name: 'Buy each item automatically up to its shop price?' })
  expect(screen.getAllByRole('group', { name: 'Buy each item automatically up to its shop price?' })).toHaveLength(1)
  for (const x of within(question).getAllByRole('button')) expect(x.getAttribute('aria-pressed')).toBe('false')
  expect(start).toHaveProperty('disabled', true)
  expect(calls.some((x) => x.method === 'POST')).toBe(false)
  await user.click(within(question).getByRole('button', { name: 'No, ask me each time' }))
  await user.click(start)
  await waitFor(() => expect(address()).toBe(`/subscriptions/${page.id}`))
  const sent = calls.find((x) => x.method === 'POST')!.body as SubscriptionInput
  expect(sent).toMatchObject({ basketId: 1, rhythm: 'weekly', buy: 'askMe' })
  expect(sent.items.every((x) => !x.autoBuy && x.maxPrice === null)).toBe(true)
})

test('cancel a subscription: first what stays, then the action', async () => {
  let page = subscriptions(wishes(groups()))[0]
  const { user, calls } = renderApp(`/subscriptions/${page.id}`, sessions.member, {
    [`GET /member/subscriptions/${page.id}`]: () => page,
    [`POST /member/subscriptions/${page.id}/effect`]: { text: 'No new wishes are made.', stays: ['Onions for Thu 24 Dec are ordered'], stillComing: [], canSkipDay: false },
    [`POST /member/subscriptions/${page.id}/cancel`]: () => (page = { ...page, state: 'cancelled', days: [] }),
  })
  await user.click(await screen.findByRole('button', { name: 'Cancel the subscription' }))
  const dialog = screen.getByRole('dialog')
  await within(dialog).findByText('Onions for Thu 24 Dec are ordered')
  expect(calls.some((x) => x.path.endsWith('/cancel'))).toBe(false)
  await user.click(within(dialog).getByRole('button', { name: `Cancel ${page.name}` }))
  await screen.findByRole('button', { name: 'Start again' })
})

test('home and electronics written with a rhythm are bought once, and the row says why', async () => {
  const { user, calls } = await check('tv monthly', {
    'POST /member/wishes/parse': [row(p.tv, { written: 'tv monthly', howOften: 'every4Weeks', amount: 1 })],
    'POST /member/wishes': saved('Television'),
  })
  const tv = await screen.findByRole('group', { name: p.tv.name })
  within(tv).getByText('Bought once, because home and electronics cannot repeat.')
  expect(within(tv).queryByText(/My 4-week list/)).toBeNull()
  await user.click(screen.getByRole('button', { name: 'Save this wish' }))
  await screen.findByRole('heading', { level: 1, name: 'Saved' })
  expect((calls.find((x) => x.path === '/member/wishes')!.body as { rows: WishInput[] }).rows[0].howOften).toBe('once')
})

test('the result of a skip stays after the page has asked again, until the next action', async () => {
  const page = subscriptions(wishes(groups()))[0]
  const text = 'My 2-week list is skipped on Thu 31 Dec. Next My 2-week list: Thu 14 Jan.'
  const { user, calls } = renderApp(`/subscriptions/${page.id}`, sessions.member, {
    [`GET /member/subscriptions/${page.id}`]: () => page,
    [`POST /member/subscriptions/${page.id}/effect`]: { text: 'It is skipped.', stays: [], stillComing: [], canSkipDay: false },
    [`POST /member/subscriptions/${page.id}/skip`]: { ...page, lastEffect: text },
    [`POST /member/subscriptions/${page.id}/cancel`]: { ...page, lastEffect: 'My 2-week list is cancelled.' },
  })
  const asked = () => calls.filter((x) => x.method === 'GET' && x.path === `/member/subscriptions/${page.id}`).length
  await user.click(await screen.findByRole('button', { name: 'Skip Thu 31 Dec' }))
  await user.click(await screen.findByRole('button', { name: `Skip ${page.name}` }))
  await waitFor(() => expect(asked()).toBe(2))
  await new Promise((done) => setTimeout(done, 50))
  screen.getByText(text)
  await user.click(screen.getByRole('button', { name: 'Cancel the subscription' }))
  await user.click(await screen.findByRole('button', { name: `Cancel ${page.name}` }))
  await waitFor(() => expect(asked()).toBe(3))
  await new Promise((done) => setTimeout(done, 50))
  screen.getByText('My 2-week list is cancelled.')
  expect(screen.queryByText(text)).toBeNull()
})

test('a pause until a date says when it goes on, not that it waits for the person', async () => {
  const page = subscriptions(wishes(groups()))[0]
  const { user, container } = renderApp(`/subscriptions/${page.id}`, sessions.member, {
    [`GET /member/subscriptions/${page.id}`]: page,
    [`POST /member/subscriptions/${page.id}/effect`]: ({ body }: { body: { day?: string } }) => ({
      text: body.day === '2027-01-20' ? 'Paused until Wed 20 Jan. Next: Thu 28 Jan.' : 'Nothing comes from it until you resume it.',
      stays: [],
      stillComing: [],
      canSkipDay: false,
    }),
  })
  await user.click(await screen.findByRole('button', { name: 'Pause' }))
  await screen.findByText('Nothing comes from it until you resume it.')
  await user.click(screen.getByLabelText('Until a date'))
  expect(screen.queryByText('Nothing comes from it until you resume it.')).toBeNull()
  fireEvent.change(container.querySelector('input[type=date]')!, { target: { value: '2027-01-20' } })
  await screen.findByText('Paused until Wed 20 Jan. Next: Thu 28 Jan.')
})

test('my list: a shared sentence stands once, and the past is short until it is asked for', async () => {
  const some = wishes(groups())
  const inGroup = some.find((x) => x.state === 'inGroup')!
  const received = some.find((x) => x.state === 'received')!
  const { user } = renderApp('/list', sessions.member, {
    'GET /member/wishes': {
      needAnswer: [],
      active: [inGroup, { ...inGroup, id: 20, product: p.onions }, { ...inGroup, id: 21, product: p.milk, status: { tone: 'good', text: 'Ordered. You pay when you collect.' } }],
      ended: Array.from({ length: 7 }, (_, i) => ({ ...received, id: 30 + i })),
    },
  })
  expect(await screen.findAllByText(inGroup.status.text)).toHaveLength(1)
  screen.getByText('For these 2')
  screen.getByText('Ordered. You pay when you collect.')
  const past = () => screen.getAllByRole('link').filter((x) => x.getAttribute('href') === `/orders/${received.orderId}`)
  expect(past()).toHaveLength(3)
  await user.click(screen.getByRole('button', { name: 'Show all 7 of the last 90 days' }))
  expect(past()).toHaveLength(7)
})

test('P-10: my list of a business does not promise that joining binds nothing', async () => {
  const inGroup = wishes(groups()).find((x) => x.state === 'inGroup')!
  const business = { ...sessions.member, household: { ...sessions.member.household!, kind: 'business' as const } }
  renderApp('/list', business, { 'GET /member/wishes': { needAnswer: [], active: [inGroup], ended: [] } })
  await screen.findByText('A counted amount binds once it is held at the end of the auction.')
  expect(screen.queryByText(/binds you to nothing/)).toBeNull()
})

test('a subscription day: a shared sentence stands once, and a passed deadline is not offered', async () => {
  const page = subscriptions(wishes(groups()))[1]
  const first = page.days[0].wishes[0]
  const same = [first, { ...first, id: 50, product: p.onions }, { ...first, id: 51, product: p.apples }]
  renderApp(`/subscriptions/${page.id}`, sessions.member, { [`GET /member/subscriptions/${page.id}`]: { ...page, days: [{ ...page.days[0], wishes: same }, ...page.days.slice(1)] } })
  expect(await screen.findAllByText(first.status.text)).toHaveLength(1)
  screen.getByText('For these 3')
  // It is Sat 19 Dec, 10:00: the change deadline of Thu 24 Dec was Fri 18 Dec.
  screen.getByText(/^It cannot be changed any more\. Say no until Sat 19 Dec, 20:00\.$/)
  expect(screen.queryByText(/Change by Fri 18 Dec/)).toBeNull()
  screen.getByText('Change by Fri 25 Dec, 20:00.')
})
