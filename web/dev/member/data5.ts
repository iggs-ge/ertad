import type { CaptainPage, OrderCard, PayerHome, PayerHousehold, PricesPage, Product, ReceiptCheck, ReceiptInput, Session, SharePage, Wish } from '../../src/api/types'
import { householdV5 } from '../../src/pages/dev/v5'
import * as d from './data'

// Version 5 answers of the member mock: payer, captain, receipts, share and prices. All made up.

/** Dato pays for the Lomidze family from abroad (M-12); Eka is the captain of 14 Vine Street (M-13). */
export const dato: Session = {
  ...d.sessions.visitor,
  user: { id: 9, name: 'Dato', role: 'payer' },
  payer: { id: 1, households: [{ id: 1, name: 'Lomidze family', areaName: 'Green Hill' }], cardSaved: true },
}
export const eka: Session = {
  ...d.sessions.nino,
  user: { id: 8, name: 'Eka', role: 'member' },
  household: { ...d.sessions.nino.household!, ...householdV5, id: 8, name: 'Beridze family', buildingName: '14 Vine Street', isCaptain: true },
  unread: 0,
}

export const start = {
  line: { text: 'Last 30 days: 19 households in Green Hill paid on average 16 % less than the shop price.', areaId: 1 },
  firstDelivery: 'Your first delivery: about Thu 24 Dec. After that, every week on Thursday.',
}

export function prices(areaId: number): PricesPage {
  const rows = areaId === 2 ? [] : [
    { product: d.p.potatoes, paid: 1.31, shopPrice: { price: 1.8, source: 'Demo price check', seenOn: '2026-12-12' }, percentLess: 27, households: 14 },
    { product: d.p.honey, paid: 21.5, shopPrice: { price: 24, source: 'Demo price check', seenOn: '2026-12-12' }, percentLess: 10, households: 6 },
    { product: d.p.powder, paid: 20.9, shopPrice: null, percentLess: null, households: 9 },
  ]
  return { areas: d.areas, areaId, week: { from: '2026-12-07', to: '2026-12-13' }, rows, empty: rows.length ? null : 'No product had 3 or more households last week.' }
}

export function share(code: string, product: Product, households: number | null): SharePage {
  return {
    code,
    product,
    place: 'Green Hill',
    households,
    quantity: null,
    few: households === null,
    endsText: 'Joining ends Fri 25 Dec, 20:00',
    lastText: 'Last time 1.31 ₾ per kg, shop 1.80 ₾',
    text: `Neighbours in Green Hill are buying ${product.name.toLowerCase()} together on Ertad. Join until Fri 25 Dec. · http://127.0.0.1:5191/s/${code}`,
    link: `http://127.0.0.1:5191/s/${code}`,
    cardPath: `/api/share/${code}/card.svg`,
    previewNote: 'The preview shows once Ertad is on the internet. Until then, post the picture with the link.',
  }
}

/** A 1200 × 630 card like the server's (13.2), drawn with system fonts only. */
export const cardSvg = (x: SharePage) => `<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="630" viewBox="0 0 1200 630">
<rect width="1200" height="630" fill="#23324a"/><text x="80" y="200" font-family="system-ui, sans-serif" font-size="72" font-weight="600" fill="#f3efe6">${x.product.name} in ${x.place}</text>
<text x="80" y="290" font-family="system-ui, sans-serif" font-size="40" fill="#d8d2c4">${x.households === null ? 'A few neighbours' : `${x.households} households`} are buying together</text>
<text x="80" y="540" font-family="system-ui, sans-serif" font-size="36" fill="#f3efe6">Ertad · ${x.endsText}</text></svg>`

