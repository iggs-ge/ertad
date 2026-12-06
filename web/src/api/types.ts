// The contract: docs/TECHNICAL.md, chapters 12 to 16, word for word. Who changes one changes the other in the same step.

// ---- 12.1 Form ----

export type Day = string // "2026-12-26"
export type Time = string // "2026-12-20T16:00:00Z"
export type Clock = string // "17:00", Tbilisi
export type Money = number // GEL, 2 decimals
export type Amount = number // unit of the product, up to 3 decimals
export type Percent = number // 5 = 5 %, up to 2 decimals
export interface Problem {
  status: number
  title: string
  detail: string | null
  code: ErrorCode | null
  errors: Record<string, string[]> | null // field (camelCase path like "items[0].amount") -> sentences
  retryAt: Time | null
  wish: ExistingWish | null
}
export interface ExistingWish {
  productId: number
  productName: string
  amount: Amount
  unit: Unit
  wishId: number | null
  day: Day | null // a one-time wish; day null = Waiting
  subscriptionId: number | null
  subscriptionName: string | null
} // or an item of an active or paused subscription

// ---- 12.2 Errors ----

export type ErrorCode =
  | 'invalid'
  | 'missingKey'
  | 'notSignedIn'
  | 'wrongSignIn'
  | 'wrongRole'
  | 'noHousehold'
  | 'notFound'
  | 'linkNotFound'
  | 'changed'
  | 'emailInUse'
  | 'companyCodeInUse'
  | 'groupClosed'
  | 'otherArea'
  | 'alreadyWanted'
  | 'inOtherGroup'
  | 'inSubscription'
  | 'notPossibleNow'
  | 'householdHasOrders'
  | 'answersOpen'
  | 'ownerOnly'
  | 'inUse'
  | 'auctionEnded'
  | 'bidTooHigh'
  | 'aboveCeiling'
  | 'minimumTooHigh'
  | 'notEligible'
  | 'planLimit'
  | 'noPayoutAccount'
  | 'suspended'
  | 'noSavedCard'
  | 'paymentFailed'
  | 'wrongCode'
  | 'tooManyTries'
  | 'tooManyRequests'

// ---- 12.3 Enums ----

