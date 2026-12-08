import { screen } from '@testing-library/react'
import { expect, test, vi } from 'vitest'
import { renderApp, sessions } from './app'

// A build while the server has no v5 endpoints yet (lib/v5.ts): no page or link leads to one of them, so nothing ends in a 404.
vi.mock('../src/lib/v5', () => ({ v5Live: false }))

test.each(['/captain', '/receipt', '/payer', '/send-home'])('%s is not a page yet', async (path) => {
  renderApp(path, path === '/payer' ? sessions.payer : sessions.member)
  await screen.findByRole('heading', { level: 1, name: /no page at this address/ })
})

test('the member menu has no link to an unbuilt page', async () => {
  renderApp('/plus', sessions.member, { 'GET /member/plus': undefined })
  await screen.findAllByRole('link', { name: /Household/ })
  expect(screen.queryByRole('link', { name: /Check a receipt/ })).toBeNull()
})
