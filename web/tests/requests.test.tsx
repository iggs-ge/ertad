import { screen, waitFor, within } from '@testing-library/react'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { expect, test } from 'vitest'
import type { OrderPage } from '../src/api/types'
import { renderApp, sessions, type Call } from './app'
import { groups, household, orderPages, payPage, wishes } from './member/data'

// Version 5.1: the web sent the address as {street, number, flat} while the server took one text, so every save answered 400.
// The mocks of the other tests answer whatever is sent, so they could not see it. tests/requests/*.json are the bodies the server
// test (RequestShapesTests) posts to the real API; here the web must send exactly that form (names and kinds of values).

const request = (name: string) => JSON.parse(readFileSync(resolve(`../tests/requests/${name}.json`), 'utf8'))

/** As the server's Fixtures.Form: every path with the kind of its value. */
function form(value: unknown, path = ''): string[] {
  const kind = value === null ? 'null' : Array.isArray(value) ? 'array' : typeof value
  const own = [`${path}:${kind}`]
  if (kind === 'object') return [...own, ...Object.entries(value as object).flatMap(([k, v]) => form(v, `${path}.${k}`))].toSorted()
  if (kind === 'array') return [...own, ...(value as unknown[]).flatMap((v) => form(v, `${path}[]`))].toSorted()
  return own
}
const sent = (calls: Call[], method: string, path: string) => calls.find((x) => x.method === method && x.path === path)?.body

test('the request files hold the address as street, number and flat, never one text', () => {
  for (const name of ['household-input', 'delivery-choice', 'keep']) expect(Object.keys(request(name).address).toSorted()).toEqual(['flat', 'number', 'street'])
})

test('/household sends HouseholdInput in the form of tests/requests/household-input.json', async () => {
  // Nino's address of an older version: one text, the fields empty.
  const old = { ...household(), address: null, addressText: '7 Pear Street, flat 3' }
  const { user, calls } = renderApp('/household', sessions.member, { 'GET /member/household': old, 'PUT /member/household': household() })
  await user.type(await screen.findByLabelText(/^Street/), 'Vine Street')
  await user.type(screen.getByLabelText(/^Number/), '14')
  await user.type(screen.getByLabelText(/^Flat/), '3')
  await user.click(screen.getAllByRole('button', { name: 'Save' })[0])
  await waitFor(() => expect(sent(calls, 'PUT', '/member/household')).toBeDefined())
  expect(form(sent(calls, 'PUT', '/member/household'))).toEqual(form(request('household-input')))
})

test('door delivery asked in place sends DeliveryChoice in the form of tests/requests/delivery-choice.json', async () => {
  const page = payPage(wishes(groups()))
  const { user, calls } = renderApp('/pay', sessions.member, {
    'GET /member/pay': { ...page, items: page.items.filter((x) => x.product.name === 'Milk') },
    'GET /member/household': { ...household(), address: null, addressText: null, phone: null },
    'POST /member/household/delivery': household(),
  })
  const milk = await screen.findByRole('article', { name: /^Milk/ })
  await waitFor(() => expect(calls.some((x) => x.path === '/member/household')).toBe(true))
  await user.click(within(milk).getByLabelText('To the door'))
  await user.type(screen.getByLabelText(/^Street/), 'Vine Road')
  await user.type(screen.getByLabelText(/^Number/), '3')
  await user.type(screen.getByLabelText(/^Phone/), '555 100 201')
  await user.click(screen.getByRole('button', { name: 'Save for door delivery' }))
  await waitFor(() => expect(sent(calls, 'POST', '/member/household/delivery')).toBeDefined())
  expect(form(sent(calls, 'POST', '/member/household/delivery'))).toEqual(form(request('delivery-choice')))
})

test('“Keep it” with a missing address sends the form of tests/requests/keep.json', async () => {
  const taken = orderPages().find((x) => x.keep)!
  const order: OrderPage = { ...taken, keep: { ...taken.keep!, needs: ['address', 'phone'] } }
  const { user, calls } = renderApp(`/orders/${order.id}`, sessions.member, { [`GET /member/orders/${order.id}`]: order, [`POST /member/orders/${order.id}/keep`]: order })
  await user.type(await screen.findByLabelText(/^Street/), 'Pear Street')
  await user.type(screen.getByLabelText(/^Number/), '7')
  await user.type(screen.getByLabelText(/^Flat/), '4')
  await user.type(screen.getByLabelText(/^Phone/), '555 100 202')
  await user.click(screen.getByRole('button', { name: order.keep!.text }))
  await waitFor(() => expect(sent(calls, 'POST', `/member/orders/${order.id}/keep`)).toBeDefined())
  expect(form(sent(calls, 'POST', `/member/orders/${order.id}/keep`))).toEqual(form(request('keep')))
})

test('M-13.6 “Bring it to my door” with a missing address sends the form of tests/requests/keep.json (the server reads KeepInput)', async () => {
  const base = orderPages()[0]
  const order: OrderPage = { ...base, state: 'nobodyHome', captain: { name: 'Eka, flat 3', handOnCode: '615204', text: 'Your captain was not at home.', canOwnDoor: true } }
  const { user, calls } = renderApp(`/orders/${order.id}`, sessions.member, {
    [`GET /member/orders/${order.id}`]: order,
    'GET /member/household': { ...household(), address: null, addressText: null, phone: null },
    [`POST /member/orders/${order.id}/own-door`]: order,
  })
  await user.type(await screen.findByLabelText(/^Street/), 'Pear Street')
  await user.type(screen.getByLabelText(/^Number/), '7')
  await user.type(screen.getByLabelText(/^Flat/), '4')
  await user.type(screen.getByLabelText(/^Phone/), '555 100 202')
  await user.click(screen.getByRole('button', { name: 'Bring it to my door' }))
  await waitFor(() => expect(sent(calls, 'POST', `/member/orders/${order.id}/own-door`)).toBeDefined())
  expect(form(sent(calls, 'POST', `/member/orders/${order.id}/own-door`))).toEqual(form(request('keep')))
})
