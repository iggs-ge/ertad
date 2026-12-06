import type {
  AuctionPage,
  AuctionRow,
  AuctionsPage,
  BidForm,
  DeliveryRow,
  Notification,
  PickupPoint,
  Product,
  Session,
  SupplierMoney,
  SupplierOrderPage,
  SupplierOrderRow,
  SupplierOwnProfile,
  SupplierProblem,
  SupplierProfile,
  SupplierTerms,
} from '../../src/api/types'

// Made-up answers of the supplier API (TECHNICAL.md 15), along the worked example of PRODUCT.md 6.
// Saturday 19 Dec 2026, 10:00 in Tbilisi. The potatoes auction of Green Hill is live until Sun 20 Dec, 20:00.
// Also the data of the mock in web/dev/supplier.

export const NOW = '2026-12-19T06:00:00Z'
export const TODAY = '2026-12-19'

export const kartliSession: Session = {
  now: NOW,
  today: TODAY,
  user: { id: 20, name: 'Kartli Fields', role: 'supplier' },
  household: null,
  supplier: {
    id: 1,
    name: 'Kartli Fields',
    state: 'active',
    plan: 'free',
    payoutConnected: true,
  },
  unread: 2,
  help: { phone: '+995 555 00 00 00', email: 'help@example.com' },
  plusOn: true,
  plansOn: true,
  demo: { people: ['nino', 'keti', 'kartli', 'admin'] },
}

const product = (id: number, name: string, unit: Product['unit'], accept: string, category: Product['category'] = 'freshProduce'): Product => ({
  id,
  name,
  category,
  unit,
  smallest: 1,
  most: 50,
  accept,
})

export const potatoes = product(1, 'Potatoes', 'kg', 'Washed, not green, size 5 to 8 cm')
export const apples = product(2, 'Apples', 'kg', 'Sweet, not soft, any colour')
export const onions = product(3, 'Onions', 'kg', 'Yellow, dry')
export const carrots = product(4, 'Carrots', 'kg', 'Orange, not bent')
export const tomatoes = product(5, 'Tomatoes', 'kg', 'Red, firm')

export const shop: PickupPoint = {
  id: 7,
  name: 'Kartli Fields shop',
  address: '5 Market Street',
  hours: 'Mon to Sat 09:00 to 20:00',
}

const row = (x: Partial<AuctionRow> & Pick<AuctionRow, 'groupId' | 'product'>): AuctionRow => ({
  code: `g${x.groupId}abcdefgh`.slice(0, 10),
  areaName: 'Green Hill',
  day: '2026-12-26',
  state: 'auction',
  opensAt: '2026-12-18T16:00:00Z',
  endsAt: '2026-12-20T16:00:00Z',
  households: 13,
  quantity: 110,
  automaticAtLowest: 78,
  ceiling: 1.6,
  lowest: 1.4,
  bids: 2,
  myPrice: 1.4,
  leading: true,
  myBid: 'active',
  ...x,
})

export const liveRows: AuctionRow[] = [
  row({
    groupId: 11,
    product: potatoes,
    households: 14,
    quantity: 120,
    automaticAtLowest: 78,
    ceiling: 1.6,
    lowest: 1.4,
    bids: 2,
    myPrice: 1.4,
    leading: true,
  }),
  row({
    groupId: 12,
    product: carrots,
    households: 6,
    quantity: 18,
    automaticAtLowest: 0,
    ceiling: 2.1,
    lowest: 1.95,
    bids: 1,
    myPrice: null,
    leading: false,
    myBid: null,
  }),
]
export const comingRows: AuctionRow[] = [
  row({
    groupId: 13,
    product: onions,
    state: 'open',
    day: '2027-01-02',
    opensAt: '2026-12-25T16:00:00Z',
    endsAt: null,
    households: 9,
    quantity: 22,
    automaticAtLowest: 0,
    ceiling: null,
    lowest: null,
    bids: 0,
    myPrice: null,
    leading: false,
    myBid: null,
  }),
]
export const endedRows: AuctionRow[] = [
  row({
    groupId: 9,
    product: apples,
    state: 'ordered',
    day: '2026-12-19',
    endsAt: '2026-12-13T16:00:00Z',
    households: 11,
    quantity: 48,
    automaticAtLowest: 40,
    ceiling: 2.4,
    lowest: 2.05,
    bids: 3,
    myPrice: 2.05,
    leading: true,
    myBid: 'won',
  }),
  row({
    groupId: 8,
    product: tomatoes,
    state: 'answering',
    day: '2026-12-21',
    endsAt: '2026-12-18T16:00:00Z',
    households: 7,
    quantity: 20,
    automaticAtLowest: 12,
    ceiling: 3.2,
    lowest: 2.7,
    bids: 2,
    myPrice: 2.9,
    leading: false,
    myBid: 'lost',
  }),
]

