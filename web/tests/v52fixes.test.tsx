import { screen, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import type { Forecast } from '../src/api/types'
import { share } from '../dev/member/data5'
import { problem, renderApp, sessions } from './app'
import * as d from './supplier/data'

// Version 5.2, review and final check findings, web. Made-up data.

// ---- the short forecast list shows one range per product, never joined week sentences ----

type Week = Forecast['rows'][number]['weeks'][number]
const past = (week: string, low: number | null, high: number | null, text: string): Week => ({ week, low, high, subscriptions: 0, inGroup: false, text })

test('"Seen in past rounds": one range per product, the highest week; below the minimum one plain line', async () => {
  const honey: Forecast['rows'][number] = {
    product: d.potatoes,
    areaName: 'Green Hill',
    place: null,
    weeks: [past('2026-12-21', 0, 0, 'Nothing due'), past('2026-12-28', null, null, 'Too few households to show a number')],
  }
  const yoghurt: Forecast['rows'][number] = {
    product: { ...d.potatoes, id: 99, name: 'Yoghurt' },
    areaName: 'Green Hill',
    place: null,
    weeks: [past('2026-12-21', 0, 11, '0–11 kg, from past rounds'), past('2026-12-28', 4, 15, '4–15 kg, from past rounds')],
  }
  renderApp('/supplier/forecast', d.kartliSession, { 'GET /supplier/forecast': { pro: true, upsell: null, note: 'From subscriptions and the last 4 rounds.', rows: [honey, yoghurt] } })
  const list = await screen.findByRole('list', { name: 'Seen in past rounds' })
  within(list).getByText('Too few households to show a number')
  within(list).getByText('4–15 kg')
  expect(list.textContent).not.toMatch(/;/)
})

// ---- the share page says the number of households once ----

test('/s/:code: the households stand once, in the windows strip; the heading says the amount', async () => {
  renderApp('/s/potatoes', sessions.visitor, { 'GET /share/potatoes': { ...share('potatoes', d.potatoes, 13), quantity: 110 } })
  await screen.findByText('110 kg wanted together')
  expect(screen.getAllByText(/13 households/)).toHaveLength(1)
})

test('/s/:code below the privacy minimum: no count anywhere, "a few neighbours" once', async () => {
  renderApp('/s/potatoes', sessions.visitor, { 'GET /share/potatoes': share('potatoes', d.potatoes, null) })
  await screen.findByText('Neighbours are buying together')
  expect(screen.getAllByText(/a few neighbours/i)).toHaveLength(1)
})

// ---- an old or foreign link opened while signed out ----

test('a checkout link opened while signed out offers "Sign in" back to it, not "Try again"', async () => {
  renderApp('/test-pay/t9', sessions.visitor, { 'GET /test-provider/checkouts/t9': () => problem(401, 'notSignedIn', 'Please sign in.') })
  const link = within(await screen.findByRole('alert')).getByRole('link', { name: 'Sign in' })
  expect(link.getAttribute('href')).toBe('/sign-in?to=%2Ftest-pay%2Ft9')
  expect(screen.queryByRole('button', { name: 'Try again' })).toBeNull()
})

test('/s/:code: the link field gives way at 390 px, the Copy button keeps its word on one line', async () => {
  renderApp('/s/potatoes', sessions.visitor, { 'GET /share/potatoes': share('potatoes', d.potatoes, 13) })
  const copy = await screen.findByRole('button', { name: 'Copy' })
  expect(copy.className).toMatch(/\bshrink-0\b/)
  expect(copy.className).toMatch(/\bwhitespace-nowrap\b/)
  expect(screen.getByLabelText('Link').className).toMatch(/\bmin-w-0\b/)
})
