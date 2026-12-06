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

test('before the auction there is no price, and the shop price stands for comparison', () => {
  const now = show(of('nappies'))
  expect(now).toContain('No price yet')
  expect(now).toContain('Shop price 32.90 ₾ per pack')
})

test('the own amount is on the card', () => {
  expect(show(of('potatoes'))).toContain('You want 10 kg')
})

test('a stopped group says why', () => {
  expect(show(of('oil'))).toContain('Stopped: no supplier made a valid bid.')
})
