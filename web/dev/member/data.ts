import type {
  Area,
  AutoOffer,
  Basket,
  CalendarEvent,
  Category,
  Comparison,
  DropCard,
  GroupCard,
  GroupPage,
  GroupPrice,
  HomePage,
  HouseholdPage,
  Money,
  Notification,
  OrderCard,
  OrderPage,
  PayItem,
  PayPage,
  PickupPoint,
  PlusPage,
  Product,
  SavingsLine,
  SavingsPage,
  Session,
  ShopPrice,
  SubscriptionPage,
  SupplierBrief,
  SupplierProfile,
  Unit,
  Wish,
} from '../../src/api/types'
import { categories, groupPageV5, groupV5, householdV5, productV5, terms as v5Terms } from '../../src/pages/dev/v5'

// Made up, as in PRODUCT.md 13: the seed day S is Sat 19 Dec 2026, 10:00 in Tbilisi. Used by the tests in web/tests/member and by the mock
// backend of the member pages (web/dev/member/mock.ts). The numbers are written in by hand, like the server would send them.
// Unlike the real demo, washing powder is in its live auction already, so the live state can be seen without moving a clock.

export const NOW = '2026-12-19T06:00:00Z'
export const TODAY = '2026-12-19'
const S5 = '2026-12-24' // Thu, delivery day of Green Hill
const S12 = '2026-12-31'
const S_2 = '2026-12-17'

export const areas: Area[] = [
  { id: 1, name: 'Green Hill', nextDeliveryDay: S5 },
  { id: 2, name: 'River Side', nextDeliveryDay: '2026-12-26' },
]

const help = { phone: '+995 555 00 00 00', email: 'help@example.com' }
const sessionTerms = v5Terms
const demoPeople: NonNullable<Session['demo']> = {
  people: ['nino', 'keti', 'kartli', 'admin'],
}
export const sessions = {
  visitor: {
    now: NOW,
    today: TODAY,
    user: null,
    household: null,
    supplier: null,
    unread: 0,
    help,
    plusOn: true,
    plansOn: true,
    demo: null,
    terms: sessionTerms,
    categories,
    payer: null,
  } as Session,
  nino: {
    now: NOW,
    today: TODAY,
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
    help,
    plusOn: true,
    plansOn: true,
    demo: null,
    terms: sessionTerms,
    categories,
    payer: null,
  } as Session,
  keti: {
    now: NOW,
    today: TODAY,
    user: { id: 5, name: 'Keti', role: 'member' },
    // New in the demo: prefers the door and has no address or phone yet, so ticking an offer asks for them (M-3.9, M-5.7).
    household: {
      id: 7,
      name: 'Maisuradze home',
      areaId: 1,
      areaName: 'Green Hill',
      prefers: 'door',
      askDelivery: true,
      ...householdV5,
    },
    supplier: null,
    unread: 0,
    help,
    plusOn: true,
    plansOn: true,
    demo: null,
    terms: sessionTerms,
    categories,
    payer: null,
  } as Session,
}
/** The same sessions with the demo mark and one-tap sign-in (D-1). */
export const withDemo = (session: Session): Session => ({
  ...session,
  demo: demoPeople,
})

let productId = 0
const product = (name: string, category: Category, unit: Unit, smallest: number, most: number, accept = ''): Product => ({
  id: ++productId,
  name,
  category,
  unit,
  smallest,
  most,
  accept,
  ...productV5(category),
})
export const p = {
  potatoes: product('Potatoes', 'freshProduce', 'kg', 1, 50, 'Class 1, washed or not, 4 to 8 cm'),
  powder: product('Washing powder, pack of 3 kg', 'cleaning', 'pack', 1, 5, 'For white and coloured clothes, any known brand'),
  honey: product('Honey', 'dairyBreakfast', 'kg', 0.1, 5, 'Flower honey of this year, in glass'),
  tomatoes: product('Tomatoes', 'freshProduce', 'kg', 0.5, 15, 'Red, firm'),
  milk: product('Milk', 'dairyBreakfast', 'l', 1, 20, '3.2%, fresh'),
  eggs: product('Eggs, pack of 10', 'dairyBreakfast', 'pack', 1, 10, 'Size M or L'),
  rice: product('Rice', 'foodBasics', 'kg', 0.5, 20, 'Round or long, any brand'),
  flour: product('Bread flour', 'foodBasics', 'kg', 1, 20, 'Wheat, type 550'),
  sugar: product('Sugar', 'foodBasics', 'kg', 1, 10, 'White, fine'),
  oil: product('Sunflower oil', 'foodBasics', 'l', 1, 10, 'Refined, in plastic bottles'),
  tv: product('Television, 55 inch', 'homeElectronics', 'piece', 1, 2, '4K, with 2 years of guarantee'),
  onions: product('Onions', 'freshProduce', 'kg', 0.5, 20, 'Yellow, dry'),
  apples: product('Apples', 'freshProduce', 'kg', 0.5, 20, 'Red or green, this year'),
  cat: product('Cat food, dry', 'pets', 'kg', 1, 20, 'For grown cats, at least 30% protein'),
  soap: product('Dish soap', 'cleaning', 'l', 1, 5),
  nappies: product('Nappies, pack of 60', 'baby', 'pack', 1, 6, 'Size 4 or 5'),
}
export const products = Object.values(p)

const shopPrices = new Map<number, Money>([
  [p.potatoes.id, 1.8],
  [p.powder.id, 26.9],
  [p.tomatoes.id, 4.9],
  [p.milk.id, 3.6],
  [p.eggs.id, 6.5],
  [p.rice.id, 4.2],
  [p.flour.id, 2.4],
  [p.sugar.id, 2.9],
  [p.tv.id, 1499],
  [p.onions.id, 1.6],
  [p.apples.id, 2.6],
  [p.cat.id, 11.2],
  [p.nappies.id, 32.9],
])
export const shop = (x: Product): ShopPrice | null =>
  shopPrices.has(x.id)
    ? {
        price: shopPrices.get(x.id)!,
        source: 'Demo price check',
        seenOn: '2026-12-10',
      }
    : null
export function compare(x: Product, price: Money | null, amount: number | null = null): Comparison | null {
  const s = shop(x)
  if (!s || price === null) return null
  const difference = Number((s.price - price).toFixed(2))
  const below = Math.floor((difference / s.price) * 100)
  return {
    ...s,
    percentBelow: below >= 1 ? below : null,
    difference,
    forAmount: amount === null ? null : Number((difference * amount).toFixed(2)),
  }
}

