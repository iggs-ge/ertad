import type { IncomingMessage, ServerResponse } from 'node:http'
import type { Plugin } from 'vite'
import * as admin from '../../tests/admin/data'
import * as s from '../../tests/supplier/data'
import type { AuctionPage, BidInput, Session, SupplierOrderPage } from '../../src/api/types'

// A mock of the supplier and admin API (TECHNICAL.md 15 and 16), for building the pages while the backend is being built.
// Only for `npm run dev` with dev/supplier/vite.config.ts; never in a build. All data is made up (tests/supplier/data.ts, tests/admin/data.ts).
// The potatoes auction is live for 10 minutes from the start of the mock; a made-up rival lowers its price now and then,
// and a bid in the last 5 minutes moves the end (anti-sniping), so the live page can be watched.

const started = Date.now()
const nowIso = () => new Date(Date.now() + clockOffset).toISOString().replace(/\.\d+Z$/, 'Z')
let clockOffset = 0

const visitor: Session = {
  ...s.kartliSession,
  user: null,
  supplier: null,
  unread: 0,
}
let person: 'kartli' | 'admin' | 'visitor' = 'kartli'
const session = (): Session => {
  const base = person === 'kartli' ? s.kartliSession : person === 'admin' ? admin.adminSession : visitor
  return {
    ...base,
    now: nowIso(),
    today: nowIso().slice(0, 10),
    supplier: base.supplier && {
      ...base.supplier,
      plan,
      payoutConnected,
      state: supplierState,
    },
  }
}

let plan: 'free' | 'pro' = 'free'
let payoutConnected = true
let supplierState: 'active' | 'suspended' = 'active'

// ---- the live auction ----

const round = (x: number) => Math.round(x * 100) / 100
const stepOf = (lowest: number) => Math.max(0.01, Math.ceil(lowest * 0.01 * 100 - 1e-9) / 100)
const auctionEnd0 = started + 10 * 60_000
let endsAt = auctionEnd0
let rival = 1.45
let mine: { price: number; at: number; input: BidInput } | null = {
  price: 1.5,
  at: started - 3600_000,
  input: {
    price: 1.5,
    steps: [],
    minimum: null,
    deliveryDay: '2026-12-26',
    door: { from: '17:00', to: '20:00' },
    pickupPointId: 7,
  },
}
const history: { price: number; at: number; mine: boolean }[] = [
  { price: 1.5, at: started - 3600_000, mine: true },
  { price: 1.45, at: started - 1800_000, mine: false },
]

function tick() {
  const now = Date.now()
  // The rival lowers by one step every 40 seconds while it does not lead, down to 1.30.
  const lowest = Math.min(rival, mine?.price ?? Infinity)
  if (now < endsAt && mine && mine.price <= rival && rival > 1.3 && now - history[0].at > 40_000) {
    rival = round(Math.max(1.3, lowest - stepOf(lowest)))
    history.unshift({ price: rival, at: now, mine: false })
  }
}

function live(): AuctionPage {
  tick()
  const now = Date.now()
  const ended = now >= endsAt
  const lowest = Math.min(rival, mine?.price ?? Infinity)
  const leading = mine !== null && mine.price <= rival
  const maxPrice = round(lowest - stepOf(lowest))
  const base = s.auction
  return {
    ...base,
    state: ended ? 'answering' : 'auction',
    endsAt: new Date(endsAt).toISOString(),
    lowest,
    bids: mine ? 2 : 1,
    myPrice: mine?.price ?? null,
    leading,
    stateText: ended ? `Ended on ${new Date(endsAt).toISOString()}.` : 'Live. Bids until the time below (later if someone bids in the last 5 minutes).',
    history: history.map((x) => ({
      price: x.price,
      at: new Date(x.at).toISOString(),
      mine: x.mine,
    })),
    myBid: mine && {
      ...base.myBid!,
      state: ended ? (leading ? 'won' : 'lost') : 'active',
      price: mine.price,
      priceNow: mine.price,
      steps: mine.input.steps,
      minimum: mine.input.minimum,
      deliveryDay: mine.input.deliveryDay,
      door: mine.input.door,
      pickupPoint: mine.input.pickupPointId ? s.shop : null,
      placedAt: new Date(mine.at).toISOString(),
    },
    form: ended || supplierState === 'suspended' || !payoutConnected ? null : { ...s.form, maxPrice: Math.min(maxPrice, 1.6) },
    cannotBid: ended ? 'The auction has ended.' : supplierState === 'suspended' ? 'You are suspended and cannot bid.' : !payoutConnected ? 'Connect a payout account before your first bid.' : null,
    result: ended
      ? leading
        ? 'You won at your price. The order comes after households have paid.'
        : `Another supplier won at ${rival.toFixed(2)}. Your bid may still be offered the order at that price if the winner cannot take it.`
      : null,
  }
}

