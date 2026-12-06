import type { GroupCard, ListRow, OrderPage, PayItem, Session, TestCheckout, Wish } from '../../src/api/types'
import * as d from './data'

// A small backend of its own for the member pages while the real one is built (TECHNICAL.md 13 and 14). It keeps its state in memory and
// answers like the contract says, so the pages can be looked at in a browser. It is not the rules of the server: numbers are made up.

interface Answer {
  status: number
  body: unknown
}

const problem = (status: number, code: string, detail: string, errors: Record<string, string[]> | null = null): Answer => ({
  status,
  body: { status, title: detail, detail, code, errors, retryAt: null, wish: null },
})
const ok = (body: unknown): Answer => ({ status: body === undefined ? 204 : 200, body })

function fresh() {
  const cards = [...d.groupCards(), ...d.ownGroups()]
  const wishes = d.wishes(cards)
  return {
    session: d.withDemo(d.sessions.visitor),
    cards,
    wishes,
    pay: d.payPage(wishes),
    orders: d.orderPages(),
    household: d.household(),
    plus: d.plus(),
    notifications: d.notifications(),
    checkouts: new Map<string, TestCheckout & { items?: PayItem[] }>(),
    started: Date.now(),
  }
}
let state = fresh()

/** The live auction of washing powder falls by 0.10 every 15 seconds, down to 20.00, so the pages can be seen asking again. */
function live(card: GroupCard): GroupCard {
  if (card.code !== 'powder' || card.price.kind !== 'live' || card.price.price === null) return card
  const steps = Math.floor((Date.now() - state.started) / 15_000)
  const price = Math.max(20, Number((22.4 - steps * 0.1).toFixed(2)))
  return { ...card, price: { ...card.price, price, bids: card.price.bids + Math.min(steps, 24) }, stateText: `Live price ${price.toFixed(2)}. You can join until Fri 25 Dec, 20:00 (a little later if bids come at the end).`, comparison: d.compare(card.product, price, card.mine) }
}
const cards = () => state.cards.map(live)
const isKeti = () => state.session.user?.id === d.sessions.keti.user!.id
const mineOf = (code: string) => (isKeti() ? [] : state.wishes.filter((x) => x.group?.code === code))

function groupPage(code: string) {
  const card = cards().find((x) => x.code === code)
  if (!card) return null
  const user = state.session.user
  const viewer = !user ? 'visitor' : user.role !== 'member' ? 'admin' : 'ownArea'
  const own = viewer === 'ownArea' ? { ...card, mine: isKeti() ? null : card.mine } : card
  return d.groupPage(own, viewer, mineOf(code))
}

function wishList(list: Wish[]) {
  return {
    needAnswer: list.filter((x) => x.state === 'asked'),
    active: list.filter((x) => x.state !== 'asked' && x.state !== 'ended' && x.state !== 'received'),
    ended: list.filter((x) => x.state === 'ended' || x.state === 'received'),
  }
}

function parse(text: string): ListRow[] {
  return text
    .split(/[,\n]/)
    .map((x) => x.trim())
    .filter(Boolean)
    .map((written) => {
      const product = d.products.find((x) => written.toLowerCase().includes(x.name.split(',')[0].toLowerCase().replace(/s$/, ''))) ?? null
      const number = Number(written.match(/\d+(\.\d+)?/)?.[0] ?? NaN)
      return {
        written,
        product,
        amount: product ? (Number.isNaN(number) ? product.smallest : number) : null,
        howOften: /week/.test(written) ? 'weekly' : 'once',
        freeText: written,
        freeAmount: null,
        near: [],
        maxPrice: null,
        notes: [],
        shopPrice: product ? d.shop(product) : null,
        existing: null,
        possible: product ? { day: '2026-12-31', closesAt: '2026-12-25T16:00:00Z', groupCode: null, firstDay: '2026-12-31', text: 'Delivery between Tue 29 Dec and Thu 31 Dec. Join until Fri 25 Dec, 20:00.' } : null,
      }
    })
}

function saved(list: Wish[]) {
  return { things: list.map((x) => ({ text: x.status.text, wish: x, subscriptionId: null, addedTo: null })), note: 'We tell you here in the app.' }
}

const coming = (x: OrderPage) => ['held', 'ordered', 'readyForPickup', 'handedOver', 'nobodyHome'].includes(x.state)