export type Role = 'member' | 'supplier' | 'admin'
export type DemoPerson = 'nino' | 'keti' | 'kartli' | 'admin'
export type Category = 'foodBasics' | 'freshProduce' | 'dairyBreakfast' | 'cleaning' | 'baby' | 'pets' | 'homeElectronics'
export type Unit = 'kg' | 'l' | 'pack' | 'piece'
export type Rhythm = 'weekly' | 'every2Weeks' | 'every4Weeks'
export type HowOften = 'once' | Rhythm // only in lists and forms
export type BasketFor = 'everyone' | 'baby' | 'pets' | 'cleaning' | 'dairyBreakfast' | 'freshProduce'
export type Way = 'door' | 'pickup'
export type WishState = 'waiting' | 'inGroup' | 'asked' | 'yes' | 'no' | 'ordered' | 'received' | 'ended'
export type WishEnd = 'cancelled' | 'leftGroup' | 'saidNo' | 'noAnswer' | 'groupStopped' | 'datePassed' | 'cannotGet' | 'refunded' | 'notCollected' | 'skipped' | 'movedArea'
export type GroupState = 'open' | 'auction' | 'answering' | 'ordered' | 'done' | 'stopped'
export type StopReason = 'noSupplier' | 'noPriceLimit' | 'noWishes' | 'noValidBid' | 'nobodyPaid' | 'belowMinimum' | 'supplierFailed' | 'tooLate'
export type BidState = 'active' | 'won' | 'lost' | 'offered' | 'tookOver' | 'declined' | 'removed'
export type SupplierOrderState = 'waitingToAccept' | 'accepted' | 'delivering' | 'done' | 'cancelled'
export type PassOnReason = 'declined' | 'noAnswer' | 'suspended'
export type OrderState = 'held' | 'released' | 'ordered' | 'readyForPickup' | 'handedOver' | 'nobodyHome' | 'confirmed' | 'notCollected' | 'paidOut' | 'refunded'
export type RefundReason = 'shortHandover' | 'problem' | 'notDelivered' | 'supplierCancelled' | 'noSupplier' | 'cancelledAfterTakeover' | 'belowMinimum' | 'tooLate'
export type ProblemKind = 'missing' | 'damaged' | 'wrong' | 'badQuality' | 'didNotGet' | 'wasAtHome' | 'goodsNotThere'
export type ProblemState = 'open' | 'accepted' | 'disputed' | 'decided'
export type SubscriptionState = 'active' | 'paused' | 'cancelled'
export type SupplierState = 'active' | 'suspended'
export type Plan = 'free' | 'pro'
export type PaymentKind = 'hold' | 'release' | 'take' | 'refund' | 'plusReturn' | 'payout' | 'charge'
export type PaymentState = 'succeeded' | 'failed'
export type CheckoutPurpose = 'pay' | 'saveCard' | 'pro' | 'payoutAccount'
export type CheckoutState = 'open' | 'approved' | 'declined' | 'expired'
export type CaseKind = 'disputedProblem' | 'passwordRequest' | 'freeText' | 'noSupplier' | 'noPriceLimit' | 'oldShopPrice' | 'failedPayment' | 'failedEmail' | 'systemError'
export type Tone = 'neutral' | 'good' | 'warn' | 'bad'
export type NotificationKind =
  | 'auctionOpened'
  | 'payNeeded'
  | 'yesForYou'
  | 'payReminder'
  | 'paid'
  | 'ordered'
  | 'supplierChanged'
  | 'notOrdered'
  | 'refunded'
  | 'tomorrow'
  | 'readyForPickup'
  | 'handedOverWithoutCode'
  | 'nobodyHome'
  | 'notCollected'
  | 'problemAnswered'
  | 'paidOut'
  | 'subscriptionSoon'
  | 'wishEnding'
  | 'freeTextAnswered'
  | 'plusCharged'
  | 'plusFailed' // member
  | 'auctionsOpened'
  | 'outbid'
  | 'auctionWon'
  | 'auctionLost'
  | 'orderToAccept'
  | 'takeoverOffered'
  | 'deliveryTomorrow'
  | 'problemReported'
  | 'problemDecided'
  | 'supplierPaid'
  | 'recordWarning'
  | 'suspended'
  | 'lifted'
  | 'planCharged'
  | 'planFailed' // supplier

// ---- 12.4 Shared parts ----

export interface Status {
  tone: Tone
  text: string
} // text: the whole sentence, ready to show
export interface Product {
  id: number
  name: string
  category: Category
  unit: Unit
  smallest: Amount
  most: Amount
  accept: string
}
export interface ShopPrice {
  price: Money
  source: string
  seenOn: Day
}
export interface Comparison extends ShopPrice {
  percentBelow: number | null
  difference: Money /* per unit, may be negative */
  forAmount: Money | null
}
export interface Area {
  id: number
  name: string
  nextDeliveryDay: Day
}
export interface Window {
  from: Clock
  to: Clock
}
export interface PriceStep {
  from: Amount
  price: Money
}
export interface PickupPoint {
  id: number
  name: string
  address: string
  hours: string
}
export interface SupplierBrief {
  id: number
  name: string
  rating: number | null /* 4.7 */
  ratings: number
  isNew: boolean
}
export interface Delivery {
  way: Way
  day: Day
  window: Window | null
  point: PickupPoint | null
  collectUntil: Time | null /* pickup: CollectUntil(day) */
  text: string
} // "Sat 26 Dec, 17:00-20:00 at your door"
export interface Notification {
  id: number
  kind: NotificationKind
  at: Time
  title: string
  lines: string[]
  link: string
  read: boolean
}
export interface CheckoutStart {
  checkoutPath: string
} // "/test-pay/<id>"; the browser navigates there

