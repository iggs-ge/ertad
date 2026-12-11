import { render, screen, within } from '@testing-library/react'
import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { expect, test } from 'vitest'
import type { CaptainPage, Forecast } from '../src/api/types'
import { notCounted, notCountedText } from '../src/components/supplier/AuctionList'
import { PayBar } from '../src/components/ui'
import { captain, dato, eka, payerHome } from '../dev/member/data5'
import * as a from './admin/data'
import { renderApp } from './app'
import * as d from './supplier/data'

// Version 5.1, tester's findings after the switch-on, web (DECISIONS). Made-up data.

const kartli = d.kartliSession

// ---- 1: the quantity a supplier bids on adds up ----

test('the business amount that does not count is an addition to the quantity, never a bare "sure, maybe" beside it', async () => {
  // White Cow's milk at S: 32 l counted (Q) for 7 households; sure 30 l, maybe 17 l (2 l of a home without automatic yes + Hill Office's 15 l).
  const milk = { ...d.liveRows[0], quantity: 32, households: 7, sure: 30, maybe: 17, automaticAtLowest: 30 }
  expect(notCounted(milk)).toBe(15)
  expect(notCountedText({ ...milk, product: { ...milk.product, unit: 'l' } })).toMatch(/^\+ 15\sl maybe from businesses, not counted for the price$/)
  // Only home amounts not on automatic: everything counts, nothing to add.
  expect(notCountedText({ ...milk, sure: 30, maybe: 2 })).toBeNull()
  // After the end the split is of other wishes: nothing is said.
  expect(notCounted({ ...milk, state: 'answering' })).toBe(0)

  renderApp('/supplier', kartli, { 'GET /supplier/auctions': { ...d.auctions, live: [milk] } })
  const card = (await screen.findByText('32 kg for 7 households', { exact: false })).closest('a')!
  within(card).getByText(/^\+ 15\skg maybe from businesses, not counted for the price$/)
  expect(within(card).queryByText(/sure,/)).toBeNull()
})

// ---- 3: the forecast carries information ----

const past = (id: number, name: string): Forecast['rows'][number] => ({
  product: { ...d.apples, id, name },
  areaName: 'Green Hill',
  place: null,
  weeks: ['2026-12-21', '2026-12-28'].map((week) => ({ week, low: 0, high: 11, subscriptions: 0, inGroup: false, text: '0–11 kg, from past rounds' })),
})