export const suppliers = {
  kartli: {
    id: 1,
    name: 'Kartli Fields',
    rating: 4.7,
    ratings: 12,
    isNew: false,
  } as SupplierBrief,
  whiteCow: {
    id: 5,
    name: 'White Cow Dairy',
    rating: 4.8,
    ratings: 10,
    isNew: false,
  } as SupplierBrief,
  valley: {
    id: 3,
    name: 'Valley Harvest',
    rating: null,
    ratings: 0,
    isNew: true,
  } as SupplierBrief,
  sunny: {
    id: 6,
    name: 'Sunny Pantry',
    rating: 4.1,
    ratings: 6,
    isNew: false,
  } as SupplierBrief,
  bright: {
    id: 9,
    name: 'Bright Screen House',
    rating: 4.5,
    ratings: 4,
    isNew: false,
  } as SupplierBrief,
}
export const kartliShop: PickupPoint = {
  id: 1,
  name: 'Kartli Fields shop',
  address: '5 Market Street',
  hours: 'Mon to Sat 9:00–19:00',
}
const pantryPoint: PickupPoint = {
  id: 4,
  name: 'Sunny Pantry store',
  address: '22 Vine Road',
  hours: 'Every day 10:00–20:00',
}
const evening = { from: '17:00', to: '20:00' }

export const supplierProfile = (id: number): SupplierProfile | null => {
  const brief = Object.values(suppliers).find((x) => x.id === id)
  if (!brief) return null
  return {
    id,
    name: brief.name,
    categories: id === 1 ? ['freshProduce'] : ['foodBasics', 'dairyBreakfast'],
    areas: ['Green Hill'],
    ways: id === 1 ? ['door', 'pickup'] : ['door'],
    delivered: brief.isNew ? 0 : brief.ratings,
    onTimePercent: brief.isNew ? null : 100,
    rating: brief.rating,
    ratings: brief.ratings,
    isNew: brief.isNew,
    texts: brief.isNew ? [] : [{ stars: 5, text: 'Fresh and on time.', day: '2026-12-12' }],
  }
}

const C12 = '2026-12-25T16:00:00Z' // closing of the S + 12 groups, Fri 25 Dec, 20:00
const between = (day: string) => `Delivery between ${day === S12 ? 'Tue 29 Dec and Thu 31 Dec' : 'Tue 22 Dec and Thu 24 Dec'}; the day and time are known after the auction`

function card(code: string, x: Product, households: number, quantity: number, price: GroupPrice, more: Partial<GroupCard> = {}): GroupCard {
  const live = price.kind === 'live' ? price.price : price.kind === 'final' ? price.price : null
  return {
    code,
    product: x,
    areaName: 'Green Hill',
    day: S12,
    deliveryText: between(S12),
    state: 'open',
    stateText: 'No price yet. You can join until Fri 25 Dec, 20:00.',
    closesAt: C12,
    endsAt: null,
    households,
    quantity,
    record: null,
    price,
    shopPrice: shop(x),
    comparison: compare(x, live, more.mine ?? null),
    mine: null,
    waitingFor: null,
    ...groupV5,
    ...more,
  }
}

const opens = '2026-12-23T16:00:00Z'
export function groupCards(): GroupCard[] {
  return [
    card(
      'potatoes',
      p.potatoes,
      13,
      110,
      {
        kind: 'none',
        opensAt: opens,
        text: 'Suppliers bid from Wed 23 Dec, 20:00.',
        lastRound: 'Last price: 1.53 ₾ per kg (Fri 27 Nov)',
      },
      { mine: 10, record: 'Last 3 rounds: 2 ordered, 1 had no bid' },
    ),
    card(
      'powder',
      p.powder,
      8,
      11,
      {
        kind: 'live',
        price: 22.4,
        bids: 3,
        ceiling: 25.55,
        ceilingText: 'Never above 25.55, 5 % below the shop price',
        next: { from: 15, price: 21.9, missing: 4 },
      },
      {
        state: 'auction',
        stateText: 'Live price 22.40. You can join until Sun 20 Dec, 20:00 (a little later if bids come at the end).',
        closesAt: '2026-12-20T16:00:00Z',
        endsAt: '2026-12-20T16:00:00Z',
        mine: 2,
      },
    ),
    card(
      'honey',
      p.honey,
      3,
      1.5,
      {
        kind: 'none',
        opensAt: opens,
        text: 'Suppliers can bid once someone gives a highest price.',
        lastRound: null,
      },
      { mine: 1, waitingFor: 'noPriceLimit' },
    ),
    card(
      'tomatoes',
      p.tomatoes,
      4,
      9,
      {
        kind: 'none',
        opensAt: opens,
        text: 'No supplier for this yet.',
        lastRound: null,
      },
      { mine: 3, waitingFor: 'noSupplier' },
    ),
    card(
      'catfood',
      p.cat,
      5,
      14,
      {
        kind: 'live',
        price: null,
        bids: 0,
        ceiling: 10.5,
        ceilingText: 'Never above 10.50',
        next: null,
      },
      {
        state: 'auction',
        stateText: 'Waiting for the first bid. You can join until Fri 25 Dec, 20:00 (a little later if bids come at the end).',
        endsAt: C12,
      },
    ),
    card(
      'nappies',
      p.nappies,
      6,
      9,
      {
        kind: 'none',
        opensAt: opens,
        text: 'Suppliers bid from Wed 23 Dec, 20:00.',
        lastRound: null,
      },
      { record: 'Last 3 rounds: 1 ordered, 2 had no bid' },
    ),
  ]
}

/** Groups of S + 5 and S − 2 that Nino is in: answering, stopped, ordered. */
export function ownGroups(): GroupCard[] {
  const s5 = {
    day: S5,
    closesAt: '2026-12-18T16:00:00Z',
    endsAt: '2026-12-18T16:00:00Z',
    deliveryText: between(S5),
  }
  return [
    card(
      'milk',
      p.milk,
      11,
      46,
      { kind: 'final', price: 3.12 },
      {
        ...s5,
        state: 'answering',
        stateText: 'Final price 3.12. Pay until Sat 19 Dec, 20:00.',
        mine: 4,
      },
    ),
    card(
      'eggs',
      p.eggs,
      9,
      18,
      { kind: 'final', price: 6.05 },
      {
        ...s5,
        state: 'answering',
        stateText: 'Final price 6.05. Pay until Sat 19 Dec, 20:00.',
        mine: 2,
      },
    ),
    card(
      'rice',
      p.rice,
      10,
      24,
      { kind: 'final', price: 3.7 },
      {
        ...s5,
        state: 'answering',
        stateText: 'Final price 3.70. Pay until Sat 19 Dec, 20:00.',
        mine: 2,
      },
    ),
    card(
      'oil',
      p.oil,
      7,
      12,
      {
        kind: 'none',
        opensAt: '2026-12-16T16:00:00Z',
        text: 'No valid bid.',
        lastRound: null,
      },
      {
        ...s5,
        state: 'stopped',
        stateText: 'Stopped: no supplier made a valid bid. Nothing was taken.',
        mine: null,
      },
    ),
    card(
      'tv',
      p.tv,
      23,
      23,
      { kind: 'final', price: 1249 },
      {
        ...s5,
        deliveryText: 'Thu 24 Dec, 17:00–20:00 at your door',
        state: 'ordered',
        stateText: 'Ordered. Bright Screen House delivers on Thu 24 Dec.',
        mine: 1,
      },
    ),
  ]
}