export const captain = (): CaptainPage => ({
  building: '14 Vine Street',
  since: '2026-11-04',
  active: true,
  progress: { neighbours: 3, neededNeighbours: 4, sum: 214, neededSum: 300, text: '3 of 4 neighbours, 214.00 of 300.00 ₾. Reach both by Sun 3 Jan and Plus is free for your next period.', notCounted: null },
  freePeriods: 1,
  drops: [
    {
      id: 1,
      supplierName: 'Kartli Fields',
      day: '2026-12-24',
      window: { from: '17:00', to: '20:00' },
      captainCode: '615 204',
      wasHomeUntil: null,
      text: 'Give the supplier your captain code when you have checked each flat.',
      orders: [
        { id: 301, flat: 'flat 5', product: 'Potatoes', amount: 10, unit: 'kg', state: 'ordered', handedOn: null, until: null, text: 'Coming' },
        { id: 302, flat: 'flat 7', product: 'Potatoes', amount: 15, unit: 'kg', state: 'ordered', handedOn: null, until: null, text: 'Coming' },
        { id: 303, flat: 'flat 9', product: 'Onions', amount: 4, unit: 'kg', state: 'ordered', handedOn: null, until: null, text: 'Coming' },
      ],
    },
    {
      id: 2,
      supplierName: 'White Cow Dairy',
      day: '2026-12-17',
      window: { from: '09:00', to: '12:00' },
      captainCode: null,
      wasHomeUntil: null,
      text: 'Confirmed with your captain code at 18:10',
      orders: [
        { id: 304, flat: 'flat 12', product: 'Milk', amount: 6, unit: 'l', state: 'confirmed', handedOn: null, until: '2026-12-19T13:00:00Z', text: 'With you: hand on by Sat 19 Dec, 17:00' },
        { id: 305, flat: 'flat 5', product: 'Milk', amount: 4, unit: 'l', state: 'confirmed', handedOn: 'by code at 19:02', until: null, text: 'Handed on by code at 19:02' },
      ],
    },
  ],
  rule: 'Neighbours’ claims count on your record; 2 from different neighbours in 90 days end the role.',
})

export function receipt(input: ReceiptInput, saved: boolean): ReceiptCheck {
  const lines = input.lines.map((x) => {
    const product = d.products.find((y) => y.id === x.productId)!
    const here = product.id === d.p.potatoes.id ? 1.31 : null
    const saving = here === null ? null : Number((x.paid - here * x.amount).toFixed(2))
    return {
      product,
      amount: x.amount,
      paid: x.paid,
      lastHere: here,
      lastDay: here === null ? null : '2026-12-12',
      saving,
      text: here === null ? 'Not in a group yet.' : `Here on Sat 12 Dec: ${here.toFixed(2)} ₾ per ${product.unit}. On ${x.amount} ${product.unit} you would have saved ${saving!.toFixed(2)} ₾.`,
      row: { written: product.name, product, amount: x.amount, howOften: 'once' as const, freeText: product.name, freeAmount: null, near: [], maxPrice: null, notes: [], shopPrice: d.shop(product), existing: null, auto: null, possible: null },
    }
  })
  const savings = lines.map((x) => x.saving).filter((x): x is number => x !== null)
  return { lines, total: savings.length ? Number(savings.reduce((a, b) => a + b, 0).toFixed(2)) : null, saved, note: 'Your photo stays on this computer. Only the prices you typed are saved, without your name.' }
}

export function payerHome(toPay: number): PayerHome {
  return {
    name: 'Dato',
    households: [{ id: 1, name: 'Lomidze family', areaName: 'Green Hill', limit: 200, used: 165.8, toPay, text: toPay ? `Lomidze family: ${toPay} prices to pay by Sat 19 Dec, 20:00` : 'Lomidze family: nothing to pay now' }],
    invitations: [],
    card: { savedAt: '2026-11-02T10:00:00Z', foreign: true },
    month: { sent: 165.8, saved: 31.4, text: 'In December you sent 165.80 ₾ for the Lomidze family and saved 31.40 ₾ against shop prices.' },
    isNew: false,
    newText: null,
    record: { claims: 0, autosStopped: null, disputes: [] },
  }
}

/** The payer sees the wishes it may pay or added; can.* only remove and pay. */
export function payerHousehold(wishes: Wish[]): PayerHousehold {
  const none = Object.fromEntries(Object.keys(wishes[0]?.can ?? {}).map((k) => [k, false])) as Wish['can']
  return {
    id: 1,
    name: 'Lomidze family',
    areaName: 'Green Hill',
    limit: 200,
    used: 165.8,
    room: 34.2,
    text: '34.20 ₾ left of 200.00 ₾ in the last 30 days',
    wishes: wishes.filter((x) => x.state !== 'ended' && x.state !== 'received').map((x) => ({ ...x, can: { ...none, pay: x.can.pay, remove: x.addedBy !== null } })),
    subscriptions: [],
    savedThisMonth: 31.4,
  }
}

/** Past orders by the month of their delivery, newest first (14.3 OrdersPage.months). */
export function byMonth(cards: OrderCard[]) {
  const months = new Map<string, OrderCard[]>()
  for (const x of cards) {
    const day = x.delivery?.day ?? '2026-12-01'
    const name = new Date(`${day}T12:00:00Z`).toLocaleDateString('en-GB', { month: 'long', year: 'numeric', timeZone: 'UTC' })
    months.set(name, [...(months.get(name) ?? []), x])
  }
  return [...months].map(([month, orders]) => ({ month, orders }))
}
