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
  | 'belowFloor'
  | 'confirmNeeded'
  | 'notEligible'
  | 'planLimit'
  | 'newSupplierLimit'
  | 'noPayoutAccount'
  | 'suspended'
  | 'debtOwed'
  | 'payoutAccountInUse'
  | 'noSavedCard'
  | 'wrongCode'
  | 'tooManyTries'
  | 'tooManyRequests'
  | 'addressNeeded' // version 5: a service wish or a captain step without street, number and flat; the web opens the address fields in place
  | 'windowFull' // version 5: the chosen service window has no visit left
  | 'overLimit' // version 5: a payer's hold above its room (8.9)
  | 'captainTaken' // version 5: the building has a captain already

// ---- 12.3 Enums ----

export type Role = 'member' | 'payer' | 'supplier' | 'admin'
export type DemoPerson = 'nino' | 'keti' | 'eka' | 'dato' | 'tamar' | 'kartli' | 'whiteCow' | 'admin' | 'cafe' | 'office' | 'warmHome' | 'mountainRoot'
export type Category = string // a key of the categories table ('foodBasics', 'homeServices', …); names and kinds in Session.categories (A-4)
export type CategoryKind = 'goods' | 'service'
export type Drawing =
  | 'grains'
  | 'rootVeg'
  | 'fruit'
  | 'honey'
  | 'dairy'
  | 'eggs'
  | 'cleaning'
  | 'baby'
  | 'pets'
  | 'electronics'
  | 'fuel'
  | 'water'
  | 'feast'
  | 'school'
  | 'service'
  | 'letter' // G-17; 'letter' = the neutral tile with the first letter
export type GroupsBy = 'area' | 'building' | 'street'
export type HouseholdKind = 'home' | 'business'
export type HandOn = 'code' | 'noCode'
export type PayerLinkState = 'invited' | 'active' | 'ended'
export type CaptainEnd = 'stopped' | 'claims' | 'noCodes' | 'misses'
export type SeasonRule = 'fixed' | 'easter'
export type DisputeKind = 'fraud' | 'notReceived'
export type Unit = 'kg' | 'l' | 'pack' | 'piece' | 'visit' | 'm3' // m3: cubic metres, shown "m³" (firewood)
export type Rhythm = 'weekly' | 'every2Weeks' | 'every4Weeks'
export type HowOften = 'once' | Rhythm // only in lists and forms
export type BasketFor = 'everyone' | 'baby' | 'pets' | 'cleaning' | 'dairyBreakfast' | 'freshProduce'
export type Way = 'door' | 'pickup' | 'captain' | 'visit' // captain: door delivery to the building's captain (M-13.2); visit: a service window (S-9)
export type Weekday = 'mon' | 'tue' | 'wed' | 'thu' | 'fri' | 'sat' | 'sun' // pickup open days (S-1.1)
export type LimitFrom = 'typed' | 'shopPrice' | 'lastPrice' // where a highest price came from (P-3, M-3.9, M-6.7)
export type WishState = 'waiting' | 'inGroup' | 'asked' | 'yes' | 'no' | 'ordered' | 'received' | 'ended'
export type WishEnd =
  'cancelled' | 'leftGroup' | 'saidNo' | 'noAnswer' | 'groupStopped' | 'datePassed' | 'cannotGet' | 'refunded' | 'notCollected' | 'skipped' | 'movedArea' | 'seasonOver'
export type GroupState = 'open' | 'auction' | 'answering' | 'ordered' | 'done' | 'stopped'
export type StopReason = 'noSupplier' | 'noPriceLimit' | 'noWishes' | 'noValidBid' | 'nobodyPaid' | 'belowMinimum' | 'supplierFailed' | 'tooLate' | 'tooSmall'
export type BidState = 'active' | 'won' | 'lost' | 'offered' | 'tookOver' | 'declined' | 'removed'
export type SupplierOrderState = 'waitingToAccept' | 'accepted' | 'delivering' | 'done' | 'cancelled'
export type PassOnReason = 'declined' | 'noAnswer' | 'suspended' | 'cannotDeliver'
export type OrderState =
  'held' | 'released' | 'ordered' | 'readyForPickup' | 'handedOver' | 'nobodyHome' | 'confirmed' | 'notCollected' | 'paidOut' | 'refunded'
export type RefundReason = 'shortHandover' | 'problem' | 'notDelivered' | 'noSupplier' | 'cancelledAfterTakeover' | 'wayNotKept' | 'belowMinimum' | 'tooLate'
  | 'captainMiss' // version 5: refunded by Ertad from its own balance (M-13.6)
export type RefundState = 'done' | 'onItsWay' | 'delayed' // 6.3
export type ProblemKind = 'missing' | 'damaged' | 'wrong' | 'badQuality' | 'didNotGet' | 'wasAtHome' | 'goodsNotThere'
  | 'noOneCame' | 'notFinished' | 'doneBadly' // services (S-9.4)