const timeline = (x: GroupCard): GroupPage['timeline'] => {
  const before = x.state === 'open'
  const after = x.state !== 'open' && x.state !== 'auction'
  return [
    {
      key: 'auctionOpens',
      label: before ? 'Suppliers bid from' : 'Auction opened',
      at: new Date(Date.parse(x.closesAt) - 48 * 3600_000).toISOString().replace('.000Z', 'Z'),
      day: null,
      done: !before,
    },
    {
      key: 'joiningEnds',
      label: after ? 'Auction and joining ended' : 'Auction and joining end',
      at: x.endsAt ?? x.closesAt,
      day: null,
      done: after,
    },
    {
      key: 'payUntil',
      label: 'Pay until',
      at: after ? '2026-12-19T16:00:00Z' : '2026-12-26T16:00:00Z',
      day: null,
      done: x.state === 'ordered',
    },
    {
      key: 'ordered',
      label: 'Ordered',
      at: x.state === 'ordered' ? '2026-12-12T17:00:00Z' : null,
      day: null,
      done: x.state === 'ordered',
    },
    { key: 'delivery', label: 'Delivery', at: null, day: x.day, done: false },
  ]
}

/** M-3.9: the one-tick offer at a recent shop price, or a field for a typed limit. */
export function autoOffer(x: Product, note: string | null = null): AutoOffer {
  const s = shop(x)
  return s
    ? {
        shopPrice: s.price,
        text: `Buy automatically up to ${s.price.toFixed(2)} (shop price, 10 Dec)`,
        note,
      }
    : {
        shopPrice: null,
        text: `Buy automatically up to … per ${x.unit}`,
        note,
      }
}

export function groupPage(x: GroupCard, viewer: GroupPage['viewer'], myWishes: Wish[]): GroupPage {
  const after = x.state === 'answering' || x.state === 'ordered' || x.state === 'done'
  const winner =
    after && viewer === 'ownArea'
      ? x.code === 'tv'
        ? {
            supplier: suppliers.bright,
            deliveryDay: S5,
            ways: ['door' as const],
            window: evening,
            point: null,
          }
        : {
            supplier: x.code === 'milk' || x.code === 'eggs' ? suppliers.whiteCow : suppliers.sunny,
            deliveryDay: S5,
            ways: ['door' as const, 'pickup' as const],
            window: evening,
            point: pantryPoint,
          }
      : null
  const canJoin = (x.state === 'open' || x.state === 'auction') && viewer !== 'otherArea' && viewer !== 'admin' && viewer !== 'supplier'
  return {
    ...x,
    mine: viewer === 'ownArea' ? x.mine : null,
    viewer,
    auto: viewer === 'ownArea' && canJoin ? autoOffer(x.product) : null,
    ...groupPageV5,
    otherAreaText: viewer === 'otherArea' ? 'This group is in Green Hill. You are in River Side.' : null,
    canJoin,
    suggestedAmount: x.code === 'potatoes' ? 10 : x.product.smallest,
    myWishes: viewer === 'ownArea' ? myWishes : [],
    stopReason: x.state === 'stopped' ? 'noValidBid' : null,
    winner,
    timeline: timeline(x),
    sharePath: `/g/${x.code}`,
  }
}

const can: Wish['can'] = {
  change: false,
  limits: false,
  lower: false,
  leave: false,
  keep: false,
  pay: false,
  sayNo: false,
  wishAgain: false,
  remove: false,
  nextSeason: false,
  changeWindow: false,
}
function wish(id: number, x: Product | null, amount: number | null, state: Wish['state'], text: string, more: Partial<Wish> = {}): Wish {
  return {
    id,
    state,
    status: {
      tone: state === 'asked' ? 'warn' : state === 'yes' || state === 'ordered' || state === 'received' ? 'good' : 'neutral',
      text,
    },
    product: x,
    freeText: null,
    freeAmount: null,
    matchedFrom: null,
    amount,
    maxPrice: null,
    autoBuy: false,
    limitFrom: 'typed',
    neededBy: null,
    lastsUntil: null,
    subscription: null,
    group: null,
    orderId: null,
    endReason: null,
    endText: null,
    endedAt: null,
    addedBy: null,
    paidBy: null,
    bound: state === 'yes' || state === 'ordered',
    window: null,
    place: null,
    ...more,
    can: { ...can, ...more.can },
  }
}
const groupOf = (x: GroupCard): Wish['group'] => ({
  code: x.code,
  state: x.state,
  day: x.day,
  closesAt: x.closesAt,
  endsAt: x.endsAt,
  price: x.price,
})
const family = { id: 2, name: 'Family basics' }
const twoWeek = { id: 1, name: 'My 2-week list' }

const asked = (price: string, total: string) => `${price}, ${total} in total. Pay until Sat 19 Dec, 20:00 to say yes. No answer means no.`

export function wishes(all: GroupCard[]): Wish[] {
  const of = (code: string) => groupOf(all.find((x) => x.code === code)!)
  return [
    wish(1, p.milk, 4, 'asked', asked('3.12 per l', '12.48'), {
      group: of('milk'),
      subscription: family,
      can: { ...can, lower: true, pay: true, sayNo: true },
    }),
    wish(2, p.eggs, 2, 'asked', asked('6.05 per pack', '12.10'), {
      group: of('eggs'),
      maxPrice: 5.9,
      can: { ...can, lower: true, pay: true, sayNo: true },
    }),
    wish(3, p.rice, 2, 'yes', 'You said yes. 7.40 is held on your test card, not taken. You can change to no until Sat 19 Dec, 20:00; the hold is then let go.', {
      group: of('rice'),
      maxPrice: 4,
      autoBuy: true,
      subscription: family,
      can: { ...can, lower: true, sayNo: true },
    }),
    wish(
      4,
      p.potatoes,
      10,
      'inGroup',
      'You are not bound yet. When the auction ends on Fri 25 Dec, 20:00 or a little later, we hold the price on your saved test card if it is at or below 1.60. You then have 24 hours to change it. Otherwise we ask you.',
      {
        group: of('potatoes'),
        maxPrice: 1.6,
        autoBuy: true,
        subscription: twoWeek,
        can: { ...can, change: true, limits: true, leave: true },
      },
    ),
    wish(5, p.honey, 1, 'inGroup', 'Suppliers can bid once someone gives a highest price. Add yours? You are not bound.', {
      group: of('honey'),
      can: { ...can, change: true, limits: true, leave: true },
    }),
    wish(6, p.tomatoes, 3, 'inGroup', 'No supplier for this yet. You are not bound.', {
      group: of('tomatoes'),
      subscription: { id: 4, name: 'Tomatoes weekly' },
      can: { ...can, change: true, limits: true, leave: true },
    }),
    wish(
      12,
      p.powder,
      2,
      'inGroup',
      'You are not bound. The auction ends Sun 20 Dec, 20:00 (a little later if bids come at the end). Then you have 24 hours to pay. Without paying we buy nothing for you.',
      {
        group: of('powder'),
        can: { ...can, change: true, limits: true, leave: true },
      },
    ),
    wish(7, null, null, 'waiting', 'We are looking for this. You are not bound.', {
      freeText: 'Christmas tree, about 2 m',
      freeAmount: '1 piece',
      lastsUntil: '2027-02-10T06:00:00Z',
      can: { ...can, leave: true },
    }),
    wish(8, p.oil, 2, 'waiting', 'Waiting for a group. You are not bound. The group of Thu 24 Dec stopped: no supplier made a valid bid. Nothing was taken.', {
      lastsUntil: '2027-02-10T06:00:00Z',
      can: { ...can, change: true, limits: true, leave: true, keep: true },
    }),
    wish(9, p.tv, 1, 'ordered', 'Ordered. 1,249.00 paid. Bright Screen House brings it on Thu 24 Dec, 17:00–20:00.', { group: of('tv'), orderId: 21 }),
    wish(10, p.onions, 2, 'received', 'Received', {
      orderId: 22,
      subscription: twoWeek,
      endedAt: '2026-12-17T14:10:00Z',
      can: { ...can, wishAgain: true },
    }),
    wish(11, p.flour, 1, 'ended', 'You said no. Your wish ended.', {
      endReason: 'saidNo',
      endedAt: '2026-12-18T17:00:00Z',
      can: { ...can, wishAgain: true },
    }),
  ]
}

