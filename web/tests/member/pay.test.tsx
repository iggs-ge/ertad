import { screen, waitFor, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import { household, payPage, wishes, groups } from './data'
import type { AddressInput, PayInput, PayPage } from '../../src/api/types'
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
    { wishId: 1, price: 3.12, amount: 4, way: 'pickup', windowIndex: null },
    { wishId: 2, price: 6.05, amount: 2, way: 'door', windowIndex: null },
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

test('what is paid for stands before the terms: the bar says the total and the deadline once, and the items come before “Before you pay”', async () => {
  renderApp('/pay', sessions.member, { 'GET /member/pay': page() })
  const all = await screen.findByRole('button', { name: /^Pay for all, 24.58.₾$/ })
  const due = all.closest('.rounded-xl')!
  // v5: the total and the deadline stand once, on the bar beside the button.
  expect(due.textContent).toMatch(/^24.58.₾2 prices, pay by /)
  const terms = screen.getByRole('heading', { name: 'Before you pay' })
  for (const name of ['Milk', 'Eggs']) expect(card(name).compareDocumentPosition(terms) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  // Where the money goes and what binds stands before the first price, also on a phone (the owner's question, M-6.5); it is not repeated below.
  const money = screen.getByText(/until delivery the money waits in the supplier's held account at the payment provider, not with Ertad/)
  expect(money.compareDocumentPosition(card('Milk')) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  expect(screen.getAllByText(/until delivery the money waits in the supplier's held account at the payment provider, not with Ertad/)).toHaveLength(1)
})

test('M-6.6: picking “To the door” here without an address asks for it in place, and Pay works right after it is saved', async () => {
  let address: AddressInput | null = null
  const { user, calls } = renderApp('/pay', sessions.member, {
    'GET /member/pay': { ...page(), items: page().items.filter((x) => x.product.name === 'Milk') },
    'GET /member/household': () => ({ ...household(), address }),
    'POST /member/household/delivery': () => {
      address = { street: 'Vine Road', number: '3', flat: null }
      return { ...household(), address }
    },
  })
  const pay = await screen.findByRole('button', { name: /^Pay 12.48.₾$/ })
  await waitFor(() => expect(calls.some((x) => x.path === '/member/household')).toBe(true))
  expect((pay as HTMLButtonElement).disabled).toBe(false)
  expect(screen.queryByText(/needs your address and phone/)).toBeNull()
  await user.click(within(card('Milk')).getByLabelText('To the door'))
  // DESIGN 6: Pay stays a button; without the address it sends nothing, and the item says what is missing.
  await user.click(pay)
  expect(starts(calls)).toHaveLength(0)
  within(card('Milk')).getByText(/Door delivery needs your address and phone/)
  // Asked here, not on another page: only the missing address, the phone is there.
  expect(screen.queryByRole('link', { name: /Add/ })).toBeNull()
  expect(screen.queryByLabelText(/^Phone/)).toBeNull()
  await user.type(screen.getByLabelText(/^Street/), 'Vine Road')
  await user.type(screen.getByLabelText(/^Number/), '3')
  await user.click(screen.getByRole('button', { name: 'Save for door delivery' }))
  await waitFor(() => expect((pay as HTMLButtonElement).disabled).toBe(false))
  // The household's way stays as it is (TECHNICAL.md 14.2).
  expect(calls.find((x) => x.path === '/member/household/delivery')?.body).toEqual({ prefers: 'door', address: { street: 'Vine Road', number: '3', flat: null }, phone: null })
  expect(starts(calls)).toHaveLength(0)
})

test('M-6.6: choosing pickup where the winner offers it needs no address', async () => {
  const { user, calls } = renderApp('/pay', sessions.member, {
    'GET /member/pay': { ...page(), items: page().items.filter((x) => x.product.name === 'Milk') },
    'GET /member/household': { ...household(), address: null },
  })
  const pay = await screen.findByRole('button', { name: /^Pay 12.48.₾$/ })
  await waitFor(() => expect(calls.some((x) => x.path === '/member/household')).toBe(true))
  await user.click(within(card('Milk')).getByLabelText('To the door'))
  // DESIGN 6: Pay stays a button; without the address it sends nothing, and the item says what is missing.
  await user.click(pay)
  expect(starts(calls)).toHaveLength(0)
  within(card('Milk')).getByText(/Door delivery needs your address and phone/)
  await user.click(within(card('Milk')).getByLabelText('Pickup'))
  expect((pay as HTMLButtonElement).disabled).toBe(false)
  expect(screen.queryByRole('button', { name: 'Save for door delivery' })).toBeNull()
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
    'GET /member/pay?checkout=t1': { ...page(), checkout: { state: 'declined', text: 'The test payment was declined. Nothing is held.', held: false } },
  })
  expect((await screen.findByText('The test payment was declined. Nothing is held.')).closest('[role=status]')).not.toBeNull()
})

test('an approved second payment that held nothing is a warning, not a green approval', async () => {
  const text = 'Nothing was held for this payment. Eggs: already paid by an earlier payment. Nothing more is held for it.'
  renderApp('/pay?checkout=t2', sessions.member, {
    'GET /member/pay?checkout=t2': { ...page(), checkout: { state: 'approved', text, held: false } },
  })
  const box = (await screen.findByText(text)).closest('.rounded-xl')
  expect(box?.className).toContain('bg-warn-soft')
  expect(box?.className).not.toContain('bg-good-soft')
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
  expect(calls.find((x) => x.path.endsWith('/approve'))!.body).toEqual({ saveCard: true, threeDs: false })
})

test('a payment that does not exist', async () => {
  renderApp('/test-pay/nope', sessions.member)
  await screen.findByText('This is not here, or not any more.')
})

test('M-6.6: a winner that only brings to the door does not send the household looking for a pickup', async () => {
  renderApp('/pay', sessions.member, {
    'GET /member/pay': { ...page(), items: page().items.filter((x) => x.wishId === 2) }, // Eggs: door only
    'GET /member/household': { ...household(), address: null },
  })
  const hint = await screen.findByText(/^Door delivery needs your address and phone\./)
  expect(hint.textContent).toBe('Door delivery needs your address and phone. Add them above.')
})

test('PRODUCT 13 step 2: the prices to answer are short cards first; every answered item is one row with "Change", and the hold term opens on request', async () => {
  const base = page()
  const yes = base.items.find((x) => x.answer === 'yes' && x.automatic)!
  renderApp('/pay', sessions.member, { 'GET /member/pay': base })
  await screen.findByRole('button', { name: /^Pay for all/ })
  const answered = screen.getByRole('region', { name: 'Already answered' })
  const row = within(answered).getAllByText(yes.product.name)[0].closest("details")!
  expect(row.open).toBe(false)
  within(row).getByText('Change')
  for (const name of ['Milk', 'Eggs']) {
    expect(card(name).compareDocumentPosition(answered) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    // The price is said once: no status sentence repeats it, and who brings it waits under "Details".
    expect(within(card(name)).queryByText(/in total. Pay until/)).toBeNull()
    expect(within(card(name)).getByText('Details').closest('details')!.open).toBe(false)
  }
  screen.getByText('How the hold works')
})

test('P-10: a bound business row says it is bound and offers no "Change", even when its way may still be chosen', async () => {
  const base = page()
  const yes = base.items.find((x) => x.answer === 'yes' && x.automatic)!
  const bound = { ...yes, bound: true, canPay: true, canNo: false, canLower: false, canKeepWish: false }
  renderApp('/pay', sessions.member, { 'GET /member/pay': { ...base, items: base.items.map((x) => (x === yes ? bound : x)) } })
  const answered = await screen.findByRole('region', { name: 'Already answered' })
  const row = within(answered).getAllByText(yes.product.name)[0].closest('details')!
  within(row).getByText('· Yes, bound')
  within(row).getByText('Details')
  expect(within(row).queryByText('Change')).toBeNull()
})
