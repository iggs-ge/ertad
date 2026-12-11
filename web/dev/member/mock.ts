import type { AddressInput, GroupCard, HouseholdPage, ListRow, OrderPage, PayItem, Session, TestCheckout, Wish } from '../../src/api/types'
import * as d from './data'
import * as v5 from './data5'

// A small backend of its own for the member pages while the real one is built (TECHNICAL.md 13 and 14). It keeps its state in memory and
// answers like the contract says, so the pages can be looked at in a browser. It is not the rules of the server: numbers are made up.

interface Answer {
  status: number
  body: unknown
  /** Not JSON: the body is sent as it is (the share card SVG). */
  type?: string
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
    ketiHousehold: { ...d.household(), id: 7, name: 'Maisuradze home', address: null, phone: null, askDelivery: true, card: null, persons: [{ id: 5, name: 'Keti', isOwner: true, isMe: true, since: d.TODAY, canRemove: false, canMakeLink: false }], recoveryCodeAt: d.NOW, history: [] } as HouseholdPage,
    plus: d.plus(),
    notifications: d.notifications(),
    checkouts: new Map<string, TestCheckout & { items?: PayItem[] }>(),
    started: Date.now(),
    /** 6.4: a hold or a charge is Pending for a moment after the approval, so the pages can be seen asking again every second. */
    holding: new Map<number, number>(),
    chargingUntil: 0,
    recoverTries: 0,
    captain: v5.captain(),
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
        auto: product ? d.autoOffer(product, /week/.test(written) ? `Without this, your weekly ${product.name.toLowerCase()} needs a yes every week.` : null) : null,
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
  state.checkouts.set(id, { id, purpose, title, lines, total, canSaveCard: purpose === 'pay' || purpose === 'saveCard', state: 'open', foreign: purpose === 'payerCard', returnPath: purpose === 'pay' ? `/pay?checkout=${id}` : returnPath, items })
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
    const pending = (state.holding.get(x.wishId) ?? 0) > Date.now()
    const answer = w.state === 'yes' ? 'yes' : w.state === 'no' ? 'no' : 'asked'
    // M-6.7: a paid subscription item that does not buy automatically at this price yet.
    const nextTime = w.subscription && answer === 'yes' && !(w.autoBuy && (w.maxPrice ?? 0) >= x.price) ? { text: `Next time buy automatically up to ${x.price.toFixed(2)} (this price)` } : null
    const status = pending ? { tone: 'neutral' as const, text: `Holding ${total.toFixed(2)} on your test card…` } : x.automatic && w.state === 'yes' ? x.status : w.status
    return { ...x, amount: w.amount!, total, answer, status, canPay: w.can.pay && !pending, canNo: w.can.sayNo && !pending, pending, nextTime, calendar: answer === 'asked' ? x.calendar : null } as PayItem
  })
  const toPayTotal = Number(items.filter((x) => x.canPay).reduce((sum, x) => sum + x.total, 0).toFixed(2))
  const held = Number(items.filter((x) => x.answer === 'yes').reduce((sum, x) => sum + x.total, 0).toFixed(2))
  return { ...state.pay, items, toPayTotal, held }
}