const terms = [
  "Your card is only held now, not charged. The payment provider takes the amount on Sat 19 Dec, 20:00, when we order; until then you can say no, and the hold is let go. From then until delivery the money waits in the supplier's held account at the payment provider, not with Ertad. After the order you cannot cancel.",
  'Be at home for apples on Thu 24 Dec, 17:00–20:00, or collect by Sat 26 Dec at the pickup point of the supplier.',
  'If you are not at home twice or do not collect, the money is not returned. If the goods do not come, are missing or bad, you get the money back by the rules in How it works.',
]

/** M-11: the pay deadline of an Asked item, with its product only. */
const payDeadline = (x: Product, amount: number, total: Money): CalendarEvent => ({
  title: `Ertad: pay for ${x.name.toLowerCase()} by 20:00`,
  start: '2026-12-19T15:30:00Z',
  end: '2026-12-19T16:00:00Z',
  place: null,
  note: `${x.name}, ${amount} ${x.unit}, ${total.toFixed(2)} ₾. Pay or say no in Ertad until Sat 19 Dec, 20:00. Ertad (made-up demo data)`,
})

function payItem(w: Wish, price: Money, total: Money, supplier: SupplierBrief, more: Partial<PayItem>): PayItem {
  const x = w.product!
  return {
    wishId: w.id,
    groupCode: w.group!.code,
    product: x,
    amount: w.amount!,
    price,
    total,
    comparison: compare(x, price, w.amount),
    windows: null,
    chosenWindow: null,
    paidBy: null,
    bound: false,
    maxPrice: w.maxPrice,
    aboveBy: w.maxPrice !== null && price > w.maxPrice ? Number((price - w.maxPrice).toFixed(2)) : null,
    supplier,
    deliveryDay: S5,
    ways: ['door', 'pickup'],
    window: evening,
    point:
      supplier.id === suppliers.sunny.id
        ? pantryPoint
        : {
            id: 7,
            name: 'White Cow Dairy counter',
            address: '3 Mill Street',
            hours: 'Mon to Fri 8:00–18:00',
          },
    way: 'pickup',
    payUntil: '2026-12-19T16:00:00Z',
    answer: w.state === 'yes' ? 'yes' : w.state === 'no' ? 'no' : 'asked',
    automatic: false,
    status: w.status,
    canPay: w.can.pay,
    canNo: w.can.sayNo,
    canLower: w.can.lower,
    canKeepWish: w.subscription === null,
    keepWish: true,
    result: null,
    pending: false,
    nextTime: null,
    calendar: w.state === 'asked' ? payDeadline(x, w.amount!, total) : null,
    ...more,
  }
}

export function payPage(all: Wish[]): PayPage {
  const byId = (id: number) => all.find((x) => x.id === id)!
  const items = [
    payItem(byId(1), 3.12, 12.48, suppliers.whiteCow, {}),
    payItem(byId(2), 6.05, 12.1, suppliers.whiteCow, {
      ways: ['door'],
      way: 'door',
    }),
    payItem(byId(3), 3.7, 7.4, suppliers.sunny, {
      automatic: true,
      status: {
        tone: 'good',
        text: 'Yes, because 3.70 is at or below your 4.00. 7.40 is held. Be at home on Thu 24 Dec, 17:00–20:00, or collect at Sunny Pantry store by Sat 26 Dec.',
      },
    }),
  ]
  return {
    items,
    toPayTotal: 24.58,
    held: 7.4,
    terms,
    checkout: null,
    needsAddress: false,
  }
}

export const CLAIM_RULE =
  'If the supplier disputes it, it is decided by your refunded disputes and card disputes won in the last 90 days: you have 0. Problems the supplier accepted, and refunds decided by the supplier’s record, do not count.'

/** M-11: a door window or the collect days, with the products and the place of this household only. */
const doorEvent = (names: string, day: string, supplier: string): CalendarEvent => ({
  title: `Ertad delivery: ${names}`,
  start: `${day}T13:00:00Z`,
  end: `${day}T16:00:00Z`,
  place: '7 Pear Street, flat 3 (your door)',
  note: `${supplier} brings ${names} to your door, 17:00–20:00. Ertad (made-up demo data)`,
})

function order(id: number, x: Product, amount: number, price: Money, total: Money, more: Partial<OrderPage>): OrderPage {
  return {
    id,
    product: x,
    supplierName: 'Kartli Fields',
    captain: null,
    visit: null,
    paidBy: null,
    statement: null,
    state: 'ordered',
    status: { tone: 'neutral', text: '' },
    delivery: null,
    total,
    refunded: 0,
    groupCode: x.name.toLowerCase(),
    amount,
    price,
    comparison: compare(x, price, amount),
    code: null,
    dropId: null,
    leftCode: null,
    confirmedText: null,
    calendar: null,
    supplierPhone: null,
    supplierId: suppliers.kartli.id,
    refunds: [],
    keep: null,
    problems: [],
    canGotIt: false,
    canReport: false,
    reportKinds: ['missing', 'damaged', 'wrong', 'badQuality'],
    reportMost: amount,
    reportUntil: null,
    claimRule: CLAIM_RULE,
    dispute: null,
    canCancel: false,
    cancelUntil: null,
    cancelRefund: null,
    canRate: false,
    rateUntil: null,
    stars: null,
    ratingText: null,
    takenBack: 0,
    ...more,
  }
}

