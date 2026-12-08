import type { GroupCard, GroupPage, Product, Session } from '../../api/types'
import { categories, groupPageV5, groupV5, householdV5, productV5, terms } from './v5'

// The worked example of PRODUCT.md 6. All made up.

const session = {
  now: '2026-12-19T06:00:00Z',
  today: '2026-12-19',
  help: { phone: '+995 555 00 00 00', email: 'help@example.com' },
  plusOn: true,
  plansOn: true,
  demo: { people: ['nino', 'keti', 'kartli', 'admin'] },
  terms,
  categories,
  payer: null,
} satisfies Partial<Session>

export const visitor: Session = {
  ...session,
  user: null,
  household: null,
  supplier: null,
  unread: 0,
}
export const nino: Session = {
  ...session,
  user: { id: 1, name: 'Nino', role: 'member' },
  household: {
    id: 1,
    name: 'Lomidze family',
    areaId: 1,
    areaName: 'Green Hill',
    prefers: 'door',
    askDelivery: false,
    ...householdV5,
  },
  supplier: null,
  unread: 3,
}
export const admin: Session = {
  ...session,
  user: { id: 2, name: 'Admin', role: 'admin' },
  household: null,
  supplier: null,
  unread: 0,
}

const base = { smallest: 1, most: 50 }
const potatoes: Product = {
  ...base,
  id: 1,
  name: 'Potatoes',
  category: 'freshProduce',
  ...productV5('freshProduce'),
  unit: 'kg',
  accept: 'Class 1, washed or not, 4 to 8 cm',
}

const shop = { price: 1.8, source: 'Demo price check', seenOn: '2026-12-10' }
const open = {
  areaName: 'Green Hill',
  day: '2026-12-26',
  deliveryText: 'Delivery between Thu 24 and Sat 26 Dec; the day and time are known after the auction',
  closesAt: '2026-12-20T16:00:00Z',
  endsAt: null,
  state: 'open',
  stateText: 'No price yet. You can join until Sun 20 Dec, 20:00.',
  shopPrice: null,
  comparison: null,
  mine: null,
  record: null,
  waitingFor: null,
  ...groupV5,
} as const
const live = {
  ...open,
  state: 'auction',
  endsAt: '2026-12-20T16:00:00Z',
  stateText: 'Live price. You can join until Sun 20 Dec, 20:00 (a little later if bids come at the end).',
} as const

export const groups: GroupCard[] = [
  {
    ...live,
    code: 'potatoes',
    product: potatoes,
    households: 14,
    quantity: 120,
    price: {
      kind: 'live',
      price: 1.33,
      bids: 4,
      ceiling: 1.6,
      ceilingText: 'Never above 1.60',
      next: { from: 160, price: 1.25, missing: 40 },
    },
    shopPrice: shop,
    comparison: { ...shop, percentBelow: 26, difference: 0.47, forAmount: 4.7 },
    mine: 10,
  },
  {
    ...live,
    code: 'powder',
    product: {
      ...base,
      id: 2,
      name: 'Washing powder, pack of 3 kg',
      category: 'cleaning',
  ...productV5('cleaning'),
      unit: 'pack',
      accept: '',
    },
    households: 8,
    quantity: 10,
    price: {
      kind: 'live',
      price: null,
      bids: 0,
      ceiling: 22.9,
      ceilingText: 'Never above 22.90',
      next: null,
    },
  },
  {
    ...open,
    code: 'cat',
    product: {
      ...base,
      id: 3,
      name: 'Cat food, dry',
      category: 'pets',
  ...productV5('pets'),
      unit: 'kg',
      accept: '',
    },
    households: 5,
    quantity: 14,
    price: {
      kind: 'none',
      opensAt: '2026-12-18T16:00:00Z',
      text: 'No price yet. Suppliers bid from Fri 18 Dec, 20:00.',
      lastRound: null,
    },
    shopPrice: { ...shop, price: 11.2 },
  },
  {
    ...open,
    code: 'nappies',
    product: {
      ...base,
      id: 4,
      name: 'Nappies, pack of 60',
      category: 'baby',
  ...productV5('baby'),
      unit: 'pack',
      accept: '',
    },
    households: 1,
    quantity: 2,
    price: {
      kind: 'none',
      opensAt: '2026-12-18T16:00:00Z',
      text: 'No supplier for this yet',
      lastRound: null,
    },
    mine: 2,
  },
  {
    ...open,
    code: 'tv',
    state: 'answering',
    stateText: 'Final price 1249.00. Pay until Mon 21 Dec, 20:02.',
    product: {
      ...base,
      id: 5,
      name: 'Television, 55 inch',
      category: 'homeElectronics',
  ...productV5('homeElectronics'),
      unit: 'piece',
      accept: '',
    },
    households: 23,
    quantity: 23,
    price: { kind: 'final', price: 1249 },
    shopPrice: { ...shop, price: 1199 },
    comparison: {
      ...shop,
      price: 1199,
      percentBelow: null,
      difference: -50,
      forAmount: null,
    },
  },
]

export const groupPage: GroupPage = {
  ...groups[0],
  viewer: 'ownArea',
  otherAreaText: null,
  ...groupPageV5,
  canJoin: true,
  suggestedAmount: 10,
  auto: null,
  myWishes: [],
  waitingFor: null,
  stopReason: null,
  winner: null,
  timeline: [
    {
      key: 'auctionOpens',
      label: 'Auction opens',
      at: '2026-12-18T16:00:00Z',
      day: null,
      done: true,
    },
    {
      key: 'joiningEnds',
      label: 'Joining and auction until',
      at: '2026-12-20T16:00:00Z',
      day: null,
      done: false,
    },
    {
      key: 'payUntil',
      label: 'Pay until',
      at: '2026-12-21T16:00:00Z',
      day: null,
      done: false,
    },
    {
      key: 'ordered',
      label: 'Ordered',
      at: '2026-12-21T16:00:00Z',
      day: null,
      done: false,
    },
    {
      key: 'delivery',
      label: 'Delivery',
      at: null,
      day: '2026-12-26',
      done: false,
    },
  ],
  sharePath: '/g/potatoes',
}

export const months = [0, 12.4, 18.9, 9.3, 22.6, 31.2, -3.4, 14.8, 27.5, 36.1, 41.7, 23.35].map((value, i) => ({
  month: `2026-${String(i + 1).padStart(2, '0')}`,
  value,
}))
