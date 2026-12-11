import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, test } from 'vitest'
import type { PaymentsPage } from '../../src/api/types'
import { json, problem, renderApp } from '../app'
import * as d from './data'

// Version 5, admin side (PRODUCT.md A-1, A-4, A-6, A-7, A-9, Y-9; TECHNICAL 16). Made-up data.

const admin = d.adminSession
const common = { 'GET /admin/cases': d.cases, 'GET /admin/categories': d.categories, 'GET /admin/products': d.products }

// ---- every new page: loading, empty, error, gone ----

test.each([
  ['/admin/seasons', 'GET /admin/seasons', d.seasons, 'Firewood and gas'],
  ['/admin/households/41', 'GET /admin/households/41', d.household, 'Corner Cafe'],
])('%s loads, and can be tried again after an error', async (path, call, body, shows) => {
  let fail = true
  const { user } = renderApp(path, admin, { ...common, [call]: () => new Promise((done) => setTimeout(() => done(fail ? problem(500, 'invalid', 'Broken.') : json(body)), 30)) })
  screen.getByText('Loading…')
  const again = await screen.findByRole('button', { name: 'Try again' }, { timeout: 5000 })
  fail = false
  await user.click(again)
  expect((await screen.findAllByText(shows)).length).toBeGreaterThan(0)
})

test('seasons with nothing say so', async () => {
  renderApp('/admin/seasons', admin, { ...common, 'GET /admin/seasons': [] })
  await screen.findByText('No seasons yet')
})

test('a household that is not there says so', async () => {
  renderApp('/admin/households/999', admin, { ...common, 'GET /admin/households/999': problem(404, 'notFound', 'Not found.') })
  await screen.findByText('This is not here, or not any more.')
})

// ---- A-9: seasons ----

describe('seasons', () => {
  test('each season says its dates this year, its rule and what waits for it', async () => {
    renderApp('/admin/seasons', admin, { ...common, 'GET /admin/seasons': d.seasons })
    const easter = (await screen.findByRole('button', { name: 'Easter feast' })).closest('li')!
    within(easter).getByText('Closed')
    within(easter).getByText(/21 days before Easter to 1 day before Easter/)
    within(easter).getByText(/4 wishes waiting for it to open/)
  })

  test('a season names its products, and its dialog lists them first', async () => {
    const withApples = d.seasons.map((x) => (x.id === 2 ? { ...x, productIds: [d.products[1].id] } : x))
    const { user } = renderApp('/admin/seasons', admin, { ...common, 'GET /admin/seasons': withApples })
    const easter = (await screen.findByRole('button', { name: 'Easter feast' })).closest('li')!
    await within(easter).findByText(new RegExp(`^${d.products[1].name} · 4 wishes waiting`))
    within((await screen.findByRole('button', { name: 'New Year feast' })).closest('li')!).getByText('No products yet')
    await user.click(within(easter).getByRole('button', { name: 'Easter feast' }))
    const boxes = within(await screen.findByRole('dialog')).getAllByRole('checkbox')
    expect((boxes[0] as HTMLInputElement).checked).toBe(true)
    expect(boxes[0].closest('label')!.textContent).toContain(d.products[1].name)
  })

  test('a new season around Easter is sent with its offsets and products', async () => {
    const { user, calls } = renderApp('/admin/seasons', admin, { ...common, 'GET /admin/seasons': d.seasons, 'POST /admin/seasons': d.seasons })
    await user.click(await screen.findByRole('button', { name: 'New season' }))
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByLabelText('Name'), 'Lent')
    await user.click(within(dialog).getByRole('radio', { name: 'Around Easter' }))
    const from = within(dialog).getByLabelText('From')
    await user.clear(from)
    await user.type(from, '-48')
    await user.click(within(dialog).getByLabelText(d.products[0].name))
    await user.click(within(dialog).getByRole('button', { name: 'Add the season' }))
    await waitFor(() => expect(calls.find((x) => x.method === 'POST' && x.path === '/admin/seasons')?.body).toEqual({ name: 'Lent', rule: 'easter', from: '-48', to: '0', productIds: [d.products[0].id] }))
  })

  test('a fixed date is checked as MM-DD before it is sent', async () => {
    const { user, calls } = renderApp('/admin/seasons', admin, { ...common, 'GET /admin/seasons': d.seasons })
    await user.click(await screen.findByRole('button', { name: 'Firewood and gas' }))
    const dialog = await screen.findByRole('dialog')
    const to = within(dialog).getByLabelText('To')
    await user.clear(to)
    await user.type(to, '12-32')
    expect((within(dialog).getByRole('button', { name: 'Save the season' }) as HTMLButtonElement).disabled).toBe(true)
    expect(calls.some((x) => x.method === 'PUT')).toBe(false)
  })
})