export function orderPages(): OrderPage[] {
  return [
    order(21, p.tv, 1, 1249, 1249, {
      supplierName: 'Bright Screen House',
      supplierId: suppliers.bright.id,
      groupCode: 'tv',
      status: {
        tone: 'good',
        text: 'Ordered. 1,249.00 paid.',
      },
      delivery: {
        way: 'door',
        day: S5,
        window: evening,
        point: null,
        collectUntil: null,
        collectBy: null,
        text: 'Thu 24 Dec, 17:00–20:00 at your door',
      },
      code: '731508',
      dropId: 1,
      calendar: doorEvent('television, 55 inch', S5, 'Bright Screen House'),
      supplierPhone: '+995 555 40 40 40',
    }),
    // One drop of Sunny Pantry with two orders and one code (decision 9).
    order(29, p.rice, 2, 3.7, 7.4, {
      supplierName: 'Sunny Pantry',
      supplierId: suppliers.sunny.id,
      groupCode: 'rice',
      status: {
        tone: 'neutral',
        text: 'Ordered. 7.40 paid.',
      },
      delivery: {
        way: 'door',
        day: S5,
        window: evening,
        point: null,
        collectUntil: null,
        collectBy: null,
        text: 'Thu 24 Dec, 17:00–20:00 at your door',
      },
      code: '681173',
      dropId: 2,
      calendar: doorEvent('rice, sunflower oil', S5, 'Sunny Pantry'),
      supplierPhone: '+995 555 60 60 60',
    }),
    order(30, p.oil, 2, 4.95, 9.9, {
      supplierName: 'Sunny Pantry',
      supplierId: suppliers.sunny.id,
      groupCode: 'oil',
      status: {
        tone: 'neutral',
        text: 'Ordered. 9.90 paid. Sunny Pantry brings it on Thu 24 Dec, 17:00–20:00.',
      },
      delivery: {
        way: 'door',
        day: S5,
        window: evening,
        point: null,
        collectUntil: null,
        collectBy: null,
        text: 'Thu 24 Dec, 17:00–20:00 at your door',
      },
      code: '681173',
      dropId: 2,
      calendar: doorEvent('rice, sunflower oil', S5, 'Sunny Pantry'),
      supplierPhone: '+995 555 60 60 60',
    }),
    order(23, p.apples, 3, 2.05, 6.15, {
      state: 'readyForPickup',
      groupCode: 'apples',
      status: {
        tone: 'good',
        text: 'Ready for pickup. Collect by Sat 19 Dec, in the opening hours of the point.',
      },
      delivery: {
        way: 'pickup',
        day: S_2,
        window: null,
        point: kartliShop,
        collectUntil: '2026-12-19T15:00:00Z',
        collectBy: 'Sat 19 Dec, 19:00',
        text: 'Pickup at Kartli Fields shop, 5 Market Street, from Thu 17 Dec',
      },
      code: '482913',
      dropId: 3,
      calendar: {
        title: 'Ertad pickup: apples',
        start: '2026-12-17T05:00:00Z',
        end: '2026-12-19T15:00:00Z',
        place: 'Kartli Fields shop, 5 Market Street (Mon to Sat 9:00–19:00)',
        note: 'Collect apples, 3 kg, with code 482 913 by Sat 19 Dec, 19:00. Ertad (made-up demo data)',
      },
      supplierPhone: '+995 555 12 34 56',
    }),
    order(22, p.onions, 2, 1.22, 2.44, {
      state: 'confirmed',
      groupCode: 'onions',
      status: {
        tone: 'good',
        text: 'Received on Thu 17 Dec, 18:10. If something is wrong, tell us by Sat 19 Dec, 18:10.',
      },
      delivery: {
        way: 'door',
        day: S_2,
        window: evening,
        point: null,
        collectUntil: null,
        collectBy: null,
        text: 'Thu 17 Dec, 17:00–20:00 at your door',
      },
      confirmedText: 'Confirmed by your code at 18:10: onions 2 kg',
      leftCode: { code: '275640', products: ['Carrots 1 kg'] },
      supplierPhone: '+995 555 12 34 56',
      problems: [
        {
          id: 9,
          kind: 'missing',
          quantity: 1,
          text: 'One bag of 1 kg was missing.',
          state: 'partOffered',
          steps: ['You reported it on Fri 18 Dec, 09:00.', 'Kartli Fields offered a part on Fri 18 Dec, 14:10.'],
          refund: null,
          part: {
            quantity: 0.5,
            refund: 0.61,
            until: '2026-12-19T10:10:00Z',
            text: 'Onions: Kartli Fields offers 0.61 back for 0.5 kg. Answer by Sat 19 Dec, 14:10; without an answer you accept 0.61. If you say no, your claim record decides, and you get at least 0.61.',
            canAnswer: true,
          },
          decision: null,
          byTime: false,
        },
      ],
      canReport: true,
      reportUntil: '2026-12-19T14:10:00Z',
      canRate: true,
      rateUntil: '2026-12-31T14:10:00Z',
      refunded: 0.61,
      refunds: [
        {
          at: '2026-12-17T14:10:00Z',
          amount: 0.61,
          quantity: 0.5,
          reason: 'shortHandover',
          state: 'onItsWay',
          text: '0.61 is on its way back to your card, usually within a day.',
        },
      ],
    }),
    order(14, p.potatoes, 10, 1.31, 13.1, {
      state: 'paidOut',
      groupCode: 'potatoes-nov',
      status: {
        tone: 'good',
        text: 'Done. Kartli Fields was paid. 2.62 came back to your card.',
      },
      delivery: {
        way: 'door',
        day: '2026-11-28',
        window: evening,
        point: null,
        collectUntil: null,
        collectBy: null,
        text: 'Sat 28 Nov, 17:00–20:00 at your door',
      },
      refunded: 2.62,
      refunds: [
        {
          at: '2026-11-29T09:00:00Z',
          amount: 2.62,
          quantity: 2,
          reason: 'problem',
          state: 'done',
          text: '2.62 refunded to your card. Kartli Fields accepted your problem: 2 kg at 1.31.',
        },
      ],
      problems: [
        {
          id: 3,
          kind: 'badQuality',
          quantity: 2,
          text: 'Two kilos were rotten.',
          state: 'accepted',
          steps: ['You reported it on Sun 29 Nov, 08:30.', 'Kartli Fields accepted it on Sun 29 Nov, 11:00.', '2.62 went back to your test card.'],
          refund: 2.62,
          part: null,
          decision: null,
          byTime: false,
        },
      ],
      reportMost: 8,
      stars: 4,
      ratingText: 'Mostly good, two kilos were bad.',
    }),
    order(15, p.milk, 4, 3.05, 12.2, {
      state: 'handedOver',
      supplierName: 'White Cow Dairy',
      supplierId: suppliers.whiteCow.id,
      groupCode: 'milk-dec',
      status: {
        tone: 'warn',
        text: 'White Cow Dairy says it delivered on Thu 17 Dec, 18:10. Did you get it? No answer: confirmed on Sat 19 Dec, 18:10.',
      },
      delivery: {
        way: 'door',
        day: S_2,
        window: evening,
        point: null,
        collectUntil: null,
        collectBy: null,
        text: 'Thu 17 Dec, 17:00–20:00 at your door',
      },
      code: '550127',
      supplierPhone: '+995 555 77 00 11',
      canGotIt: true,
      reportKinds: ['didNotGet'],
    }),
    // Passed on (P-14): no code, no old day, no supplier phone while other suppliers are asked.
    order(24, p.flour, 2, 2.1, 4.2, {
      supplierName: 'Sunny Pantry',
      supplierId: suppliers.sunny.id,
      groupCode: 'flour',
      status: {
        tone: 'warn',
        text: 'Sunny Pantry cannot deliver. We are asking other suppliers at the same price until Sun 20 Dec, 21:00. If none takes it, your money comes back to your card.',
      },
    }),
    // Taken over by a supplier without pickup: "Keep it" until the cancel time, else refunded in full (wayNotKept).
    order(25, p.sugar, 2, 2.55, 5.1, {
      supplierName: 'Valley Harvest',
      supplierId: suppliers.valley.id,
      groupCode: 'sugar',
      status: {
        tone: 'warn',
        text: 'Valley Harvest took over at the same price. It delivers only to the door, on Thu 24 Dec, 17–20.',
      },
      code: '640219',
      supplierPhone: '+995 555 30 30 30',
      keep: {
        way: 'door',
        text: 'Keep it: door, Thu 24 Dec, 17–20',
        until: '2026-12-19T19:00:00Z',
        needs: [],
        refund: 5.1,
      },
    }),
    order(26, p.cat, 2, 9.8, 19.6, {
      state: 'refunded',
      supplierName: 'Valley Harvest',
      supplierId: suppliers.valley.id,
      groupCode: 'catfood-nov',
      status: {
        tone: 'neutral',
        text: 'Refunded in full. Valley Harvest took over with another delivery way, and you did not keep it.',
      },
      refunded: 19.6,
      refunds: [
        {
          at: '2026-12-12T19:00:00Z',
          amount: 19.6,
          quantity: 2,
          reason: 'wayNotKept',
          state: 'done',
          text: '19.60 refunded to your card. Valley Harvest took over with another delivery way, and you did not keep it.',
        },
      ],
    }),
    // Not collected stays so after payout: no saving (P-17).
    order(27, p.tomatoes, 3, 3.9, 11.7, {
      state: 'notCollected',
      groupCode: 'tomatoes-dec',
      status: {
        tone: 'bad',
        text: 'Not collected. The money was not refunded.',
      },
      delivery: {
        way: 'pickup',
        day: '2026-12-10',
        window: null,
        point: kartliShop,
        collectUntil: '2026-12-12T15:00:00Z',
        collectBy: 'Sat 12 Dec, 19:00',
        text: 'Pickup at Kartli Fields shop, 5 Market Street, from Thu 10 Dec',
      },
      supplierPhone: '+995 555 12 34 56',
    }),
    order(28, p.nappies, 1, 29.9, 29.9, {
      state: 'refunded',
      supplierName: 'Sunny Pantry',
      supplierId: suppliers.sunny.id,
      groupCode: 'nappies-dec',
      status: {
        tone: 'warn',
        text: 'Not delivered. Your refund of 29.90 is delayed.',
      },
      refunded: 29.9,
      refunds: [
        {
          at: '2026-12-15T08:00:00Z',
          amount: 29.9,
          quantity: 1,
          reason: 'notDelivered',
          state: 'delayed',
          text: 'Your refund of 29.90 is delayed. We are on it; you do not need to do anything. Help: +995 555 00 00 00.',
        },
      ],
    }),
  ]
}