export type ProblemState = 'open' | 'partOffered' | 'accepted' | 'disputed' | 'decided'
export type DecidedBy = 'admin' | 'claimRecord' | 'supplierRecord' | 'cardDispute' | 'captain' // captain: a captain claim, never refunded (R-10)
export type ConfirmedBy = 'code' | 'gotIt' | 'time' | 'afterClaim' | 'captain' // captain: by the captain code (M-13)
export type SubscriptionState = 'active' | 'paused' | 'cancelled'
export type SupplierState = 'active' | 'suspended'
export type Plan = 'free' | 'pro'
export type PaymentKind = 'hold' | 'release' | 'take' | 'move' | 'refund' | 'payout' | 'charge' | 'answer' | 'plusReturn' /* only rows from before cycle 5 */
export type PaymentState = 'pending' | 'succeeded' | 'failed'
export type ChargeKind = 'extraWinFee' | 'cardDispute' | 'disputeReturned' | 'earlySettle'
export type DisputeState = 'open' | 'forHousehold' | 'forSupplier'
export type CheckoutPurpose = 'pay' | 'saveCard' | 'pro' | 'payoutAccount' | 'debt' | 'payerCard'
export type CheckoutState = 'open' | 'approved' | 'declined' | 'expired'
export type CaseKind =
  | 'disputedProblem'
  | 'passwordRequest'
  | 'freeText'
  | 'noSupplier'
  | 'noPriceLimit'
  | 'oldShopPrice'
  | 'failedPayment'
  | 'mismatch'
  | 'failedEmail'
  | 'systemError'
  | 'receiptsOff'
  | 'noReferencePrice'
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
  | 'plusFailed'
  | 'supplierGaveUp'
  | 'lastDayToCollect'
  | 'refundDelayed'
  | 'plusReview'
  | 'codeUsed'
  | 'partOffered'
  | 'disputeDecided' // member
  | 'payerInvited'
  | 'payerAdded'
  | 'payerEnded'
  | 'withCaptain'
  | 'handedOn'
  | 'captainNotHome'
  | 'captainEnded'
  | 'freePlus'
  | 'handOnAgain'
  | 'captainRecord' // a captain: a neighbour's captain claim or a hand-on without code counts on its record (M-13.5)
  | 'workerNamed'
  | 'seasonOver' // member, version 5
  | 'payerMonth' // payer (it also gets the member kinds of 8.9)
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
  | 'planFailed'
  | 'acceptedAutomatically'
  | 'auctionsForYou'
  | 'payoutFailed'
  | 'priceListBid'
  | 'cardDispute' // supplier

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
  most: Amount /* for the viewer: a Business member (and its payer) gets most × businessMostTimes, everyone else the product's most (M-14); forms cap at it */
  accept: string
  kind: CategoryKind
  groupsBy: GroupsBy
  drawing: Drawing /* the product's, else its category's */
  season: {
    id: number
    name: string
    open: boolean /* today */
    opensOn: Day | null /* next start when not open: "Opens on 1 Sep" */
  } | null
}
export interface CategoryInfo {
  key: Category
  name: string
  kind: CategoryKind
  drawing: Drawing
} // Session.categories, in seeded order
export interface ServiceWindow {
  day: Day
  from: Clock
  to: Clock
  visits: number
}
export interface WindowChoice extends ServiceWindow {
  index: number
  left: number /* visits free for this household (its own booked visit counts as free); 0: full, shown but not choosable */
  text: string /* "Sat 19 Dec, 10:00–14:00" */
}
export interface AddressInput {
  street: string
  number: string
  flat: string | null /* a flat is needed for captains and buildings; a house may leave it out */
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
  hours: string /* made from the open days: "Mon–Sat 9:00–19:00" */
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
  collectBy: string | null /* pickup: the last collect day as the Ready status says it: "today, Mon 7 Dec, 20:00", "Tue 8 Dec, in the opening hours" */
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
  payer?: PayerSelf | null
  unread: number
  help: { phone: string; email: string }
  plusOn: boolean
  plansOn: boolean
  demo: { people: DemoPerson[] } | null
  categories: CategoryInfo[]
  terms: Terms
}
/** G-15: every number of time the web shows, from the Rules in force; claimRule: the present rules for /how (M-10.4). */
export interface Terms {
  answerHours: number
  reportHours: number
  supplierAnswerHours: number
  partAnswerHours: number
  confirmWithoutCodeHours: number
  cancelAfterTakeoverHours: number
  handOnHours: number
  collectDays: number
  decideDays: number
  claimRule: string /* Texts.ClaimRuleHow */
}
export interface SignedUp {
  session: Session
  recoveryCode: string /* "k7Qm-2xTp-9bWe"; members see it after their first join or saved list (M-1), payers and suppliers at once */
}
export interface Household {
  id: number
  name: string
  areaId: number
  areaName: string
  kind: HouseholdKind
  prefers: Way
  askDelivery: boolean /* prefers door or captain and address or phone missing: list, Join dialog and pay page ask in place (M-3.9, M-5.7, M-6.6) */
  buildingName?: string | null /* "14 Vine Street" when street and number are set */
  isCaptain?: boolean
  hasPayer?: boolean /* an Active payer link: menu "Payer" (G-8) */
  recoveryDue?: boolean /* M-1: the household joined or saved a list and this member has not saved its code yet: show it once, then one reminder line on Household */
}
export interface PayerSelf {
  id: number
  households: { id: number; name: string; areaName: string }[] /* its Active links */
  cardSaved: boolean
}
export interface Company {
  name: string
  code: string /* 9 digits */
  usualOrder: string /* "about 20 l milk and 25 kg flour a week" */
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
  kind: HouseholdKind
  people: number /* a business: 1 */
  hasBaby: boolean
  hasPets: boolean
  company: Company | null /* business only */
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
    openDays: Weekday[] /* 1+ */
    opens: Clock
    closes: Clock /* opens < closes */
  }[] // door or at least one point
  autoAccept: boolean /* S-7.4; the sign-up form sends true */
}
export interface SupplierSignUp extends SupplierProfileInput {
  companyCode: string
  email: string
  password: string
  acceptTerms: true
}
export interface SupplierProfileChange extends SupplierProfileInput {
  email: string
} // S-7.1; saving sets every point's days as checked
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

export interface PayerSignUp {
  name: string
  email: string
  password: string
  token: string | null /* /send-home/:token */
}
/** G /payer-invitations/{token} (/send-home/:token); never the address or members. */
export interface PayerInvitationView {
  householdName: string
  areaName: string
  invitedBy: string
  expiresAt: Time
}

// ---- 13.2 Visitor ----