// ---- 13.1 Account (key needed, answers not stored) ----

export interface Session {
  now: Time
  today: Day
  user: { id: number; name: string; role: Role } | null
  household: Household | null
  supplier: SupplierSelf | null
  unread: number
  help: { phone: string; email: string }
  plusOn: boolean
  plansOn: boolean
  demo: { people: DemoPerson[] } | null
}
export interface Household {
  id: number
  name: string
  areaId: number
  areaName: string
}
export interface SupplierSelf {
  id: number
  name: string
  state: SupplierState
  plan: Plan
  payoutConnected: boolean
}
export interface SignUp {
  name: string
  email: string
  password: string
  household: NewHousehold
}
export interface NewHousehold {
  areaId: number
  people: number
  hasBaby: boolean
  hasPets: boolean
} // name is made: "Nino's home"
export interface SupplierProfileInput {
  companyName: string
  contact: string
  phone: string
  categories: Category[] /* 1+ */
  areaIds: number[] /* 1+ */
  door: { areaIds: number[] /* subset of areaIds */; window: Window } | null
  pickupPoints: {
    id: number | null
    name: string
    address: string
    hours: string
  }[]
} // door or at least one point
export interface SupplierSignUp extends SupplierProfileInput {
  companyCode: string
  email: string
  password: string
  acceptTerms: true
}
export interface SupplierProfileChange extends SupplierProfileInput {
  email: string
} // S-7.1
export interface InvitationView {
  invitedBy: string
  householdName: string
  shared: string[]
  expiresAt: Time
  alreadyMember: boolean
  leaving: {
    householdName: string
    refused: string | null
    texts: string[]
  } | null
}

// ---- 13.2 Visitor ----

export interface ProductHit {
  product: Product
  shopPrice: ShopPrice | null
  group: { code: string; day: Day; closesAt: Time } | null
  lastAmount: Amount | null
}
export type GroupPrice =
  | { kind: 'none'; opensAt: Time; text: string } // before the auction; text: "No price yet. Suppliers bid from Fri 18 Dec, 20:00." or the waiting reason
  | {
      kind: 'live'
      price: Money | null /* null: no bid yet */
      bids: number
      ceiling: Money
      next: { from: Amount; price: Money; missing: Amount } | null
    } // leading bid's next lower step (M-4)
  | { kind: 'final'; price: Money }
export interface GroupCard {
  code: string
  product: Product
  areaName: string
  day: Day
  deliveryText: string /* G-11 */
  state: GroupState
  stateText: string /* 7.2 */ // both name the supplier and point only for a viewer that would get GroupPage.winner, else "Ordered. Delivery on Sat 26 Dec"
  closesAt: Time
  endsAt: Time | null
  households: number
  quantity: Amount
  price: GroupPrice
  shopPrice: ShopPrice | null
  comparison: Comparison | null
  mine: Amount | null
}
export interface GroupPage extends GroupCard {
  viewer: 'visitor' | 'ownArea' | 'otherArea' | 'supplier' | 'admin'
  otherAreaText: string | null
  canJoin: boolean
  suggestedAmount: Amount
  myWishes: Wish[]
  waitingFor: 'noSupplier' | 'noPriceLimit' | null
  stopReason: StopReason | null
  winner: {
    supplier: SupplierBrief
    deliveryDay: Day
    ways: Way[]
    window: Window | null
    point: PickupPoint | null
  } | null
  // from E on, only for 'ownArea', 'admin' and a 'supplier' that is the winner or the current supplier; else null
  timeline: {
    key: 'auctionOpens' | 'joiningEnds' | 'payUntil' | 'ordered' | 'delivery'
    label: string
    at: Time | null
    day: Day | null
    done: boolean
  }[]
  sharePath: string
}
export interface SupplierProfile {
  id: number
  name: string
  categories: Category[]
  areas: string[]
  ways: Way[]
  delivered: number
  onTimePercent: number | null
  rating: number | null
  ratings: number
  isNew: boolean /* below 3 orders */
  texts: {
    stars: number
    text: string
    day: Day
  }[] /* last 20, never a household */
}
export interface SupplierTerms {
  categories: { category: Category; commissionPercent: Percent }[]
  commissionOn: boolean
  plans:
    | {
        plan: Plan
        fee: Money
        auctionsPerMonth: number | null
        areas: number | null
        reduction: Percent
        text: string
      }[]
    | null // null: plans off
  payoutText: string
  refundRules: string[] /* R-1 to R-7 */
  thresholds: string[] /* SU-1 with missed and late */
}

