import type { Forecast, Session, SupplierMoney } from '../../src/api/types'
import * as a from '../../tests/admin/data'
import * as s from '../../tests/supplier/data'

// A small backend for the supplier, admin and Sell pages while the real one is built (TECHNICAL.md 15 and 16). It reuses the made-up
// data of the tests and keeps the few changes in memory, so the pages can be looked at in a browser. Not the rules of the server.

interface Answer {
  status: number
  body: unknown
  type?: string
}

const problem = (status: number, code: string, detail: string): Answer => ({ status, body: { status, title: detail, detail, code, errors: null, retryAt: null, wish: null } })
const ok = (body: unknown): Answer => ({ status: body === undefined ? 204 : 200, body })

const visitor: Session = { ...s.kartliSession, user: null, supplier: null }

const forecast: Forecast = {
  pro: false,
  upsell: 'Pro shows 4 weeks with a range',
  note: 'From subscriptions and the last 4 rounds. Households can still change them.',
  rows: [
    { product: s.potatoes, areaName: 'Green Hill', place: null, weeks: [{ week: '2026-12-21', low: null, high: 55, subscriptions: 9, inGroup: false, text: 'up to 55 kg next week' }] },
    { product: s.apples, areaName: 'Green Hill', place: null, weeks: [{ week: '2026-12-21', low: null, high: 30, subscriptions: 6, inGroup: false, text: 'up to 30 kg next week' }] },
  ],
}
const proForecast: Forecast = {
  ...forecast,
  pro: true,
  upsell: null,
  rows: [
    {
      product: s.potatoes,
      areaName: 'Green Hill',
      place: null,
      weeks: [
        { week: '2026-12-21', low: 40, high: 55, subscriptions: 9, inGroup: false, text: '40–55 kg, from 9 subscriptions' },
        { week: '2026-12-28', low: 35, high: 50, subscriptions: 8, inGroup: false, text: '35–50 kg, from 8 subscriptions' },
        { week: '2027-01-04', low: 30, high: 52, subscriptions: 8, inGroup: false, text: '30–52 kg, from 8 subscriptions' },
        { week: '2027-01-11', low: null, high: null, subscriptions: 2, inGroup: false, text: 'Too few households to show' },
      ],
    },
    {
      product: s.boiler,
      areaName: 'Green Hill',
      place: '14 Vine Street',
      weeks: [
        { week: '2026-12-21', low: 3, high: 5, subscriptions: 4, inGroup: false, text: '3–5 visits, from 4 subscriptions' },
        { week: '2026-12-28', low: 2, high: 4, subscriptions: 3, inGroup: false, text: '2–4 visits, from 3 subscriptions' },
        { week: '2027-01-04', low: null, high: null, subscriptions: 1, inGroup: false, text: 'Too few households to show' },
        { week: '2027-01-11', low: 3, high: 6, subscriptions: 4, inGroup: false, text: '3–6 visits, from 4 subscriptions' },
      ],
    },
  ],
}

function fresh() {
  return { session: s.kartliSession as Session, money: s.money as SupplierMoney }
}
let state = fresh()

const supplier = (method: string, path: string, body: Record<string, unknown>): Answer => {
  const m = path.match(/^\/auctions\/(\d+)$/)
  if (method === 'GET') {
    if (path === '/auctions') return ok(s.auctions)
    if (m) return ok([s.auction, s.firstBid, s.lostAuction, s.comingAuction].find((x) => x.groupId === Number(m[1])) ?? s.auction)
    if (path === '/orders') return ok(s.orders)
    const o = path.match(/^\/orders\/(\d+)$/)
    if (o) return ok([s.activeOrderPage, s.toAcceptPage, s.passedOnPage, s.takenOverPage, s.takeoverPage, s.acceptedPage].find((x) => x.id === Number(o[1])) ?? s.activeOrderPage)
    if (path === '/drops') return ok(s.drops)
    if (path.startsWith('/codes/')) return ok(path.endsWith('731552') ? s.captainHit : s.codeHit)
    if (path === '/problems') return ok(s.problemsPage)
    if (path === '/money') return ok(state.money)
    if (path === '/profile') return ok(s.ownProfile)
    if (path === '/price-list') return ok(s.priceList)
    if (path === '/forecast') return ok(state.money.plan === 'pro' ? proForecast : forecast)
  }
  if (method === 'POST' && path === '/early-payout') {
    state.money = { ...state.money, early: { ...state.money.early, on: body.on === true } }
    return ok(state.money)
  }
  if (method === 'POST' && /^\/auctions\/\d+\/preview$/.test(path)) return ok(s.previewOk)
  if (method === 'POST' && path.startsWith('/drops/')) return ok({ text: 'You confirmed what you ticked.', left: null })
  return problem(409, 'notPossibleNow', 'Not in this mock.')
}

const admin = (method: string, path: string): Answer => {
  if (method !== 'GET') return problem(409, 'notPossibleNow', 'Not in this mock.')
  if (path === '/overview') return ok(a.overview)
  if (path === '/cases') return ok([...a.cases, a.mismatchCase])
  if (path === '/suppliers') return ok(a.supplierRows)
  if (path.startsWith('/suppliers/')) return ok(a.supplierDetail)
  if (path === '/categories') return ok(a.categories)
  if (path === '/products') return ok(a.products)
  if (/^\/products\/\d+\/shop-prices$/.test(path)) return ok([])
  if (path === '/baskets') return ok([])
  if (path === '/areas') return ok(a.areaRows)
  if (path === '/seasons') return ok(a.seasons)
  if (path.startsWith('/households/')) return ok({ ...a.household, linked: ['Lomidze family'] })
  if (path === '/payments') return ok({ ...a.paymentsPage, day: { day: s.TODAY, payouts: [{ supplierName: 'Kartli Fields', supplier: 81.13, ertad: -0.14, returns: 0.2, early: 9.95 }] } })
  if (path === '/settings') return ok(a.settings)
  return problem(404, 'notFound', 'Not found.')
}

export function handle(method: string, url: string, body: Record<string, unknown>): Answer {
  const path = url.split('?')[0]
  if (path === '/session') return ok(state.session)
  // The demo sign-in switches who is looking: Kartli Fields (supplier), the admin, or a visitor (sign out).
  if (method === 'POST' && path === '/account/demo') {
    state.session = body.as === 'admin' ? a.adminSession : s.kartliSession
    return ok(state.session)
  }
  if (method === 'POST' && path === '/account/sign-out') {
    state.session = visitor
    return ok(undefined)
  }
  if (method === 'POST' && path === '/mock/reset') {
    state = fresh()
    return ok(undefined)
  }
  if (method === 'POST' && path === '/mock/pro') {
    state.money = s.proMoney
    return ok(undefined)
  }
  if (path === '/areas') return ok(s.areas)
  if (path === '/sell/terms') return ok(s.terms)
  if (path === '/sell/demand') return ok(s.demand)
  if (path === '/notifications') return ok(s.notifications)
  if (/^\/suppliers\/\d+$/.test(path)) return ok(s.publicProfile)
  if (path.startsWith('/supplier/')) return supplier(method, path.slice('/supplier'.length), body)
  if (path.startsWith('/admin/')) return admin(method, path.slice('/admin'.length))
  return problem(404, 'notFound', 'Not found.')
}