test('products with subscriptions come first in full; those only seen in past rounds fold into one light list', async () => {
  const potatoes: Forecast['rows'][number] = {
    product: d.potatoes,
    areaName: 'Green Hill',
    place: null,
    weeks: [
      { week: '2026-12-21', low: 40, high: 55, subscriptions: 9, inGroup: false, text: '40–55 kg, from 9 subscriptions' },
      { week: '2026-12-28', low: 0, high: 30, subscriptions: 0, inGroup: false, text: '0–30 kg, from past rounds' },
    ],
  }
  const forecast: Forecast = { pro: true, upsell: null, note: 'From subscriptions and the last 4 rounds.', rows: [past(2, 'Apples'), past(3, 'Bananas'), potatoes] }
  renderApp('/supplier/forecast', kartli, { 'GET /supplier/forecast': forecast })
  const weeks = await screen.findAllByRole('list', { name: 'Weeks ahead, in kg' })
  expect(weeks).toHaveLength(1) // only Potatoes is drawn
  // A past-rounds week is drawn light, a week with subscriptions in full.
  expect(weeks[0].querySelectorAll('[data-past]')).toHaveLength(1)
  const also = screen.getByRole('list', { name: 'Seen in past rounds' })
  expect(within(also).getAllByRole('listitem').map((x) => x.textContent)).toEqual(['Apples Green Hill0–11 kg', 'Bananas Green Hill0–11 kg'])
  screen.getByRole('heading', { name: 'Also seen in past rounds' })
  // Potatoes stands before the list.
  expect(weeks[0].compareDocumentPosition(also) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
})

const fourWeeks = (low: number, high: number, text: string) => ['2026-12-21', '2026-12-28', '2027-01-04', '2027-01-11'].map((week) => ({ week, low, high, subscriptions: 3, inGroup: false, text }))

test('a product alone in its unit with the same 4 weeks is one line, not 4 full bars; same weeks on a shared scale stay drawn', async () => {
  const eggs: Forecast['rows'][number] = { product: { ...d.apples, id: 9, name: 'Eggs', unit: 'pack' }, areaName: 'Green Hill', place: null, weeks: fourWeeks(0, 18, '0–18 packs, from 3 subscriptions') }
  const potatoes: Forecast['rows'][number] = { product: d.potatoes, areaName: 'Green Hill', place: null, weeks: fourWeeks(10, 20, '10–20 kg, from 3 subscriptions') }
  const onions: Forecast['rows'][number] = { product: { ...d.apples, id: 8, name: 'Onions' }, areaName: 'Green Hill', place: null, weeks: fourWeeks(30, 45, '30–45 kg, from 3 subscriptions') }
  renderApp('/supplier/forecast', kartli, { 'GET /supplier/forecast': { pro: true, upsell: null, note: 'From subscriptions and the last 4 rounds.', rows: [eggs, potatoes, onions] } })
  await screen.findByText('Each of the next 4 weeks from Mon 21 Dec: 0–18 packs, from 3 subscriptions')
  expect(screen.queryByRole('list', { name: 'Weeks ahead, in pack' })).toBeNull()
  expect(screen.getAllByRole('list', { name: 'Weeks ahead, in kg' })).toHaveLength(2)
})

// ---- 4: the pay bar is in view on a desk ----

test('the pay bar sticks to the bottom on a desk and is fixed on a phone', () => {
  render(
    <PayBar total="24.58 ₾" deadline="pay by today, 20:00">
      <button type="button">Pay for all</button>
    </PayBar>,
  )
  const bar = screen.getByText('24.58 ₾').closest('div')!.parentElement!.parentElement!
  expect(bar.className).toMatch(/lg:sticky/)
  expect(bar.className).toMatch(/lg:bottom-4/)
  expect(bar.className).toMatch(/max-lg:fixed/)
})

// ---- 5: the captain's done drops fold by month ----

const done = (id: number, day: string): CaptainPage['drops'][number] => ({
  id,
  supplierName: 'White Cow Dairy',
  day,
  window: null,
  captainCode: null,
  wasHomeUntil: null,
  text: 'Confirmed with your captain code at 18:10',
  orders: [
    { id: id * 10, flat: 'flat 5', product: 'Milk', amount: 2, unit: 'l', state: 'confirmed', handedOn: 'by code at 19:00', until: null, text: 'Handed on by code at 19:00' },
  ],
})

test('the captain sees coming drops first and done drops folded by month, newest open', async () => {
  const base = captain()
  const page: CaptainPage = { ...base, drops: [...base.drops, done(7, '2026-12-01'), done(8, '2026-11-24'), done(9, '2026-11-10')] }
  renderApp('/captain', eka, { 'GET /member/captain': { page, text: null } })
  const coming = (await screen.findByRole('heading', { name: 'Deliveries to your door' })).closest('section')!
  expect(within(coming).queryByText('Tue 1 Dec')).toBeNull()
  const doneSection = screen.getByRole('heading', { name: 'Done' }).closest('section')!
  const months = doneSection.querySelectorAll('details')
  expect([...months].map((x) => [x.querySelector('summary')!.textContent, x.open])).toEqual([
    ['December 2026 · 1', true],
    ['November 2026 · 2', false],
  ])
  // The rule stands before the long done list.
  expect(screen.getByText(base.rule).compareDocumentPosition(doneSection) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
})

// ---- 6: the payer's month is said once ----

test('the payer month: two numbers without the same sentence, ink for no saving, one quiet line when nothing was sent', async () => {
  const home = { ...payerHome(0), households: [] }
  const { unmount } = renderApp('/payer', dato, { 'GET /payer/home': home })
  await screen.findByText('Sent this month')
  expect(screen.queryByText(home.month.text)).toBeNull()
  expect(screen.getByText('31.40 ₾', { exact: false }).className).toMatch(/text-good/)
  unmount()

  renderApp('/payer', dato, { 'GET /payer/home': { ...home, month: { sent: 0, saved: 0, text: 'December: so far you sent 0.00 ₾ and saved 0.00 ₾.' } } })
  await screen.findByText('Nothing sent this month yet.')
  expect(screen.queryByText('Sent this month')).toBeNull()
  expect(screen.queryByText('Saved against shop prices')).toBeNull()
})

// ---- 8: a closed season shows when it opens next, its rule in words ----

test('a closed season says its next dates and its rule in words', async () => {
  const rows = a.seasons.map((x) =>
    x.name === 'Easter feast'
      ? { ...x, thisYear: { from: '2026-03-22', to: '2026-04-11' }, next: { from: '2027-04-11', to: '2027-05-01' } }
      : x.name === 'Firewood and gas'
        ? { ...x, next: x.thisYear }
        : x,
  )
  renderApp('/admin/seasons', a.adminSession, { 'GET /admin/cases': a.cases, 'GET /admin/categories': a.categories, 'GET /admin/products': a.products, 'GET /admin/seasons': rows })
  const easter = (await screen.findByRole('button', { name: 'Easter feast' })).closest('li')!
  within(easter).getByText(/^Next: Sun 11 Apr to Sat 1 May 2027/)
  const firewood = screen.getByRole('button', { name: 'Firewood and gas' }).closest('li')!
  within(firewood).getByText(/^Now Tue 1 Sep to Thu 31 Dec/)
  within(firewood).getByText('1 Sep to 31 Dec, every year')
  expect(document.body.textContent).not.toMatch(/month-day|This year/)
})

// ---- 7: targets at least 44 px ----

test('the back link and the admin rail are at least 44 px high', async () => {
  renderApp('/admin/seasons', a.adminSession, { 'GET /admin/cases': a.cases, 'GET /admin/categories': a.categories, 'GET /admin/products': a.products, 'GET /admin/seasons': a.seasons })
  // The season name opens its dialog: a target of 44 px too (5.1 findings; it was 26 px).
  expect((await screen.findByRole('button', { name: 'Easter feast' })).className).toMatch(/min-h-11/)
  const rail = screen.getAllByRole('link', { name: /Seasons/ })
  expect(rail.some((x) => x.className.includes('min-h-11'))).toBe(true)
  expect(document.querySelector('.min-h-8, .min-h-9, .min-h-10')).toBeNull()
  for (const logo of screen.getAllByRole('link', { name: 'Ertad, overview' })) expect(logo.className).toMatch(/min-h-11/)
})

test('a name button or table link styled as a link is a 44 px target (DESIGN 4; seasons, areas, products, suppliers)', () => {
  const files: string[] = []
  const walk = (dir: string) => {
    for (const name of readdirSync(dir)) {
      const path = join(dir, name)
      if (statSync(path).isDirectory()) walk(path)
      else if (name.endsWith('.tsx')) files.push(path)
    }
  }
  walk(join(__dirname, '../src'))
  const small = files.flatMap((f) =>
    readFileSync(f, 'utf8')
      .split('\n')
      .map((line, i) => ({ line, at: `${f}:${i + 1}` }))
      .filter(({ line }) => /<button\b.*\$\{linkClass\}/.test(line) && !line.includes('min-h-11'))
      .map((x) => x.at),
  )
  expect(small).toEqual([])
})