// ---- 14.1 Member: home, groups, wishes, subscriptions ----

export interface HomePage {
  isNew: boolean
  toPay: { count: number; until: Time; text: string } | null // "3 prices to pay by Mon 21 Dec, 20:02"
  deliveries: OrderCard[] /* next 3 */
  savedThisMonth: Money
  live: GroupCard[] /* own groups in Auction */
  groups: GroupCard[] /* 3 others */
}
export interface JoinGroup {
  amount: Amount
  maxPrice: Money | null
  autoBuy: boolean
  move?: boolean
}
export interface Saved {
  things: {
    text: string
    wish: Wish | null
    subscriptionId: number | null
    addedTo: string | null
  }[]
  note: string
}
export interface Wish {
  id: number
  state: WishState
  status: Status
  product: Product | null
  freeText: string | null
  freeAmount: string | null
  matchedFrom: string | null
  amount: Amount | null
  maxPrice: Money | null
  autoBuy: boolean
  neededBy: Day | null
  lastsUntil: Time | null
  subscription: { id: number; name: string } | null
  group: {
    code: string
    state: GroupState
    day: Day
    closesAt: Time
    endsAt: Time | null
    price: GroupPrice
  } | null
  orderId: number | null
  endReason: WishEnd | null
  endText: string | null
  endedAt: Time | null
  can: {
    change: boolean
    limits: boolean
    lower: boolean
    leave: boolean
    keep: boolean
    pay: boolean
    sayNo: boolean
    wishAgain: boolean
  }
}
export interface ListRow {
  written: string
  product: Product | null
  amount: Amount | null
  howOften: HowOften
  freeText: string
  freeAmount: string | null
  near: {
    product: Product
    amount: Amount
    notes: string[]
    shopPrice: ShopPrice | null
  }[]
  maxPrice: Money | null
  notes: string[]
  shopPrice: ShopPrice | null
  existing: ExistingWish | null
  possible: PossibleDay | null
}
export interface PossibleDay {
  day: Day | null
  closesAt: Time | null
  groupCode: string | null
  firstDay: Day
  text: string
}
export interface WishInput {
  productId: number | null
  freeText: string | null
  freeAmount: string | null
  amount: Amount | null
  howOften: HowOften
  maxPrice: Money | null
  autoBuy: boolean
  neededBy: Day | null
}
export interface WishChange {
  amount: Amount
  maxPrice: Money | null
  autoBuy: boolean
  neededBy: Day | null
}

// Baskets and subscriptions, unchanged from version 1
export interface Basket {
  id: number
  name: string
  rhythm: Rhythm
  suggested: boolean
  forText: string // "for 4 people"
  items: { product: Product; amount: Amount; shopPrice: ShopPrice | null }[]
  about: Money
  withoutPrice: number
  alreadyIn: ExistingWish[]
} // M-7.3, M-7.6
export interface ItemInput {
  productId: number
  amount: Amount
  maxPrice: Money | null
  autoBuy: boolean
}
export interface SubscriptionInput {
  name: string
  basketId: number | null
  rhythm: Rhythm
  buy: 'automatic' | 'askMe'
  items: ItemInput[]
}
export interface SubscriptionCard {
  id: number
  name: string
  rhythm: Rhythm
  state: SubscriptionState
  pausedUntil: Day | null
  products: number
  nextDay: Day | null
  changeBy: Time | null
  status: Status
}
export interface SubscriptionPage extends SubscriptionCard {
  isOwnList: boolean
  about: Money
  items: {
    product: Product
    amount: Amount
    maxPrice: Money | null
    autoBuy: boolean
    shopPrice: ShopPrice | null
  }[]
  days: {
    day: Day
    changeBy: Time
    sayNoUntil: Time | null
    skipped: boolean
    canSkip: boolean
    canUnskip: boolean
    wishes: Wish[]
    unavailable: string[]
  }[] // three; wishes are filled for days already made
  lastEffect: string | null
} // result in words after a change (M-7.8)
export interface Effect {
  text: string
  stays: string[] /* ordered, or cannot be changed */
  stillComing: string[]
  canSkipDay: boolean
}