// ---- A-4: categories as data ----

describe('categories', () => {
  test('a new service category is sent with its kind and how its groups form', async () => {
    const { user, calls } = renderApp('/admin/catalogue?view=categories', admin, { ...common, 'POST /admin/categories': d.categories })
    await user.click(await screen.findByRole('button', { name: 'Add a category' }))
    const dialog = await screen.findByRole('dialog')
    await user.type(within(dialog).getByLabelText('Name'), 'Window cleaning')
    await user.click(within(dialog).getByRole('radio', { name: 'Service' }))
    await user.selectOptions(within(dialog).getByLabelText('Groups form'), 'street')
    await user.click(within(dialog).getByRole('button', { name: 'Add the category' }))
    await waitFor(() =>
      expect(calls.find((x) => x.method === 'POST' && x.path === '/admin/categories')?.body).toMatchObject({ key: null, name: 'Window cleaning', kind: 'service', groupsBy: 'street', minCommission: 0.15 }),
    )
  })

  test('the kind of a category with products is fixed', async () => {
    const { user } = renderApp('/admin/catalogue?view=categories', admin, common)
    await user.click(await screen.findByRole('button', { name: 'Change Baby' }))
    const dialog = await screen.findByRole('dialog')
    within(dialog).getByText('Fixed, because 4 products use it.')
  })

  test('each row says its rate, its minimum per order with ₾ and services as such', async () => {
    renderApp('/admin/catalogue?view=categories', admin, common)
    const row = (await screen.findByRole('button', { name: 'Change Home services' })).closest('li')!
    within(row).getByText(/service, by building/)
    within(row).getByText(/8\s%, at least 0.15\s₾ per household order/)
  })
})

// ---- A-6: Payments by day ----

describe('payments', () => {
  test('one day at a time: Failed and Pending lead, then the rest', async () => {
    const [failed] = d.payments
    const succeeded = d.payments.find((x) => x.state === 'succeeded')!
    const page: PaymentsPage = { ...d.paymentsPage, rows: [succeeded, d.pendingRow, failed] }
    const { user, calls } = renderApp('/admin/payments', admin, { ...common, 'GET /admin/payments': page })
    const table = await screen.findByRole('region', { name: 'Payments' })
    const states = within(table)
      .getAllByRole('row')
      .slice(1)
      .map((r) => r.textContent!.match(/Failed|Pending|Succeeded/)![0])
    expect(states).toEqual(['Failed', 'Pending', 'Succeeded'])
    expect(calls.some((x) => x.path.startsWith('/admin/payments?') && x.path.includes(`day=${d.adminSession.today}`))).toBe(true)
    await user.click(screen.getByRole('button', { name: 'Day before' }))
    await waitFor(() => expect(calls.some((x) => x.path.includes('day=2026-12-18'))).toBe(true))
    expect((screen.getByRole('button', { name: 'Day after' }) as HTMLButtonElement).disabled).toBe(false)
  })

  test("the day's payouts and Ertad's debt are shown", async () => {
    const page: PaymentsPage = {
      ...d.paymentsPage,
      ertadOwes: 12.4,
      day: { day: '2026-12-19', payouts: [{ supplierName: 'Kartli Fields', supplier: 81.13, ertad: -0.14, returns: 0.2, early: 9.95 }] },
    }
    renderApp('/admin/payments', admin, { ...common, 'GET /admin/payments': page })
    await screen.findByText(/^Owed by Ertad: 12.40.₾$/)
    const day = screen.getByRole('region', { name: 'Payouts of the day' })
    within(day).getByText(/^−0.14.₾$|^-0.14.₾$/)
  })
})

