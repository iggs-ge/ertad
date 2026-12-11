import { screen, waitFor, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import { json, problem, renderApp } from '../app'
import * as d from './data'

const admin = d.adminSession
const common = { 'GET /admin/cases': d.cases }

const pages: {
  path: string
  get: string
  full: unknown
  shows: RegExp
  empty?: unknown
  emptyShows?: RegExp
}[] = [
  {
    path: '/admin',
    get: '/admin/overview',
    full: d.overview,
    shows: /Commission of orders paid out/,
    empty: { ...d.overview, stops: [] },
    emptyShows: /No group stopped/,
  },
  {
    path: '/admin/cases',
    get: '/admin/cases',
    full: d.cases,
    shows: /gluten free flour/,
    empty: [],
    emptyShows: /Nothing needs you/,
  },
  {
    path: '/admin/suppliers',
    get: '/admin/suppliers',
    full: d.supplierRows,
    shows: /Big Barn Wholesale/,
    empty: [],
    emptyShows: /No suppliers yet/,
  },
  {
    path: '/admin/suppliers/1',
    get: '/admin/suppliers/1',
    full: d.supplierDetail,
    shows: /Signed up and accepted the terms/,
  },
  {
    path: '/admin/catalogue?view=categories',
    get: '/admin/categories',
    full: d.categories,
    shows: /Home and electronics/,
  },
  {
    path: '/admin/catalogue',
    get: '/admin/products',
    full: d.products,
    shows: /Too old/,
    empty: [],
    emptyShows: /No products yet/,
  },
  {
    path: '/admin/areas',
    get: '/admin/areas',
    full: d.areaRows,
    shows: /River Side/,
    empty: [],
    emptyShows: /No areas yet/,
  },
  {
    path: '/admin/payments',
    get: '/admin/payments',
    full: d.paymentsPage,
    shows: /The test payout account was removed/,
    empty: { rows: [], held: [], ertad: 0 },
    emptyShows: /No payments yet/,
  },
  {
    path: '/admin/settings',
    get: '/admin/settings',
    full: d.settings,
    shows: /Not set up/,
  },
]

test.each(pages)('$path shows its data', async ({ path, get, full, shows }) => {
  renderApp(path, admin, {
    ...common,
    'GET /admin/categories': d.categories,
    [`GET ${get}`]: full,
  })
  expect((await screen.findAllByText(shows)).length).toBeGreaterThan(0)
})

test.each(pages.filter((x) => x.empty))('$path says it when there is nothing', async ({ path, get, empty, emptyShows }) => {
  renderApp(path, admin, { ...common, [`GET ${get}`]: empty })
  expect((await screen.findAllByText(emptyShows!)).length).toBeGreaterThan(0)
})

test.each(pages)('$path can be tried again after an error', async ({ path, get, full, shows }) => {
  let broken = true
  const { user } = renderApp(path, admin, {
    ...common,
    'GET /admin/categories': d.categories,
    [`GET ${get}`]: () => (broken ? problem(500, 'invalid', 'It broke.') : json(full)),
  })
  const again = (await screen.findAllByRole('button', { name: 'Try again' }))[0]
  broken = false
  await user.click(again)
  expect((await screen.findAllByText(shows)).length).toBeGreaterThan(0)
})

test('a supplier does not get the admin pages', async () => {
  const supplier = {
    ...admin,
    user: { id: 20, name: 'Kartli Fields', role: 'supplier' as const },
    supplier: {
      id: 1,
      name: 'Kartli Fields',
      state: 'active' as const,
      plan: 'free' as const,
      payoutConnected: true,
    },
  }
  const { address } = renderApp('/admin/settings', supplier, {
    'GET /supplier/auctions': null,
  })
  await waitFor(() => expect(address()).toBe('/supplier'))
})

test('deciding a disputed problem: refund a quantity with a reason both read', async () => {
  let decided = false
  const { user, calls } = renderApp('/admin/cases', admin, {
    'GET /admin/cases': () => json(decided ? d.cases.slice(1) : d.cases),
    'POST /admin/cases/problems/40/decide': () => ((decided = true), json(d.cases.slice(1))),
  })
  await screen.findByText(/^2.kg; refund /) // the claimed quantity has its unit (version 5.2)
  await user.click(await screen.findByRole('button', { name: 'Decide' }))
  const dialog = await screen.findByRole('dialog')
  await user.click(within(dialog).getByLabelText(/^Refund/))
  const quantity = within(dialog).getByLabelText('Quantity to refund')
  await user.clear(quantity)
  await user.type(quantity, '1')
  await user.type(within(dialog).getByLabelText('Reason'), 'One kilo is likely.')
  await user.click(within(dialog).getByRole('button', { name: 'Refund' }))
  await waitFor(() =>
    expect(calls.find((x) => x.method === 'POST')?.body).toEqual({
      quantity: 1,
      reason: 'One kilo is likely.',
    }),
  )
  await waitFor(() => expect(screen.queryByText('Onions, Green Hill: 2 kg missing, disputed')).toBeNull())
})

test('refusing sends no quantity', async () => {
  const { user, calls } = renderApp('/admin/cases', admin, {
    'GET /admin/cases': d.cases,
    'POST /admin/cases/problems/40/decide': d.cases.slice(1),
  })
  await user.click(await screen.findByRole('button', { name: 'Decide' }))
  const dialog = await screen.findByRole('dialog')
  await user.click(within(dialog).getByLabelText(/^Refuse/))
  await user.type(within(dialog).getByLabelText('Reason'), 'The supplier weighed it.')
  await user.click(within(dialog).getByRole('button', { name: 'Refuse the refund' }))
  await waitFor(() =>
    expect(calls.find((x) => x.method === 'POST')?.body).toEqual({
      quantity: null,
      reason: 'The supplier weighed it.',
    }),
  )
})

test('suspending needs a reason, lifting shows the supplier active again', async () => {
  const suspended = {
    ...d.supplierDetail,
    state: 'suspended' as const,
    record: d.suspendedDetail.record,
  }
  let now = d.supplierDetail
  const { user, calls } = renderApp('/admin/suppliers/1', admin, {
    ...common,
    'GET /admin/suppliers/1': () => json(now),
    'POST /admin/suppliers/1/suspend': () => json((now = suspended)),
    'POST /admin/suppliers/1/lift': () => json((now = d.supplierDetail)),
  })
  await user.click(await screen.findByRole('button', { name: 'Suspend' }))
  const dialog = await screen.findByRole('dialog')
  await user.type(within(dialog).getByLabelText('Reason'), 'Asked by the supplier.')
  await user.click(within(dialog).getByRole('button', { name: 'Suspend' }))
  await screen.findByText(/Suspended until/)
  expect(calls.find((x) => x.path === '/admin/suppliers/1/suspend')?.body).toEqual({ reason: 'Asked by the supplier.' })
  await user.click(screen.getByRole('button', { name: 'Lift now' }))
  await user.click(
    within(await screen.findByRole('dialog')).getByRole('button', {
      name: 'Lift now',
    }),
  )
  await waitFor(() => expect(screen.queryByText(/Suspended until/)).toBeNull())
})

test('settings: switching Plus off and saving sends all rules', async () => {
  const { user, calls } = renderApp('/admin/settings', admin, {
    ...common,
    'GET /admin/categories': d.categories,
    'GET /admin/settings': d.settings,
    'PUT /admin/settings': d.settings,
  })
  await user.click(await screen.findByLabelText(/^Plus for households/))
  expect(screen.queryByLabelText('Plus fee per 30 days')).toBeNull()
  await user.click(screen.getByRole('button', { name: 'Save the settings' }))
  await waitFor(() =>
    expect(calls.find((x) => x.method === 'PUT')?.body).toEqual({
      rules: { ...d.rules, plusOn: false },
      phone: d.settings.phone,
      email: d.settings.email,
    }),
  )
})

test('a commission rate is saved for its category', async () => {
  const { user, calls } = renderApp('/admin/catalogue?view=categories', admin, {
    ...common,
    'GET /admin/categories': d.categories,
    'PUT /admin/categories/baby': d.categories,
  })
  await user.click(await screen.findByRole('button', { name: 'Change Baby' }))
  const field = within(await screen.findByRole('dialog')).getByLabelText('Commission')
  await user.clear(field)
  await user.type(field, '4.5')
  await user.click(screen.getByRole('button', { name: 'Save the category' }))
  await waitFor(() => expect(calls.find((x) => x.method === 'PUT')?.body).toMatchObject({ commissionPercent: 4.5, newSupplierLimit: 300 }))
})

test('a failed payout can be tried again', async () => {
  const { user, calls } = renderApp('/admin/payments', admin, {
    ...common,
    'GET /admin/payments': d.paymentsPage,
    'POST /admin/payments/301/retry': {
      ...d.payments[0],
      state: 'succeeded',
      canRetry: false,
    },
  })
  const row = (await screen.findByText('The test payout account was removed.')).closest('tr')!
  await user.click(within(row).getByRole('button', { name: 'Try again now' }))
  await waitFor(() => expect(calls.some((x) => x.path === '/admin/payments/301/retry')).toBe(true))
})

test('the demo clock is on the admin pages only', async () => {
  const { unmount } = renderApp('/admin/cases', admin, common)
  await screen.findByRole('button', { name: 'One hour on' })
  unmount()
})

test('a past order of a supplier is not tagged Done beside the sentence "Done."', async () => {
  renderApp('/admin/suppliers/1', admin, {
    ...common,
    'GET /admin/suppliers/1': d.supplierDetail,
  })
  const orders = (await screen.findByRole('heading', { name: 'Orders' })).closest('section')!
  within(orders).getByText(d.supplierDetail.orders[2].status.text)
  expect(within(orders).queryByText('Done')).toBeNull()
})