export const auctions: AuctionsPage = {
  usage: { used: 3, limit: 10 },
  coming: comingRows,
  live: liveRows,
  ended: endedRows,
  text: 'Interested households are not yet bound. You are paid for what households pay for.',
}

export const form: BidForm = {
  maxPrice: 1.38,
  commissionPercent: 5,
  rateText: 'Commission 5 %. It holds for this auction, also when you lower your bid.',
  days: ['2026-12-24', '2026-12-25', '2026-12-26'],
  door: { from: '17:00', to: '20:00' },
  points: [shop],
  minimumMost: 78,
}

export const rules = [
  'The lowest price at the end wins. With equal prices, the bid whose present version was placed first leads.',
  'A bid in the last 5 minutes moves the end to 5 minutes after it, at most until 21:00.',
  'A bid cannot be withdrawn. It binds until the auction ends; after that only the winner is bound.',
  'The winning price holds for any paid quantity at or above your minimum, also below the quantity of your lower price.',
]

export const auction: AuctionPage = {
  ...liveRows[0],
  stateText: 'Live. Bids until Sun 20 Dec, 20:00 (later if someone bids in the last 5 minutes).',
  history: [
    { price: 1.4, at: '2026-12-19T06:00:00Z', mine: true },
    { price: 1.45, at: '2026-12-18T16:30:00Z', mine: false },
  ],
  myBid: {
    id: 5,
    state: 'active',
    price: 1.4,
    steps: [],
    minimum: null,
    deliveryDay: '2026-12-26',
    door: { from: '17:00', to: '20:00' },
    pickupPoint: shop,
    commissionPercent: 5,
    placedAt: '2026-12-19T06:00:00Z',
    priceNow: 1.4,
  },
  form: { ...form, maxPrice: 1.38 },
  cannotBid: null,
  result: null,
  rules,
}

/** Carrots: no own bid yet, the form allows up to the ceiling minus a step. */
export const firstBid: AuctionPage = {
  ...liveRows[1],
  myBid: null,
  stateText: 'Live. Bids until Sun 20 Dec, 20:00 (later if someone bids in the last 5 minutes).',
  history: [{ price: 1.95, at: '2026-12-19T05:00:00Z', mine: false }],
  form: { ...form, maxPrice: 1.93, minimumMost: 0 },
  cannotBid: null,
  result: null,
  rules,
}

export const lostAuction: AuctionPage = {
  ...endedRows[1],
  myBid: { ...auction.myBid!, state: 'lost', price: 2.9, priceNow: 2.9 },
  stateText: 'Ended on Fri 18 Dec, 20:00.',
  history: [
    { price: 2.7, at: '2026-12-18T15:58:00Z', mine: false },
    { price: 2.9, at: '2026-12-18T10:00:00Z', mine: true },
  ],
  form: null,
  cannotBid: 'The auction has ended.',
  result: 'Another supplier won at 2.70. Your bid may still be offered the order at that price if the winner cannot take it.',
  rules,
}

export const comingAuction: AuctionPage = {
  ...comingRows[0],
  myBid: null,
  stateText: 'Bidding opens Fri 25 Dec, 20:00.',
  history: [],
  form: null,
  cannotBid: 'Bidding opens Fri 25 Dec, 20:00',
  result: null,
  rules,
}

// ---- orders ----

const orderRow = (x: Partial<SupplierOrderRow> & Pick<SupplierOrderRow, 'id' | 'product'>): SupplierOrderRow => ({
  groupId: 9,
  areaName: 'Green Hill',
  state: 'accepted',
  takeover: false,
  quantity: 48,
  households: 11,
  price: 2.05,
  total: 98.4,
  commission: 4.92,
  payout: 93.48,
  deliveryDay: '2026-12-19',
  ways: ['door', 'pickup'],
  acceptUntil: null,
  status: {
    tone: 'good',
    text: 'Accepted. Deliver on Sat 19 Dec: 6 to the door 17–20, 5 at Kartli Fields shop.',
  },
  ...x,
})

