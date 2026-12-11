import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { expect, test } from 'vitest'
import type { GroupCard as Group } from '../../src/api/types'
import { GroupCard } from '../../src/components/group'
import { groupCards, ownGroups } from './data'

// M-4: a group card says the price the server sent, how it compares, and what is next. It never works out money itself.

const text = (element: Element) => element.textContent?.replaceAll('\u00a0', ' ') ?? ''
const show = (group: Group) =>
  text(
    render(
      <MemoryRouter>
        <GroupCard group={group} action={null} />
      </MemoryRouter>,
    ).container,
  )
const of = (code: string) => [...groupCards(), ...ownGroups()].find((x) => x.code === code)!

test('a live auction shows its price, the comparison and the next lower price', () => {
  const now = show(of('powder'))
  expect(now).toContain('Live auction')
  expect(now).toContain('22.40 ₾')
  expect(now).toContain('16% below the shop price')
  expect(now).toContain('From 15 packs: 21.90 ₾ (4 packs more needed)')
})

test('a live auction without a bid waits for the first one', () => {
  expect(show(of('catfood'))).toContain('Waiting for the first bid')
})

test('before the auction the card leads with the shop price and when bidding opens (v5)', () => {
  const now = show(of('nappies'))
  expect(now).toContain('32.90 ₾ per pack in the shop')
  expect(now).toContain('Bidding opens')
})

test('the own amount is on the card', () => {
  expect(show(of('potatoes'))).toContain('You want 10 kg')
})

test('a stopped group says why', () => {
  expect(show(of('oil'))).toContain('Stopped: no supplier made a valid bid.')
})

test('M-4: households and quantity stand in one line under the name, with no wall band; no separator hangs without a second part', () => {
  const g = of('nappies')
  const now = show({ ...g, shopPrice: null, households: 3, quantity: 12, few: false, mine: null })
  expect(now).toMatch(/3 households · 12 packs? together/)
  expect(now).not.toMatch(/·\s*$|No price yet ·/)
  expect(show({ ...g, few: true, households: null, quantity: null, mine: null })).toContain('A few neighbours')
})

test('firewood is priced per m³, never "per m3" (unitName)', () => {
  const nappies = of('nappies')
  const firewood = { ...nappies, product: { ...nappies.product, name: 'Firewood', unit: 'm3' as const }, shopPrice: nappies.shopPrice && { ...nappies.shopPrice, price: 180 } }
  const now = show(firewood)
  expect(now).toContain('180.00 ₾ per m³ in the shop')
  expect(now).not.toContain('m3')
})
