import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { expect, test } from 'vitest'
import { GroupCard } from '../src/components/group'
import { captain, dato, eka, payerHome, payerHousehold } from '../dev/member/data5'
import { renderApp, sessions } from './app'
import { groupCards } from './member/data'
import * as sd from './supplier/data'

// Version 5.1: every version 5 screen is on in a build (lib/v5.ts and its flags are gone). Each test opens one screen the way a build serves it.

// Owner feature 10: the server answers the receipt check and save, so a build has "Check a receipt" and its menu link.
test('a member has Check a receipt and its menu link in a build', async () => {
  renderApp('/receipt', sessions.member)
  await screen.findByRole('heading', { level: 1, name: 'Check a receipt' })
  expect(screen.getAllByRole('link', { name: /Check a receipt/ }).length).toBeGreaterThan(0)
})

// Owner feature 5: the server answers the captain calls, so a build has the page and, for a captain, the menu link.
test('a captain has its page and its menu link in a build', async () => {
  renderApp('/captain', eka, { 'GET /member/captain': { page: captain(), text: null } })
  await screen.findByRole('heading', { level: 1, name: 'Your building' })
  expect(screen.getAllByRole('link', { name: /Captain/ }).length).toBeGreaterThan(0)
})

// Owner feature 1: the server answers /api/payer, so a build has the payer's pages and the visitor's way in.
test('a payer has its pages in a build, and a visitor finds "Pay for a home in Georgia"', async () => {
  renderApp('/payer', dato, { 'GET /payer/home': payerHome(1), 'GET /payer/h/1': payerHousehold([]) })
  await screen.findByRole('heading', { level: 1, name: 'Lomidze family’s home' })
})

test('a visitor reaches the payer sign-up from the sign-in page', async () => {
  renderApp('/sign-in', sessions.visitor)
  expect((await screen.findByRole('link', { name: 'Pay for a home in Georgia' })).getAttribute('href')).toBe('/send-home')
})

// Owner feature 4: the server keeps a household's kind and company, so a build offers a small business at sign-up.
test('sign-up offers a small business in a build', async () => {
  const { user } = renderApp('/start', sessions.visitor, { 'GET /areas': [] })
  await user.type(await screen.findByLabelText('Your first name'), 'Manana')
  await user.type(screen.getByLabelText('Email'), 'cafe@example.com')
  await user.type(screen.getByLabelText('Password'), 'long enough 1')
  await user.click(screen.getByRole('button', { name: 'Next' }))
  await user.click(await screen.findByText('A small business'))
  screen.getByLabelText(/Company ID/)
})

// Owner feature 3: the server answers /admin/seasons, so a build has the admin's Seasons page and its menu link.
test('the admin has Seasons in a build', async () => {
  renderApp('/admin/seasons', sessions.admin, { 'GET /admin/seasons': [], 'GET /admin/products': [] })
  await screen.findByRole('heading', { level: 1, name: 'Seasons' })
  expect(screen.getAllByRole('link', { name: /Seasons/ }).length).toBeGreaterThan(0)
})

// Owner feature 9: the server answers P /supplier/early-payout and sends `early`, so a build has "Early payout" on Money.
test('a supplier can switch early payout in a build', async () => {
  renderApp('/supplier/money', sd.kartliSession, { 'GET /supplier/money': sd.money })
  await screen.findByRole('heading', { name: 'Early payout' })
  screen.getByRole('switch', { name: 'Pay me early' })
})

// M-5.6: a weak group card leads with Share in a build; the card's own action steps back beside it.
test('a weak group card offers Share in a build', () => {
  const group = { ...groupCards()[0], weak: 'Groups this small rarely get a bid. 3 more households usually bring one.' }
  render(
    <MemoryRouter>
      <GroupCard group={group} action={<button type="button">Join</button>} />
    </MemoryRouter>,
  )
  screen.getByText(group.weak)
  expect(screen.getByRole('link', { name: 'Share' }).getAttribute('href')).toBe(`/s/${group.code}`)
  screen.getByRole('button', { name: 'Join' })
})