function refusal(input: BidInput): string | null {
  const page = live()
  if (page.state !== 'auction') return 'The auction has ended.'
  if (input.price > 1.6) return 'Above the ceiling 1.60.'
  const lowest = page.lowest!
  const max = round(lowest - stepOf(lowest))
  if (input.price > max)
    return rival === lowest && mine && mine.price > rival ? `Someone bid ${lowest.toFixed(2)} first. Your bid must be ${max.toFixed(2)} or lower.` : `Your price must be ${max.toFixed(2)} or lower.`
  if (input.minimum !== null && input.minimum > s.form.minimumMost) return `Your minimum can be at most ${s.form.minimumMost} kg.`
  return null
}

function preview(input: BidInput) {
  const q = s.auction.quantity
  const priceNow = input.steps.toSorted((a, b) => b.from - a.from).find((x) => x.from <= q)?.price ?? input.price
  const total = round(priceNow * q)
  const commission = round(total * 0.05)
  return {
    priceNow,
    total,
    commission,
    payout: round(total - commission),
    removedSteps: input.steps.filter((x) => x.price >= input.price),
    refusal: refusal(input),
  }
}

// ---- orders ----

const orders = new Map<number, SupplierOrderPage>([
  [30, s.activeOrderPage],
  [31, s.toAcceptPage],
  [32, s.takeoverPage],
  [
    25,
    {
      ...s.activeOrderPage,
      ...s.pastOrder,
      deliveries: [],
      can: { accept: false, decline: false, cannotDeliver: false },
    },
  ],
])
const codes: Record<string, number> = {
  '482913': 101,
  '120934': 102,
  '555201': 103,
  '731002': 104,
}
let wrongCodes = 0

function row(x: SupplierOrderPage) {
  const { window: _w, point: _p, deliveries: _d, can: _c, declineText: _t, passedOn: _o, ...rest } = x
  return rest
}

function lists() {
  const all = [...orders.values()]
  return {
    toAccept: all.filter((x) => x.state === 'waitingToAccept').map(row),
    active: all.filter((x) => x.state === 'accepted' || x.state === 'delivering').map(row),
    past: all.filter((x) => x.state === 'done' || x.state === 'cancelled').map(row),
  }
}

function orderOfDelivery(orderId: number) {
  return [...orders.values()].find((x) => x.deliveries.some((d) => d.orderId === orderId))!
}

function setDelivery(orderId: number, change: Partial<SupplierOrderPage['deliveries'][number]>) {
  const order = orderOfDelivery(orderId)
  order.deliveries = order.deliveries.map((d) => (d.orderId === orderId ? { ...d, ...change } : d))
  return order
}

// ---- small state of the rest ----

let problems = structuredClone(s.problems)
let money = structuredClone(s.money)
let profile = structuredClone(s.ownProfile)
let cases = structuredClone(admin.cases)
let settings = structuredClone(admin.settings)
let categories = structuredClone(admin.categories)
let suspended = false

// ---- HTTP ----

const problem = (status: number, code: string, detail: string, errors: Record<string, string[]> | null = null) => ({
  status,
  body: {
    status,
    title: detail,
    detail,
    code,
    errors,
    retryAt: null,
    wish: null,
  },
})

type Answer = { status: number; body: unknown } | unknown