// ---- 14.2 Member: pay (M-6) ----

export interface PayPage {
  items: PayItem[] /* to answer first, then yes, then ended */
  toPayTotal: Money /* items with canPay that are not answered yet (a No is not pushed again) */
  held: Money
  terms: string[] /* M-6.5 */
  checkout: { state: CheckoutState; text: string } | null
  needsAddress: boolean
}
export interface PayItem {
  wishId: number
  groupCode: string
  product: Product
  amount: Amount
  price: Money
  total: Money
  comparison: Comparison | null
  maxPrice: Money | null /* the wish's highest price */
  aboveBy: Money | null /* price − maxPrice when above */
  supplier: SupplierBrief
  deliveryDay: Day
  ways: Way[]
  window: Window | null
  point: PickupPoint | null
  way: Way | null /* chosen, else preferred if offered */
  payUntil: Time
  answer: 'asked' | 'yes' | 'no'
  automatic: boolean
  status: Status /* "Yes, because 1.31 is at or below your 1.60. 13.10 is held." */
  canPay: boolean
  canNo: boolean
  canLower: boolean
  canKeepWish: boolean
  keepWish: boolean
  result: string | null /* M-6.7 */
}
export interface PayInput {
  items: {
    wishId: number
    price: Money /* as seen */
    amount: Amount
    way: Way
  }[]
}

// ---- 14.3 Member: orders, savings, household, Plus ----

export interface OrderCard {
  id: number
  product: Product
  supplierName: string | null
  state: OrderState
  status: Status
  delivery: Delivery | null
  total: Money
  refunded: Money
}
export interface OrderPage extends OrderCard {
  groupCode: string
  amount: Amount
  price: Money
  comparison: Comparison | null
  code: string | null /* from Accepted */
  supplierPhone: string | null /* door */
  supplierId: number | null
  refunds: {
    at: Time
    amount: Money
    quantity: Amount
    reason: RefundReason
    text: string
  }[]
  problems: {
    id: number
    kind: ProblemKind
    quantity: Amount
    text: string
    state: ProblemState
    steps: string[]
    refund: Money | null
  }[]
  canGotIt: boolean
  canReport: boolean
  reportKinds: ProblemKind[]
  reportMost: Amount
  reportUntil: Time | null
  canCancel: boolean
  cancelUntil: Time | null
  cancelRefund: Money | null /* total − refunded when canCancel */
  canRate: boolean
  rateUntil: Time | null
  stars: number | null
  ratingText: string | null
}
export interface SavingsPage {
  thisMonth: Money /* as months: without Plus fees */
  total: Money /* with Plus fees */
  months: {
    month: string
    saved: Money /* orders and Plus returns, no Plus fee */
    plusFees: Money /* <= 0, its own row */
  }[] /* 12 */
  categories: { category: Category; saved: Money }[]
  plusReturns: Money
  plusFees: Money /* <= 0 */
  costMore: Money /* <= 0 */
  notCompared: number
  method: string[]
}
export interface SavingsLine {
  kind: 'order' | 'plusReturn' | 'plusFee'
  orderId: number | null
  date: Day
  name: string
  category: Category | null
  amount: Amount | null
  unit: Unit | null
  price: Money | null
  shopPrice: ShopPrice | null
  saved: Money | null /* null = not compared */
}
export interface HouseholdPage extends Household {
  people: number
  hasBaby: boolean
  hasPets: boolean
  saveOn: Category[]
  address: string | null
  phone: string | null
  prefers: Way
  area: Area
  card: { savedAt: Time } | null
  persons: {
    id: number
    name: string
    isOwner: boolean
    isMe: boolean
    since: Day
    canRemove: boolean
  }[]
  history: { at: Time; who: string; text: string }[]
}
export interface HouseholdInput {
  name: string
  people: number
  hasBaby: boolean
  hasPets: boolean
  address: string | null
  phone: string | null
  prefers: Way
}
export interface AreaChange {
  refused: string | null
  texts: string[]
  subscriptions: {
    id: number
    name: string
    oldDay: Day | null
    newDay: Day | null
    ordered: string[]
  }[]
} // as version 1
export interface PlusPage {
  fee: Money
  returnPercent: Percent
  member: { since: Day; paidUntil: Time; renews: boolean } | null
  paid: Money
  gotBack: Money
  canJoin: boolean
  needsCard: boolean
  text: string /* M-10.3 */
  endedText: string | null
}

