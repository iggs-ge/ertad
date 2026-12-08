import * as data from './data'
import type { ExistingWish, GroupPage, ListRow, Problem, Product, Saved } from '../../src/api/types'
import { json } from '../app'

// On top of the made-up data of data.ts.

const cards = [...data.groupCards(), ...data.ownGroups()]

export const group = (code: string, more: Partial<GroupPage> = {}): GroupPage => ({ ...data.groupPage(cards.find((x) => x.code === code)!, 'ownArea', []), ...more })

export const refused = (code: Problem['code'], detail: string, wish: Partial<ExistingWish>) =>
  json(
    {
      status: 409,
      title: detail,
      detail,
      code,
      errors: null,
      retryAt: null,
      wish: { productId: 1, productName: 'Potatoes', amount: 1, unit: 'kg', wishId: null, day: null, subscriptionId: null, subscriptionName: null, ...wish },
    },
    409,
  )

export const row = (product: Product | null, more: Partial<ListRow> = {}): ListRow => ({
  written: product?.name ?? 'something',
  product,
  amount: product ? 2 : null,
  howOften: 'once',
  freeText: product ? '' : 'something',
  freeAmount: null,
  near: [],
  maxPrice: null,
  notes: [],
  shopPrice: null,
  existing: null,
  auto: null,
  possible: product && { day: data.DAY, closesAt: '2026-12-25T16:00:00Z', groupCode: null, firstDay: data.DAY, text: 'We start a group for Thu 31 Dec.' },
  ...more,
})

export const saved = (...texts: string[]): Saved => ({ things: texts.map((text) => ({ text, wish: null, subscriptionId: null, addedTo: null })), note: 'We tell you here in the app.' })