function route(method: string, path: string, body: any): Answer {
  const m = (pattern: string) => {
    const re = new RegExp(`^${pattern.replace(/:\w+/g, '([^/]+)')}$`)
    const found = path.match(re)
    return found ? found.slice(1) : null
  }
  let p: string[] | null
  const is = (verb: string, pattern: string) => method === verb && (p = m(pattern)) !== null

  // account and visitor
  if (is('GET', '/session')) return session()
  if (is('POST', '/account/demo')) {
    person = body.as === 'admin' ? 'admin' : body.as === 'kartli' ? 'kartli' : 'visitor'
    return session()
  }
  if (is('POST', '/account/sign-in')) {
    person = String(body.email).startsWith('admin') ? 'admin' : 'kartli'
    return session()
  }
  if (is('POST', '/account/sign-out')) {
    person = 'visitor'
    return { status: 204, body: null }
  }
  if (is('POST', '/account/supplier-sign-up')) {
    if (body.companyCode === '000123456') return problem(409, 'companyCodeInUse', 'This identification code is already signed up.')
    person = 'kartli'
    payoutConnected = false
    profile = { ...profile, ...body, payoutConnected: false }
    return session()
  }
  if (is('GET', '/areas')) return s.areas
  if (is('GET', '/sell/terms')) return { ...s.terms, plans: settings.rules.plansOn ? s.terms.plans : null }
  if (is('GET', '/suppliers/:id')) return s.publicProfile
  if (is('GET', '/notifications')) return s.notifications
  if (is('POST', '/notifications/read')) return { unread: 0 }
  if (is('GET', '/start')) return { areas: s.areas, groups: [] }

  // test provider: approve makes the thing happen
  if (is('GET', '/test-provider/checkouts/:id')) {
    const purpose = p![0] === 'pro' ? 'pro' : 'payoutAccount'
    return {
      id: p![0],
      purpose,
      title: purpose === 'pro' ? 'Ertad Pro, 30 days' : 'Test payout account',
      lines: purpose === 'pro' ? [{ text: 'Pro, 30 days', amount: 49 }] : [],
      total: purpose === 'pro' ? 49 : null,
      canSaveCard: false,
      state: 'open',
      returnPath: purpose === 'pro' ? '/supplier/money' : '/supplier/profile',
    }
  }
  if (is('POST', '/test-provider/checkouts/:id/approve')) {
    if (p![0] === 'pro') {
      plan = 'pro'
      money = structuredClone(s.proMoney)
      return { returnPath: '/supplier/money' }
    }
    payoutConnected = true
    profile.payoutConnected = true
    return { returnPath: '/supplier/profile' }
  }
  if (is('POST', '/test-provider/checkouts/:id/decline'))
    return {
      returnPath: p![0] === 'pro' ? '/supplier/money' : '/supplier/profile',
    }

  // supplier (15)
  if (path.startsWith('/supplier/') && person !== 'kartli') return problem(person === 'visitor' ? 401 : 403, person === 'visitor' ? 'notSignedIn' : 'wrongRole', 'Not for you.')
  if (is('GET', '/supplier/auctions')) {
    const page = live()
    const liveRow = {
      ...s.liveRows[0],
      state: page.state,
      endsAt: page.endsAt,
      lowest: page.lowest,
      bids: page.bids,
      myPrice: page.myPrice,
      leading: page.leading,
      myBid: page.myBid?.state ?? null,
    }
    return {
      ...s.auctions,
      usage: plan === 'pro' || !settings.rules.plansOn ? null : s.auctions.usage,
      live: page.state === 'auction' ? [liveRow, s.liveRows[1]] : [s.liveRows[1]],
      ended: page.state === 'auction' ? s.endedRows : [liveRow, ...s.endedRows],
    }
  }
  if (is('GET', '/supplier/auctions/11')) return live()
  if (is('GET', '/supplier/auctions/12')) return s.firstBid
  if (is('GET', '/supplier/auctions/13')) return s.comingAuction
  if (is('GET', '/supplier/auctions/8')) return s.lostAuction
  if (is('GET', '/supplier/auctions/9'))
    return {
      ...s.lostAuction,
      ...s.endedRows[0],
      myBid: {
        ...s.lostAuction.myBid!,
        state: 'won',
        price: 2.05,
        priceNow: 2.05,
      },
      result: 'You won at 2.05. The order is under Orders.',
    }
  if (is('POST', '/supplier/auctions/:id/preview')) return preview(body)
  if (is('POST', '/supplier/auctions/11/bid')) {
    if (supplierState === 'suspended') return problem(409, 'suspended', 'You are suspended and cannot bid.')
    const why = refusal(body)
    if (why) return problem(409, why.startsWith('Above') ? 'aboveCeiling' : why.startsWith('The auction') ? 'auctionEnded' : why.startsWith('Your minimum') ? 'minimumTooHigh' : 'bidTooHigh', why)
    const now = Date.now()
    mine = { price: body.price, at: now, input: body }
    history.unshift({ price: body.price, at: now, mine: true })
    if (endsAt - now < 5 * 60_000) endsAt = Math.min(now + 5 * 60_000, auctionEnd0 + 60 * 60_000)
    return live()
  }
  if (is('POST', '/supplier/auctions/:id/bid')) return problem(409, 'bidTooHigh', 'Someone bid 1.93 first. Your bid must be 1.91 or lower.')
  if (is('GET', '/supplier/orders')) return lists()
  if (is('GET', '/supplier/orders/:id')) return orders.get(Number(p![0])) ?? problem(404, 'notFound', 'Not found.')
  if (is('POST', '/supplier/orders/:id/accept')) {
    const o = orders.get(Number(p![0]))!
    if (supplierState === 'suspended') return problem(409, 'suspended', 'You are suspended and cannot take new orders.')
    Object.assign(o, {
      ...s.acceptedPage,
      id: o.id,
      product: o.product,
      takeover: o.takeover,
      groupId: o.groupId,
    })
    return o
  }
  if (is('POST', '/supplier/orders/:id/decline')) {
    const o = orders.get(Number(p![0]))!
    Object.assign(o, {
      state: 'cancelled',
      can: { accept: false, decline: false, cannotDeliver: false },
      status: {
        tone: 'neutral',
        text: 'You declined. The order went to the next bid.',
      },
      passedOn: o.takeover ? null : { at: nowIso(), reason: 'declined' },
    })
    return o
  }
  if (is('POST', '/supplier/orders/:id/cannot-deliver')) {
    const o = orders.get(Number(p![0]))!
    Object.assign(o, {
      state: 'cancelled',
      deliveries: [],
      can: { accept: false, decline: false, cannotDeliver: false },
      status: {
        tone: 'bad',
        text: `Cancelled by you: ${body.reason}. Every household got its money back. It counts as missed.`,
      },
    })
    return o
  }
  if (is('GET', '/supplier/codes/:code')) {
    const orderId = codes[p![0]]
    if (!orderId) {
      wrongCodes += 1
      return wrongCodes > 5
        ? problem(429, 'tooManyTries', 'Too many wrong codes. Try again in an hour.')
        : problem(409, 'wrongCode', 'This code belongs to no order of yours that waits for a handover.')
    }
    const order = orderOfDelivery(orderId)
    return {
      supplierOrderId: order.id,
      product: order.product,
      delivery: order.deliveries.find((d) => d.orderId === orderId),
    }
  }
  if (is('POST', '/supplier/deliveries/:id/handover')) {
    const orderId = Number(p![0])
    if (codes[body.code] !== orderId) return problem(409, 'wrongCode', 'This is not the code of this order. Ask the household again.')
    delete codes[body.code]
    const ordered = orderOfDelivery(orderId).deliveries.find((d) => d.orderId === orderId)!.amount
    return setDelivery(orderId, {
      state: 'confirmed',
      delivered: body.delivered,
      status: {
        tone: 'good',
        text: body.delivered < ordered ? `Handed over ${body.delivered} kg of ${ordered} kg. The household gets the difference back.` : 'Handed over with the code.',
      },
      can: {
        handover: false,
        withoutCode: false,
        nobodyHome: false,
        ready: false,
      },
    })
  }
  if (is('POST', '/supplier/deliveries/:id/without-code'))
    return setDelivery(Number(p![0]), {
      state: 'handedOver',
      status: {
        tone: 'warn',
        text: 'Handed over without code. The household is asked to confirm.',
      },
      can: {
        handover: false,
        withoutCode: false,
        nobodyHome: false,
        ready: false,
      },
    })
  if (is('POST', '/supplier/deliveries/:id/nobody-home'))
    return setDelivery(Number(p![0]), {
      state: 'nobodyHome',
      secondTryDay: '2026-12-20',
      status: {
        tone: 'warn',
        text: 'Nobody was at home. Second try on Sun 20 Dec, 17:00 to 20:00.',
      },
    })
  if (is('POST', '/supplier/deliveries/:id/ready'))
    return setDelivery(Number(p![0]), {
      state: 'readyForPickup',
      status: {
        tone: 'good',
        text: 'Ready for pickup until Mon 21 Dec, 20:00.',
      },
      can: {
        handover: true,
        withoutCode: false,
        nobodyHome: false,
        ready: false,
      },
    })
  if (is('GET', '/supplier/problems')) return problems
  if (is('POST', '/supplier/problems/:id/answer')) {
    const x = problems.find((q) => q.id === Number(p![0]))!
    Object.assign(x, body.accept ? { state: 'accepted', canAnswer: false } : { state: 'disputed', reason: body.reason, canAnswer: false })
    return x
  }
  if (is('GET', '/supplier/money')) return { ...money, from: (body?.from as string) ?? money.from }
  if (is('POST', '/supplier/plan')) {
    if (body.plan === 'pro') return { checkout: { checkoutPath: '/test-pay/pro' }, money }
    money = { ...money, pro: money.pro && { ...money.pro, renews: false } }
    return { checkout: null, money }
  }
  if (is('DELETE', '/supplier/card')) {
    money = { ...money, card: null }
    return money
  }
  if (is('GET', '/supplier/profile'))
    return {
      ...profile,
      plan,
      payoutConnected,
      record: supplierState === 'suspended' ? s.suspendedProfile.record : profile.record,
    }
  if (is('PUT', '/supplier/profile')) {
    if (plan === 'free' && body.areaIds.length > 2)
      return problem(409, 'planLimit', 'On the Free plan you can serve at most 2 areas.', { areaIds: ['On the Free plan you can serve at most 2 areas.'] })
    profile = { ...profile, ...body }
    return profile
  }
  if (is('POST', '/supplier/payout-account')) return { checkoutPath: '/test-pay/payout' }

  // admin (16)
  if (path.startsWith('/admin/') && person !== 'admin') return problem(person === 'visitor' ? 401 : 403, person === 'visitor' ? 'notSignedIn' : 'wrongRole', 'Not for you.')
  if (is('GET', '/admin/overview')) return admin.overview
  if (is('GET', '/admin/cases')) return cases
  if (
    is('POST', '/admin/cases/problems/:id/decide') ||
    is('POST', '/admin/cases/password-requests/:id/done') ||
    is('POST', '/admin/cases/wishes/:id/match') ||
    is('POST', '/admin/cases/wishes/:id/cannot-get')
  ) {
    const id = Number(p![0])
    cases = cases.filter((x) => x.id !== id)
    return cases
  }
  if (is('GET', '/admin/suppliers'))
    return admin.supplierRows
      .map((x) => (x.id === 1 && suspended ? admin.suspendedDetail : x))
      .map((x) => ({
        id: x.id,
        name: x.name,
        companyCode: x.companyCode,
        plan: x.plan,
        state: x.id === 1 && suspended ? 'suspended' : x.state,
        record: x.record,
        joined: x.joined,
      }))
  if (is('GET', '/admin/suppliers/:id')) {
    const id = Number(p![0])
    if (id === 1)
      return suspended
        ? {
            ...admin.supplierDetail,
            state: 'suspended',
            record: {
              ...admin.suspendedDetail.record,
              suspended: {
                ...admin.suspendedDetail.record.suspended!,
                byAdmin: true,
              },
            },
          }
        : admin.supplierDetail
    const found = admin.supplierRows.find((x) => x.id === id)
    return found ? { ...admin.supplierDetail, ...found, bids: [], orders: [] } : problem(404, 'notFound', 'Not found.')
  }
  if (is('POST', '/admin/suppliers/:id/suspend')) {
    suspended = true
    supplierState = 'suspended'
    return route('GET', `/admin/suppliers/${p![0]}`, null)
  }
  if (is('POST', '/admin/suppliers/:id/lift')) {
    suspended = false
    supplierState = 'active'
    return route('GET', `/admin/suppliers/${p![0]}`, null)
  }
  if (is('GET', '/admin/categories')) return categories
  if (is('PUT', '/admin/categories/:category')) {
    categories = categories.map((x) => (x.category === p![0] ? { ...x, commissionPercent: body.commissionPercent } : x))
    return categories
  }
  if (is('GET', '/admin/products')) return admin.products
  if (is('GET', '/admin/products/:id/shop-prices'))
    return [
      {
        id: 1,
        price: 1.8,
        source: 'Demo price check',
        seenOn: '2026-12-10',
        canRemove: false,
      },
    ]
  if (is('GET', '/admin/baskets')) return []
  if (is('GET', '/admin/areas')) return admin.areaRows
  if (is('POST', '/admin/areas'))
    return {
      id: 3,
      ...body,
      firstDayFixed: false,
      households: 0,
      suppliers: 0,
    }
  if (is('PUT', '/admin/areas/:id')) return { ...admin.areaRows.find((x) => x.id === Number(p![0]))!, ...body }
  if (is('GET', '/admin/payments')) return admin.payments
  if (is('POST', '/admin/payments/:id/retry'))
    return {
      ...admin.payments[0],
      state: 'succeeded',
      canRetry: false,
      reference: 'test_payout_77ab',
      error: null,
    }
  if (is('GET', '/admin/settings')) return settings
  if (is('PUT', '/admin/settings')) {
    settings = { ...settings, ...body }
    return settings
  }
  if (is('POST', '/admin/password-link'))
    return {
      path: '/password/mock-token-123',
      expiresAt: new Date(Date.now() + 86400_000).toISOString(),
    }
  if (is('POST', '/admin/clock')) {
    clockOffset += body.to === 'hour' ? 3600_000 : body.to === 'day' ? 86400_000 : 600_000
    return { now: nowIso(), text: `The clock is now ${nowIso()}.` }
  }
  if (is('GET', '/health')) return { status: 'ok' }
  return problem(404, 'notFound', `The mock has no ${method} ${path}.`)
}

