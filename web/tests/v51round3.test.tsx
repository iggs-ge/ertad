import { QueryClientProvider } from '@tanstack/react-query'
import { act, render, renderHook, screen, waitFor, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { expect, test } from 'vitest'
import { api } from '../src/api/client'
import { createQueryClient } from '../src/api/queryClient'
import type { Forecast } from '../src/api/types'
import { useAction } from '../src/api/useAction'
import { GroupCard } from '../src/components/group'
import { answer, json, problem, renderApp, sessions } from './app'
import { groupCards } from './member/data'
import * as d from './supplier/data'

// Version 5.1, tester's findings round 3, web. Made-up data.

// ---- 1: a product only in a coming group is demand that is there, not a past round ----

const week = (w: string, inGroup: boolean) =>
  inGroup
    ? { week: w, low: 78, high: 110, subscriptions: 0, inGroup, text: '78–110 kg: 110 kg already wished in the coming group' }
    : { week: w, low: 0, high: 9, subscriptions: 0, inGroup, text: '0–9 kg, from past rounds' }

test('a row known only from a coming group is drawn in full, not under "Seen in past rounds"', async () => {
  const potatoes: Forecast['rows'][number] = {
    product: d.potatoes,
    areaName: 'Green Hill',
    place: null,
    weeks: [week('2026-12-21', false), week('2026-12-28', true), week('2027-01-04', false), week('2027-01-11', false)],
  }
  renderApp('/supplier/forecast', d.kartliSession, { 'GET /supplier/forecast': { pro: true, upsell: null, note: 'From subscriptions and the last 4 rounds.', rows: [potatoes] } })
  const weeks = await screen.findByRole('list', { name: 'Weeks ahead, in kg' })
  // The week of the group keeps its date and is drawn in full; the past-rounds weeks stay light.
  within(weeks).getByTitle('From Mon 28 Dec: 78–110 kg: 110 kg already wished in the coming group')
  expect(weeks.querySelectorAll('[data-past]')).toHaveLength(3)
  expect(screen.queryByRole('list', { name: 'Seen in past rounds' })).toBeNull()
})

// ---- 2 and 3: the card's button keeps its word; the whole card leads to the group ----

test('a group card: the button never shrinks, the name link is stretched over the card and the button stays above it', () => {
  const group = { ...groupCards()[0], mine: 2 }
  render(
    <MemoryRouter>
      <GroupCard group={group} action={<a href="/x">See</a>} />
    </MemoryRouter>,
  )
  const see = screen.getByRole('link', { name: 'See' })
  expect(see.parentElement!.className).toMatch(/\bshrink-0\b/)
  expect(see.parentElement!.className).toMatch(/\bwhitespace-nowrap\b/)
  expect(see.parentElement!.className).toMatch(/\brelative\b/)
  const name = screen.getByRole('link', { name: group.product.name })
  expect(name.className).toMatch(/after:absolute after:inset-0/)
  expect(name.closest('article')!.className).toMatch(/\brelative\b/)
})

// ---- 4: answered in another window ----

test('the test provider page shows the answer given in another window instead of an error under the buttons', async () => {
  let state = 'open'
  const checkout = () => ({ id: 't1', purpose: 'pay', title: 'Pay for 2 orders', lines: [{ text: 'Milk, 4 l', amount: 12.48 }], total: 12.48, canSaveCard: false, state, returnPath: '/pay?checkout=t1' })
  const { user } = renderApp('/test-pay/t1', sessions.member, {
    'GET /test-provider/checkouts/t1': () => checkout(),
    'POST /test-provider/checkouts/t1/approve': () => problem(404, 'notFound', 'This does not exist any more.'),
  })
  await screen.findByRole('button', { name: 'Approve (test)' })
  state = 'approved' // the other window approved it meanwhile
  await user.click(screen.getByRole('button', { name: 'Approve (test)' }))
  await screen.findByText('This was approved.')
  screen.getByRole('link', { name: 'Back to Ertad' })
  expect(screen.queryByRole('button', { name: 'Approve (test)' })).toBeNull()
  expect(screen.queryByText('This does not exist any more.')).toBeNull()
})

// ---- 5: a double tap sends one request ----

test('a second tap while the same action is on its way sends nothing and gets the same answer', async () => {
  let release: (() => void) | undefined
  const calls = answer({ 'POST /account/supplier-sign-up': () => new Promise<Response>((done) => (release = () => done(json({ id: 1 })))) })
  const client = createQueryClient()
  const { result } = renderHook(() => useAction((input: { email: string }, key) => api.post<{ id: number }>('/account/supplier-sign-up', input, key), { side: 'public' }), {
    wrapper: ({ children }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>,
  })
  let first: Promise<{ id: number }> = Promise.resolve({ id: 0 })
  let second: Promise<{ id: number }> = Promise.resolve({ id: 0 })
  act(() => {
    first = result.current.mutateAsync({ email: 'a@example.invalid' })
    second = result.current.mutateAsync({ email: 'a@example.invalid' })
  })
  await waitFor(() => expect(calls).toHaveLength(1))
  release?.()
  await act(async () => {
    expect(await first).toEqual({ id: 1 })
    expect(await second).toEqual({ id: 1 })
  })
  expect(calls).toHaveLength(1)
})
