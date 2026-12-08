import { screen, waitFor, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import type { Session } from '../src/api/types'
import { problem, renderApp, sessions } from './app'
import { kartliSession } from './supplier/data'

test.each<[string, Session, string, string]>([
  ['a visitor signs in first and comes back', sessions.visitor, '/orders?all=1', '/sign-in?to=%2Forders%3Fall%3D1'],
  ['a member who was removed starts again', sessions.homeless, '/groups', '/start'],
  ['an admin has no orders', sessions.admin, '/orders', '/admin'],
  ['a member is not an admin', sessions.member, '/admin/payments', '/'],
])('%s', async (_, session, from, to) => {
  const { address } = renderApp(from, session)
  await waitFor(() => expect(address()).toBe(to))
})

test('a member has the five places at hand, and the present one is marked', async () => {
  renderApp('/groups', sessions.member)
  const [menu] = await screen.findAllByRole('navigation')
  expect(within(menu).getAllByRole('link').map((x) => x.textContent)).toEqual(['Home', 'Groups', 'I want', 'My list', 'Orders'])
  expect(within(menu).getByRole('link', { name: 'Groups' }).getAttribute('aria-current')).toBe('page')
})

test('an unknown share link says the group has ended, and still points an old supplier link to sign-in, without sign-in', async () => {
  const { address } = renderApp('/s/abc', sessions.visitor)
  await screen.findByRole('heading', { level: 1, name: 'This group has ended' })
  screen.getByRole('link', { name: 'See what neighbours buy' })
  screen.getByRole('link', { name: 'sign in' })
  expect(address()).toBe('/s/abc')
  expect(screen.queryByRole('navigation')).toBeNull()
})

test('an unknown address says so', async () => {
  renderApp('/nothing/here', sessions.member)
  await screen.findByRole('heading', { level: 1, name: /no page at this address/ })
})

test('when the app does not answer, the person can try again', async () => {
  let running = false
  const { user } = renderApp('/groups', sessions.member, { 'GET /session': () => (running ? sessions.member : problem(503, 'notFound', 'Starting.')) })
  const again = await screen.findByRole('button', { name: 'Try again' }, { timeout: 4000 })
  running = true
  await user.click(again)
  await screen.findByRole('heading', { level: 1, name: 'Groups' })
})

test.each([
  ['/supplier/price-list', 'Price list'],
  ['/supplier/deliveries', 'Delivery list'],
])('the supplier reaches %s, a visitor signs in first', async (path, title) => {
  renderApp(path, kartliSession)
  await screen.findByRole('heading', { level: 1, name: title })
  const { address } = renderApp(path, sessions.visitor)
  await waitFor(() => expect(address()).toBe(`/sign-in?to=${encodeURIComponent(path)}`))
})