export const toAccept = orderRow({
  id: 31,
  groupId: 14,
  product: carrots,
  state: 'waitingToAccept',
  quantity: 102,
  households: 12,
  price: 1.31,
  total: 133.62,
  commission: 6.68,
  payout: 126.94,
  deliveryDay: '2026-12-26',
  acceptUntil: '2026-12-22T04:02:00Z',
  status: {
    tone: 'warn',
    text: 'Paid by 12 households. Accept by Tue 22 Dec, 08:02, or it goes to the next bid and counts as missed.',
  },
})
export const takeoverOffer = orderRow({
  id: 32,
  groupId: 15,
  product: tomatoes,
  state: 'waitingToAccept',
  takeover: true,
  quantity: 20,
  households: 7,
  price: 2.7,
  total: 54,
  commission: 2.7,
  payout: 51.3,
  deliveryDay: '2026-12-21',
  acceptUntil: '2026-12-19T12:00:00Z',
  status: {
    tone: 'warn',
    text: 'The winner could not take this order. You may take it at the winning price 2.70 until Sat 19 Dec, 16:00.',
  },
})
export const activeOrder = orderRow({ id: 30, product: apples })
export const pastOrder = orderRow({
  id: 25,
  groupId: 6,
  product: onions,
  state: 'done',
  quantity: 30,
  households: 8,
  price: 1.1,
  total: 33,
  commission: 1.65,
  payout: 31.35,
  deliveryDay: '2026-12-12',
  status: { tone: 'good', text: 'Done. Every order is paid out.' },
})

export const orders = {
  toAccept: [toAccept, takeoverOffer],
  active: [activeOrder],
  past: [pastOrder],
  waitingForPayout: [],
}

const delivery = (x: Partial<DeliveryRow> & Pick<DeliveryRow, 'orderId'>): DeliveryRow => ({
  amount: 4,
  way: 'door',
  household: 'Lomidze family',
  address: '12 Vine Street, flat 3',
  phone: '+995 555 12 34 56',
  state: 'ordered',
  status: { tone: 'neutral', text: 'Bring it on Sat 19 Dec, 17–20.' },
  delivered: null,
  secondTryDay: null,
  can: { handover: true, withoutCode: true, nobodyHome: true, ready: false },
  ...x,
})

export const deliveries: DeliveryRow[] = [
  delivery({ orderId: 101 }),
  delivery({
    orderId: 102,
    household: 'Beridze family',
    address: '3 Lake Road',
    phone: '+995 555 22 11 00',
    amount: 6,
  }),
  delivery({
    orderId: 103,
    household: 'Kapanadze family',
    address: '40 Hill Street',
    phone: '+995 555 33 44 55',
    state: 'nobodyHome',
    status: {
      tone: 'warn',
      text: 'Nobody was at home. Second try on Sun 20 Dec, 17–20.',
    },
    secondTryDay: '2026-12-20',
    can: { handover: true, withoutCode: true, nobodyHome: true, ready: false },
  }),
  delivery({
    orderId: 104,
    way: 'pickup',
    household: 'Gelashvili family',
    address: null,
    phone: null,
    amount: 5,
    status: {
      tone: 'neutral',
      text: 'Mark it ready at Kartli Fields shop on Sat 19 Dec.',
    },
    can: { handover: true, withoutCode: false, nobodyHome: false, ready: true },
  }),
  delivery({
    orderId: 105,
    way: 'pickup',
    household: 'Tsereteli family',
    address: null,
    phone: null,
    amount: 3,
    state: 'confirmed',
    delivered: 3,
    status: {
      tone: 'good',
      text: 'Collected with the code on Sat 19 Dec, 09:40.',
    },
    can: {
      handover: false,
      withoutCode: false,
      nobodyHome: false,
      ready: false,
    },
  }),
]

export const activeOrderPage: SupplierOrderPage = {
  ...activeOrder,
  window: { from: '17:00', to: '20:00' },
  point: shop,
  deliveries,
  can: { accept: false, decline: false, cannotDeliver: false },
  declineText: '',
  passedOn: null,
  waitingForPayout: false,
}

export const toAcceptPage: SupplierOrderPage = {
  ...toAccept,
  window: { from: '17:00', to: '20:00' },
  point: shop,
  deliveries: [],
  can: { accept: true, decline: true, cannotDeliver: false },
  declineText: 'If you decline, the order goes to the next bid and counts as a missed order for you.',
  passedOn: null,
  waitingForPayout: false,
}

