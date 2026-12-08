import { screen, waitFor, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import { problem, renderApp } from '../app'
import * as d from './data'

// Version 3 of the admin side (TECHNICAL.md 0.1, 0.10, chapter 16).

const admin = d.adminSession
const common = { 'GET /admin/cases': d.cases, 'GET /admin/categories': d.categories }
const plusRefusal = 'Plus returns 1.5 %, so with the Pro reduction of 1 point every category needs at least 2.5 %: Baby (2 %), Pets (2 %).'

test('Payments shows the tries of each failed chain and the next automatic try, or that it is now a case (R-8)', async () => {
  renderApp('/admin/payments', admin, { ...common, 'GET /admin/payments': d.paymentsPage })
  const payout = (await screen.findByText('The test payout account was removed.')).closest('tr')!
  within(payout).getByText('2 tries. Next try by itself Sat 19 Dec, 11:00.')
  const refund = screen.getByText('The test card refused the refund.').closest('tr')!
  within(refund).getByText('4 tries. No more tries by itself: it is under Cases.')
  const hold = screen.getByText('test_hold_8f2a91').closest('tr')!
  expect(within(hold).queryByText(/tries?\./)).toBeNull()
})

test('settings show the version 3 rules: won auctions of Free, Plus return of what households pay, ceiling margin', async () => {
  renderApp('/admin/settings', admin, { ...common, 'GET /admin/settings': d.settings })
  expect(((await screen.findByLabelText('Free: counted wins per month without a fee')) as HTMLInputElement).value).toBe('5')
  expect((screen.getByLabelText('Returned to the household') as HTMLInputElement).value).toBe('1.5')
  expect((screen.getByLabelText('Plus fee per 30 days') as HTMLInputElement).value).toBe('2.00')
  expect((screen.getByLabelText('Ceiling below the shop price') as HTMLInputElement).value).toBe('5')
  expect(screen.queryByText(/auctions with a bid/)).toBeNull()
})

test('settings that break the Plus rule are refused with the categories concerned, and the form keeps the input (P-18)', async () => {
  const { user, calls } = renderApp('/admin/settings', admin, {
    ...common,
    'GET /admin/settings': d.settings,
    'PUT /admin/settings': problem(400, 'invalid', plusRefusal, { 'rules.plusReturnPercent': [plusRefusal] }),
  })
  const field = await screen.findByLabelText('Returned to the household')
  await user.clear(field)
  await user.type(field, '3')
  await user.click(screen.getByRole('button', { name: 'Save the settings' }))
  expect((await screen.findAllByText(plusRefusal)).length).toBeGreaterThan(0)
  expect((screen.getByLabelText('Returned to the household') as HTMLInputElement).value).toBe('3')
  const sent = calls.find((x) => x.method === 'PUT')!.body as { rules: Record<string, unknown> }
  expect(sent.rules).toMatchObject({ plusReturnPercent: 3, freeWins: 5, ceilingMarginPercent: 5 })
  expect(sent.rules).not.toHaveProperty('freeAuctions')
})

test('Plus without commission is refused at the Plus switch', async () => {
  const { user } = renderApp('/admin/settings', admin, {
    ...common,
    'GET /admin/settings': d.settings,
    'PUT /admin/settings': problem(400, 'invalid', 'Plus needs commission on.', { 'rules.plusOn': ['Plus needs commission on.'] }),
  })
  await user.click(await screen.findByLabelText(/^CommissionOff: suppliers keep/))
  await user.click(screen.getByRole('button', { name: 'Save the settings' }))
  expect((await screen.findAllByText('Plus needs commission on.')).length).toBe(2)
})

test('a category rate below the Plus rule is refused with the sentence of the server, and the lowest allowed rate is shown', async () => {
  const detail = 'Plus returns 1.5 %, so with the Pro reduction of 1 point every category needs at least 2.5 %: Baby (2 %).'
  const { user } = renderApp('/admin/catalogue?view=categories', admin, {
    ...common,
    'PUT /admin/categories/baby': problem(400, 'invalid', detail, { commissionPercent: [detail] }),
  })
  const row = (await screen.findByRole('button', { name: 'Change Baby' })).closest('li')!
  within(row).getByText(/not below 4.5\s% while Plus is on/)
  await user.click(within(row).getByRole('button', { name: 'Change Baby' }))
  const dialog = await screen.findByRole('dialog')
  const field = within(dialog).getByLabelText('Commission')
  await user.clear(field)
  await user.type(field, '2')
  await user.click(within(dialog).getByRole('button', { name: 'Save the category' }))
  expect((await within(dialog).findAllByText(detail)).length).toBeGreaterThan(0)
})

test('without Plus no lowest rate is shown', async () => {
  renderApp('/admin/catalogue?view=categories', admin, {
    ...common,
    'GET /admin/categories': d.categories.map((x) => ({ ...x, lowest: null })),
  })
  await screen.findByRole('button', { name: 'Change Baby' })
  expect(screen.queryByText(/while Plus is on/)).toBeNull()
})

test('a retry that is no longer possible (409) says what is true now', async () => {
  const { user } = renderApp('/admin/payments', admin, {
    ...common,
    'GET /admin/payments': d.paymentsPage,
    'POST /admin/payments/301/retry': problem(409, 'notPossibleNow', 'The worker already paid it on its own try.'),
  })
  const row = (await screen.findByText('The test payout account was removed.')).closest('tr')!
  await user.click(within(row).getByRole('button', { name: 'Try again now' }))
  await screen.findByText('The worker already paid it on its own try.')
  await waitFor(() => expect(screen.getAllByRole('button', { name: 'Try again now' }).length).toBeGreaterThan(0))
})