test('a captain-drop dispute decided for the supplier can still be decided for the household (R-9)', async () => {
  const succeeded = d.payments.find((x) => x.state === 'succeeded')!
  const page: PaymentsPage = { ...d.paymentsPage, rows: [{ ...succeeded, canDispute: false, disputeId: 3, disputeCaptain: true }] }
  const { user, calls } = renderApp('/admin/payments', admin, { ...common, 'GET /admin/payments': page, 'POST /admin/payments/disputes/3/decide': page })
  await screen.findByText(/captain drop: decided for the supplier/)
  expect(screen.queryByRole('button', { name: 'Decide for the supplier (test)' })).toBeNull()
  await user.click(screen.getByRole('button', { name: 'Decide for the household (test)' }))
  await waitFor(() => expect(calls.find((x) => x.path === '/admin/payments/disputes/3/decide')?.body).toEqual({ forSupplier: false }))
})

test('the overview shows what Ertad paid for captains and the free captain Plus', async () => {
  renderApp('/admin', admin, { ...common, 'GET /admin/overview': { ...d.overview, revenue: { ...d.overview.revenue, captainRefunds: -7.2, captainPlus: -5 }, ertadOwes: 3.1 } })
  await screen.findByText('Paid by Ertad for captain misses and disputes')
  screen.getByText('Free Plus for captains')
  screen.getByText(/^Owed by Ertad: 3.10.₾$/)
})

// ---- A-1, P-21: Overview after fees ----

test('the overview leads with revenue after provider fees and says it is a guess', async () => {
  renderApp('/admin', admin, { ...common, 'GET /admin/overview': d.overview })
  // The headline names its days beside it (Mon 9 Nov – Tue 8 Dec).
  await screen.findByText(/^After provider fees, a guess · /)
  expect(screen.getAllByText(/^338.35.₾$/)[0].className).toContain('text-[40px]')
  screen.getByText(d.overview.providerFees!.how, { exact: false })
  screen.getByText('Early payout fees')
  // P-21: per order and per category, as the server sends them.
  screen.getByText(/^0.42.₾$/)
  const row = within(screen.getByRole('region', { name: 'Revenue after provider fees per category' })).getByRole('row', { name: /Fresh fruit and vegetables/ })
  expect(row.textContent).toMatch(/120.60.₾.*180.40.₾.*40.20.₾.*120$/)
})

// ---- A-7: Settings with every version 5 key and its range ----

test('settings show every version 5 key with its range', async () => {
  renderApp('/admin/settings', admin, { ...common, 'GET /admin/settings': d.settings })
  await screen.findByLabelText('Early payout pays')
  const source = readFileSync(join(__dirname, '../../src/pages/admin/SettingsPage.tsx'), 'utf8')
  const v5 = ['minCommission', 'earlyPayoutPercent', 'earlyFeePercent', 'earlyFeeProPercent', 'earlyMinDone', 'businessMostTimes', 'businessPlusFee', 'newPayerLimit', 'newPayerConfirmed', 'payerDisputesStop', 'captainMinNeighbours', 'captainMinOrders', 'handOnHours', 'serviceMinHouseholds', 'publicMinHouseholds', 'referenceDays', 'receiptDays', 'receiptMinHouseholds', 'receiptOutlierPercent', 'receiptBandPercent', 'suspendMissedFrom', 'suspendMissedPercent', 'suspendMinRatedOrders', 'feeTakePercent', 'feeForeignPercent', 'feeOperation', 'closeDaysBeforeLongLead']
  for (const key of v5) expect(source).toContain(`key: '${key}'`)
  screen.getByText(/1 to 90/, { selector: '#' + screen.getByLabelText('Early payout pays').getAttribute('aria-describedby')?.split(' ')[0] })
  expect(screen.getByLabelText('Provider fee per payment').getAttribute('aria-describedby')).toBeTruthy()
})