let nextId = 100
let nextCheckout = 1

function checkout(purpose: TestCheckout['purpose'], title: string, lines: TestCheckout['lines'], total: number | null, returnPath: string, items?: PayItem[]) {
  const id = `t${nextCheckout++}`
  state.checkouts.set(id, { id, purpose, title, lines, total, canSaveCard: purpose === 'pay' || purpose === 'saveCard', state: 'open', returnPath: purpose === 'pay' ? `/pay?checkout=${id}` : returnPath, items })
  return ok({ checkoutPath: `/test-pay/${id}` })
}

function setWish(id: number, change: (x: Wish) => Wish) {
  state.wishes = state.wishes.map((x) => (x.id === id ? change(x) : x))
}

function payItems() {
  // The items follow the wishes: an answer or a lower amount changes them.
  const items = state.pay.items.map((x) => {
    const w = state.wishes.find((y) => y.id === x.wishId)!
    const total = Number((x.price * w.amount!).toFixed(2))
    return { ...x, amount: w.amount!, total, answer: w.state === 'yes' ? 'yes' : w.state === 'no' ? 'no' : 'asked', status: x.automatic && w.state === 'yes' ? x.status : w.status, canPay: w.can.pay, canNo: w.can.sayNo } as PayItem
  })
  const toPayTotal = Number(items.filter((x) => x.canPay).reduce((sum, x) => sum + x.total, 0).toFixed(2))
  const held = Number(items.filter((x) => x.answer === 'yes').reduce((sum, x) => sum + x.total, 0).toFixed(2))
  return { ...state.pay, items, toPayTotal, held }
}

const signIn = (session: Session) => {
  state.session = d.withDemo(session)
  return ok(state.session)
}

