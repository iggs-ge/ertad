import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, expect, test, vi } from 'vitest'
import { dato, payerHome } from '../../dev/member/data5'
import { json, renderApp, sessions } from '../app'
import { household, orderPages, plus } from './data'

// Version 5.2, payer abroad: the points left open by 5.1 (PRODUCT M-10.3, P-20, M-1, M-12). All data made up.

afterEach(() => vi.unstubAllGlobals())

const withPayer = {
  ...sessions.member,
  household: { ...sessions.member.household!, hasPayer: true },
}
const NO_RETURN = /^Orders your payer pays get no Plus return\./
const payerText = 'Orders your payer pays get no Plus return.'
const allText = `${payerText} Every order of your last 30 days was paid by Dato, so Plus would return nothing on them.`

test('M-10.3: while a payer pays, Plus says payer orders get no return, in the server’s words', async () => {
  renderApp('/plus', withPayer, {
    'GET /member/plus': { ...plus(), payerText },
  })
  await screen.findByText(NO_RETURN)
})

test('M-10.3: without a payer the line is not there', async () => {
  renderApp('/plus', sessions.member, { 'GET /member/plus': plus() })
  await screen.findByText(/Pays off from about 134/)
  expect(screen.queryByText(NO_RETURN)).toBeNull()
})

test('M-10.3: Join is not offered when every order of the last 30 days was paid by the payer, not even a card to save', async () => {
  const page = {
    ...plus(),
    member: null,
    canJoin: false,
    needsCard: true,
    charging: false,
    review: null,
    period: null,
    last30Days: 0,
  }
  renderApp('/plus', withPayer, {
    'GET /member/plus': {
      ...page,
      payerText: allText,
      paysOffText: 'Pays off from about 134 ₾ of orders per 30 days. Your last 30 days: 0.00 ₾',
    },
  })
  // v5.2 UX walk: the reason comes first, under the h1, once; the offer follows as facts only (the full test is in tests/v52ux.test.tsx).
  const reason = await screen.findByText(allText)
  expect(screen.getAllByText(allText)).toHaveLength(1)
  screen.getByText(/offered again once your household pays an order with its own card/)
  expect(reason.compareDocumentPosition(screen.getByRole('heading', { name: 'What Plus is' })) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  expect(screen.queryByRole('heading', { name: 'Join' })).toBeNull()
  expect(screen.queryByRole('button', { name: /Join Plus/ })).toBeNull()
  expect(screen.queryByRole('button', { name: /Save a test card/ })).toBeNull()
})

test('M-1: a new payer sees the recovery code once, on the payer pages, and it goes after "I saved it"', async () => {
  let signedUp = false
  const { user } = renderApp('/send-home', sessions.visitor, {
    'GET /session': () => json(signedUp ? dato : sessions.visitor),
    'GET /payer/home': { ...payerHome(0), households: [] },
    'POST /account/payer-sign-up': () => {
      signedUp = true
      return json({ session: dato, recoveryCode: 'Pq7m-2xTp-9bWe' })
    },
  })
  await user.type(await screen.findByLabelText('Your first name'), 'Dato')
  await user.type(screen.getByLabelText('Email'), 'dato@example.invalid')
  await user.type(screen.getByLabelText('Password'), 'long enough password')
  await user.click(screen.getByRole('button', { name: 'Make my account' }))
  await screen.findByText('Pq7m-2xTp-9bWe')
  await user.click(screen.getByRole('button', { name: 'I saved it' }))
  await waitFor(() => expect(screen.queryByText('Pq7m-2xTp-9bWe')).toBeNull())
})

test('M-1: a payer makes a new recovery code on Card, after saying yes', async () => {
  const { user, calls } = renderApp('/payer/card', dato, {
    'GET /payer/home': { ...payerHome(0), recoveryAt: '2026-12-09T08:00:00Z' },
    'POST /account/recovery-code': { code: 'Zx4v-7Kd9-Rw2x' },
  })
  await screen.findByText(/Your code was made on/)
  await user.click(await screen.findByRole('button', { name: 'Make a new recovery code' }))
  await user.click(
    within(await screen.findByRole('dialog')).getByRole('button', {
      name: 'Make a new code',
    }),
  )
  await screen.findByText('Zx4v-7Kd9-Rw2x')
  expect(calls.filter((x) => x.path === '/account/recovery-code')).toHaveLength(1)
})

test('M-12.2: a new payer’s Card page does not read as if the typed limit applied', async () => {
  const newText = 'Limit while you are new: 150.00 ₾ per 30 days, until 2 deliveries were confirmed by code with no dispute. Deliveries through a building captain do not count.'
  const home = payerHome(0)
  const limitText =
    'While you are new: 0.00 ₾ used of 150.00 ₾ in the last 30 days. Your limit of 400.00 ₾ for Lomidze family applies after 2 deliveries confirmed by code with no dispute.'
  renderApp('/payer/card', dato, {
    'GET /payer/home': {
      ...home,
      isNew: true,
      newText,
      households: [{ ...home.households[0], limit: 400, used: 0, cap: 150, limitText }],
    },
  })
  await screen.findByText(limitText)
  expect(screen.queryByText(/used of 400.00/)).toBeNull()
})

test('M-12.3: the payer’s order page says "Paid by you"', async () => {
  const order = { ...orderPages()[0], code: null, paidBy: 'Paid by you' }
  renderApp(`/payer/h/1/orders/${order.id}`, dato, {
    [`GET /payer/h/1/orders/${order.id}`]: order,
  })
  await screen.findByText('Paid by you')
})

test('M-12.1: while the household’s own link waits, no new link is offered, and ending it withdraws the invitation', async () => {
  const page = household()
  const waiting = {
    ...page,
    payer: {
      link: {
        id: 4,
        state: 'invited' as const,
        payerName: null,
        limit: null,
        text: 'Your link for someone abroad works until Sat 19 Dec, 10:00. Nobody has opened it yet.',
        canAccept: false,
        canEnd: true,
      },
      canInvite: false,
    },
  }
  const { user } = renderApp('/household', sessions.member, {
    'GET /member/household': waiting,
  })
  await screen.findByText(/Nobody has opened it yet/)
  expect(screen.queryByRole('button', { name: 'Make a link for the payer' })).toBeNull()
  await user.click(screen.getByRole('button', { name: 'Withdraw the invitation' }))
  const dialog = await screen.findByRole('dialog')
  within(dialog).getByText(/nothing is held on anyone’s card/)
  expect(dialog.textContent).not.toMatch(/held on their card/)
})

test('M-12.1: a payer’s offer is declined, not "ended"', async () => {
  const page = household()
  const offer = {
    ...page,
    payer: {
      link: {
        id: 5,
        state: 'invited' as const,
        payerName: 'Dato',
        limit: 150,
        text: 'Dato offers to pay for your orders from abroad.',
        canAccept: true,
        canEnd: true,
      },
      canInvite: false,
    },
  }
  const { user } = renderApp('/household', sessions.member, {
    'GET /member/household': offer,
  })
  await screen.findByRole('button', { name: 'Accept Dato' })
  expect(screen.queryByRole('button', { name: 'Make a link for the payer' })).toBeNull()
  await user.click(screen.getByRole('button', { name: 'Decline the offer' }))
  await screen.findByRole('dialog', { name: 'Decline Dato’s offer?' })
})