/** One card per drop (decision 9): the orders of one supplier, day, way and window or point that share a code. */
export function drops(orders: OrderPage[], leaveOut: number[] = []): DropCard[] {
  const open = orders.filter((x) => x.dropId !== null && x.code !== null && !leaveOut.includes(x.id) && ['ordered', 'readyForPickup', 'nobodyHome'].includes(x.state))
  const ids = [...new Set(open.map((x) => x.dropId!))]
  return ids.map((id) => {
    const of = open.filter((x) => x.dropId === id)
    const first = of[0]
    const total = Number(of.reduce((sum, x) => sum + x.total, 0).toFixed(2))
    const names = of.map((x) => x.product.name.toLowerCase()).join(', ')
    const when = first.delivery!.window ? `Thu 24 Dec, 17–20` : `ready at Kartli Fields shop, collect by Sat 19 Dec, 19:00 (hours: Mon–Sat 9:00–19:00)`
    return {
      id,
      supplierName: first.supplierName!,
      day: first.delivery!.day,
      delivery: first.delivery!,
      orders: of.map((x) => ({
        id: x.id,
        product: x.product,
        amount: x.amount,
      })),
      total,
      code: first.code,
      codeFor: null,
      text: `${first.supplierName}, ${when}: ${names}, ${total.toFixed(2)} ₾. Code ${first.code!.slice(0, 3)} ${first.code!.slice(3)}`,
      calendar: first.calendar!,
    }
  })
}

export const orderCard = (x: OrderPage): OrderCard => ({
  id: x.id,
  product: x.product,
  supplierName: x.supplierName,
  state: x.state,
  status: x.status,
  delivery: x.delivery,
  total: x.total,
  refunded: x.refunded,
})

export function home(cards: GroupCard[], orders: OrderPage[], isNew = false): HomePage {
  if (isNew)
    return {
      isNew: true,
      header: 'Green Hill: 21 households this week',
      firstDelivery: 'Your first delivery: about Thu 24 Dec. After that, every week on Thursday.',
      payer: null,
      captain: null,
      toPay: null,
      collect: [],
      decide: [],
      deliveries: [],
      savedThisMonth: 0,
      live: [],
      groups: cards.filter((x) => x.mine === null && (x.state === 'open' || x.state === 'auction')).slice(0, 3),
    }
  return {
    isNew: false,
    header: 'Green Hill: 21 households this week',
    firstDelivery: null,
    payer: { name: 'Dato', text: 'Dato pays for your orders, up to 200.00 ₾ in any 30 days.' },
    captain: null,
    toPay: {
      count: 2,
      until: '2026-12-19T16:00:00Z',
      text: '2 prices to pay by Sat 19 Dec, 20:00',
    },
    collect: orders.some((x) => x.id === 23 && x.state === 'readyForPickup')
      ? [
          {
            orderId: 23,
            text: 'Apples: last day to collect, today at Kartli Fields shop (hours: Mon to Sat 9:00–19:00).',
            code: '482913',
            calendar: { title: 'Ertad pickup: Apples', start: '2026-12-13T05:00:00Z', end: '2026-12-15T15:00:00Z', place: 'Kartli Fields shop, 5 Market Street', note: 'Apples. Ertad (made-up demo data).' },
          },
        ]
      : [],
    decide: [
      ...orders.flatMap((x) =>
        x.problems
          .filter((y) => y.part?.canAnswer)
          .map((y) => ({
            orderId: x.id,
            kind: 'part' as const,
            text: y.part!.text,
            until: y.part!.until,
          })),
      ),
      ...orders
        .filter((x) => x.canGotIt)
        .map((x) => ({
          orderId: x.id,
          kind: 'gotIt' as const,
          text: `${x.product.name}: ${x.status.text}`,
          until: '2026-12-19T14:10:00Z',
        })),
    ],
    // The orders of collect and decide are left out (TECHNICAL.md HomePage.deliveries).
    deliveries: drops(orders, [23]).slice(0, 3),
    savedThisMonth: 3.92,
    live: cards.filter((x) => x.state === 'auction' && x.mine !== null),
    groups: cards.filter((x) => x.mine === null && (x.state === 'open' || x.state === 'auction')).slice(0, 3),
  }
}