const RECOVERY_CODE = 'k7Qm-2xTp-9bWe'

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
  if (is('POST', /^\/account\/demo$/)) return body.as === 'keti' ? signIn(d.sessions.keti) : body.as === 'nino' ? signIn(d.sessions.nino) : body.as === 'dato' ? signIn(v5.dato) : body.as === 'eka' ? signIn(v5.eka) : problem(404, 'notFound', 'Only Nino, Keti, Dato and Eka in the member mock.')
  if (is('POST', /^\/account\/sign-in$/)) return signIn(d.sessions.nino)
  if (is('POST', /^\/account\/sign-up$/)) {
    signIn(d.sessions.keti)
    return ok({ session: state.session, recoveryCode: RECOVERY_CODE })
  }
  // 13.1: the made-up pair is nino@example.com and k7Qm-2xTp-9bWe; 5 wrong tries, then a wait.
  if (is('POST', /^\/account\/recover$/)) {
    if (state.recoverTries >= 5) return { ...problem(429, 'tooManyTries', 'Too many tries. Wait a moment.'), body: { status: 429, title: 'Too many tries', detail: 'Too many tries. You can try again in 15 minutes.', code: 'tooManyTries', errors: null, retryAt: '2026-12-19T06:15:00Z', wish: null } }
    if (String(body.password ?? '').length < 10) return problem(400, 'invalid', 'Check the password.', { password: ['At least 10 characters.'] })
    if (body.email !== 'nino@example.com' || String(body.code).trim() !== RECOVERY_CODE) {
      state.recoverTries++
      return problem(401, 'wrongSignIn', 'Email or recovery code is not right.')
    }
    signIn(d.sessions.nino)
    return ok({ session: state.session, recoveryCode: 'Zp4r-8Lw2-Qe6n' })
  }
  if (is('POST', /^\/account\/recovery-code$/)) return signedIn ? ok({ code: 'Hn3v-7Kd9-Rw2x' }) : problem(401, 'notSignedIn', 'Please sign in.')
  if (is('POST', /^\/account\/sign-out$/)) {
    state.session = d.withDemo(d.sessions.visitor)
    return ok(undefined)
  }
  if (is('POST', /^\/account\/forgot$/)) return ok({ text: 'We will make you a new link; ask at +995 555 00 00 00 or help@example.com.' })
  if (is('GET', /^\/start$/)) return ok({ areas: d.areas, groups: cards().filter((x) => x.state === 'open' || x.state === 'auction').slice(0, 3), ...v5.start })
  if (is('GET', /^\/prices$/)) return ok(v5.prices(Number(query.get('areaId') ?? 1)))
  const shared = route.match(/^\/share\/([^/]+)(\/card\.svg)?$/)
  if (method === 'GET' && shared) {
    const card = cards().find((x) => x.code === shared[1])
    if (!card) return problem(404, 'notFound', 'This group does not exist.')
    const page = v5.share(card.code, card.product, card.households)
    return shared[2] ? { status: 200, body: v5.cardSvg(page), type: 'image/svg+xml' } : ok(page)
  }
  if (is('GET', /^\/payer-invitations\/[^/]+$/))
    return route.endsWith('/demo-link') ? ok({ householdName: 'Lomidze family', areaName: 'Green Hill', invitedBy: 'Nino', expiresAt: '2026-12-22T06:00:00Z' }) : problem(404, 'linkNotFound', 'This link no longer works.')
  if (is('POST', /^\/account\/payer-sign-up$/)) {
    signIn(v5.dato)
    return ok({ session: state.session, recoveryCode: RECOVERY_CODE })
  }
  if (is('GET', /^\/products$/)) {
    const q = (query.get('q') ?? '').toLowerCase()
    // M-3: a word that only starts a longer name is a guess ("pot" → Potatoes), to be chosen by the person.
    const hits = d.products.filter((x) => x.name.toLowerCase().includes(q))
    const guesses = hits.length ? [] : d.products.filter((x) => q.length >= 3 && x.name.toLowerCase().startsWith(q.slice(0, 3)))
    return ok([...hits.map((x) => ({ product: x, shopPrice: d.shop(x), group: null, lastAmount: null, guess: false })), ...guesses.map((x) => ({ product: x, shopPrice: d.shop(x), group: null, lastAmount: null, guess: true }))])
  }

  // ---- payer (14.5): Dato pays for the Lomidze family; household 1 only ----
  if (route.startsWith('/payer')) {
    if (state.session.user?.role !== 'payer') return problem(signedIn ? 403 : 401, signedIn ? 'forbidden' : 'notSignedIn', 'Only for a payer.')
    const p = route.replace(/^\/payer/, '')
    const hh = p.match(/^\/h\/(\d+)/)
    if (hh && hh[1] !== '1') return problem(404, 'notFound', 'You do not pay for this home.')
    const toPay = state.wishes.filter((x) => x.can.pay).length
    if (method === 'GET' && p === '/home') return ok(v5.payerHome(toPay))
    if (method === 'GET' && p === '/h/1') return ok(v5.payerHousehold(state.wishes))
    if (method === 'GET' && p === '/h/1/pay') return ok({ ...payItems(), items: payItems().items.map((x) => ({ ...x, calendar: null })) })
    if (method === 'GET' && p === '/h/1/orders') {
      const dropped = d.drops(state.orders).map((x) => ({ ...x, code: null, codeFor: null, text: x.text.replace(/\. Code [\d ]+/, '') }))
      return ok({ coming: dropped, waiting: [], months: v5.byMonth(state.orders.filter((x) => !coming(x)).map(d.orderCard)) })
    }
    const order = p.match(/^\/h\/1\/orders\/(\d+)$/)
    if (method === 'GET' && order) {
      const x = state.orders.find((y) => y.id === Number(order[1]))
      return x ? ok({ ...x, code: null, confirmedText: x.confirmedText?.replace(/your code/, 'code') ?? null, paidBy: 'Paid by you' }) : problem(404, 'notFound', 'This order does not exist.')
    }
    if (method === 'GET' && p === '/h/1/savings') return ok({ ...d.savings(), plusReturns: 0, plusFees: 0 })
    if (method === 'POST' && p === '/h/1/pay') return checkout('pay', 'Pay for the Lomidze family', [], payItems().toPayTotal, '/payer/h/1/pay')
    if (method === 'POST' && p === '/h/1/wishes') return ok({ things: [], note: 'They see it on their list as added by you.' })
    if (method === 'POST' && p === '/h/1/subscriptions') return ok(v5.payerHousehold(state.wishes))
    if (method === 'POST' && p === '/invite') return ok({ text: 'If this email belongs to a household on Ertad, it sees your invitation on its Household page.' })
    if (method === 'PUT' && p === '/h/1/limit') return ok({ ...v5.payerHousehold(state.wishes), limit: Number(body.limit) })
    if (method === 'POST' && p === '/card') return checkout('payerCard', 'Save a foreign test card', [], null, '/payer/card')
    return problem(404, 'notFound', 'Not in the member mock.')
  }
  if (is('GET', /^\/areas$/)) return ok(d.areas)
  if (is('GET', /^\/groups\/[^/]+$/)) {
    const page = groupPage(route.split('/')[2])
    return page ? ok(page) : problem(404, 'notFound', 'This group does not exist.')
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
    if (approved && (body.saveCard || found.purpose === 'saveCard')) {
      if (isKeti()) state.ketiHousehold = { ...state.ketiHousehold, card: { savedAt: d.NOW } }
      else state.household = { ...state.household, card: { savedAt: d.NOW } }
    }
    if (found.purpose === 'pay' && approved) {
      for (const x of found.items ?? []) {
        state.holding.set(x.wishId, Date.now() + 2500)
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
      checkout: found.purpose === 'pay' ? { state: found.state, text: approved ? 'Paid. The amounts are held on your test card, not taken.' : 'The test payment was declined. Nothing is held.', held: approved } : state.pay.checkout,
    }
    return ok({ returnPath: found.returnPath })
  }

  if (!route.startsWith('/member') && route !== '/notifications' && route !== '/notifications/read') return problem(404, 'notFound', 'Not in the member mock.')
  if (!signedIn) return problem(401, 'notSignedIn', 'Please sign in.')
  const m = route.replace(/^\/member/, '')
  const mis = (x: string, pattern: RegExp) => method === x && pattern.test(m)

  const isEka = state.session.user?.id === v5.eka.user!.id
  if (mis('GET', /^\/home$/))
    return ok(
      isEka
        ? { ...d.home(cards(), [], true), header: '14 Vine Street: 5 households', firstDelivery: null, captain: { text: "Thu 24 Dec: 3 flats' orders, 29 kg, 17–20. Your captain code: 615 204", link: '/captain' } }
        : d.home(cards(), state.orders, isKeti()),
    )

  // ---- v5: captain (14.6), receipts (14.7), the household's payer (14.3) ----
  if (mis('GET', /^\/captain$/)) return ok(isEka ? { page: state.captain, text: null } : { page: null, text: "You are not your building's captain." })
  if (mis('POST', /^\/captain\/hand-on$/)) {
    const code = String(body.code ?? '')
    if (code !== '1234567') return problem(400, 'invalid', 'This is not the neighbour’s code.', { code: ['This is not the code of this order. Ask again; after 5 wrong tries the order waits for the supplier.'] })
    state.captain = { ...state.captain, drops: state.captain.drops.map((x) => ({ ...x, orders: x.orders.map((o) => (o.id === body.orderId ? { ...o, handedOn: 'by code at 09:14', until: null, text: 'Handed on by code at 09:14' } : o)) })) }
    return ok({ page: state.captain, text: null })
  }
  if (mis('POST', /^\/captain\/was-home$/)) return ok({ page: state.captain, text: null })
  if (mis('POST', /^\/captain\/(start|stop)$/)) return problem(409, 'notPossibleNow', 'Not in the member mock.')
  if (mis('POST', /^\/receipts\/check$/)) return ok(v5.receipt(body as never, false))
  if (mis('POST', /^\/receipts$/)) return ok(v5.receipt(body as never, true))
  if (mis('POST', /^\/household\/payer\/token$/)) return ok({ path: '/send-home/demo-link', expiresAt: '2026-12-22T06:00:00Z' })
  if (mis('POST', /^\/household\/payer\/end$/)) {
    state.household = { ...state.household, hasPayer: false, payer: { link: null, canInvite: true } }
    return ok(state.household)
  }
  if (mis('POST', /^\/wishes\/\d+\/(remove|next-season)$/)) {
    state.wishes = state.wishes.filter((x) => x.id !== id || m.endsWith('next-season'))
    return ok(wishList(state.wishes))
  }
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
      limitFrom: (body.limitFrom as Wish['limitFrom']) ?? 'typed',
      subscription: null,
      group: { code, state: card.state, day: card.day, closesAt: card.closesAt, endsAt: card.endsAt, price: card.price },
      status: { tone: 'neutral', text: `You are not bound. The auction ends Fri 25 Dec, 20:00 (a little later if bids come at the end). Then you have 24 hours to pay. Without paying we buy nothing for you.` },
    }
    state.wishes.push(w)
    state.cards = state.cards.map((x) => (x.code === code ? { ...x, households: (x.households ?? 0) + 1, quantity: (x.quantity ?? 0) + w.amount!, mine: w.amount } : x))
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
  if (mis('POST', /^\/pay\/\d+\/next-time$/)) {
    if (!state.household.card) return problem(409, 'noSavedCard', 'Buying automatically needs a saved test card.')
    const item = state.pay.items.find((x) => x.wishId === id)!
    setWish(id, (w) => ({ ...w, autoBuy: true, maxPrice: item.price, limitFrom: 'lastPrice' }))
    return ok(payItems())
  }
  if (mis('POST', /^\/pay\/\d+\/way$/)) {
    state.pay = { ...state.pay, items: state.pay.items.map((x) => (x.wishId === id ? { ...x, way: body.way as PayItem['way'] } : x)) }
    return ok(payItems())
  }

  // ---- orders ----
  const orders = isKeti() ? [] : state.orders
  if (mis('GET', /^\/orders$/)) {
    const dropped = d.drops(orders)
    const inDrop = (x: OrderPage) => dropped.some((y) => y.orders.some((z) => z.id === x.id))
    return ok({ coming: dropped, waiting: orders.filter((x) => coming(x) && !inDrop(x)).map(d.orderCard), months: v5.byMonth(orders.filter((x) => !coming(x)).map(d.orderCard)) })
  }
  // R-4: accept the part, or decline it (Disputed, decided by the claim record).
  if (mis('POST', /^\/problems\/\d+\/part$/)) {
    const owner = orders.find((x) => x.problems.some((y) => y.id === id))
    const problemOf = owner?.problems.find((y) => y.id === id)
    if (!owner || !problemOf?.part) return problem(404, 'notFound', 'This problem does not exist.')
    if (!problemOf.part.canAnswer) return problem(409, 'notPossibleNow', 'The time to answer this offer has ended. The part was accepted.')
    const part = problemOf.part
    const changed: OrderPage['problems'][number] = body.accept
      ? { ...problemOf, state: 'accepted', part: { ...part, canAnswer: false }, refund: part.refund, steps: [...problemOf.steps, `You accepted ${part.refund.toFixed(2)} back.`] }
      : { ...problemOf, state: 'disputed', part: { ...part, canAnswer: false }, steps: [...problemOf.steps, 'You said no to the part. It is decided by the rule by Tue 22 Dec, 14:10, never below 0.61.'] }
    state.orders = state.orders.map((x) => (x.id === owner.id ? { ...x, problems: x.problems.map((y) => (y.id === id ? changed : y)) } : x))
    return ok(state.orders.find((x) => x.id === owner.id))
  }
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
      problems: [...x.problems, { id: nextId++, kind: body.kind as OrderPage['problems'][number]['kind'], quantity: Number(body.quantity), text: String(body.text), state: 'open', steps: ['You reported it on Sat 19 Dec, 10:00.', `${x.supplierName} answers by Sun 20 Dec, 10:00. Without an answer you get the money back by itself.`], refund: null, part: null, decision: null, byTime: false }],
    }))
  }
  if (mis('POST', /^\/orders\/\d+\/rating$/)) return setOrder((x) => ({ ...x, canRate: false, stars: Number(body.stars), ratingText: (body.text as string | null) ?? null }))
  if (mis('POST', /^\/orders\/\d+\/keep$/)) {
    const keep = found!.keep
    if (!keep) return problem(409, 'notPossibleNow', 'This order keeps its way. Nothing to confirm.')
    return setOrder((x) => ({ ...x, keep: null, delivery: { way: 'door', day: '2026-12-24', window: { from: '17:00', to: '20:00' }, point: null, collectUntil: null, collectBy: null, text: 'Thu 24 Dec, 17:00–20:00 at your door' }, status: { tone: 'good', text: `Ordered. ${x.total.toFixed(2)} paid. ${x.supplierName} brings it on Thu 24 Dec, 17–20.` } }))
  }
  if (mis('POST', /^\/orders\/\d+\/cancel$/)) return setOrder((x) => ({ ...x, state: 'refunded', canCancel: false, refunded: x.total, status: { tone: 'neutral', text: `Cancelled. ${x.total.toFixed(2)} back to your test card.` } }))

  // ---- savings, household, card, Plus ----
  if (mis('GET', /^\/savings$/)) return ok(isKeti() ? { ...d.savings(), thisMonth: 0, total: 0, months: d.savings().months.map((x) => ({ ...x, saved: 0 })), categories: [], plusReturns: 0, plusFees: 0, costMore: 0, notCompared: 0 } : d.savings())
  if (mis('GET', /^\/savings\/lines$/)) return ok(isKeti() ? [] : d.savingsLines())
  if (mis('GET', /^\/household$/)) return ok(isKeti() ? state.ketiHousehold : state.household)
  if (mis('POST', /^\/household\/delivery$/)) {
    // P /household/delivery (TECHNICAL.md 14.3): door needs address and phone, given or stored.
    const home = isKeti() ? state.ketiHousehold : state.household
    const address = (body.address as AddressInput | null) ?? home.address
    const phone = (body.phone as string | null) ?? home.phone
    if (body.prefers === 'door' && (!address || !phone)) return problem(400, 'invalid', 'Add your address and phone for door delivery.', { address: address ? [] : ['Add your address for door delivery.'], phone: phone ? [] : ['Add your phone for door delivery.'] })
    const next = { ...home, prefers: body.prefers as HouseholdPage['prefers'], address, phone, askDelivery: body.prefers === 'door' && (!address || !phone) }
    if (isKeti()) state.ketiHousehold = next
    else state.household = next
    if (state.session.household) state.session = { ...state.session, household: { ...state.session.household, prefers: next.prefers, askDelivery: next.askDelivery } }
    return ok(next)
  }
  if (mis('PUT', /^\/household$/)) {
    if (body.prefers === 'door' && !body.address) return problem(400, 'invalid', 'Something is missing.', { address: ['Add your address for door delivery.'] })
    const next = { ...(isKeti() ? state.ketiHousehold : state.household), ...(body as Partial<HouseholdPage>), askDelivery: body.prefers === 'door' && (!body.address || !body.phone) }
    if (isKeti()) state.ketiHousehold = next
    else state.household = next
    if (state.session.household) state.session = { ...state.session, household: { ...state.session.household, prefers: next.prefers, askDelivery: next.askDelivery } }
    return ok(next)
  }
  if (mis('POST', /^\/card$/)) return checkout('saveCard', 'Save a test card', [], null, String(body.returnPath ?? '/household'))
  if (mis('DELETE', /^\/card$/)) {
    state.household = { ...state.household, card: null }
    return ok(state.household)
  }
  if (mis('GET', /^\/plus$/)) {
    if (state.plus.charging && Date.now() > state.chargingUntil) state.plus = { ...state.plus, charging: false, member: { since: d.TODAY, paidUntil: '2027-01-18T06:00:00Z', renews: true }, paid: state.plus.paid + state.plus.fee }
    return ok(state.plus)
  }
  if (mis('POST', /^\/household\/people\/\d+\/password-link$/)) {
    const home = isKeti() ? state.ketiHousehold : state.household
    if (!home.persons.some((x) => x.id === id && !x.isMe)) return problem(404, 'notFound', 'This person is not in your household.')
    return ok({ path: '/password/made-up-demo-link', expiresAt: '2026-12-20T06:00:00Z' })
  }
  if (mis('POST', /^\/plus\/cancel$/)) {
    state.plus = { ...state.plus, review: null, member: state.plus.member && { ...state.plus.member, renews: false } }
    return ok(state.plus)
  }
  if (mis('POST', /^\/plus\/join$/)) {
    if (!state.household.card) return problem(409, 'noSavedCard', 'Plus needs a saved test card.')
    // 6.4: the charge is Pending first; GET /plus shows the member once it is recorded.
    state.chargingUntil = Date.now() + 2500
    state.plus = { ...state.plus, charging: true, canJoin: false }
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