// ---- 14.4 Test provider ----

export interface TestCheckout {
  id: string
  purpose: CheckoutPurpose
  title: string
  lines: { text: string; amount: Money }[]
  total: Money | null
  canSaveCard: boolean
  state: CheckoutState
  returnPath: string
} // returnPath: "/pay?checkout=<id>", "/household", "/supplier/money", "/supplier/profile"

// ---- 7 Rules (settings.rules, A-7) ----

export interface Rules {
  closeDaysBefore: number /*6*/
  closeDaysBeforeHomeElectronics: number /*13*/
  auctionHours: number /*48*/
  antiSnipingMinutes: number /*5*/
  antiSnipingMaxMinutes: number /*60*/
  minStepPercent: number /*1*/
  answerHours: number /*24*/
  acceptHours: number /*12*/
  takeoverHours: number /*6*/
  takeoverMax: number /*2*/
  confirmWithoutCodeHours: number /*48*/
  reportHours: number /*48*/
  supplierAnswerHours: number /*24*/
  decideDays: number /*7*/
  rateDays: number /*14*/
  cancelAfterTakeoverHours: number /*12*/
  collectDays: number /*2*/
  shopPriceDays: number /*45*/
  wishDays: number /*60*/
  suspendMissed: number /*2*/
  suspendLate: number /*3, of the last 10*/
  suspendRatingBelow: number /*3.0*/
  suspendMinRatings: number /*5*/
  warnRatingBelow: number /*3.5*/
  recordDays: number /*90*/
  suspendDays: number /*30*/
  commissionOn: boolean
  plansOn: boolean
  plusOn: boolean
  proFee: Money /*49.00*/
  freeAuctions: number /*10*/
  freeAreas: number /*2*/
  proReduction: number /*1 point*/
  plusFee: Money /*4.00*/
  plusReturnPercent: number /*50*/
}

// ---- 15 Supplier ----

