import { screen, waitFor, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import { json, problem, renderApp } from '../app'
import * as d from './data'

// Version 3, cycle 5, admin side (TECHNICAL.md 0; chapter 16; PRODUCT.md 9, 10). Made-up data.

const admin = d.adminSession
const common = { 'GET /admin/cases': d.cases, 'GET /admin/categories': d.categories }

// ---- each changed page: loading, empty, error ----

test.each([
  ['/admin/payments', 'GET /admin/payments', d.paymentsPage],
  ['/admin/cases', 'GET /admin/cases', [...d.cases, d.mismatchCase]],
  ['/admin/settings', 'GET /admin/settings', d.settings],
  ['/admin', 'GET /admin/overview', d.overview],
])('%s shows a skeleton while loading, then "Try again" after an error', async (path, call, body) => {
  let fail = true
  const { user } = renderApp(path, admin, { ...common, [call]: () => new Promise((done) => setTimeout(() => done(fail ? problem(500, 'invalid', 'Broken.') : json(body)), 30)) })
  screen.getByText('Loading…')
  const again = await screen.findByRole('button', { name: 'Try again' }, { timeout: 5000 })
  fail = false
  await user.click(again)
  await waitFor(() => expect(screen.queryByRole('button', { name: 'Try again' })).toBeNull())
})

test('Payments with nothing says so, also of the held accounts', async () => {
  renderApp('/admin/payments', admin, { ...common, 'GET /admin/payments': { rows: [], held: [], ertad: 0, ertadOwes: 0, day: null } })
  await screen.findByText('No payments on this day')
  screen.getByText('No supplier holds money now.')
})

// ---- R-9: card disputes (test provider) ----

test('Payments shows pending operations, held accounts and Ertad balance', async () => {
  renderApp('/admin/payments', admin, { ...common, 'GET /admin/payments': d.paymentsPage })
  const row = (await screen.findByText('Order 122')).closest('tr')!
  within(row).getByText('Pending')
  const held = screen.getByRole('heading', { name: 'Held accounts' }).closest('section')!
  within(held).getByText('Kartli Fields')
  within(held).getAllByText(/133.62/)
  screen.getByText(/41.37/)
})

test('a card dispute is simulated on a take with an amount, and an open one is decided either way', async () => {
  const { user, calls } = renderApp('/admin/payments', admin, {
    ...common,
    'GET /admin/payments': d.paymentsPage,
    'POST /admin/payments/orders/120/dispute': d.paymentsPage,
    'POST /admin/payments/disputes/9/decide': d.paymentsPage,
  })
  const take = (await screen.findByText('test_take_77c1')).closest('tr')!
  await user.click(within(take).getByRole('button', { name: 'Simulate a card dispute (test)' }))
  const dialog = await screen.findByRole('dialog')
  const amount = within(dialog).getByLabelText('Disputed amount')
  await user.clear(amount)
  await user.type(amount, '5.00')
  // Version 5: the bank's reason is chosen, Fraud or Not received; nothing is chosen for the admin.
  expect((within(dialog).getByRole('button', { name: 'Open the card dispute' }) as HTMLButtonElement).disabled).toBe(true)
  await user.click(within(dialog).getByRole('radio', { name: /^Fraud/ }))
  await user.click(within(dialog).getByRole('button', { name: 'Open the card dispute' }))
  await waitFor(() => expect(calls.find((x) => x.path === '/admin/payments/orders/120/dispute')?.body).toEqual({ amount: 5, kind: 'fraud' }))

  const open = screen.getByText('Order 121').closest('tr')!
  within(open).getByText('Card dispute open')
  await user.click(within(open).getByRole('button', { name: 'Decide for the household (test)' }))
  await waitFor(() => expect(calls.find((x) => x.path === '/admin/payments/disputes/9/decide')?.body).toEqual({ forSupplier: false }))
  await user.click(within(open).getByRole('button', { name: 'Decide for the supplier (test)' }))
  await waitFor(() => expect(calls.filter((x) => x.path === '/admin/payments/disputes/9/decide').map((x) => x.body)).toEqual([{ forSupplier: false }, { forSupplier: true }]))
})

test('Payments can be filtered to pending', async () => {
  const { user, calls } = renderApp('/admin/payments', admin, { ...common, 'GET /admin/payments': d.paymentsPage })
  await screen.findByText('test_take_77c1')
  await user.click(screen.getByRole('radio', { name: 'Pending' }))
  await waitFor(() => expect(calls.some((x) => x.path.startsWith('/admin/payments?') && x.path.includes('state=pending'))).toBe(true))
})

// ---- 6.5: reconciliation mismatch ----

test('a provider mismatch case is marked as looked at', async () => {
  const { user, calls } = renderApp('/admin/cases', admin, {
    ...common,
    'GET /admin/cases': [d.mismatchCase],
    'POST /admin/cases/mismatches/12/done': [],
  })
  const item = (await screen.findByText(d.mismatchCase.title)).closest('li')!
  await user.click(within(item).getByRole('button', { name: 'I looked at it' }))
  await waitFor(() => expect(calls.some((x) => x.method === 'POST' && x.path === '/admin/cases/mismatches/12/done')).toBe(true))
})

test('a disputed problem says what the rule decides without the admin', async () => {
  renderApp('/admin/cases', admin, { ...common })
  await screen.findByText('On Sun 20 Dec, 12:00 the claim record refunds half: 1.10 ₾')
})

// ---- settings and categories ----

test('settings show the cycle 5 rules', async () => {
  renderApp('/admin/settings', admin, { ...common, 'GET /admin/settings': d.settings })
  expect(((await screen.findByLabelText('Bid floor')) as HTMLInputElement).value).toBe('50')
  expect((screen.getByLabelText('Ask to confirm a bid this far below') as HTMLInputElement).value).toBe('20')
  expect((screen.getByLabelText('A disputed problem is decided by rule after') as HTMLInputElement).value).toBe('3')
  expect((screen.getByLabelText('Half refunded from') as HTMLInputElement).value).toBe('2')
  expect((screen.getByLabelText('Free: extra-win fee') as HTMLInputElement).value).toBe('3.00')
  expect((screen.getByLabelText('A supplier is new until') as HTMLInputElement).value).toBe('3')
})

test('a category saves its new-supplier limit with its commission', async () => {
  const { user, calls } = renderApp('/admin/catalogue?view=categories', admin, {
    ...common,
    'PUT /admin/categories/baby': d.categories,
  })
  // Version 5, A-4: a category is changed in its own dialog; key and kind are never sent with a change.
  await user.click(await screen.findByRole('button', { name: 'Change Baby' }))
  const dialog = await screen.findByRole('dialog')
  const field = within(dialog).getByLabelText('New-supplier limit')
  await user.clear(field)
  await user.type(field, '500')
  await user.click(within(dialog).getByRole('button', { name: 'Save the category' }))
  await waitFor(() => expect(calls.find((x) => x.method === 'PUT')?.body).toMatchObject({ name: 'Baby', commissionPercent: 6, newSupplierLimit: 500 }))
  expect(calls.find((x) => x.method === 'PUT')?.body).not.toHaveProperty('kind')
  expect(calls.find((x) => x.method === 'PUT')?.body).not.toHaveProperty('key')
})

test('the overview shows stops by week and the new revenue lines', async () => {
  renderApp('/admin', admin, { ...common, 'GET /admin/overview': d.overview })
  const weeks = (await screen.findByRole('heading', { name: 'Stops by week' })).closest('section')!
  expect(within(weeks).getAllByRole('row')).toHaveLength(4)
  screen.getByText('Extra-win fees')
  screen.getByText('Commission reversed by card disputes')
})

test('the overview counts only the cases that wait for the admin, and leads with revenue and what households saved', async () => {
  // d.cases: a disputed problem and a free-text wish answer themselves; a password request, a group without a price limit and a failed payment wait.
  renderApp('/admin', admin, { ...common, 'GET /admin/overview': d.overview })
  await screen.findByText('3 cases need you')
  screen.getByText('2 more cases answer themselves on their dates if you do nothing.')
  const revenue = await screen.findByRole('heading', { name: "Ertad's revenue" })
  const numbers = screen.getByRole('heading', { name: 'Numbers' })
  expect(revenue.compareDocumentPosition(numbers) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  const households = screen.getByRole('heading', { name: 'Households' }).closest('section')!
  expect(households.compareDocumentPosition(numbers) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
})

test('with only cases that answer themselves, nothing says the admin is needed', async () => {
  renderApp('/admin', admin, { ...common, 'GET /admin/cases': d.cases.filter((c) => c.kind === 'freeText'), 'GET /admin/overview': d.overview })
  await screen.findByText('1 case answers itself on its date if you do nothing.')
  expect(screen.queryByText(/need(s)? you/)).toBeNull()
})

test('the Cases badge counts only what needs the admin, as the Overview does', async () => {
  // d.cases: 5 cases, 2 of them answer themselves on their dates (refundsBy set by the server).
  renderApp('/admin', admin, { ...common, 'GET /admin/overview': d.overview })
  await screen.findByText('3 cases need you')
  const cases = screen.getAllByRole('link', { name: /^Cases/ })[0]
  expect(cases.textContent).toBe('Cases, 3')
})

test('the Cases page puts what needs the admin first; what answers itself follows with its date and no primary button', async () => {
  renderApp('/admin/cases', admin, common)
  const needs = (await screen.findByRole('heading', { name: 'Needs you (3)' })).closest('section')!
  const itself = screen.getByRole('heading', { name: 'Answers itself if you do nothing (2)' }).closest('section')!
  expect(needs.compareDocumentPosition(itself) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  within(itself).getByText('By itself on Tue 22 Dec, 14:00')
  expect(within(itself).getByRole('button', { name: 'Decide' }).className).toBe(within(needs).getByRole('button', { name: 'Mark as done' }).className)
  expect(within(needs).queryByRole('button', { name: 'Decide' })).toBeNull()
})