export const savings = (): SavingsPage => ({
  thisMonth: 3.92,
  notCollected: 1,
  total: 48.31,
  months: Array.from({ length: 12 }, (_, i) => {
    const m = new Date(Date.UTC(2026, i, 1)).toISOString().slice(0, 7)
    return {
      month: m,
      saved: i < 8 ? 0 : [9.4, 14.6, 16.1, 3.92][i - 8],
      plusFees: i < 8 ? 0 : -2,
    }
  }),
  categories: [
    { category: 'freshProduce', saved: 21.3 },
    { category: 'foodBasics', saved: 12.75 },
    { category: 'dairyBreakfast', saved: 8.2 },
    { category: 'cleaning', saved: -0.4 },
  ],
  plusReturns: 1.3,
  plusFees: -8,
  costMore: -0.4,
  notCompared: 2,
  method: [
    'For each order we compare the final price with the shop price that the admin wrote down, with its source and date.',
    'A shop price counts for 45 days. Without a recent one, the order is not compared.',
    'Saving = (shop price − your price) × the amount you kept. It can be less than nothing.',
    'It counts when the supplier is paid, in that month.',
    'Plus returns are added, Plus fees are taken off.',
  ],
})

export const savingsLines = (): SavingsLine[] => [
  {
    kind: 'order',
    orderId: 22,
    date: '2026-12-19',
    name: 'Onions',
    category: 'freshProduce',
    amount: 2,
    unit: 'kg',
    price: 1.22,
    shopPrice: shop(p.onions),
    saved: 0.76,
    notCollected: false,
  },
  {
    kind: 'order',
    orderId: 14,
    date: '2026-12-01',
    name: 'Potatoes',
    category: 'freshProduce',
    amount: 8,
    unit: 'kg',
    price: 1.31,
    shopPrice: shop(p.potatoes),
    saved: 3.92,
    notCollected: false,
  },
  {
    kind: 'plusReturn',
    orderId: 14,
    date: '2026-12-01',
    name: 'Plus return for Potatoes',
    category: null,
    amount: null,
    unit: null,
    price: null,
    shopPrice: null,
    saved: 0.15,
    notCollected: false,
  },
  {
    kind: 'plusFee',
    orderId: null,
    date: '2026-12-05',
    name: 'Plus fee',
    category: null,
    amount: null,
    unit: null,
    price: null,
    shopPrice: null,
    saved: -2,
    notCollected: false,
  },
  {
    kind: 'order',
    orderId: 27,
    date: '2026-12-14',
    name: 'Tomatoes',
    category: 'freshProduce',
    amount: 3,
    unit: 'kg',
    price: 3.9,
    shopPrice: shop(p.tomatoes),
    saved: null,
    notCollected: true,
  },
  {
    kind: 'order',
    orderId: 16,
    date: '2026-12-01',
    name: 'Honey',
    category: 'dairyBreakfast',
    amount: 0.5,
    unit: 'kg',
    price: 18.5,
    shopPrice: null,
    saved: null,
    notCollected: false,
  },
]

export const household = (): HouseholdPage => ({
  id: 1,
  name: 'Lomidze family',
  areaId: 1,
  areaName: 'Green Hill',
  people: 4,
  hasBaby: true,
  hasPets: true,
  saveOn: ['foodBasics', 'freshProduce'],
  address: { street: 'Pear Street', number: '7', flat: '3' },
  addressText: '7 Pear Street, flat 3',
  kind: 'home',
  buildingName: '7 Pear Street',
  isCaptain: false,
  hasPayer: true,
  recoveryDue: false,
  company: null,
  payer: {
    link: { id: 1, state: 'active', payerName: 'Dato', limit: 200, text: 'Dato pays for your orders, up to 200.00 ₾ in any 30 days.', canAccept: false, canEnd: true },
    canInvite: false,
  },
  captain: { isCaptain: false, captainOfBuilding: null, canStart: true, why: null },
  phone: '+995 555 11 22 33',
  prefers: 'door',
  askDelivery: false,
  area: areas[0],
  card: { savedAt: '2026-10-20T08:00:00Z' },
  persons: [
    {
      id: 1,
      name: 'Nino',
      isOwner: true,
      isMe: true,
      since: '2026-08-14',
      canRemove: false,
      canMakeLink: false,
    },
    {
      id: 4,
      name: 'Levan',
      isOwner: false,
      isMe: false,
      since: '2026-08-15',
      canRemove: true,
      canMakeLink: true,
    },
  ],
  recoveryCodeAt: '2026-08-14T09:00:00Z',
  history: Array.from({ length: 9 }, (_, i) => ({
    at: `2026-12-${18 - i}T15:30:00Z`,
    who: i % 2 ? 'Levan' : 'Nino',
    text: i % 2 ? 'joined the group for Potatoes with 10 kg' : 'paid 7.40 for Rice',
  })),
})

export const plus = (): PlusPage => ({
  fee: 2,
  returnPercent: 1.5,
  member: {
    since: '2026-10-20',
    paidUntil: '2026-12-19T08:00:00Z',
    renews: true,
  },
  paysOffFrom: 134,
  last30Days: 96.4,
  paysOffText: 'Pays off from about 134 ₾ of orders per 30 days. Your last 30 days: 96.40 ₾',
  paid: 4,
  gotBack: 1.3,
  netText: 'Paid 4.00, got back 1.30: 2.70 more paid than returned',
  period: {
    from: '2026-11-19',
    to: '2026-12-18',
    returned: 1.1,
    coming: 0.2,
    text: '1.10 returned, 0.20 coming after delivery',
  },
  review: {
    text: 'Your Plus period 20 Oct to 18 Nov returned 0.20 for a fee of 2.00. Stop Plus?',
  },
  canJoin: false,
  needsCard: false,
  charging: false,
  text: '1.5 % of what you pay for orders back to your card.',
  endedText: null,
})