export interface AuctionRow {
  groupId: number
  code: string
  product: Product
  areaName: string
  day: Day
  state: GroupState
  opensAt: Time
  endsAt: Time | null
  households: number
  quantity: Amount
  automaticAtLowest: Amount
  ceiling: Money | null
  lowest: Money | null
  bids: number
  myPrice: Money | null /* at the present quantity */
  leading: boolean
  myBid: BidState | null
}
export interface AuctionsPage {
  usage: { used: number; limit: number } | null /* null: no limit */
  coming: AuctionRow[]
  live: AuctionRow[]
  ended: AuctionRow[] /* last 7 days */
  text: string /* S-2.1 */
}
// The contract says `extends AuctionRow`; its `myBid` is a BidView here, so the row's `myBid` is left out.
export interface AuctionPage extends Omit<AuctionRow, 'myBid'> {
  stateText: string
  history: { price: Money; at: Time; mine: boolean }[] /* newest first */
  myBid: BidView | null
  form: BidForm | null /* null: cannot bid now; cannotBid says why */
  cannotBid: string | null
  result: string | null /* S-3.5 */
  rules: string[] /* S-3.4 */
}
export interface BidView {
  id: number
  state: BidState
  price: Money
  steps: PriceStep[]
  minimum: Amount | null
  deliveryDay: Day
  door: Window | null
  pickupPoint: PickupPoint | null
  commissionPercent: Percent
  placedAt: Time
  priceNow: Money
}
export interface BidForm {
  maxPrice: Money /* allowed now */
  commissionPercent: Percent
  rateText: string
  days: Day[]
  door: Window | null /* own usual window, null: no door here */
  points: PickupPoint[]
  minimumMost: Amount /* P-8 at maxPrice */
}
export interface BidInput {
  price: Money
  steps: PriceStep[] /* 0 to 3 */
  minimum: Amount | null
  deliveryDay: Day
  door: Window | null
  pickupPointId: number | null
}
export interface BidPreview {
  priceNow: Money
  total: Money
  commission: Money
  payout: Money
  removedSteps: PriceStep[]
  refusal: string | null /* the S-3.3 sentence the bid would get */
}
export interface SupplierOrderRow {
  id: number
  groupId: number
  product: Product
  areaName: string
  state: SupplierOrderState
  takeover: boolean
  quantity: Amount
  households: number
  price: Money
  total: Money
  commission: Money
  payout: Money
  deliveryDay: Day
  ways: Way[]
  acceptUntil: Time | null
  status: Status
}
export interface SupplierOrderPage extends SupplierOrderRow {
  window: Window | null
  point: PickupPoint | null
  deliveries: DeliveryRow[] /* filled only for the current supplier_id once it accepted; [] for everyone else (waitingToAccept, a winner that passed on) */
  can: {
    accept: boolean /* false after a pass-on for the winner */
    decline: boolean
    cannotDeliver: boolean
  }
  declineText: string /* missed or not */
  passedOn: { at: Time; reason: PassOnReason } | null
  waitingForPayout: boolean /* nothing left to deliver, as in the waitingForPayout list */
}
export interface DeliveryRow {
  orderId: number
  amount: Amount
  way: Way
  household: string | null
  address: string | null /* door */
  phone: string | null /* door */ // section 10: current supplier, from Accepted until 14 days after the order ended, else null
  state: OrderState
  status: Status
  delivered: Amount | null
  secondTryDay: Day | null
  can: {
    handover: boolean
    withoutCode: boolean
    nobodyHome: boolean
    ready: boolean
  }
}
export interface CodeHit {
  supplierOrderId: number
  product: Product
  delivery: DeliveryRow
}
export interface SupplierProblem {
  id: number
  orderId: number
  product: Product
  household: string
  kind: ProblemKind
  quantity: Amount
  text: string
  refundIfAccepted: Money /* the refund made once accepted or decided */
  state: ProblemState
  answerUntil: Time
  reason: string | null
  decision: string | null
  canAnswer: boolean
}
export interface SupplierMoney {
  from: Day
  to: Day
  totals: {
    taken: Money
    refunds: Money
    commission: Money
    payout: Money
    waiting: Money /* sum of coming payouts, whatever days */
  }
  orders: {
    orderId: number
    supplierOrderId: number
    product: string
    day: Day
    taken: Money
    refunds: Money
    commission: Money | null
    payout: Money | null
    state: 'waiting' | 'held' | 'paid' | 'refunded' | 'failed'
    until: Time | null
    paidAt: Time | null
    held: string | null /* held only: why the payout waits and until when; its payout is the most */
  }[]
  plan: Plan
  plansOn: boolean
  pro: { fee: Money; paidUntil: Time; renews: boolean } | null
  proFee: Money
  charges: { at: Time; amount: Money; state: PaymentState }[]
  card: { savedAt: Time } | null
  coming: SupplierMoney['orders'] /* payout still to come, whatever from/to say */
  paidOut: SupplierMoney['orders'] /* payouts made in from..to, whatever day the money was taken; newest first */
  paidOutTotal: Money
}
export interface SupplierOwnProfile extends SupplierProfileInput {
  companyCode: string
  email: string
  payoutConnected: boolean
  plan: Plan
  public: SupplierProfile
  record: RecordView
}
export interface RecordView {
  state: SupplierState
  tone: Tone
  missed: number
  late: number
  lateOf: number
  rating: number | null
  ratings: number
  thresholds: string[]
  warning: string | null
  suspended: {
    reason: string
    until: Time
    byAdmin: boolean
    lifts: string
  } | null
}