export const takeoverPage: SupplierOrderPage = {
  ...takeoverOffer,
  window: null,
  point: shop,
  deliveries: [],
  can: { accept: true, decline: true, cannotDeliver: false },
  declineText: 'Saying no to a takeover does not count against you.',
  passedOn: null,
  waitingForPayout: false,
}

export const acceptedPage: SupplierOrderPage = {
  ...toAcceptPage,
  state: 'accepted',
  acceptUntil: null,
  status: { tone: 'good', text: 'Accepted. Deliver on Sat 26 Dec.' },
  deliveries: deliveries.slice(0, 2),
  can: { accept: false, decline: false, cannotDeliver: true },
}

// ---- problems ----

export const problems: SupplierProblem[] = [
  {
    id: 41,
    orderId: 105,
    product: apples,
    household: 'Tsereteli family',
    kind: 'damaged',
    quantity: 1,
    text: 'One kilo was soft and brown inside.',
    refundIfAccepted: 2.05,
    state: 'open',
    answerUntil: '2026-12-20T06:00:00Z',
    reason: null,
    decision: null,
    canAnswer: true,
  },
  {
    id: 40,
    orderId: 90,
    product: onions,
    household: 'Beridze family',
    kind: 'missing',
    quantity: 2,
    text: 'Only 4 kg came, 6 were ordered.',
    refundIfAccepted: 2.2,
    state: 'disputed',
    answerUntil: '2026-12-14T06:00:00Z',
    reason: 'We weighed 6 kg at the door with the household.',
    decision: null,
    canAnswer: false,
  },
]

// ---- money ----

export const money: SupplierMoney = {
  from: '2026-12-01',
  to: '2026-12-31',
  totals: { taken: 131.4, refunds: 2.2, commission: 6.46, payout: 122.74, waiting: 0 },
  orders: [
    {
      orderId: 105,
      supplierOrderId: 30,
      product: 'Apples',
      day: '2026-12-19',
      taken: 6.15,
      refunds: 0,
      commission: null,
      payout: null,
      state: 'waiting',
      until: '2026-12-21T06:00:00Z',
      paidAt: null,
      held: null,
    },
    {
      orderId: 90,
      supplierOrderId: 25,
      product: 'Onions',
      day: '2026-12-12',
      taken: 6.6,
      refunds: 2.2,
      commission: 0.22,
      payout: 4.18,
      state: 'paid',
      until: null,
      paidAt: '2026-12-14T14:00:00Z',
      held: null,
    },
    {
      orderId: 91,
      supplierOrderId: 25,
      product: 'Onions',
      day: '2026-12-12',
      taken: 4.4,
      refunds: 4.4,
      commission: null,
      payout: null,
      state: 'refunded',
      until: null,
      paidAt: null,
      held: null,
    },
  ],
  plan: 'free',
  plansOn: true,
  pro: null,
  proFee: 49,
  charges: [],
  card: null,
  coming: [
    {
      orderId: 105,
      supplierOrderId: 30,
      product: 'Apples',
      day: '2026-12-19',
      taken: 6.15,
      refunds: 0,
      commission: 0.31,
      payout: 5.84,
      state: 'waiting',
      until: '2026-12-21T06:00:00Z',
      paidAt: null,
      held: null,
    },
  ],
  paidOut: [
    {
      orderId: 90,
      supplierOrderId: 25,
      product: 'Onions',
      day: '2026-12-12',
      taken: 6.6,
      refunds: 2.2,
      commission: 0.22,
      payout: 4.18,
      state: 'paid',
      until: null,
      paidAt: '2026-12-14T14:00:00Z',
      held: null,
    },
  ],
  paidOutTotal: 4.18,
}

export const proMoney: SupplierMoney = {
  ...money,
  plan: 'pro',
  pro: { fee: 49, paidUntil: '2027-01-04T06:00:00Z', renews: true },
  charges: [{ at: '2026-12-05T06:00:00Z', amount: 49, state: 'succeeded' }],
  card: { savedAt: '2026-12-05T06:00:00Z' },
}

// ---- profile ----

export const publicProfile: SupplierProfile = {
  id: 1,
  name: 'Kartli Fields',
  categories: ['freshProduce'],
  areas: ['Green Hill'],
  ways: ['door', 'pickup'],
  delivered: 12,
  onTimePercent: 100,
  rating: 4.7,
  ratings: 9,
  isNew: false,
  texts: [
    { stars: 5, text: 'Fresh and on time.', day: '2026-12-13' },
    {
      stars: 4,
      text: 'Good potatoes, one bag was a little dirty.',
      day: '2026-12-06',
    },
  ],
}

