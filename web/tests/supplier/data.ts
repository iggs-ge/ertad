import type {
  AuctionPage,
  AuctionRow,
  AuctionsPage,
  BidForm,
  BidPreview,
  CategoryInfo,
  CodeHit,
  DeliveryRow,
  DropList,
  Notification,
  PickupPoint,
  PriceListPage,
  Product,
  Session,
  SupplierMoney,
  SupplierOrderPage,
  SupplierOrderRow,
  SupplierOwnProfile,
  SupplierProblem,
  SupplierProblems,
  SupplierProfile,
  SellDemand,
  SupplierTerms,
} from '../../src/api/types'

// Made-up answers of the supplier API (TECHNICAL.md 15), along the worked example of PRODUCT.md 6.
// Saturday 19 Dec 2026, 10:00 in Tbilisi. The potatoes auction of Green Hill is live until Sun 20 Dec, 20:00.

export const NOW = '2026-12-19T06:00:00Z'
export const TODAY = '2026-12-19'

/** Session.categories (A-4): names and kinds, in seeded order. */
export const categories: CategoryInfo[] = [
  { key: 'freshProduce', name: 'Fresh fruit and vegetables', kind: 'goods', drawing: 'rootVeg' },
  { key: 'foodBasics', name: 'Food basics', kind: 'goods', drawing: 'grains' },
  { key: 'dairyBreakfast', name: 'Dairy and breakfast', kind: 'goods', drawing: 'dairy' },
  { key: 'cleaning', name: 'Cleaning', kind: 'goods', drawing: 'cleaning' },
  { key: 'baby', name: 'Baby', kind: 'goods', drawing: 'baby' },
  { key: 'pets', name: 'Pets', kind: 'goods', drawing: 'pets' },
  { key: 'homeElectronics', name: 'Home and electronics', kind: 'goods', drawing: 'electronics' },
  { key: 'homeServices', name: 'Home services', kind: 'service', drawing: 'service' },
  { key: 'fuelWater', name: 'Fuel and water', kind: 'goods', drawing: 'fuel' },
  { key: 'feastsSchool', name: 'Feasts and school', kind: 'goods', drawing: 'feast' },
]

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
  demo: { people: ['nino', 'keti', 'eka', 'dato', 'kartli', 'admin'] },
  payer: null,
  categories,
  terms: {
    answerHours: 24,
    reportHours: 48,
    supplierAnswerHours: 24,
    partAnswerHours: 24,
    confirmWithoutCodeHours: 48,
    cancelAfterTakeoverHours: 12,
    handOnHours: 48,
    collectDays: 2,
    decideDays: 3,
    claimRule:
      'If the supplier disputes it, your claim record decides after 3 days: you get it back in full if you had at most 1 refunded dispute in the last 90 days, half with 2, and nothing with 3 or more.',
  },
}

const product = (id: number, name: string, unit: Product['unit'], accept: string, category: Product['category'] = 'freshProduce'): Product => ({
  id,
  name,
  category,
  unit,
  smallest: 1,
  most: 50,
  accept,
  kind: 'goods',
  groupsBy: 'area',
  drawing: category === 'freshProduce' ? 'rootVeg' : 'letter',
  season: null,
})

/** A service product of Home services (S-9): one visit, grouped by building. */
export const boiler: Product = {
  id: 40,
  name: 'Boiler service',
  category: 'homeServices',
  unit: 'visit',
  smallest: 1,
  most: 1,
  accept: 'Gas boiler checked and cleaned, about 1 hour',
  kind: 'service',
  groupsBy: 'building',
  drawing: 'service',
  season: null,
}

export const potatoes = product(1, 'Potatoes', 'kg', 'Washed, not green, size 5 to 8 cm')
export const apples = product(2, 'Apples', 'kg', 'Sweet, not soft, any colour')
export const onions = product(3, 'Onions', 'kg', 'Yellow, dry')
export const carrots = product(4, 'Carrots', 'kg', 'Orange, not bent')
export const tomatoes = product(5, 'Tomatoes', 'kg', 'Red, firm')