export interface ProductHit {
  product: Product
  shopPrice: ShopPrice | null
  group: { code: string; day: Day; closesAt: Time } | null
  lastAmount: Amount | null
  guess?: boolean /* M-3: the name only starts with the word and differs ("bread" → Bread flour): "Did you mean Bread flour?", must be chosen, no automatic buying until then */
}
export interface StartPage {
  areas: Area[]
  groups: GroupCard[] /* at most 3, after them the waiting ones */
  line: {
    text: string /* "Last 30 days: 19 households in Green Hill paid on average 16 % less than the shop price." */
    areaId: number
  } | null /* M-1.1, only above publicMinHouseholds; links to /prices */
  firstDelivery: string /* "Your first delivery: about Sun 20 Dec. After that, every week on Sunday." for areaId or the first area */
}
export interface PricesPage {
  areas: Area[]
  areaId: number
  week: { from: Day; to: Day } /* the last full week, Monday to Sunday */
  rows: {
    product: Product
    paid: Money /* average per unit weighted by amount kept */
    shopPrice: ShopPrice | null
    percentLess: number | null
    households: number
  }[]
  empty: string | null /* "No product had 3 or more households last week." */
}
export interface SharePage {
  code: string
  product: Product
  place: string /* "Green Hill", "14 Vine Street" or "a building on Vine Street" (G-18) */
  households: number | null
  quantity: Amount | null /* null below publicMinHouseholds: then few is true */
  few: boolean
  endsText: string /* "bidding ends Mon 14 Dec, 20:00", or the state sentence */
  lastText: string | null /* "last time 1.31, shop 1.80" */
  text: string /* the one line of "Copy text" */
  link: string /* origin + /s/<code> */
  cardPath: string /* /api/share/<code>/card.svg (same origin); "Download picture" draws it on a 1200 × 630 canvas (lib/shareCard.ts) */
  previewNote: string /* "The preview shows once Ertad is on the internet. Until then, post the picture with the link." */
}
export type GroupPrice =
  | { kind: 'none'; opensAt: Time; text: string; lastRound: string | null } // before the auction; text: "No price yet. Suppliers bid from Fri 18 Dec, 20:00." or the waiting reason; lastRound: "Last price: 1.53 ₾ per kg (Fri 27 Nov)"
  | {
      kind: 'live'
      price: Money | null /* null: no bid yet */
      bids: number
      ceiling: Money
      ceilingText: string /* "Never above 1.60" or, with groups.ceiling_from_shop, "Never above 1.71, 5 % below the shop price" (M-5.2) */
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
  stateText: string /* 7.2 */ // both name the supplier and point only for a viewer that would get GroupPage.winner, else "Ordered. Delivery on Sat 26 Dec"; while passed on, 'ownArea' and 'admin' get the passed-on sentence (8.4), every other viewer the one without name (11)
  closesAt: Time
  endsAt: Time | null
  households: number | null
  quantity: Amount | null /* null below publicMinHouseholds for every viewer but suppliers and admin (G-18): then few is true and the card says "a few neighbours" */
  few?: boolean
  record: string | null /* 8.2: "Last 3 rounds: 1 ordered, 2 had no bid"; null without a round in 90 days; null for members and visitors (M-4) */
  weak?: string | null /* 8.2: "Groups this small rarely get a bid. 3 more households usually bring one."; members and visitors; Share is then the main button */
  place?: string | null /* a service group: "14 Vine Street" (or "a building on Vine Street" below the privacy minimum) or "Vine Street"; null for goods */
  season?: string | null /* "New Year feast": the event's mark */
  windows?: string | null /* a service group from E on: "Visit on Sat 19 Dec, 10:00–14:00" (the winner's windows, joined) */
  price: GroupPrice
  shopPrice: ShopPrice | null /* a service: its reference price */
  comparison: Comparison | null
  mine: Amount | null
  waitingFor: 'noSupplier' | 'noPriceLimit' | 'moreHouseholds' | null /* only while open; price.text then says it, with the amount still missing (7.2) */
}
export interface GroupPage extends GroupCard {
  viewer: 'visitor' | 'ownArea' | 'otherArea' | 'supplier' | 'admin'
  otherAreaText: string | null
  canJoin: boolean
  suggestedAmount: Amount /* M-5.7: basket amount per person × people when a basket has the product per person; a business: its last amount; else smallest */
  joinText: string | null /* M-14: a business that would count: "Your 100 kg counts for the price. When bidding ends …"; a captain way offered: the R-10 sentence */
  ways?: { way: Way; text: string }[] /* the ways a join may prefer here: door, pickup, and "Collect from your building's captain (flat 3)" when the building has one */
  myWishes: Wish[]
  stopReason: StopReason | null
  auto: AutoOffer | null // the Join dialog's offer (M-3.9), same server rule as ListRow.auto; only for 'ownArea' while canJoin, else null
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
/** Public (S-1.1): per area and category, open groups and their households, and groups stopped in the last noBidDays without a bid. No prices (G-12). */
export interface SellDemand {
  rows: {
    area: string
    category: Category
    groups: number
    households: number
    noBid: number
  }[]
  noBidDays: number
}
export interface SupplierTerms {
  commissionOn: boolean /* no rate: public (G-12) */
  plans:
    | {
        plan: Plan
        fee: Money
        winsPerMonth: number | null
        areas: number | null
        reduction: Percent
        text: string
      }[]
    | null // null: plans off
  payoutText: string /* S-1.3 in full, with "not with Ertad" and the captain hand-on */
  newSupplierText: string /* P-4a */
  refundRules: string[] /* R-1 to R-10, with the claim record of R-6 and captain drops */
  thresholds: string[] /* SU-1 with missed and late as in 7.8 */
  earlyText: string /* P-22 */
  noDirectDeals: string /* "No direct deals with households met through Ertad." */
}

// ---- 14.1 Member: home, groups, wishes, subscriptions ----

export type DecideKind = 'keep' | 'gotIt' | 'part'
export interface HomePage {
  isNew: boolean
  toPay: { count: number; until: Time; text: string } | null // "3 prices to pay by Mon 21 Dec, 20:02"
  header?: string /* M-2.1, G-18: "Green Hill · 21 households this week"; "a few neighbours" below the minimum; a captain: "14 Vine Street · 5 households" */
  firstDelivery?: string | null /* a household without an order yet: "Your first delivery: about Sun 20 Dec. After that, every week on Sunday." */
  payer?: { name: string; text: string /* "Dato pays for your orders, up to 200.00 ₾ in any 30 days." */ } | null
  captain?: { text: string /* "Tomorrow: 4 flats' potatoes, 41 kg, 17–20. Your captain code: 615 204" */; link: '/captain' } | null
  collect: {
    orderId: number
    text: string /* product, last day and point, without the code */
    code?: string | null /* the drop's code: the web shows it as a CodeChip, never at the end of the sentence (M-2.1) */
    calendar?: CalendarEvent /* v5.2 "Add to my calendar" (M-11): the order page's event, up to the closing time of the last collect day */
  }[] /* pickup orders ReadyForPickup on their last collect day (M-2.1), shown first */
  decide: {
    orderId: number
    kind: DecideKind
    text: string /* "<product>: " + the order's status, or the part sentence of R-4 */
    until: Time
  }[] /* M-2.1, nearest first. The web shows one Due: collect first, then by until with toPay; the rest as rows */
  deliveries: DropCard[] /* next 3 drops, without the orders in collect and decide */
  savedThisMonth: Money /* order savings and Plus returns paid out this month, without Plus fees */
  live: GroupCard[] /* own groups in Auction */
  groups: GroupCard[] /* 3 others */
}
export interface DropCard {
  id: number
  supplierName: string
  day: Day
  delivery: Delivery /* way, window or point of the drop */
  orders: { id: number; product: Product; amount: Amount }[]
  total: Money
  code: string | null /* the drop's code (an order passed on is in no drop, 8.4); way captain: the order's own hand-on code for the captain; a payer's view: null */
  codeFor?: string | null /* the chip's label; null: "Your code". Way captain: "Give Eka (flat 3) this code"; a visit: "Give the worker this code before the work starts" */
  text: string /* "Sunny Pantry, Sat 12 Dec, 17–20": who and when only (the orders are their own lines); never the code: that is in code, shown as a CodeChip (M-2.1) */
  calendar: CalendarEvent
}
export interface CalendarEvent {
  title: string
  start: Time
  end: Time
  place: string | null
  note: string /* products, and "Ertad (made-up demo data)" in demo; never another household */
} // M-11: the web makes the .ics (lib/calendar.ts); door: the window; pickup: from the delivery day to CollectUntil; Asked: PayItem.calendar (the pay deadline)
export interface JoinGroup {
  amount: Amount
  maxPrice: Money | null
  autoBuy: boolean
  limitFrom: LimitFrom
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
  limitFrom: LimitFrom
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
  addedBy?: string | null /* "Added by Dato" (M-12.4) */
  paidBy?: string | null /* "Dato pays" */
  bound: boolean /* P-10 */
  window?: WindowChoice | null /* a service Yes */
  place?: string | null /* a service: "14 Vine Street" */
  windows?: WindowChoice[] | null /* while can.changeWindow: all the winner's windows; a full one has left 0, the booked one counts its own visit as free */
  can: {
    change: boolean
    limits: boolean
    lower: boolean
    leave: boolean
    keep: boolean
    pay: boolean
    sayNo: boolean
    wishAgain: boolean
    remove?: boolean /* addedBy, not yet Ordered */
    nextSeason?: boolean /* seasonOver */
    changeWindow?: boolean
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
  auto: AutoOffer | null /* null: free text or no product */
}
export interface AutoOffer {
  shopPrice: Money | null /* newest shop price within shopPriceDays: the one-tick offer; null: the member types a limit */
  text: string /* "Buy automatically up to 1.80 (shop price, 10 Dec)" or "Buy automatically up to a price I set" */
  note: string | null /* subscription rows: "Without this, your weekly milk needs a yes every week." */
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
  limitFrom: LimitFrom
  neededBy: Day | null
}
export interface WishChange {
  amount: Amount
  maxPrice: Money | null
  autoBuy: boolean
  limitFrom: LimitFrom
  neededBy: Day | null
}

// Baskets and subscriptions, unchanged from version 1
export interface Basket {
  id: number
  name: string
  rhythm: Rhythm
  suggested: boolean
  forText: string // "for 4 people"
  items: {
    product: Product
    amount: Amount
    shopPrice: ShopPrice | null
    autoPrice: Money | null /* the newest shop price within shopPriceDays: the offer of "Buy each item automatically up to its shop price?" (M-7) */
  }[]
  about: Money
  withoutPrice: number
  alreadyIn: ExistingWish[]
} // M-7.3, M-7.6
export interface ItemInput {
  productId: number
  amount: Amount
  maxPrice: Money | null
  autoBuy: boolean
  limitFrom: LimitFrom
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
    limitFrom: LimitFrom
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
  heldText?: string | null /* v5.1: labels held, naming the card(s): "Held on Dato's card now, not taken"; under /api/payer "Held on your card now, not taken" */
  terms: string[] /* M-6.5 */
  checkout: { state: CheckoutState; text: string; held: boolean /* 5.2: false when nothing was held (all refused, declined, expired): warn tone */ } | null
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
  way: Way | null /* chosen, else preferred if offered and not askDelivery, else the only way */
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
  pending: boolean /* its hold is Pending: status "Holding 13.10 on your test card…" (6.4) */
  nextTime: {
    text: string /* "Next time buy automatically up to 2.84 (this price)" or the shop-price offer */
  } | null /* a subscription item, paid or not bought for no payment, not already automatic at or above that number */
  calendar: CalendarEvent | null /* Asked: the pay deadline */
  windows?: WindowChoice[] | null /* a service: all the winner's windows (a full one has left 0, shown but not choosable); the booked one in chosenWindow */
  chosenWindow?: WindowChoice | null /* the chosen service window (TECHNICAL 14.2 names it "window" twice; see DECISIONS, web v5) */
  paidBy?: string | null /* "Dato pays: 13.10 is held on his card, not taken. You pay nothing." */
  bound: boolean /* P-10: no No, no lower */
}
export interface PayInput {
  items: {
    wishId: number
    price: Money /* as seen */
    amount: Amount
    way: Way
    windowIndex: number | null /* services */
  }[]
}

// ---- 14.3 Member: orders, savings, household, Plus ----

/** G /orders (G-14: past orders by month, newest first). */
export interface OrdersPage {
  coming: DropCard[]
  waiting: OrderCard[]
  months: { month: string /* "December 2026" */; count: number; total: Money /* paid less refunds */; orders: OrderCard[] }[]
}
export interface OrderCard {
  id: number
  product: Product
  supplierName: string | null
  state: OrderState
  status: Status
  delivery: Delivery | null /* null while passed on (8.4) or while a new way waits for Keep it */
  total: Money
  refunded: Money
}
export interface OrderPage extends OrderCard {
  groupCode: string
  amount: Amount
  price: Money
  comparison: Comparison | null
  code: string | null /* the drop's code, from Accepted, only while Ordered, ReadyForPickup or NobodyHome and not passed on (8.4): never a used code */
  dropId: number | null
  leftCode: {
    code: string
    products: string[]
  } | null /* M-8.2: the new code of the orders left unticked, while that drop is open */
  confirmedText: string | null /* "Confirmed by your code at 18:10: potatoes 10 kg, onions 2 kg" */
  calendar: CalendarEvent | null
  supplierPhone: string | null /* door and pickup; null while passed on */
  supplierId: number | null
  refunds: {
    at: Time
    amount: Money
    quantity: Amount
    reason: RefundReason
    state: RefundState
    text: string /* 6.3 */
  }[]
  keep: {
    way: Way
    text: string /* "Keep it: door, Sat 26 Dec, 17–20" */
    until: Time
    needs: ('address' | 'phone')[]
    refund: Money /* refunded without it */
  } | null
  problems: {
    id: number
    kind: ProblemKind
    quantity: Amount
    text: string
    state: ProblemState
    steps: string[]
    refund: Money | null
    part: {
      quantity: Amount
      refund: Money
      until: Time
      text: string /* R-4 sentence */
      canAnswer: boolean
    } | null
    decision: string | null /* "Decided by the rule: you had 2 refunded disputes in 90 days, so half is refunded: 1.31." */
    byTime: boolean /* accepted because the supplier did not answer in time (R-5) */
  }[]
  canGotIt: boolean
  canReport: boolean
  reportKinds: ProblemKind[]
  reportMost: Amount
  reportUntil: Time | null
  claimRule: string /* M-8.5: the R-6 line with the household's count n */
  refundTo?: string /* v5.1, the problem form: "Money back goes to your test card." or "Money back goes to Dato's card." */
  dispute: { state: DisputeState; text: string } | null /* R-9 */
  canCancel: boolean
  cancelUntil: Time | null
  cancelRefund: Money | null /* total − refunded when canCancel */
  canRate: boolean
  rateUntil: Time | null
  stars: number | null
  ratingText: string | null
  takenBack: Money /* R-9: what card disputes took back that were not decided for the supplier, before or after payout */
  captain?: {
    name: string /* "Eka, flat 3" */
    handOnCode: string | null /* until handed on */
    text: string /* "With your captain" / "Handed on by your code at 19:02" / "Handed on without code. Not received? Tell us by …" */
    canOwnDoor: boolean
  } | null /* way captain */
  captainClaim?: {
    kinds: ProblemKind[]
    text: string /* R-10, shown before sending in place of the supplier's answer time and the claim record */
  } | null /* confirmed by a captain code: a problem of these kinds is a captain claim */
  visit?: { window: WindowChoice; worker: string | null /* "Giorgi" */; text: string } | null /* a service */
  paidBy?: string | null /* "Paid by Dato" */
  statement: Statement | null /* a business: the printable statement, M-14 */
}
export interface Statement {
  day: Day
  product: string
  amount: Amount
  unit: Unit
  unitPrice: Money
  total: Money
  supplier: string
  company: string
  companyCode: string
}
export interface SavingsPage {
  thisMonth: Money /* as months: without Plus fees */
  notCollected: number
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
  saved: Money | null /* null = not compared or not collected */
  notCollected: boolean /* P-17: "not collected", never a saving */
}
export interface HouseholdPage extends Household {
  people: number
  hasBaby: boolean
  hasPets: boolean
  saveOn: Category[]
  address: AddressInput | null /* null: no fields yet (an old one-line address that could not be read stays in addressText, M-10.1) */
  addressText: string | null /* "14 Vine Street, flat 3" */
  phone: string | null
  prefers: Way
  area: Area
  card: { savedAt: Time } | null
  company: Company | null /* a business */
  payer?: PayerBox
  captain?: CaptainBox
  persons: {
    id: number
    name: string
    isOwner: boolean
    isMe: boolean
    since: Day
    canRemove: boolean
    canMakeLink: boolean /* not me */
  }[]
  recoveryCodeAt: Time | null /* when my code was made; P /account/recovery-code makes a new one */
  history: { at: Time; who: string; text: string }[]
}
export interface HouseholdInput {
  name: string
  people: number
  hasBaby: boolean
  hasPets: boolean
  address: AddressInput | null
  phone: string | null
  prefers: Way
  company: Company | null /* a business only; kind is fixed at sign-up */
}
export interface DeliveryChoice {
  prefers: Way
  address: AddressInput | null
  phone: string | null /* null keeps the stored one */
}
export interface PayerBox {
  link: {
    state: PayerLinkState
    payerName: string | null
    limit: Money | null
    text: string
    canAccept: boolean
    canEnd: boolean
    id: number /* the link shown; Accept sends it */
  } | null
  canInvite: boolean /* no Active link */
  holds?: string | null /* v5.1, an Active link: where automatic yeses are held (Payment box and payer section) */
  ended?: string | null /* v5.1: no Active link and one ended in the last 30 days: "Dato no longer pays for you since Mon 21 Dec, 10:00. …" */
}
export interface CaptainBox {
  isCaptain: boolean
  captainOfBuilding: string | null /* "Eka, flat 3" */
  canStart: boolean
  why: string | null /* addressNeeded, taken or the 90-day rule */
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
  returnPercent: Percent /* of what the household pays, never of a commission */
  member: { since: Day; paidUntil: Time; renews: boolean } | null
  paysOffFrom: Money /* Money.PaysOffFrom: 134 */
  last30Days: Money
  paysOffText: string /* "Pays off from about 134 ₾ of orders per 30 days. Your last 30 days: 96.40 ₾" */
  paid: Money
  gotBack: Money
  netText: string /* "Paid 4.00, got back 1.30: 2.70 more paid than returned" */
  period: {
    from: Day
    to: Day
    returned: Money
    coming: Money
    text: string /* "1.10 returned, 0.90 coming after delivery" */
  } | null /* the present period */
  review: {
    text: string /* "Your Plus period 21 Nov to 20 Dec returned 1.10 for a fee of 2.00. Stop Plus?" */
  } | null /* newest reviewed period below its fee, while Plus renews; "Stop Plus" = P /plus/cancel */
  canJoin: boolean
  needsCard: boolean
  charging: boolean /* a join or renewal charge is Pending (6.4) */
  text: string /* M-10.3 */
  endedText: string | null /* also "Plus ended: the charge failed. You owe nothing." */
  freeText?: string | null /* M-13.4: an earned captain period waives the next fee: "Your next 30 days of Plus are free … Nothing is charged when you join." */
  payerText?: string | null /* v5.2, M-10.3: while a payer link is active: "Orders your payer pays get no Plus return." (+ why Join is not offered when every order of 30 days was the payer's) */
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
  foreign?: boolean /* v5: a payer's checkout (its card, or paying for its household): "Foreign test card", approving needs the "3-D Secure (test)" tick */
} // returnPath: "/pay?checkout=<id>", "/household", "/plus", "/list", "/pay", "/g/<code>", "/supplier/money", "/supplier" (payout account, asked before the first bid)

// ---- 14.5 Payer ----

export interface PayerHome {
  name: string
  households: {
    id: number
    name: string
    areaName: string
    limit: Money
    used: Money
    toPay: number
    text: string /* "Tamar: 2 prices to pay by Mon 21 Dec, 20:02" */
    ended?: string | null /* v5.1: the link ended; listed 30 days and while an order on this card goes on */
    cap?: Money | null /* v5.2: the limit that applies now (the new-payer cap while new) */
    limitText?: string | null /* v5.2, M-12.2: the Card page's line: "While you are new: 0.00 ₾ used of 150.00 ₾ in the last 30 days. Your limit of 400.00 ₾ …" */
  }[]
  invitations: { householdName: string; expiresAt: Time }[] /* Invited by a household with this payer's email, to accept */
  card: { savedAt: Time; foreign: boolean } | null
  isNew: boolean
  newText: string | null /* "Limit while you are new: 150.00 ₾ per 30 days, until 2 deliveries were confirmed by code with no dispute. …" */
  month: { sent: Money; saved: Money; text: string }
  record: {
    claims: number /* its own claim record count (R-6), over all homes it pays for */
    disputes: { at: Time; householdName: string; product: string; state: DisputeState; text: string }[] /* its card disputes, 90 days */
    autosStopped: { until: Time; text: string } | null
  }
  recoveryAt?: Time | null /* v5.2, M-1: when the payer's recovery code was made */
}
export interface PayerHousehold {
  id: number
  name: string
  areaName: string
  limit: Money
  used: Money
  room: Money
  text: string /* "34.20 ₾ left of 200.00 ₾ in the last 30 days" */
  wishes: Wish[] /* can.* only remove and pay for the payer */
  subscriptions: SubscriptionCard[]
  savedThisMonth: Money
  ended?: string | null /* v5.1: "You no longer pay for Tamar since …": only the orders on this card are read; wishes and subscriptions [] */
}
/** G /payer/h/{householdId}/orders (payer nulls of 14.5). */
export interface PayerOrders {
  coming: DropCard[]
  months: OrdersPage['months']
  waiting: OrderCard[] /* ordered, not yet in a drop (as OrdersPage) */
}

// ---- 14.6 Captain ----

/** G /captain, P /captain/hand-on, P /captain/was-home (v5.2): never a 404 for "not captain". */
export interface CaptainAnswer {
  page: CaptainPage | null /* null: not captain, and nothing is left with the household from an ended role */
  text: string | null /* with a null page: "You are not your building's captain now. …" */
}
export interface CaptainPage {
  building: string
  since: Day
  active: boolean /* false: the role ended (stopped or M-13.5); the page stays for drops still to hand on or to report */
  progress: {
    neighbours: number
    neededNeighbours: number
    sum: Money
    neededSum: Money
    text: string /* "3 of 4 neighbours, 225.00 of 300.00 ₾"; both met (v5.2): "Reached: Plus is free for your next period." */
    notCounted: string | null /* version 5.2: "Flat 5 does not count toward free Plus: two households on one flat, or one card used by two households, count for neither." Names no household and no card */
  }
  freePeriods: number
  drops: {
    id: number
    supplierName: string
    day: Day
    window: Window | null
    captainCode: string | null /* until used */
    wasHomeUntil: Time | null /* a drop missed twice, not yet reported: "Were you at home? Tell us by Mon 21 Dec, 18:10" */
    orders: {
      id: number
      flat: string /* "flat 5" */
      product: string
      amount: Amount
      unit: Unit
      state: OrderState
      handedOn: string | null /* "by code at 19:02" / "without code"; null while still to hand on */
      until: Time | null /* the end of the hand-on time while it is with the captain */
      text: string /* the flat's status: "Coming", "With you: hand on by …", "Handed on by code at 19:02", "Refunded by Ertad: not at home twice" */
      demoCode?:
        | string
        | null /* v5.1, demo only: the neighbour's own hand-on code while the order is with the captain (story step 6; the neighbours are no one-tap people); null outside the demo */
    }[]
    text: string /* the drop's status: "Confirmed with your captain code at 18:10", "Not at home twice: …", "You said you were at home. The supplier answers by …" */
  }[]
  rule: string /* R-10 for captains */
}

// ---- 14.7 Receipts ----

export interface ReceiptInput {
  shop: string /* 1..80 */
  seenOn: Day
  lines: { productId: number; amount: Amount; paid: Money /* line total */ }[] /* 1..30 */
}
export interface ReceiptCheck {
  lines: {
    product: Product
    amount: Amount
    paid: Money
    lastHere: Money | null
    lastDay: Day | null /* the delivery day of that group */
    saving: Money | null
    text: string /* "Here on Sat 12 Dec: 1.31 per kg. On 3 kg you would have saved 1.47." or "Not in a group yet" */
    row: ListRow
  }[]
  total: Money | null
  saved: boolean /* true after P /receipts */
  note: string /* "Your photo stays on this computer. Only the prices you typed are saved, without your name." */
}

// ---- 7 Rules (settings.rules, A-7) ----

export interface Rules {
  closeDaysBefore: number /*6*/
  closeDaysBeforeLongLead: number /*13, categories with long_lead (Home and electronics)*/
  auctionHours: number /*48*/
  antiSnipingMinutes: number /*5*/
  antiSnipingMaxMinutes: number /*60*/
  minStepPercent: number /*1*/
  bidFloorPercent: number /*50: no price below this % of the ceiling, P-4*/
  confirmBelowPercent: number /*20: confirm a bid this % or more below the lowest price*/
  answerHours: number /*24*/
  acceptHours: number /*12*/
  takeoverHours: number /*6*/
  takeoverMax: number /*2*/
  confirmWithoutCodeHours: number /*48*/
  reportHours: number /*48*/
  supplierAnswerHours: number /*24*/
  partAnswerHours: number /*24, R-4*/
  decideDays: number /*3*/
  claimHalfFrom: number /*2 refunded disputes: half*/
  claimRefuseFrom: number /*3: refused*/
  supplierLostHouseholds: number /*3: the supplier's disputes refunded in full*/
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
  newSupplierDeliveries: number /*3, P-4a*/
  commissionOn: boolean
  plansOn: boolean
  plusOn: boolean
  proFee: Money /*49.00*/
  freeWins: number /*5 counted wins a month without a fee*/
  freeExtraWinFee: Money /*3.00 per further counted win*/
  freeWinFrom: Money /*50.00: a win counts from this value*/
  minGroupValue: Money /*30.00: below it at its ceiling a group waits for more households*/
  plusCapFees: number /*5: the Plus returns of a period are at most this many fees*/
  freeAreas: number /*2*/
  proReduction: number /*1 point*/
  plusFee: Money /*2.00*/
  plusReturnPercent: number /*1.5, % of the kept amount*/
  ceilingMarginPercent: number /*5*/
  // version 5
  minCommission: Money /*0.15 per order, 0 = off, P-12*/
  earlyPayoutPercent: number /*80*/
  earlyFeePercent: number /*1.5*/
  earlyFeeProPercent: number /*1.0*/
  earlyMinDone: number /*5 Done supplier orders before early payout*/
  businessMostTimes: number /*10 × most per household*/
  businessPlusFee: Money /*10.00*/
  newPayerLimit: Money /*150.00 per 30 days while new*/
  newPayerConfirmed: number /*2 orders confirmed by code with no dispute*/
  payerDisputesStop: number /*2 in 90 days*/
  captainMinNeighbours: number /*4*/
  captainMinOrders: Money /*300.00*/
  handOnHours: number /*48*/
  serviceMinHouseholds: number /*3*/
  publicMinHouseholds: number /*3, G-18*/
  referenceDays: number /*180, services*/
  receiptDays: number /*45*/
  receiptMinHouseholds: number /*3*/
  receiptOutlierPercent: number /*40*/
  receiptBandPercent: number /*25*/
  suspendMissedFrom: number /*20 supplier orders: from here a share*/
  suspendMissedPercent: number /*5*/
  suspendMinRatedOrders: number /*2*/
  feeTakePercent: number /*2.0, a guess*/
  feeForeignPercent: number /*1.0, a guess*/
  feeOperation: Money /*0.05, a guess*/
}

// ---- 15 Supplier (version 5; written by the supplier and admin developer) ----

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
  /* M-14 (as built, TECHNICAL 5): sure = automatic yes with a card (home) + counted business amounts; maybe = every interested amount − sure.
     So sure + maybe − quantity is the business amount that does not count for the price ("+ 15 l maybe from businesses"). */
  sure: Amount
  maybe: Amount
  place?: string | null /* a service: "14 Vine Street" or "Vine Street" */
  due?: string | null /* "Delivery within 2 days of the auction end" (P-2) */
  lowest: Money | null
  bids: number
  myPrice: Money | null /* at the present quantity */
  leading: boolean
  myBid: BidState | null
  byPriceList: boolean /* its bid came from a price-list row (S-8.3) */
  overLimit: string | null /* P-4a: this auction would go above the new-supplier limit */
  record: string | null /* 8.2 */
  waiting:
    | string
    | null /* an open group that waits (7.2): "Waiting for more households. Bidding opens once the group is big enough for a trip, about 16 kg more."; shown in place of opensAt */
  trip: TripMate[] /* 7.2: the other Open and Auction groups of the same area, category and day that it lists too, biggest first; [] once ended */
}
/** One supplier can win all groups of a trip and bring them in one delivery, so small groups ride along. */
export interface TripMate {
  groupId: number
  product: Product
  quantity: Amount
  state: GroupState
}
export interface AuctionsPage {
  usage: {
    counted: number
    free: number
    fees: Money /* extra-win fees this month so far */
    areas: string[] /* areas of the month, 8.3 */
    text: string /* S-2.2 */
  } | null /* null: Pro or plans off */
  newSupplier: {
    category: Category
    limit: Money
    used: Money
    text: string /* "Limit while your record is short (…): your auctions and open orders in Fresh fruit and vegetables can be worth up to 300.00 together; now 120.00." */
  }[] /* [] when not a new supplier */
  debt: string | null /* 6.6: why it cannot bid, with the way to pay */
  coming: AuctionRow[]
  live: AuctionRow[]
  ended: AuctionRow[] /* last 7 days */
  text: string /* S-2.1 */
}
// The contract says `extends AuctionRow`; its `myBid` is a BidView here, so the row's `myBid` is left out.
export interface AuctionPage extends Omit<AuctionRow, 'myBid' | 'waiting'> {
  stateText: string /* "Bidding opens …", "No bids yet. / Lowest price 1.45 ₾ per kg. Ends …", "Ended at … Households pay until …" */
  history: { price: Money; at: Time; mine: boolean }[] /* newest first */
  ceilingText: string | null /* as GroupPrice.ceilingText (0.2); null while ceiling is null */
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
  totals: string | null /* while Open or Auction and Active: Texts.BidTotals */
  windows?: ServiceWindow[] | null /* a service bid: its visit windows in time order; goods null */
}
export interface BidForm {
  maxPrice: Money /* allowed now */
  minPrice: Money /* BidFloor */
  askAtOrBelow: Money /* the form asks P-4's confirmation at or below this price */
  commissionPercent: Percent
  rateText: string /* a sentence with the rate and the minimum commission (P-12): "Your commission here is 5 %, at least 0.15 per household order. It is fixed at your first bid …" */
  extraWinText: string | null /* 8.3 */
  days: Day[]
  door: Window | null /* own usual window, null: no door here */
  points: PickupPoint[]
  minimumMost: Amount /* P-8 at maxPrice */
  service: boolean /* windows instead of day, door and point */
  feeGuess: string | null /* P-21: "Payment fees about 0.41 (Ertad pays them)", information only */
}
export interface BidInput {
  price: Money
  steps: PriceStep[] /* 0 to 3 */
  minimum: Amount | null
  deliveryDay: Day
  door: Window | null
  pickupPointId: number | null
  windows: ServiceWindow[] | null /* a service: 1..3, each a day D − 2 to D, at most 4 h, 1..500 visits, not overlapping; minimum ≤ Σ visits; deliveryDay = the first window's day */
  confirmed: boolean /* P-4: the supplier said "Place it" to the question of confirmNeeded */
}
export interface BidPreview {
  priceNow: Money
  total: Money
  commission: Money
  payout: Money /* before a fee */
  fee: Money | null /* the extra-win fee when extraWinText is set, else null */
  removedSteps: PriceStep[]
  refusal: string | null /* the S-3.3 sentence the bid would get */
  confirm: string | null /* the P-4 question when it would be asked */
  extraWinText: string | null
  totals: string /* "61 kg pay automatically now: 85.40, commission 4.27, you get 81.13. At 110 kg, …" */
}
export interface PriceRowWindow {
  dayOffset: 0 | 1 | 2
  from: Clock
  to: Clock
  visits: number
}
export interface PriceRowInput {
  productId: number
  areaIds: number[] /* 1+, its areas */
  limit: Money
  door: boolean
  pickupPointId: number | null
  dayOffset: 0 | 1 | 2 /* D, D − 1, D − 2 */
  minimum: Amount | null
  on: boolean
  windows?: PriceRowWindow[] | null /* a service row (8.8): 1..3, the checks of BidInput.windows */
}
export interface PriceRow extends PriceRowInput {
  id: number
  product: Product
  areaNames: string[]
  doorWindow: Window | null /* its usual window */
  note: string | null /* why it did not bid last, 8.8 */
  live: {
    groupId: number
    areaName: string
    myPrice: Money | null
    lowest: Money | null
    leading: boolean
  }[]
}
export interface PriceListPage {
  rows: PriceRow[]
  products: Product[] /* of its categories */
  text: string /* S-8: how a row bids, that the limit is never shown */
  extraWinText: string | null /* 8.3, for the row form */
}
export interface HandoverDone {
  text: string /* "You confirmed potatoes 10 kg, onions 2 kg." */
  left: CodeHit | null /* the unticked orders, now a new drop with a new code the household has */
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
  total: Money | null /* null for a supplier that passed the order on: it gets nothing */
  commission: Money | null
  payout: Money | null
  deliveryDay: Day
  ways: Way[]
  acceptUntil: Time | null
  status: Status /* "Accepted automatically on Mon 21 Dec, 20:02." with automatic accept */
}
export interface SupplierOrderPage extends SupplierOrderRow {
  window: Window | null
  point: PickupPoint | null
  offerText: string | null /* takeover offer (S-4.1) */
  deliveries: DeliveryRow[] /* filled only for the current supplier_id once it accepted; [] for everyone else */
  can: {
    accept: boolean /* false after a pass-on for the winner */
    decline: boolean
    cannotDeliver: boolean
  }
  declineText: string /* missed or not */
  passedOn: {
    at: Time
    reason: PassOnReason
    text: string /* 8.4: what really happened */
  } | null
  waitingForPayout: boolean /* nothing left to deliver, as in the waitingForPayout list */
}
export interface DeliveryRow {
  orderId: number
  dropId: number | null
  amount: Amount
  way: Way
  flat?: string | null /* a captain drop: "flat 5"; household is then the captain's name */
  window?: ServiceWindow | null /* a visit */
  worker?: string | null
  workerUntil?: Time | null /* a visit without worker: AddressFrom(window day) */
  invoiceTo: string | null /* a business: "Issue your invoice to: Corner Cafe, ID 400000001" */
  statement: Statement | null
  paidFromAbroad?: boolean
  household: string | null /* current supplier, from Accepted */
  address: string | null /* door, from AddressFrom(day) until the report time ends (10), else null */
  phone: string | null
  addressFrom: Time | null /* before it: "Address and phone from Fri 25 Dec, 10:00" */
  state: OrderState
  status: Status /* with new_way: "Waiting until Tue 22 Dec, 23:00 for the household to keep door delivery." */
  delivered: Amount | null
  secondTryDay: Day | null
  can: {
    handover: boolean
    withoutCode: boolean /* from StartOf(delivery_day) */
    nobodyHome: boolean
    ready: boolean
    nameWorker?: boolean /* a visit still to come: name or change the worker (8.11) */
  } /* all false while new_way is set */
}
export interface DropList {
  day: Day
  days: Day[] /* days with open drops, and second-try days */
  drops: {
    dropId: number
    household: string
    way: Way
    window: Window | null
    point: PickupPoint | null
    address: string | null
    phone: string | null
    addressFrom: Time | null /* as DeliveryRow (10) */
    captain?: {
      building: string
      households: number
      quantity: Amount
      text: string /* "Captain: 14 Vine Street, 5 households, 41 kg"; household is then the captain's name */
    } | null
    orders: {
      orderId: number
      supplierOrderId: number
      product: Product
      amount: Amount
      state: OrderState
      secondTry: boolean /* NobodyHome, second_try_day = day */
      can: DeliveryRow['can']
      flat?: string | null
      invoiceTo: string | null
      paidFromAbroad?: boolean
      window?: ServiceWindow | null
      worker?: string | null /* as DeliveryRow */
    }[]
  }[]
}
export interface CodeHit {
  dropId: number
  household: string
  day: Day
  way: Way
  window: Window | null
  point: PickupPoint | null
  orders: {
    orderId: number
    product: Product
    amount: Amount
    state: OrderState
    flat?: string | null /* a captain code: "flat 5", grouped by flat for the large print */
  }[] /* the drop's orders not yet handed over; nothing ticked (S-4.3) */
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
  decision: string | null /* "Decided by the household's claim record: half refunded, 1.31" (never the count) */
  canAnswer: boolean
  canOfferPart: boolean /* not for non-delivery kinds */
  part: { quantity: Amount; refund: Money; until: Time } | null
  byTime: boolean /* accepted because this supplier did not answer in time (R-5) */
  /** Version 5.1, M-13.6: the captain's one "I was at home" for a drop is one row for all its flats (answering it answers every flat).
   * The neighbours were refunded by Ertad, so an accepted refund goes from the payout to Ertad; acceptText replaces the household refund sentence. */
  captainDrop?: { day: Day; flats: { orderId: number; flat: string; product: string; amount: Amount; unit: Unit; toErtad: Money }[]; acceptText: string } | null
}
export interface SupplierProblems {
  rows: SupplierProblem[]
  rule: string /* how a dispute is decided (R-6), without any household's count */
  lostText: string /* "Lost to 2 households. From 3 households, your disputes are refunded in full." */
}
export interface MoneyOrder {
  orderId: number
  supplierOrderId: number
  product: string
  day: Day
  taken: Money
  refunds: Money
  disputes: Money /* card disputes taken from this order before payout: taken − refunds − disputes − commission = payout */
  commission: Money | null
  payout: Money | null
  state: 'waiting' | 'held' | 'paid' | 'refunded' | 'failed'
  until: Time | null /* waiting: report_until; held: answer_until or decide_until; failed: next_try_at of the payout, null after the last try */
  paidAt: Time | null
  held: string | null /* held only: why the payout waits and until when */
  early?: { amount: Money; fee: Money; rest: Money | null; settledAt: Time | null; text: string } | null /* 8.15 */
  earlyText?: string | null /* 8.15: why this order is not paid early */
  note?: string | null /* why the payout is lower than taken − refunds − disputes − commission (M-13.6): "7.20 to Ertad: the building's captain was at home, …" */
}
export interface SupplierMoney {
  from: Day
  to: Day
  totals: {
    taken: Money
    refunds: Money
    commission: Money
    payout: Money
    fees: Money /* extra-win fees charged in these days + early-payout fees of these orders; taken from payouts, outside the sum */
    disputes: Money /* card disputes taken from these orders before their payout; one charged after a payout is under `owed` */
    waiting: Money /* sum of coming payouts, whatever days */
    /* v5.1: taken − refunds − disputes of the orders not paid out yet, so taken − refunds − disputes − notPaidOut − paidEarly − back − commission = payout */
    notPaidOut: Money
    back: Money /* v5.1: of the orders paid out, the captain-miss amounts that went to Ertad (PayoutFlow 8.10; the row's note) */
    paidEarly: Money /* v5.1: early lines (8.15) already sent for orders that settle at their report time; taken out of notPaidOut */
  }
  orders: MoneyOrder[]
  payoutFailed: string | null /* S-6: "Payout failed: connect your payout account again. We try again by ourselves on Tue 29 Dec, 18:25." */
  plan: Plan
  plansOn: boolean
  pro: { fee: Money; paidUntil: Time; renews: boolean } | null
  proFee: Money
  charges: { at: Time; amount: Money; state: PaymentState }[] /* the Pro charges */
  card: { savedAt: Time } | null
  coming: {
    at: Time | null /* the 20:00 it is due; null: "when the problem ends" or while handed over without code */
    amount: Money
    orders: MoneyOrder[]
    text: string /* only when: "Tue 5 Jan, 20:00"; the amount and the orders are beside it */
  }[] /* nearest first, whatever from/to say */
  payouts: { at: Time; supplier: Money; orders: number; covered: Money; state: PaymentState }[] /* in from..to, newest first */
  paidDays?: { day: Day; total: Money /* what that payout sent */
    orders: MoneyOrder[] /* paid out, paid early or settled in it */
    early: Money /* of total, early lines (P-22) */
    covered: Money /* what it covered of what was owed */
  }[] /* G-14: the payouts sent in from..to, one per day, newest first (version 5.1) */
  paidOut?: MoneyOrder[] /* v3: the orders paid out in from..to; v5 sends paidDays instead */
  paidOutTotal: Money
  next?: { at: Time; amount: Money; text: string /* "Next payout: tonight 20:00, 81.13 ₾" */ } | null /* the first of coming */
  early?: {
    on: boolean
    allowed: boolean
    why: string | null /* what is missing: "3 more done orders", "a lost dispute on 2 Dec" */
    feePercent: Percent
    text: string /* P-22 */
  }
  owed: { at: Time; kind: ChargeKind; amount: Money; covered: Money; text: string /* "Card dispute, Potatoes, Sat 26 Dec: −9.96" */ }[] /* open ones and those of from..to */
  debt: { chargeId: number; amount: Money; since: Time; text: string /* "Pay 9.96 now" */ } | null /* a CardDispute or EarlySettle debt older than 30 days (6.6) */
  proCompare: string | null /* on Free: "Last 30 days on Pro: 49.00 for the plan, 21.00 less in fees and 15.60 less commission." */
  proCharging: boolean
}
export interface SupplierOwnProfile extends SupplierProfileInput {
  companyCode: string
  email: string
  payoutConnected: boolean
  plan: Plan
  daysToCheck: number[] /* ids of points whose open days were converted ("Check your open days") */
  recoveryCodeAt: Time | null
  rates: { category: Category; commissionPercent: Percent }[] /* its categories at its present plan (P-12, S-7.1); empty while commission is off */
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
  lostTo: number /* households it lost disputes to in 90 days (R-6) */
  debt: string | null
  thresholds: string[]
  warning: string | null
  suspended: { reason: string; until: Time; byAdmin: boolean; lifts: string } | null
}

// 15.2 Forecast (S-10)
export interface ForecastWeek {
  week: Day /* its Monday */
  low: Amount | null
  high: Amount | null
  subscriptions: number
  inGroup: boolean /* wishes already in a coming or live group of that week: demand that is there, not a guess from past rounds */
  text: string /* "40–55 kg, from 9 subscriptions"; Free: "up to 55 kg for deliveries from Mon 14 Dec" */
}
export interface Forecast {
  rows: {
    product: Product
    areaName: string
    place: string | null /* a service: "14 Vine Street" or "Vine Street" (G-18 as public pages) */
    weeks: ForecastWeek[]
  }[]
  pro: boolean
  upsell: string | null /* Free: "Pro shows 4 weeks with a range" */
  note: string /* "From subscriptions and the last 4 rounds. Households can still change them." */
}

// ---- 16 Admin (version 5; written by the supplier and admin developer) ----

export type OverviewKey =
  | 'householdsWithOrder'
  | 'groupsOrdered'
  | 'groupsStopped'
  | 'bidsPerAuction'
  | 'priceListBidsPerAuction'
  | 'suppliersActive'
  | 'suppliersSuspended'
  | 'taken'
  | 'stillHeld'
  | 'refunded'
  | 'paidOut'
  | 'cardDisputes'
  | 'debtsOwed'
  | 'operationsPerOrder'
  | 'saved'
  | 'payers'
  | 'captains'
  | 'businesses'
  | 'receiptsCounted'
  | 'earlyPayouts'
export interface Overview {
  from: Day
  to: Day
  numbers: { key: OverviewKey; label: string; value: number; unit: 'number' | 'money'; how: string }[]
  stops: { reason: StopReason; count: number }[]
  stopsByWeek: { week: Day /* Monday */; reason: StopReason; count: number }[] /* decision 5: which week stops groups and why */
  revenue: {
    commission: Money
    extraWinFees: Money
    earlyFees?: Money
    plans: Money
    plusFees: Money
    plusReturns: Money /* <= 0 */
    disputesReversed: Money /* <= 0 */
    captainRefunds?: Money /* <= 0, M-13.6: captain misses and captain-drop card disputes, paid by Ertad */
    captainPlus?: Money /* <= 0, M-13.4: Plus fees not charged for free captain periods */
    total: Money
    how: string
  }
  providerFees?: {
    guess: Money
    afterFees: Money /* revenue.total − guess */
    perOrder: Money /* per order paid out: commission − Plus return − its guessed fees, on average */
    byCategory: { category: string; name: string; orders: number; commission: Money; guess: Money; afterFees: Money }[] /* largest commission first */
    how: string /* P-21: "A guess at 2 % per take and 0.30 per payout; the test provider charges nothing." */
  }
  ertadOwes?: Money /* > 0 when Ertad's provider balance is below 0 ("Owed by Ertad", 6.2) */
}
export interface Case {
  kind: CaseKind
  id: number /* of the problem, request, wish, group, product, payment, message or job */
  at: Time
  title: string
  text: string
  refundsBy: Time | null /* when the case answers itself if the admin does nothing; null: it needs the admin */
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
    part: Amount | null /* a declined part: the decision is never below it */
    byRule: string /* what AutoDecide gives at refundsBy */
    captainDrop: boolean /* version 5.2: a captain's "I was at home" for a whole drop: for the captain (every flat in full) or for the supplier, never in part */
    unit: Unit | null /* version 5.2: of quantity and part; null for a captain drop (its products have different units) */
  } | null
  wish: { freeText: string; freeAmount: string | null; household: string; areaName: string } | null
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
  bids: { groupId: number; product: string; areaName: string; day: Day; state: BidState; price: Money; at: Time }[] /* last 50 */
  orders: SupplierOrderRow[] /* last 50 */
  history: { at: Time; text: string }[]
}
export interface CategoryInput {
  key: Category | null /* P only, made from name when null */
  name: string
  kind: CategoryKind
  drawing: Drawing
  commissionPercent: Percent
  newSupplierLimit: Money
  minCommission: Money
  longLead: boolean /* closes closeDaysBeforeLongLead days before D */
  groupsBy: GroupsBy /* service only; goods: area */
}
export interface CategoryRow extends CategoryInput {
  key: Category
  products: number
  lowest: Percent | null /* lowest rate the Plus rule allows while Plus is on: plusReturnPercent + proReduction + feeTakePercent */
}
export interface SeasonInput {
  name: string
  rule: SeasonRule
  from: string /* "MM-DD" (fixed) or days from Easter, e.g. "-14" */
  to: string
  productIds: number[]
}
export interface SeasonRow extends SeasonInput {
  id: number
  thisYear: { from: Day; to: Day }
  next?: { from: Day; to: Day } | null /* v5.1: open → the dates running now; closed → the next dates it opens */
  open: boolean
  waitingWishes: number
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
  tries: number /* of the chain, 1 and up */
  nextTryAt: Time | null /* next automatic try (R-8), or next call while pending */
  provider: string /* "Test provider" */
  payoutDay: Day | null
  canDispute: boolean /* a take of an order with no open dispute */
  disputeId: number | null /* an Open dispute of its order: the decide buttons */
  disputeCaptain?: boolean /* R-10: disputeId is a captain-drop dispute decided for the supplier at once; only "Decide for the household (test)" */
}
export interface PaymentsPage {
  rows: PaymentRow[]
  held: { supplierId: number; supplierName: string; ours: Money /* Ertad's books */; provider: Money /* TestProvider.Balance */ }[]
  ertadOwes?: Money /* > 0: Ertad's balance is below 0, "Owed by Ertad" */
  day?: {
    day: Day
    payouts: { supplierName: string; supplier: Money; ertad: Money /* may be < 0 with early settlement */; returns: Money; early: Money }[]
  } | null
  ertad: Money /* Ertad's balance in the provider's book (may be below 0 in version 5) */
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
  unit: Unit /* visit for a service */
  smallest: Amount
  most: Amount
  accept: string
  active: boolean
  drawing?: Drawing | null /* null: the category's */
  seasonId?: number | null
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
export interface AdminHousehold {
  name: string
  kind: HouseholdKind
  areaName: string
  linked: string[] /* Records.Linked: other households and suppliers sharing a card fingerprint or address key, Y-9 */
  claims: number
  payer: string | null
  captain: boolean
  captainText: string | null /* version 5.2, null for a household never captain: "Captain of 14 Vine Street since Mon 19 Oct. Captain claims in 90 days: 0." or "… until Wed 23 Dec: ended by rule, … can start again on Tue 23 Mar." */
}