export const ownProfile: SupplierOwnProfile = {
  companyName: 'Kartli Fields',
  contact: 'Giorgi Kartveli',
  phone: '+995 555 40 40 40',
  categories: ['freshProduce'],
  areaIds: [1],
  door: { areaIds: [1], window: { from: '17:00', to: '20:00' } },
  pickupPoints: [
    {
      id: 7,
      name: 'Kartli Fields shop',
      address: '5 Market Street',
      hours: 'Mon to Sat 09:00 to 20:00',
    },
  ],
  companyCode: '000123456',
  email: 'kartli@example.invalid',
  payoutConnected: true,
  plan: 'free',
  public: publicProfile,
  record: {
    state: 'active',
    tone: 'good',
    missed: 0,
    late: 0,
    lateOf: 10,
    rating: 4.7,
    ratings: 9,
    thresholds: [
      'Suspended for 30 days at 2 missed orders in 90 days. Missed: passed on after no answer or a no, cancelled by you, or an order not delivered.',
      'Suspended at 3 late orders out of your last 10. Late: delivered after the delivery day, until the next day 12:00.',
      'Suspended when the average rating of your last 10 rated orders is below 3.0, with at least 5 ratings.',
    ],
    warning: null,
    suspended: null,
  },
}

export const suspendedProfile: SupplierOwnProfile = {
  ...ownProfile,
  record: {
    ...ownProfile.record,
    state: 'suspended',
    tone: 'bad',
    missed: 2,
    suspended: {
      reason: '2 missed orders in 90 days: Apples on Sat 5 Dec and Onions on Sat 12 Dec.',
      until: '2027-01-06T06:00:00Z',
      byAdmin: false,
      lifts: 'Lifted by itself on Wed 6 Jan, 10:00. You can still deliver your accepted orders, answer problems and get paid.',
    },
  },
}

export const terms: SupplierTerms = {
  categories: [
    { category: 'foodBasics', commissionPercent: 4 },
    { category: 'freshProduce', commissionPercent: 5 },
    { category: 'dairyBreakfast', commissionPercent: 5 },
    { category: 'cleaning', commissionPercent: 6 },
    { category: 'baby', commissionPercent: 6 },
    { category: 'pets', commissionPercent: 6 },
    { category: 'homeElectronics', commissionPercent: 3 },
  ],
  commissionOn: true,
  plans: [
    {
      plan: 'free',
      fee: 0,
      auctionsPerMonth: 10,
      areas: 2,
      reduction: 0,
      text: 'Free: 10 auctions with a bid per month, 2 areas, normal commission.',
    },
    {
      plan: 'pro',
      fee: 49,
      auctionsPerMonth: null,
      areas: null,
      reduction: 1,
      text: 'Pro: 49.00 per 30 days, no limits, 1 point lower commission.',
    },
  ],
  payoutText: 'You are paid 48 hours after a delivery is confirmed, if no problem of the order is open, minus the commission.',
  refundRules: [
    'R-1 A household says no, or the group stops, before money is taken: the hold is let go.',
    'R-2 You decline or cancel and nobody takes over, or an order is not delivered: full refund.',
    'R-3 You hand over less: refund of the price times the missing amount.',
    'R-4 A household reports a problem and you accept it: refund of the amount concerned.',
    'R-5 You do not answer a problem in 24 hours: as R-4.',
    'R-6 You dispute a problem: the admin decides within 7 days.',
    'R-7 A household does not collect, or is not at home twice: no refund, you are paid.',
  ],
  thresholds: ownProfile.record.thresholds,
}

export const areas = [
  { id: 1, name: 'Green Hill', nextDeliveryDay: '2026-12-26' },
  { id: 2, name: 'River Side', nextDeliveryDay: '2026-12-19' },
]

export const notifications: Notification[] = [
  {
    id: 1,
    kind: 'outbid',
    at: '2026-12-19T05:30:00Z',
    title: 'Potatoes, Green Hill: the lowest price is 1.40',
    lines: ['Your bid is 1.45.'],
    link: '/supplier/auctions/11',
    read: false,
  },
  {
    id: 2,
    kind: 'orderToAccept',
    at: '2026-12-19T04:02:00Z',
    title: 'Carrots: accept by Tue 22 Dec, 08:02',
    lines: ['12 households paid 133.62.'],
    link: '/supplier/orders/31',
    read: false,
  },
]
