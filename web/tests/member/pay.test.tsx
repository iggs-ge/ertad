import { screen, waitFor, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import { household, payPage, wishes, groups } from './data'
import type { PayInput, PayPage } from '../../src/api/types'
import { problem, renderApp, sessions, type Call } from '../app'

// M-6: pay or say no. It is Sat 19 Dec, 10:00; milk and eggs are asked, rice is an automatic yes.

const page = (): PayPage => payPage(wishes(groups()))
const card = (name: string) => screen.getByRole('article', { name: new RegExp(`^${name}`) })
const starts = (calls: Call[]) => calls.filter((x) => x.method === 'POST' && x.path === '/member/pay')

test('the total stands before paying, and one approval pays for all with the prices that were shown', async () => {
  const { user, calls, address } = renderApp('/pay', sessions.member, { 'GET /member/pay': page(), 'POST /member/pay': { checkoutPath: '/test-pay/t1' } })
  const all = await screen.findByRole('button', { name: /^Pay for all, 24.58.₾$/ })
  within(card('Milk')).getAllByText(/^12.48.₾$/)
  screen.getByText('Before you pay')
  await user.click(all)
  await waitFor(() => expect(address()).toBe('/test-pay/t1'))
  expect((starts(calls)[0].body as PayInput).items).toEqual([
    { wishId: 1, price: 3.12, amount: 4, way: 'pickup' },
    { wishId: 2, price: 6.05, amount: 2, way: 'door' },
  ])
})

test('Pay and No look the same, side by side: nothing is chosen in advance (DESIGN.md 1)', async () => {
  renderApp('/pay', sessions.member, { 'GET /member/pay': page() })
  await screen.findByRole('button', { name: /^Pay for all, 24.58.₾$/ })
  const pay = within(card('Milk')).getByRole('button', { name: /^Pay 12.48.₾$/ })
  const no = within(card('Milk')).getByRole('button', { name: 'No' })
  expect(pay.parentElement).toBe(no.parentElement)
  expect(pay.parentElement!.className).toContain('grid-cols-2')
  expect(pay.className).toBe(no.className)
})

test('what is paid for stands before the terms: the Due names each item, and the items come before “Before you pay”', async () => {
  renderApp('/pay', sessions.member, { 'GET /member/pay': page() })
  const all = await screen.findByRole('button', { name: /^Pay for all, 24.58.₾$/ })
  const due = all.closest('.rounded-xl')!
  expect(due.textContent).toMatch(/Milk 12.48.₾/)
  const terms = screen.getByRole('heading', { name: 'Before you pay' })
  for (const name of ['Milk', 'Eggs']) expect(card(name).compareDocumentPosition(terms) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
})

test('M-6.6: picking “To the door” here without an address asks for it, and Pay waits until it is there', async () => {
  const { user, calls } = renderApp('/pay', sessions.member, {
    'GET /member/pay': { ...page(), items: page().items.filter((x) => x.product.name === 'Milk') },
    'GET /member/household': { ...household(), address: null },
  })
  const pay = await screen.findByRole('button', { name: /^Pay 12.48.₾$/ })
  await waitFor(() => expect(calls.some((x) => x.path === '/member/household')).toBe(true))
  expect((pay as HTMLButtonElement).disabled).toBe(false)
  expect(screen.queryByText(/needs your address and phone/)).toBeNull()
  await user.click(within(card('Milk')).getByLabelText('To the door'))
  expect((pay as HTMLButtonElement).disabled).toBe(true)
  expect(within(card('Milk')).getByRole('link', { name: 'Add them' }).getAttribute('href')).toBe('/household')
  screen.getByRole('link', { name: 'Add your address' })
  await user.click(within(card('Milk')).getByLabelText('Pickup'))
  expect((pay as HTMLButtonElement).disabled).toBe(false)
  expect(starts(calls)).toHaveLength(0)
})

test('no sends the choice to keep the wish, and nothing is paid', async () => {
  const { user, calls } = renderApp('/pay', sessions.member, { 'GET /member/pay': page(), 'POST /member/pay/2/no': page() })
  await screen.findByRole('button', { name: /^Pay for all, 24.58.₾$/ })
  await user.click(within(card('Eggs')).getByRole('button', { name: 'No' }))
  await waitFor(() => expect(calls.find((x) => x.path === '/member/pay/2/no')?.body).toEqual({ keepWish: true }))
  expect(starts(calls)).toHaveLength(0)
})

test('items said No are not pushed again: no “Pay for all”, but each keeps its own Pay to change the answer (G-5)', async () => {
  const x = page()
  const said: PayPage = { ...x, items: x.items.map((i) => (i.automatic ? i : { ...i, answer: 'no', canPay: true })), toPayTotal: 0 }
  renderApp('/pay', sessions.member, { 'GET /member/pay': said, 'GET /member/household': { ...household(), address: null } })
  await screen.findByRole('article', { name: /^Milk/ })
  within(card('Milk')).getByRole('button', { name: /^Pay 12.48.₾$/ })
  within(card('Eggs')).getByRole('button', { name: /^Pay 12.10.₾$/ })
  expect(screen.queryByRole('button', { name: /^Pay for all/ })).toBeNull()
  expect(screen.queryByText(/prices to pay/)).toBeNull()
  expect(screen.queryByRole('link', { name: 'Add your address' })).toBeNull()
})

test('a price that changed: the sentence of the server stays, and the same key is sent again', async () => {
  let online = false
  const { user, calls } = renderApp('/pay', sessions.member, {
    'GET /member/pay': page(),
    'POST /member/pay': () => {
      if (!online) throw new TypeError('offline')
      return problem(409, 'changed', 'The price changed. Please look again.')
    },
  })
  const pay = await screen.findByRole('button', { name: /^Pay 12.48.₾$/ })
  await user.click(pay)
  await screen.findByRole('alert')
  online = true
  await user.click(screen.getByRole('button', { name: /^Pay 12.48.₾$/ }))
  await screen.findByText('The price changed. Please look again.')
  const keys = starts(calls).map((x) => x.key)
  expect(keys).toHaveLength(2)
  expect(keys[0]).toBeTruthy()
  expect(keys[1]).toBe(keys[0])
})

test('back from the test provider the page says what happened', async () => {
  renderApp('/pay?checkout=t1', sessions.member, {
    'GET /member/pay?checkout=t1': { ...page(), checkout: { state: 'declined', text: 'The test payment was declined. Nothing is held.' } },
  })
  expect((await screen.findByText('The test payment was declined. Nothing is held.')).closest('[role=status]')).not.toBeNull()
})

test('nothing to pay', async () => {
  renderApp('/pay', sessions.member, { 'GET /member/pay': { ...page(), items: [], toPayTotal: 0, held: 0 } })
  await screen.findByText('Nothing to pay')
})

test('the test provider page asks for no card number, and goes back where the server says', async () => {
  const checkout = { id: 't1', purpose: 'pay', title: 'Pay for 2 orders', lines: [{ text: 'Milk, 4 l', amount: 12.48 }, { text: 'Eggs, pack of 10, 2 pack', amount: 12.1 }], total: 24.58, canSaveCard: true, state: 'open', returnPath: '/pay?checkout=t1' }
  const { user, calls, address } = renderApp('/test-pay/t1', sessions.member, {
    'GET /test-provider/checkouts/t1': checkout,
    'POST /test-provider/checkouts/t1/approve': { returnPath: '/pay?checkout=t1' },
    'GET /member/pay': page(),
  })
  await screen.findByText('Test payment: no real money')
  screen.getByText(/^24.58.₾$/)
  expect(screen.queryAllByRole('textbox')).toHaveLength(0)
  expect(screen.queryByLabelText(/card number|CVC|expiry/i)).toBeNull()
  await user.click(screen.getByLabelText(/Save this test card/))
  await user.click(screen.getByRole('button', { name: 'Approve (test)' }))
  await waitFor(() => expect(address()).toBe('/pay?checkout=t1'))
  expect(calls.find((x) => x.path.endsWith('/approve'))!.body).toEqual({ saveCard: true })
})

test('a payment that does not exist', async () => {
  renderApp('/test-pay/nope', sessions.member)
  await screen.findByText('This is not here, or not any more.')
})