// ---- 16 Admin ----

export interface Overview {
  from: Day
  to: Day
  numbers: {
    key: 'householdsWithOrder' | 'groupsOrdered' | 'groupsStopped' | 'bidsPerAuction' | 'suppliersActive' | 'suppliersSuspended' | 'taken' | 'refunded' | 'paidOut' | 'saved'
    label: string
    value: number
    unit: 'number' | 'money'
    how: string
  }[]
  stops: { reason: StopReason; count: number }[]
  revenue: {
    commission: Money
    plans: Money
    plusFees: Money
    plusReturns: Money /* <= 0 */
    total: Money
    how: string
  }
}
export interface Case {
  kind: CaseKind
  id: number /* of the problem, request, wish, group, product, payment, message or job */
  at: Time
  title: string
  text: string
  refundsBy: Time | null
  link: string | null
  problem: {
    orderId: number
    product: string
    household: string
    supplierName: string
    quantity: Amount
    refundIfAll: Money
    householdText: string
    supplierReason: string
  } | null
  wish: {
    freeText: string
    freeAmount: string | null
    household: string
    areaName: string
  } | null
  email: string | null /* password request: the email that asked */
}
export interface AdminSupplierRow {
  id: number
  name: string
  companyCode: string
  plan: Plan
  state: SupplierState
  record: RecordView
  joined: Day
}
export interface AdminSupplier extends AdminSupplierRow {
  contact: string
  email: string
  phone: string
  profile: SupplierProfile
  payoutConnected: boolean
  bids: {
    groupId: number
    product: string
    areaName: string
    day: Day
    state: BidState
    price: Money
    at: Time
  }[] /* last 50 */
  orders: SupplierOrderRow[] /* last 50 */
  history: { at: Time; text: string }[]
}
export interface CategoryRow {
  category: Category
  commissionPercent: Percent
  products: number
}
export interface AreaRow {
  id: number
  name: string
  firstDeliveryDay: Day
  firstDayFixed: boolean
  households: number
  suppliers: number
}
export interface PaymentRow {
  id: number
  kind: PaymentKind
  state: PaymentState
  amount: Money
  key: string
  reference: string | null
  error: string | null
  at: Time
  orderId: number | null
  supplierId: number | null
  supplierName: string | null
  household: string | null
  canRetry: boolean
  provider: string /* "Test provider" */
}
export interface SettingsInput {
  rules: Rules
  phone: string
  email: string
}
export interface Settings extends SettingsInput {
  emailSetUp: boolean
  note: string /* "Counts for auctions that open and periods that start later." */
}
export interface ProductInput {
  name: string
  searchWords: string
  category: Category
  unit: Unit
  smallest: Amount
  most: Amount
  accept: string
  active: boolean
}
export interface ProductRow extends ProductInput {
  id: number
  unitFixed: boolean
  shopPrice: ShopPrice | null /* newest */
  shopPriceIsOld: boolean
  openGroups: number
}
export interface ShopPriceRow extends ShopPrice {
  id: number
  canRemove: boolean
}
export interface BasketInput {
  name: string
  rhythm: Rhythm
  items: { productId: number; amount: Amount; perPerson: boolean }[]
}
export interface BasketRow {
  id: number
  name: string
  rhythm: Rhythm
  suggestFor: BasketFor
  items: { product: Product; amount: Amount; perPerson: boolean }[]
}