// ---- Y-9: a household as the admin sees it ----

test('a household shows its kind, payer and linked accounts', async () => {
  renderApp('/admin/households/41', admin, { ...common, 'GET /admin/households/41': { ...d.household, linked: ['Lomidze family', 'Kartli Fields'] } })
  await screen.findByText('Business')
  screen.getByText('Itself')
  screen.getByText('2 linked accounts')
})

// ---- P-16: the catalogue names where the counting shop price comes from ----

test('the catalogue names the source of the shop price, also when it is the households\' receipts', async () => {
  const fromReceipts = { price: 1.5, source: "Households' receipts, 4 households", seenOn: '2026-12-08' }
  const products = d.products.map((x, i) => (i === 0 ? { ...x, shopPrice: fromReceipts } : x))
  const own = { id: 7, price: 1.5, source: 'Demo price check', seenOn: '2026-11-30', canRemove: false }
  const { user } = renderApp('/admin/catalogue', admin, { ...common, 'GET /admin/products': products, [`GET /admin/products/${products[0].id}/shop-prices`]: [own] })
  await screen.findByText(/Households' receipts, 4 households/)
  screen.getByText(/Demo price check/) // another row: the admin's own entry
  await user.click(screen.getByRole('button', { name: `Shop price of ${products[0].name}` }))
  const dialog = await screen.findByRole('dialog')
  within(dialog).getByText(/^Counts now:/)
  within(dialog).getByText(/Households' receipts, 4 households, 8 Dec 2026/)
})

test('v5.2: a household that was captain shows the server’s captain sentence with the claims that hold a new start back', async () => {
  const text = 'Captain of 14 Vine Street until Wed 23 Dec: ended by rule, 2 captain drops missed twice. Captain claims in 90 days: 2; can start again on Tue 23 Mar.'
  renderApp('/admin/households/26', admin, { ...common, 'GET /admin/households/26': { ...d.household, name: 'Eka’s home', kind: 'home', captainText: text } })
  await screen.findByText(text)
})

test('v5.2: a disputed captain drop is one case, decided for the captain or the supplier with no quantity field', async () => {
  const base = d.cases[0]
  const drop = {
    ...base,
    id: 61,
    title: 'Disputed captain drop: Milk, Yoghurt',
    problem: { ...base.problem!, product: 'Milk, Yoghurt', household: 'The building’s captain (4 flats)', supplierName: 'White Cow Dairy', quantity: 12, refundIfAll: 34.08, part: null, captainDrop: true, unit: null },
  }
  const { user, calls } = renderApp('/admin/cases', admin, { ...common, 'GET /admin/cases': [drop], 'POST /admin/cases/problems/61/decide': [] })
  await screen.findByText('Disputed captain drop: Milk, Yoghurt')
  screen.getByText(/34.08.₾ of the supplier's payout goes to Ertad/)
  expect(screen.queryByText(/Quantity 12/)).toBeNull()
  await user.click(screen.getByRole('button', { name: 'Decide' }))
  const dialog = within(await screen.findByRole('dialog'))
  await user.click(dialog.getByLabelText(/^For the captain/))
  expect(dialog.queryByLabelText('Quantity to refund')).toBeNull()
  await user.type(dialog.getByLabelText('Reason'), 'The neighbours saw her at home.')
  await user.click(dialog.getByRole('button', { name: 'Decide for the captain' }))
  await waitFor(() => expect(calls.find((x) => x.method === 'POST')?.body).toEqual({ quantity: 12, reason: 'The neighbours saw her at home.' }))
  // the decided case leaves the list with its Decide button: focus goes to the page, not to its top
  await waitFor(() => expect(document.activeElement?.id).toBe('main'))
})