/** `path` is below /api, with its query. */
export function handle(method: string, path: string, body: Record<string, unknown> = {}): Answer {
  const [route, search = ''] = path.split('?')
  const query = new URLSearchParams(search)
  const is = (m: string, pattern: RegExp) => method === m && pattern.test(route)
  const id = Number(route.match(/\/(\d+)(\/|$)/)?.[1])
  const signedIn = state.session.user !== null

  if (is('GET', /^\/health$/)) return ok({ status: 'ok' })
  if (is('POST', /^\/mock\/reset$/)) {
    state = fresh()
    return ok({})
  }
  if (is('GET', /^\/session$/)) return ok({ ...state.session, unread: isKeti() || !signedIn ? 0 : state.notifications.filter((x) => !x.read).length })
  if (is('POST', /^\/account\/demo$/)) return body.as === 'keti' ? signIn(d.sessions.keti) : body.as === 'nino' ? signIn(d.sessions.nino) : problem(404, 'notFound', 'Only Nino and Keti in the member mock.')
  if (is('POST', /^\/account\/sign-in$/)) return signIn(d.sessions.nino)
  if (is('POST', /^\/account\/sign-up$/)) return signIn(d.sessions.keti)
  if (is('POST', /^\/account\/sign-out$/)) {
    state.session = d.withDemo(d.sessions.visitor)
    return ok(undefined)
  }
  if (is('POST', /^\/account\/forgot$/)) return ok({ text: 'We will make you a new link; ask at +995 555 00 00 00 or help@example.com.' })
  if (is('GET', /^\/start$/)) return ok({ areas: d.areas, groups: cards().filter((x) => x.state === 'open' || x.state === 'auction').slice(0, 3) })
  if (is('GET', /^\/areas$/)) return ok(d.areas)
  if (is('GET', /^\/groups\/[^/]+$/)) {
    const page = groupPage(route.split('/')[2])
    return page ? ok(page) : problem(404, 'notFound', 'This group does not exist.')
  }
  if (is('GET', /^\/products$/)) {
    const q = (query.get('q') ?? '').toLowerCase()
    return ok(d.products.filter((x) => x.name.toLowerCase().includes(q)).map((x) => ({ product: x, shopPrice: d.shop(x), group: null, lastAmount: null })))
  }
  if (is('GET', /^\/suppliers\/\d+$/)) {
    const profile = d.supplierProfile(id)
    return profile ? ok(profile) : problem(404, 'notFound', 'This supplier does not exist.')
  }

  // ---- test provider ----
  const checkoutId = route.match(/^\/test-provider\/checkouts\/([^/]+)/)?.[1]
  if (checkoutId) {
    const found = state.checkouts.get(checkoutId)
    if (!found || !signedIn) return problem(404, 'notFound', 'This payment does not exist.')
    if (method === 'GET') return ok({ ...found, items: undefined })
    if (found.state !== 'open') return problem(409, 'notPossibleNow', 'This payment was already answered.')
    const approved = route.endsWith('/approve')
    found.state = approved ? 'approved' : 'declined'
    if (approved && body.saveCard) state.household = { ...state.household, card: { savedAt: d.NOW } }
    if (found.purpose === 'saveCard' && approved) state.household = { ...state.household, card: { savedAt: d.NOW } }
    if (found.purpose === 'pay' && approved) {
      for (const x of found.items ?? []) {
        setWish(x.wishId, (w) => ({
          ...w,
          state: 'yes',
          status: { tone: 'good', text: `You said yes. ${x.total.toFixed(2)} is held on your test card, not taken. You can change to no until Sat 19 Dec, 20:00; the hold is then let go.` },
          can: { ...w.can, pay: false, sayNo: true },
        }))
      }
    }
    state.pay = {
      ...state.pay,
      checkout: found.purpose === 'pay' ? { state: found.state, text: approved ? 'Paid. The amounts are held on your test card, not taken.' : 'The test payment was declined. Nothing is held.' } : state.pay.checkout,
    }
    return ok({ returnPath: found.returnPath })
  }

  if (!route.startsWith('/member') && route !== '/notifications' && route !== '/notifications/read') return problem(404, 'notFound', 'Not in the member mock.')
  if (!signedIn) return problem(401, 'notSignedIn', 'Please sign in.')
  const m = route.replace(/^\/member/, '')
  const mis = (x: string, pattern: RegExp) => method === x && pattern.test(m)

  if (mis('GET', /^\/home$/)) return ok(d.home(cards(), state.orders, isKeti()))
  if (mis('GET', /^\/groups$/)) {
    const q = (query.get('q') ?? '').toLowerCase()
    const category = query.get('category')
    return ok(
      cards()
        .filter((x) => x.state === 'open' || x.state === 'auction')
        .filter((x) => x.product.name.toLowerCase().includes(q) && (!category || x.product.category === category))
        .map((x) => (isKeti() ? { ...x, mine: null } : x)),
    )
  }
  if (mis('POST', /^\/groups\/[^/]+\/join$/)) {
    const code = m.split('/')[2]
    const card = state.cards.find((x) => x.code === code)!
    const w: Wish = {
      ...state.wishes[3],
      id: nextId++,
      product: card.product,
      amount: Number(body.amount),
      maxPrice: (body.maxPrice as number | null) ?? null,
      autoBuy: Boolean(body.autoBuy),
      subscription: null,
      group: { code, state: card.state, day: card.day, closesAt: card.closesAt, endsAt: card.endsAt, price: card.price },
      status: { tone: 'neutral', text: `You are not bound. The auction ends Fri 25 Dec, 20:00 (a little later if bids come at the end). Then you have 24 hours to pay. Without paying we buy nothing for you.` },
    }
    state.wishes.push(w)
    state.cards = state.cards.map((x) => (x.code === code ? { ...x, households: x.households + 1, quantity: x.quantity + w.amount!, mine: w.amount } : x))
    return ok(saved([w]))
  }
  if (mis('GET', /^\/wishes$/)) return ok(wishList(isKeti() ? [] : state.wishes))
  if (mis('POST', /^\/wishes\/parse$/)) return ok(parse(String(body.text ?? '')))
  if (mis('GET', /^\/wishes\/day$/)) return ok({ day: '2026-12-31', closesAt: '2026-12-25T16:00:00Z', groupCode: null, firstDay: '2026-12-31', text: 'Delivery between Tue 29 Dec and Thu 31 Dec. Join until Fri 25 Dec, 20:00.' })
  if (mis('POST', /^\/wishes$/)) {
    const rows = (body.rows as { productId: number | null; amount: number | null; freeText: string | null }[]) ?? []
    const made = rows.map((x) => ({ ...state.wishes[6], id: nextId++, product: d.products.find((y) => y.id === x.productId) ?? null, amount: x.amount, freeText: x.productId ? null : x.freeText }))
    state.wishes.push(...made)
    return ok(saved(made))
  }
  if (mis('PUT', /^\/wishes\/\d+$/)) {
    setWish(id, (w) => ({ ...w, amount: Number(body.amount), maxPrice: (body.maxPrice as number | null) ?? null, autoBuy: Boolean(body.autoBuy) }))
    return ok(state.wishes.find((x) => x.id === id))
  }
  if (mis('POST', /^\/wishes\/\d+\/leave$/)) {
    setWish(id, (w) => ({ ...w, state: 'ended', endReason: 'leftGroup', status: { tone: 'neutral', text: 'You left the group. You owe nothing.' }, can: { ...w.can, leave: false, change: false, limits: false, wishAgain: true } }))
    return ok(state.wishes.find((x) => x.id === id))
  }
  if (mis('POST', /^\/wishes\/\d+\/keep$/)) return ok(state.wishes.find((x) => x.id === id))
  if (mis('GET', /^\/baskets$/)) return ok(d.baskets())
  if (mis('GET', /^\/baskets\/\d+$/)) return ok(d.baskets().find((x) => x.id === id))
  if (mis('GET', /^\/subscriptions$/)) return ok(isKeti() ? [] : d.subscriptions(state.wishes))
  if (mis('GET', /^\/subscriptions\/first-days$/)) return ok({ weekly: '2026-12-31', every2Weeks: '2026-12-31', every4Weeks: '2026-12-31' })
  if (mis('GET', /^\/subscriptions\/\d+$/)) return ok(d.subscriptions(state.wishes).find((x) => x.id === id) ?? null)

  // ---- pay ----
  if (mis('GET', /^\/pay$/)) {
    const page = isKeti() ? { ...state.pay, items: [], toPayTotal: 0, held: 0 } : payItems()
    return ok(query.get('checkout') ? page : { ...page, checkout: null })
  }
  if (mis('POST', /^\/pay$/)) {
    const page = payItems()
    const wanted = (body.items as { wishId: number; price: number }[]) ?? []
    const items = page.items.filter((x) => wanted.some((y) => y.wishId === x.wishId))
    if (items.some((x) => wanted.find((y) => y.wishId === x.wishId)!.price !== x.price)) return problem(409, 'changed', 'The price changed. Please look again.')
    const total = Number(items.reduce((sum, x) => sum + x.total, 0).toFixed(2))
    return checkout('pay', items.length === 1 ? `Pay for ${items[0].product.name}` : `Pay for ${items.length} orders`, items.map((x) => ({ text: `${x.product.name}, ${x.amount} ${x.product.unit}`, amount: x.total })), total, '/pay', items)
  }
  if (mis('POST', /^\/pay\/\d+\/no$/)) {
    setWish(id, (w) => ({
      ...w,
      state: 'no',
      status: { tone: 'neutral', text: body.keepWish ? 'You said no. Nothing is held. Your wish waits for the next group.' : 'You said no. Nothing is held. Your wish ends.' },
      can: { ...w.can, pay: true, sayNo: false },
    }))
    return ok(payItems())
  }
  if (mis('POST', /^\/pay\/\d+\/amount$/)) {
    setWish(id, (w) => ({ ...w, amount: Number(body.amount) }))
    return ok(payItems())
  }
  if (mis('POST', /^\/pay\/\d+\/way$/)) {
    state.pay = { ...state.pay, items: state.pay.items.map((x) => (x.wishId === id ? { ...x, way: body.way as PayItem['way'] } : x)) }
    return ok(payItems())
  }

  // ---- orders ----
  const orders = isKeti() ? [] : state.orders
  if (mis('GET', /^\/orders$/)) return ok({ coming: orders.filter(coming).map(d.orderCard), past: orders.filter((x) => !coming(x)).map(d.orderCard) })
  const found = orders.find((x) => x.id === id)
  const setOrder = (change: (x: OrderPage) => OrderPage) => {
    state.orders = state.orders.map((x) => (x.id === id ? change(x) : x))
    return ok(state.orders.find((x) => x.id === id))
  }
  if (mis('GET', /^\/orders\/\d+$/)) return found ? ok(found) : problem(404, 'notFound', 'This order does not exist.')
  if (mis('GET', /^\/orders\/\d+\/again$/)) return found ? ok(parse(`${found.product.name} ${found.amount}`)) : problem(404, 'notFound', 'This order does not exist.')
  if (!found && /^\/orders\/\d+\//.test(m)) return problem(404, 'notFound', 'This order does not exist.')
  if (mis('POST', /^\/orders\/\d+\/got-it$/)) return setOrder((x) => ({ ...x, state: 'confirmed', canGotIt: false, code: x.code, status: { tone: 'good', text: 'Received. If something is wrong, tell us within 48 hours.' }, canReport: true, reportKinds: ['missing', 'damaged', 'wrong', 'badQuality'], reportUntil: '2026-12-21T06:00:00Z', canRate: true }))
  if (mis('POST', /^\/orders\/\d+\/problem$/)) {
    if (Number(body.quantity) > found!.reportMost) return problem(400, 'invalid', 'Too much.', { quantity: [`You can report at most ${found!.reportMost} ${found!.product.unit} for this order.`] })
    return setOrder((x) => ({
      ...x,
      canGotIt: false,
      reportMost: Number((x.reportMost - Number(body.quantity)).toFixed(3)),
      problems: [...x.problems, { id: nextId++, kind: body.kind as OrderPage['problems'][number]['kind'], quantity: Number(body.quantity), text: String(body.text), state: 'open', steps: ['You reported it on Sat 19 Dec, 10:00.', `${x.supplierName} answers by Sun 20 Dec, 10:00. Without an answer you get the money back by itself.`], refund: null }],
    }))
  }
  if (mis('POST', /^\/orders\/\d+\/rating$/)) return setOrder((x) => ({ ...x, canRate: false, stars: Number(body.stars), ratingText: (body.text as string | null) ?? null }))
  if (mis('POST', /^\/orders\/\d+\/cancel$/)) return setOrder((x) => ({ ...x, state: 'refunded', canCancel: false, refunded: x.total, status: { tone: 'neutral', text: `Cancelled. ${x.total.toFixed(2)} back to your test card.` } }))

  // ---- savings, household, card, Plus ----
  if (mis('GET', /^\/savings$/)) return ok(isKeti() ? { ...d.savings(), thisMonth: 0, total: 0, months: d.savings().months.map((x) => ({ ...x, saved: 0 })), categories: [], plusReturns: 0, plusFees: 0, costMore: 0, notCompared: 0 } : d.savings())
  if (mis('GET', /^\/savings\/lines$/)) return ok(isKeti() ? [] : d.savingsLines())
  if (mis('GET', /^\/household$/)) return ok(isKeti() ? { ...state.household, id: 7, name: 'Maisuradze home', card: null, persons: [{ id: 5, name: 'Keti', isOwner: true, isMe: true, since: d.TODAY, canRemove: false }], history: [] } : state.household)
  if (mis('PUT', /^\/household$/)) {
    if (body.prefers === 'door' && !body.address) return problem(400, 'invalid', 'Something is missing.', { address: ['Add your address for door delivery.'] })
    state.household = { ...state.household, ...(body as object) }
    return ok(state.household)
  }
  if (mis('POST', /^\/card$/)) return checkout('saveCard', 'Save a test card', [], null, String(body.returnPath ?? '/household'))
  if (mis('DELETE', /^\/card$/)) {
    state.household = { ...state.household, card: null }
    return ok(state.household)
  }
  if (mis('GET', /^\/plus$/)) return ok(state.plus)
  if (mis('POST', /^\/plus\/cancel$/)) {
    state.plus = { ...state.plus, member: state.plus.member && { ...state.plus.member, renews: false } }
    return ok(state.plus)
  }
  if (mis('POST', /^\/plus\/join$/)) {
    if (!state.household.card) return problem(409, 'noSavedCard', 'Plus needs a saved test card.')
    state.plus = { ...state.plus, member: { since: d.TODAY, paidUntil: '2027-01-18T06:00:00Z', renews: true }, canJoin: false, paid: state.plus.paid + 4 }
    return ok(state.plus)
  }

  // ---- notifications ----
  if (method === 'GET' && route === '/notifications') return ok(isKeti() ? [] : state.notifications)
  if (method === 'POST' && route === '/notifications/read') {
    const ids = body.ids as number[] | null
    state.notifications = state.notifications.map((x) => (ids === null || ids.includes(x.id) ? { ...x, read: true } : x))
    return ok({ unread: state.notifications.filter((x) => !x.read).length })
  }
  return problem(404, 'notFound', 'Not in the member mock.')
}