export const notifications = (): Notification[] => [
  {
    id: 1,
    kind: 'payNeeded',
    at: '2026-12-18T16:00:00Z',
    title: 'Milk: 3.12 per l, 12.48. Pay until Sat 20:00',
    lines: ['Eggs, pack of 10: 6.05 per pack, 12.10'],
    link: '/pay',
    read: false,
  },
  {
    id: 2,
    kind: 'yesForYou',
    at: '2026-12-18T16:00:00Z',
    title: '7.40 held for rice: 3.70 is at or below your 4.00',
    lines: ['Change until Sat 20:00.', 'Be at home on Thu 24 Dec, 17:00–20:00, or collect at Sunny Pantry store by Sat 26 Dec.'],
    link: '/pay',
    read: false,
  },
  {
    id: 3,
    kind: 'readyForPickup',
    at: '2026-12-17T10:00:00Z',
    title: 'Apples are ready at Kartli Fields shop, 5 Market Street',
    lines: ['Collect by Sat 19 Dec, 19:00. Your code: 482 913'],
    link: '/orders/23',
    read: false,
  },
  {
    id: 5,
    kind: 'lastDayToCollect',
    at: '2026-12-19T06:00:00Z',
    title: 'Apples: last day to collect',
    lines: ['Apples: last day to collect, today at Kartli Fields shop (hours: Mon to Sat 9:00–19:00). Code 482 913.'],
    link: '/orders/23',
    read: false,
  },
  {
    id: 6,
    kind: 'supplierGaveUp',
    at: '2026-12-19T05:00:00Z',
    title: 'Bread flour: Sunny Pantry cannot deliver',
    lines: ['Sunny Pantry cannot deliver. We are asking other suppliers at the same price until Sun 20 Dec, 21:00. If none takes it, your money comes back to your card.'],
    link: '/orders/24',
    read: false,
  },
  {
    id: 7,
    kind: 'refundDelayed',
    at: '2026-12-16T08:00:00Z',
    title: 'Nappies, pack of 60: refund delayed',
    lines: ['Your refund of 29.90 is delayed. We are on it; you do not need to do anything. Help: +995 555 00 00 00.'],
    link: '/orders/28',
    read: true,
  },
  {
    id: 8,
    kind: 'plusReview',
    at: '2026-11-20T08:00:00Z',
    title: 'Your Plus period',
    lines: ['Your Plus period 20 Oct to 18 Nov returned 0.20 for a fee of 2.00.'],
    link: '/plus',
    read: true,
  },
  {
    id: 9,
    kind: 'partOffered',
    at: '2026-12-18T10:10:00Z',
    title: 'Onions: Kartli Fields offers 0.61 back',
    lines: ['Answer by Sat 19 Dec, 14:10; without an answer you accept 0.61.'],
    link: '/orders/22',
    read: false,
  },
  {
    id: 10,
    kind: 'codeUsed',
    at: '2026-12-17T14:10:00Z',
    title: 'Your code 118 204 confirmed onions 2 kg',
    lines: ['Carrots 1 kg were not handed over. Their new code is 275 640.'],
    link: '/orders/22',
    read: true,
  },
  {
    id: 4,
    kind: 'paidOut',
    at: '2026-12-01T14:10:00Z',
    title: 'Potatoes: 0.15 back to your card with Plus',
    lines: ['You saved 3.92 on potatoes.'],
    link: '/orders/14',
    read: true,
  },
]

const item = (x: Product, amount: number) => ({
  product: x,
  amount,
  shopPrice: shop(x),
  autoPrice: shop(x)?.price ?? null,
})
export const baskets = (): Basket[] => [
  {
    id: 1,
    name: 'Family basics',
    rhythm: 'weekly',
    suggested: true,
    forText: 'for 4 people',
    items: [item(p.milk, 4), item(p.rice, 1), item(p.eggs, 2), item(p.honey, 0.4)],
    about: 31.6,
    withoutPrice: 1,
    alreadyIn: [
      {
        productId: p.milk.id,
        productName: 'Milk',
        amount: 4,
        unit: 'l',
        wishId: null,
        day: null,
        subscriptionId: 2,
        subscriptionName: 'Family basics',
      },
    ],
  },
  {
    id: 2,
    name: 'Cleaning',
    rhythm: 'every4Weeks',
    suggested: false,
    forText: 'for your home',
    items: [item(p.powder, 1), item(p.soap, 1)],
    about: 26.9,
    withoutPrice: 1,
    alreadyIn: [],
  },
  {
    id: 3,
    name: 'Baby',
    rhythm: 'every2Weeks',
    suggested: true,
    forText: 'for your home',
    items: [item(p.nappies, 1)],
    about: 32.9,
    withoutPrice: 0,
    alreadyIn: [],
  },
]

const futureDay = (day: string, changeBy: string): SubscriptionPage['days'][number] => ({
  day,
  changeBy,
  sayNoUntil: null,
  skipped: false,
  canSkip: true,
  canUnskip: false,
  wishes: [],
  unavailable: [],
})
export function subscriptions(all: Wish[]): SubscriptionPage[] {
  const of = (id: number) => all.filter((x) => x.subscription?.id === id && x.state !== 'received' && x.state !== 'ended')
  return [
    {
      id: 1,
      name: 'My 2-week list',
      rhythm: 'every2Weeks',
      state: 'active',
      pausedUntil: null,
      products: 2,
      nextDay: S12,
      changeBy: '2026-12-18T16:00:00Z',
      status: {
        tone: 'neutral',
        text: 'Next delivery between Tue 29 Dec and Thu 31 Dec. Its auction ends Fri 25 Dec, 20:00.',
      },
      isOwnList: true,
      about: 21.2,
      items: [
        {
          product: p.potatoes,
          amount: 10,
          maxPrice: 1.6,
          autoBuy: true,
          limitFrom: 'typed',
          shopPrice: shop(p.potatoes),
        },
        {
          product: p.onions,
          amount: 2,
          maxPrice: 1.6,
          autoBuy: true,
          limitFrom: 'shopPrice',
          shopPrice: shop(p.onions),
        },
      ],
      days: [
        {
          ...futureDay(S12, '2026-12-25T16:00:00Z'),
          sayNoUntil: '2026-12-26T16:00:00Z',
          wishes: of(1),
        },
        futureDay('2027-01-14', '2027-01-08T16:00:00Z'),
        futureDay('2027-01-28', '2027-01-22T16:00:00Z'),
      ],
      lastEffect: null,
    },
    {
      id: 2,
      name: 'Family basics',
      rhythm: 'weekly',
      state: 'active',
      pausedUntil: null,
      products: 3,
      nextDay: S5,
      changeBy: '2026-12-18T16:00:00Z',
      status: {
        tone: 'warn',
        text: 'Next delivery Thu 24 Dec. 1 price to pay until Sat 19 Dec, 20:00.',
      },
      isOwnList: false,
      about: 31.6,
      items: [
        {
          product: p.milk,
          amount: 4,
          maxPrice: null,
          autoBuy: false,
          limitFrom: 'typed',
          shopPrice: shop(p.milk),
        },
        {
          product: p.rice,
          amount: 2,
          maxPrice: 4,
          autoBuy: true,
          limitFrom: 'typed',
          shopPrice: shop(p.rice),
        },
        {
          product: p.honey,
          amount: 0.4,
          maxPrice: null,
          autoBuy: false,
          limitFrom: 'typed',
          shopPrice: null,
        },
      ],
      days: [
        {
          ...futureDay(S5, '2026-12-18T16:00:00Z'),
          sayNoUntil: '2026-12-19T16:00:00Z',
          wishes: of(2),
        },
        futureDay(S12, '2026-12-25T16:00:00Z'),
        futureDay('2027-01-07', '2027-01-01T16:00:00Z'),
      ],
      lastEffect: null,
    },
  ]
}