export const shop: PickupPoint = {
  id: 7,
  name: 'Kartli Fields shop',
  address: '5 Market Street',
  hours: 'Mon–Sat 9:00–20:00',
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
  sure: 78,
  maybe: 0,
  place: null,
  due: null,
  lowest: 1.4,
  bids: 2,
  myPrice: 1.4,
  leading: true,
  myBid: 'active',
  byPriceList: false,
  overLimit: null,
  record: null,
  waiting: null,
  trip: [],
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
  usage: {
    counted: 3,
    free: 5,
    fees: 0,
    areas: ['Green Hill'],
    text: 'You won 3 auctions this month. On Free, from the 6th win 3.00 comes off its payout.',
  },
  newSupplier: [],
  debt: null,
  coming: comingRows,
  live: liveRows,
  ended: endedRows,
  text: 'Interested households are not yet bound. You are paid for what households pay for.',
}

export const form: BidForm = {
  maxPrice: 1.38,
  minPrice: 0.8,
  askAtOrBelow: 1.16,
  commissionPercent: 5,
  rateText: 'Your commission here is 5 %, at least 0.15 ₾ per household order. It is fixed at your first bid and stays when you lower it.',
  extraWinText: null,
  days: ['2026-12-24', '2026-12-25', '2026-12-26'],
  door: { from: '17:00', to: '20:00' },
  points: [shop],
  minimumMost: 78,
  service: false,
  feeGuess: 'Payment fees about 2.41 ₾ (Ertad pays them)',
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
  ceilingText: 'Never above 1.60',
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
    totals: '61 kg pay automatically now: 85.40, commission 4.27, you get 81.13. At 110 kg, if every interested household pays: 154.00, commission 7.70, you get 146.30.',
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
  ceilingText: 'Never above 2.10, 5 % below the shop price',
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
  ceilingText: 'Never above 3.20',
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
  ceilingText: null,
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
    text: 'Accepted automatically on Mon 14 Dec, 20:02. Deliver on Sat 19 Dec: 6 to the door 17–20, 5 at Kartli Fields shop.',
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

/** Kartli Fields said "I cannot deliver"; the next bids are being asked (8.4). */
export const passedOnOrder = orderRow({
  id: 33,
  groupId: 16,
  product: potatoes,
  state: 'waitingToAccept',
  quantity: 102,
  households: 12,
  price: 1.31,
  total: 133.62,
  commission: 6.68,
  payout: 126.94,
  deliveryDay: '2026-12-26',
  status: {
    tone: 'warn',
    text: 'Given up on Tue 22 Dec, 09:00. We are asking other suppliers until Tue 22 Dec, 21:00.',
  },
})
/** Mountain Root took over a door order with pickup households: one waits for "Keep it" (P-14). */
export const takenOver = orderRow({
  id: 34,
  groupId: 17,
  product: onions,
  takeover: true,
  quantity: 14,
  households: 3,
  price: 1.2,
  total: 16.8,
  commission: 0.84,
  payout: 15.96,
  deliveryDay: '2026-12-26',
  ways: ['door'],
  status: {
    tone: 'good',
    text: 'Taken over on Tue 22 Dec, 11:00. Deliver on Sat 26 Dec to the door, 17–20.',
  },
})

export const orders = {
  toAccept: [toAccept, takeoverOffer],
  active: [activeOrder, takenOver],
  past: [pastOrder, passedOnOrder],
  waitingForPayout: [],
}

const delivery = (x: Partial<DeliveryRow> & Pick<DeliveryRow, 'orderId'>): DeliveryRow => ({
  dropId: 500 + x.orderId,
  flat: null,
  window: null,
  worker: null,
  workerUntil: null,
  invoiceTo: null,
  statement: null,
  paidFromAbroad: false,
  addressFrom: null,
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
  offerText: null,
  deliveries,
  can: { accept: false, decline: false, cannotDeliver: false },
  declineText: '',
  passedOn: null,
  waitingForPayout: false,
}

export const passedOnPage: SupplierOrderPage = {
  ...passedOnOrder,
  window: { from: '17:00', to: '20:00' },
  point: shop,
  offerText: null,
  deliveries: [],
  can: { accept: false, decline: false, cannotDeliver: false },
  declineText: '',
  passedOn: {
    at: '2026-12-22T05:00:00Z',
    reason: 'cannotDeliver',
    text: 'Given up on Tue 22 Dec, 09:00. We are asking other suppliers until Tue 22 Dec, 21:00.',
  },
  waitingForPayout: false,
}

export const takenOverPage: SupplierOrderPage = {
  ...takenOver,
  window: { from: '17:00', to: '20:00' },
  point: null,
  offerText: null,
  deliveries: [
    delivery({
      orderId: 120,
      amount: 10,
      household: 'Lomidze family',
      address: '12 Vine Street, flat 3',
      status: { tone: 'neutral', text: 'Bring it on Sat 26 Dec, 17–20.' },
      // Before the delivery day: no "without code" (0.8) and no "nobody at home".
      can: {
        handover: true,
        withoutCode: false,
        nobodyHome: false,
        ready: false,
      },
    }),
    delivery({
      orderId: 121,
      amount: 4,
      household: 'Abashidze family',
      way: 'pickup', // its own way; the bid that took over has only door (P-14)
      address: null,
      phone: null,
      status: {
        tone: 'warn',
        text: 'Waiting until Tue 22 Dec, 23:00 for the household to keep door delivery.',
      },
      can: {
        handover: false,
        withoutCode: false,
        nobodyHome: false,
        ready: false,
      },
    }),
  ],
  can: { accept: false, decline: false, cannotDeliver: true },
  declineText: '',
  passedOn: null,
  waitingForPayout: false,
}

export const toAcceptPage: SupplierOrderPage = {
  ...toAccept,
  window: { from: '17:00', to: '20:00' },
  point: shop,
  offerText: null,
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
  offerText: '17 kg keep their way, 3 kg stay only if the households keep the new way. Households may cancel because the day or window changed.',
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
    byTime: false,
    canAnswer: true,
    canOfferPart: true,
    part: null,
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
    decision: 'Decided by the household’s claim record: half refunded, 1.10',
    byTime: false,
    canAnswer: false,
    canOfferPart: true,
    part: null,
  },
]

// ---- money ----

export const money: SupplierMoney = {
  from: '2026-12-01',
  to: '2026-12-31',
  totals: {
    taken: 131.4,
    refunds: 2.2,
    commission: 6.46,
    payout: 122.74,
    fees: 3,
    disputes: 0,
    waiting: 5.84,
    notPaidOut: 0,
    back: 0,
    paidEarly: 0,
  },
  orders: [
    {
      orderId: 105,
      supplierOrderId: 30,
      product: 'Apples',
      day: '2026-12-19',
      taken: 6.15,
      refunds: 0,
      disputes: 0,
      commission: null,
      payout: null,
      state: 'waiting',
      until: '2026-12-21T06:00:00Z',
      paidAt: null,
      held: null,
      early: null,
      earlyText: null,
    },
    {
      orderId: 90,
      supplierOrderId: 25,
      product: 'Onions',
      day: '2026-12-12',
      taken: 6.6,
      refunds: 2.2,
      disputes: 0,
      commission: 0.22,
      payout: 4.18,
      state: 'paid',
      until: null,
      paidAt: '2026-12-14T16:00:00Z',
      held: null,
      early: null,
      earlyText: null,
    },
    {
      orderId: 91,
      supplierOrderId: 25,
      product: 'Onions',
      day: '2026-12-12',
      taken: 4.4,
      refunds: 4.4,
      disputes: 0,
      commission: null,
      payout: null,
      state: 'refunded',
      until: null,
      paidAt: null,
      held: null,
      early: null,
      earlyText: null,
    },
  ],
  payoutFailed: null,
  plan: 'free',
  plansOn: true,
  pro: null,
  proFee: 49,
  charges: [],
  card: null,
  coming: [
    {
      at: '2026-12-21T16:00:00Z',
      amount: 5.84,
      text: 'Mon 21 Dec, 20:00',
      orders: [
        {
          orderId: 105,
          supplierOrderId: 30,
          product: 'Apples',
          day: '2026-12-19',
          taken: 6.15,
          refunds: 0,
          disputes: 0,
          commission: 0.31,
          payout: 5.84,
          state: 'waiting',
          until: '2026-12-21T06:00:00Z',
          paidAt: null,
          held: null,
          early: null,
          earlyText: null,
        },
      ],
    },
  ],
  payouts: [
    {
      at: '2026-12-14T16:00:00Z',
      supplier: 1.18,
      orders: 1,
      covered: 3,
      state: 'succeeded',
    },
  ],
  paidDays: [
    {
      day: '2026-12-14',
      total: 1.18,
      early: 0,
      covered: 3,
      orders: [
    {
      orderId: 90,
      supplierOrderId: 25,
      product: 'Onions',
      day: '2026-12-12',
      taken: 6.6,
      refunds: 2.2,
      disputes: 0,
      commission: 0.22,
      payout: 4.18,
      state: 'paid',
      until: null,
      paidAt: '2026-12-14T16:00:00Z',
      held: null,
      early: null,
      earlyText: null,
    },
      ],
    },
  ],
  paidOutTotal: 1.18,
  next: { at: '2026-12-21T16:00:00Z', amount: 5.84, text: 'Next payout: Mon 21 Dec, 20:00, 5.84 ₾' },
  early: {
    on: false,
    allowed: true,
    why: null,
    feePercent: 1.5,
    text: 'Paid tonight at 20:00 instead of Mon 21 Dec: 4.67 ₾ now, 1.08 ₾ on Mon 21 Dec (fee 0.09 ₾).',
  },
  owed: [
    {
      at: '2026-12-13T16:00:00Z',
      kind: 'extraWinFee',
      amount: 3,
      covered: 3,
      text: 'Extra-win fee, Onions, Sat 12 Dec: −3.00',
    },
  ],
  debt: null,
  proCompare: 'Last 30 days on Pro: 49.00 for the plan, 3.00 less in fees and 1.31 less commission.',
  proCharging: false,
}

/** S-6: the payout of the apples order failed; the worker tries again by itself (R-8). */
export const failedMoney: SupplierMoney = {
  ...money,
  totals: { ...money.totals, waiting: 5.84 },
  payoutFailed: 'Payout failed: connect your payout account again. We try again by ourselves on Mon 21 Dec, 12:15.',
  coming: [
    {
      ...money.coming[0],
      orders: [
        {
          ...money.coming[0].orders[0],
          state: 'failed',
          until: '2026-12-21T08:15:00Z',
        },
      ],
    },
  ],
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
      openDays: ['mon', 'tue', 'wed', 'thu', 'fri', 'sat'],
      opens: '09:00',
      closes: '20:00',
    },
  ],
  daysToCheck: [],
  recoveryCodeAt: '2026-12-01T08:00:00Z',
  companyCode: '000123456',
  email: 'kartli@example.invalid',
  payoutConnected: true,
  plan: 'free',
  autoAccept: true,
  rates: [{ category: 'freshProduce', commissionPercent: 5 }],
  public: publicProfile,
  record: {
    state: 'active',
    tone: 'good',
    missed: 0,
    late: 0,
    lateOf: 10,
    rating: 4.7,
    ratings: 9,
    lostTo: 1,
    debt: null,
    thresholds: [
      'Suspended for 30 days at 2 missed orders in 90 days.',
      'Suspended at 3 late orders out of your last 10.',
      'Suspended when the average rating of your last 10 rated orders is below 3.0, with at least 5 ratings.',
      'An order counts as missed if you passed it on (declined, no answer in time, or “I cannot deliver”), if one of its households’ orders was not delivered, or if a claim that nothing was delivered (“I did not get it”, “I was at home”, “The goods were not there”) was refunded because you did not answer, because Ertad decided for the household, or because you accepted it.',
      'An accepted claim of another kind (missing, damaged, bad quality) does not count. Orders refunded after a takeover changed the way do not count.',
      'An order counts as late if at least one of its households’ orders was delivered late and it is not missed. A late mark is never cleared.',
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

/** Public (S-1.1): demand per area and category, no prices. */
export const demand: SellDemand = {
  rows: [
    {
      area: 'Green Hill',
      category: 'freshProduce',
      groups: 9,
      households: 14,
      noBid: 21,
    },
    {
      area: 'Green Hill',
      category: 'dairyBreakfast',
      groups: 3,
      households: 6,
      noBid: 4,
    },
  ],
  noBidDays: 30,
}

/** Public (G-12): no rate, no percent sign anywhere in it. */
export const terms: SupplierTerms = {
  commissionOn: true,
  plans: [
    {
      plan: 'free',
      fee: 0,
      winsPerMonth: 5,
      areas: 2,
      reduction: 0,
      text: '0.00. 5 wins of 50.00 or more a month without a fee, then 3.00 off the payout of each further win. At most 2 areas a month.',
    },
    {
      plan: 'pro',
      fee: 49,
      winsPerMonth: null,
      areas: null,
      reduction: 1,
      text: '49.00 per 30 days. No limits, and a rate 1 point lower on every new bid.',
    },
  ],
  payoutText:
    'Paid at the first 20:00 after the 48-hour report time ends. That is 2 days after the household’s code, 4 days after a handover without code, 3 days after the last collect day when the goods were not collected. The money of an order waits in your held account at the provider, never on Ertad’s account.',
  newSupplierText: 'Until your 3rd delivery of 50.00 or more, your auctions and open orders in one category can be worth up to 300.00 together (Home and electronics 3,000.00).',
  refundRules: [
    'R-1 A household says no, or the group stops, before money is taken: the hold is let go.',
    'R-2 Nobody takes over an order you passed on, or an order is not delivered: full refund.',
    'R-3 You hand over less: refund of the price times the missing amount.',
    'R-4 A household reports a problem and you accept it: refund of the amount concerned.',
    'R-5 You do not answer a problem in time: as R-4.',
    'R-6 You dispute a problem: after 3 days the household’s claim record decides: at most 1 refunded claim in 90 days, the claimed quantity is refunded; 2, half of it; 3 or more, refused. If you lost disputes to 3 households in 90 days, your disputes are refunded in full.',
    'R-7 A household does not collect, or is not at home twice: no refund, you are paid.',
    'R-8 A refund or payout that fails is tried again by itself, three times.',
  ],
  thresholds: ownProfile.record.thresholds,
  earlyText: 'Early payout: 80 % of an order’s payout at 20:00 on the day of the household’s code, for a fee of 1.5 % (Pro 1.0 %). After 5 delivered supplier orders with nothing missed in 90 days.',
  noDirectDeals: 'No direct deals with households met through Ertad.',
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
  {
    id: 3,
    kind: 'acceptedAutomatically',
    at: '2026-12-14T16:02:00Z',
    title: 'Accepted automatically: Apples, 48 kg, Sat 19 Dec',
    lines: ['11 households paid 98.40.'],
    link: '/supplier/orders/30',
    read: true,
  },
  {
    id: 4,
    kind: 'auctionsForYou',
    at: '2026-12-12T08:00:00Z',
    title: 'You can bid now in 2 live auctions',
    lines: ['Potatoes, Green Hill, until Sun 20 Dec, 20:00', 'Carrots, Green Hill, until Sun 20 Dec, 20:00'],
    link: '/supplier',
    read: true,
  },
]

// ---- version 3, cycle 5 (made up) ----

/** A price far below the lowest asks once (P-4); below the floor is refused (BidFloor 0.80 at a ceiling of 1.60). */
export const previewOk: BidPreview = {
  priceNow: 1.3,
  total: 156,
  commission: 7.8,
  payout: 148.2,
  fee: null,
  removedSteps: [],
  refusal: null,
  confirm: null,
  extraWinText: null,
  totals: '61 kg pay automatically now: 79.30, commission 3.97, you get 75.33. At 120 kg, if every interested household pays: 156.00, commission 7.80, you get 148.20.',
}
export const previewFar: BidPreview = {
  ...previewOk,
  priceNow: 1.04,
  total: 124.8,
  commission: 6.24,
  payout: 118.56,
  confirm: 'You bid 1.04, 28 % below the lowest price 1.40. You cannot take this back.',
}
export const floorSentence = 'Every price, also of a step, must be at least 0.80 in this auction (half the ceiling).'
export const previewFloor: BidPreview = {
  ...previewOk,
  priceNow: 0.5,
  total: 60,
  commission: 3,
  payout: 57,
  refusal: floorSentence,
}
export const extraWinText = 'If you win this and it ends as your 6th counted win this month, 3.00 comes off its payout. Counted wins so far: 5; live auctions you lead: 2.'

export const priceList: PriceListPage = {
  rows: [
    {
      id: 1,
      productId: potatoes.id,
      product: potatoes,
      areaIds: [1],
      areaNames: ['Green Hill'],
      limit: 1.25,
      door: true,
      doorWindow: { from: '17:00', to: '20:00' },
      pickupPointId: null,
      dayOffset: 0,
      minimum: null,
      on: true,
      windows: null,
      note: null,
      live: [
        {
          groupId: 11,
          areaName: 'Green Hill',
          myPrice: 1.28,
          lowest: 1.28,
          leading: true,
        },
      ],
    },
    {
      id: 2,
      productId: carrots.id,
      product: carrots,
      areaIds: [1],
      areaNames: ['Green Hill'],
      limit: 1.6,
      door: false,
      doorWindow: { from: '17:00', to: '20:00' },
      pickupPointId: 7,
      dayOffset: 1,
      minimum: 10,
      on: false,
      windows: null,
      note: 'Did not bid in Carrots, Green Hill: your minimum 10 kg is above the 8 kg paid automatically.',
      live: [],
    },
  ],
  products: [potatoes, onions, carrots, apples, tomatoes],
  text: 'A row bids by itself in every auction of its product and areas: the ceiling, or one step below the lowest price, and lower each time it is outbid, never below your limit. Your limit is never shown to anyone.',
  extraWinText,
}

const dropOrder = (x: Partial<DropList['drops'][number]['orders'][number]> & Pick<DropList['drops'][number]['orders'][number], 'orderId' | 'product' | 'amount'>): DropList['drops'][number]['orders'][number] => ({
  supplierOrderId: 30,
  state: 'ordered',
  secondTry: false,
  can: { handover: true, withoutCode: true, nobodyHome: true, ready: false },
  flat: null,
  invoiceTo: null,
  paidFromAbroad: false,
  window: null,
  worker: null,
  ...x,
})

export const drops: DropList = {
  day: '2026-12-19',
  days: ['2026-12-19', '2026-12-20'],
  drops: [
    {
      dropId: 601,
      household: 'Lomidze family',
      way: 'door',
      window: { from: '17:00', to: '20:00' },
      point: null,
      address: '12 Vine Street, flat 3',
      phone: '+995 555 12 34 56',
      addressFrom: null,
      captain: null,
      orders: [dropOrder({ orderId: 101, product: apples, amount: 4, paidFromAbroad: true }), dropOrder({ orderId: 140, supplierOrderId: 35, product: onions, amount: 2, paidFromAbroad: true })],
    },
    {
      dropId: 605,
      household: 'Eka Beridze',
      way: 'captain',
      window: { from: '17:00', to: '20:00' },
      point: null,
      address: '14 Vine Street, flat 3',
      phone: '+995 555 70 70 70',
      addressFrom: null,
      captain: { building: '14 Vine Street', households: 3, quantity: 14, text: 'Captain: 14 Vine Street, 3 households, 14 kg' },
      orders: [
        dropOrder({ orderId: 150, product: apples, amount: 4, flat: 'flat 5' }),
        dropOrder({ orderId: 151, product: apples, amount: 6, flat: 'flat 7' }),
        dropOrder({ orderId: 152, product: apples, amount: 4, flat: 'flat 9' }),
      ],
    },
    {
      dropId: 606,
      household: 'Corner Cafe',
      way: 'door',
      window: { from: '17:00', to: '20:00' },
      point: null,
      address: '2 River Street',
      phone: '+995 555 80 80 80',
      addressFrom: null,
      captain: null,
      orders: [dropOrder({ orderId: 160, product: apples, amount: 20, invoiceTo: 'Issue your invoice to: Corner Cafe, ID 400000001' })],
    },
    {
      dropId: 602,
      household: 'Gelashvili family',
      way: 'pickup',
      window: null,
      point: shop,
      address: null,
      phone: null,
      addressFrom: null,
      captain: null,
      orders: [dropOrder({ orderId: 104, product: apples, amount: 5, can: { handover: true, withoutCode: false, nobodyHome: false, ready: true } })],
    },
    {
      dropId: 603,
      household: 'Kapanadze family',
      way: 'door',
      window: { from: '17:00', to: '20:00' },
      point: null,
      address: null,
      phone: null,
      addressFrom: '2026-12-25T06:00:00Z',
      captain: null,
      orders: [dropOrder({ orderId: 103, product: apples, amount: 4, state: 'nobodyHome', secondTry: true })],
    },
  ],
}

/** The Lomidze drop: apples and onions, nothing ticked (S-4.3). */
export const codeHit: CodeHit = {
  dropId: 601,
  household: 'Lomidze family',
  day: '2026-12-19',
  way: 'door',
  window: { from: '17:00', to: '20:00' },
  point: null,
  orders: [
    { orderId: 101, product: apples, amount: 4, state: 'ordered', flat: null },
    { orderId: 140, product: onions, amount: 2, state: 'ordered', flat: null },
  ],
}

/** A captain code (M-13): one stop at Eka's door, ticks per flat label, never a neighbour's name. */
export const captainHit: CodeHit = {
  dropId: 605,
  household: 'Eka Beridze',
  day: '2026-12-19',
  way: 'captain',
  window: { from: '17:00', to: '20:00' },
  point: null,
  orders: [
    { orderId: 150, product: apples, amount: 4, state: 'ordered', flat: 'flat 5' },
    { orderId: 153, product: onions, amount: 2, state: 'ordered', flat: 'flat 5' },
    { orderId: 151, product: apples, amount: 6, state: 'ordered', flat: 'flat 7' },
  ],
}

export const problemsPage: SupplierProblems = {
  rows: problems,
  rule: 'A disputed problem the household does not withdraw is decided after 3 days by the household’s claim record: refunded in full, half, or refused. You read only the result.',
  lostText: 'Lost to 1 household. From 3 households, your disputes are refunded in full.',
}