function read(req: IncomingMessage): Promise<unknown> {
  return new Promise((resolve) => {
    let text = ''
    req.on('data', (chunk) => (text += chunk))
    req.on('end', () => resolve(text ? JSON.parse(text) : null))
  })
}

export function supplierMock(): Plugin {
  return {
    name: 'ertad-supplier-mock',
    configureServer(server) {
      server.middlewares.use((req: IncomingMessage, res: ServerResponse, next: () => void) => void answer(req, res, next))
    },
  }
}

async function answer(req: IncomingMessage, res: ServerResponse, next: () => void) {
  const url = new URL(req.url ?? '/', 'http://mock')
  if (!url.pathname.startsWith('/api/')) return next()
  // Switch the person without a sign-in, for screenshots: /api/__as/admin
  if (url.pathname.startsWith('/api/__as/')) {
    person = url.pathname.slice('/api/__as/'.length) as typeof person
    res.statusCode = 302
    res.setHeader('Location', person === 'admin' ? '/admin' : person === 'kartli' ? '/supplier' : '/')
    return res.end()
  }
  const body = req.method === 'GET' ? Object.fromEntries(url.searchParams) : await read(req)
  const reply = route(req.method ?? 'GET', url.pathname.slice(4), body) as {
    status?: number
    body?: unknown
  }
  const status = reply && typeof reply === 'object' && 'status' in reply && 'body' in reply && typeof reply.status === 'number' ? reply.status : 200
  const out = status === 200 && !(reply && typeof reply === 'object' && 'body' in reply && 'status' in reply) ? reply : reply.body
  res.statusCode = status
  res.setHeader('Content-Type', 'application/json')
  res.end(status === 204 ? '' : JSON.stringify(out))
}
