import type {
  BidState,
  CaseKind,
  Category,
  CategoryInfo,
  ChargeKind,
  CheckoutPurpose,
  CheckoutState,
  ConfirmedBy,
  DecidedBy,
  DisputeState,
  GroupState,
  HowOften,
  LimitFrom,
  OrderState,
  PassOnReason,
  PaymentKind,
  PaymentState,
  Plan,
  ProblemKind,
  ProblemState,
  RefundReason,
  RefundState,
  StopReason,
  SubscriptionState,
  SupplierOrderState,
  SupplierState,
  Tone,
  Way,
  Weekday,
} from '../api/types'

// One word for each thing, as in PRODUCT.md 1 and 7. Whole sentences with numbers and deadlines come from the server.

/**
 * Version 5: categories are data (A-4) and `Session.categories` is the source of names, kinds and drawings; use `categoryNameIn`.
 * These are the seeded keys and names, kept only for places without a session (tests, the kit) and as the fallback for an unknown key.
 */
export const CATEGORIES: Category[] = ['foodBasics', 'freshProduce', 'dairyBreakfast', 'cleaning', 'baby', 'pets', 'homeElectronics', 'homeServices', 'fuelWater', 'feastsSchool']

export const categoryName: Record<Category, string> = {
  foodBasics: 'Food basics',
  freshProduce: 'Fresh fruit and vegetables',
  dairyBreakfast: 'Dairy and breakfast',
  cleaning: 'Cleaning',
  baby: 'Baby',
  pets: 'Pets',
  homeElectronics: 'Home and electronics',
  homeServices: 'Home services',
  fuelWater: 'Fuel and water',
  feastsSchool: 'Feasts and school',
}

/** The name of a category from the session's list; an unknown key shows as itself rather than a wrong name. */
export const categoryNameIn = (categories: CategoryInfo[], key: Category) => categories.find((x) => x.key === key)?.name ?? categoryName[key] ?? key

export const howOftenName: Record<HowOften, string> = {
  once: 'Once',
  weekly: 'Every week',
  every2Weeks: 'Every 2 weeks',
  every4Weeks: 'Every 4 weeks',
}

export const wayName: Record<Way, string> = {
  door: 'To the door',
  pickup: 'Pickup',
  captain: 'From my building’s captain',
  visit: 'A visit at home',
}

/** The supplier's words for a way: a captain drop is one stop at the captain's door (M-13), not "my" captain. */
export const supplierWayName: Record<Way, string> = {
  ...wayName,
  captain: 'To the captain’s door',
}

export const planName: Record<Plan, string> = { free: 'Free', pro: 'Pro' }

interface StateLabel {
  label: string
  tone: Tone
}

/** The server's sentence already starts with the state ("Done.", "Ready for pickup. Collect by …"): a tag beside it would say it twice. */
export const repeats = (state: StateLabel, text: string) => text.toLowerCase().startsWith(state.label.toLowerCase())

/** For lists. Members read the sentence `stateText`. */
export const groupState: Record<GroupState, StateLabel> = {
  open: { label: 'Open', tone: 'neutral' },
  auction: { label: 'Auction', tone: 'neutral' },
  answering: { label: 'Paying', tone: 'neutral' },
  ordered: { label: 'Ordered', tone: 'good' },
  done: { label: 'Done', tone: 'good' },
  stopped: { label: 'Stopped', tone: 'bad' },
}

export const orderState: Record<OrderState, StateLabel> = {
  held: { label: 'Held', tone: 'neutral' },
  released: { label: 'Let go', tone: 'neutral' },
  ordered: { label: 'Ordered', tone: 'neutral' },
  readyForPickup: { label: 'Ready for pickup', tone: 'good' },
  handedOver: { label: 'Handed over', tone: 'warn' },
  nobodyHome: { label: 'Nobody at home', tone: 'warn' },
  confirmed: { label: 'Confirmed', tone: 'good' },
  notCollected: { label: 'Not collected', tone: 'bad' },
  paidOut: { label: 'Done', tone: 'good' },
  refunded: { label: 'Refunded', tone: 'neutral' },
}

/** A visit (S-9) in the words of the server's visit texts: the worker arrived, the work is done, nobody at home twice ("Nobody at home twice.", 8.11). */
const visitState: Partial<Record<OrderState, StateLabel>> = {
  handedOver: { label: 'Arrived', tone: 'warn' },
  confirmed: { label: 'Done', tone: 'good' },
  // Not "Missed": on the supplier's row that read as a missed mark against it, while nobody at home is the household's side (R-7).
  notCollected: { label: 'Nobody home twice', tone: 'warn' }, // as Nobody at home and the server's row status: not 'bad'
}
export const orderLabel = (state: OrderState, visit: boolean) => (visit && visitState[state]) || orderState[state]

export const bidState: Record<BidState, StateLabel> = {
  active: { label: 'Active', tone: 'neutral' },
  won: { label: 'Won', tone: 'good' },
  lost: { label: 'Lost', tone: 'neutral' },
  offered: { label: 'Offered the order', tone: 'warn' },
  tookOver: { label: 'Took over', tone: 'good' },
  declined: { label: 'Declined', tone: 'neutral' },
  removed: { label: 'Removed', tone: 'bad' },
}

export const supplierOrderState: Record<SupplierOrderState, StateLabel> = {
  waitingToAccept: { label: 'Waiting to accept', tone: 'warn' },
  accepted: { label: 'Accepted', tone: 'good' },
  delivering: { label: 'Delivering', tone: 'neutral' }, // still under way: the clock, never the check of a finished state
  done: { label: 'Done', tone: 'good' },
  cancelled: { label: 'Cancelled', tone: 'bad' },
}

/** An Accepted or Delivering order with nothing left to deliver (`waitingForPayout`), tagged so on its order page; the clock means waiting. */
export const deliveredState: StateLabel = {
  label: 'Waiting for payout',
  tone: 'neutral',
}

/** An order this supplier gave up (declined, no answer, "I cannot deliver"): the server keeps it WaitingToAccept for the next bids. */
export const passedOnState: StateLabel = {
  label: 'Passed on',
  tone: 'warn',
}

export const supplierState: Record<SupplierState, StateLabel> = {
  active: { label: 'Active', tone: 'good' },
  suspended: { label: 'Suspended', tone: 'bad' },
}

export const subscriptionState: Record<SubscriptionState, StateLabel> = {
  active: { label: 'Active', tone: 'good' },
  paused: { label: 'Paused', tone: 'warn' },
  cancelled: { label: 'Cancelled', tone: 'neutral' },
}

export const problemState: Record<ProblemState, StateLabel> = {
  open: { label: 'Waiting for the supplier', tone: 'warn' },
  partOffered: { label: 'Part offered', tone: 'warn' },
  accepted: { label: 'Accepted', tone: 'good' },
  disputed: { label: 'Disputed', tone: 'warn' },
  decided: { label: 'Decided', tone: 'neutral' },
}

export const problemKind: Record<ProblemKind, string> = {
  missing: 'Something is missing',
  damaged: 'Damaged',
  wrong: 'Wrong product',
  badQuality: 'Bad quality',
  didNotGet: 'I did not get it',
  wasAtHome: 'I was at home',
  goodsNotThere: 'The goods were not there',
  noOneCame: 'No one came',
  notFinished: 'The work is not finished',
  doneBadly: 'The work was done badly',
}

export const refundReason: Record<RefundReason, string> = {
  shortHandover: 'Less was handed over',
  problem: 'Problem',
  notDelivered: 'Not delivered',
  noSupplier: 'No supplier took the order',
  cancelledAfterTakeover: 'You cancelled after the supplier changed',
  wayNotKept: 'The delivery way changed, and you did not keep it', // P-14: a new supplier's other way, or the captain's role ended (M-13.5)
  belowMinimum: 'Below the supplier’s minimum',
  tooLate: 'Too late to deliver',
  captainMiss: 'The captain was not at home twice',
}

/** R-8: only a refund the provider has not done yet gets a tag; the server's sentence says the rest. */
export const refundState: Record<RefundState, StateLabel> = {
  done: { label: 'Refunded', tone: 'good' },
  onItsWay: { label: 'Refund on its way', tone: 'neutral' },
  delayed: { label: 'Refund delayed', tone: 'warn' },
}

export const stopReason: Record<StopReason, string> = {
  noSupplier: 'No supplier',
  noPriceLimit: 'No highest price',
  noWishes: 'No wish left',
  noValidBid: 'No valid bid',
  nobodyPaid: 'Nobody paid',
  belowMinimum: 'Below the supplier’s minimum',
  supplierFailed: 'Supplier failed',
  tooLate: 'Too late',
  tooSmall: 'Too few households',
}

export const paymentKind: Record<PaymentKind, string> = {
  hold: 'Hold',
  release: 'Release',
  take: 'Take',
  move: 'Move',
  refund: 'Refund',
  plusReturn: 'Plus return',
  payout: 'Payout',
  charge: 'Charge',
  answer: 'Card dispute answer',
}

export const paymentState: Record<PaymentState, StateLabel> = {
  pending: { label: 'Pending', tone: 'neutral' },
  succeeded: { label: 'Succeeded', tone: 'good' },
  failed: { label: 'Failed', tone: 'bad' },
}

export const chargeKind: Record<ChargeKind, string> = {
  extraWinFee: 'Extra-win fee',
  cardDispute: 'Card dispute',
  disputeReturned: 'Card dispute returned',
  earlySettle: 'Early payout settled',
}

export const disputeState: Record<DisputeState, StateLabel> = {
  open: { label: 'Card dispute open', tone: 'warn' },
  forHousehold: { label: 'Decided for the household', tone: 'neutral' },
  forSupplier: { label: 'Decided for the supplier', tone: 'neutral' },
}

export const limitFrom: Record<LimitFrom, string> = {
  typed: 'Typed',
  shopPrice: 'Shop price',
  lastPrice: 'Last price',
}

export const confirmedBy: Record<ConfirmedBy, string> = {
  code: 'By the code',
  gotIt: '“Yes, I got it”',
  time: 'By time',
  afterClaim: 'After a claim',
  captain: 'By the captain’s code',
}

export const decidedBy: Record<DecidedBy, string> = {
  admin: 'By Ertad',
  claimRecord: 'By the claim record',
  supplierRecord: 'By the supplier’s record',
  cardDispute: 'By a card dispute',
  captain: 'A captain claim',
}

export const weekdayName: Record<Weekday, string> = {
  mon: 'Mon',
  tue: 'Tue',
  wed: 'Wed',
  thu: 'Thu',
  fri: 'Fri',
  sat: 'Sat',
  sun: 'Sun',
}

/** What a test checkout is for (14.4), shown on the test provider's page. */
export const checkoutPurpose: Record<CheckoutPurpose, string> = {
  pay: 'Payment',
  saveCard: 'Save a test card',
  pro: 'Pro plan',
  payoutAccount: 'Payout account',
  debt: 'Pay what you owe',
  payerCard: 'Save a card for paying from abroad',
}

export const checkoutState: Record<CheckoutState, StateLabel> = {
  open: { label: 'Open', tone: 'neutral' },
  approved: { label: 'Approved', tone: 'good' },
  declined: { label: 'Declined', tone: 'bad' },
  expired: { label: 'Expired', tone: 'neutral' },
}

export const caseKind: Record<CaseKind, string> = {
  disputedProblem: 'Disputed problem',
  passwordRequest: 'New password',
  freeText: 'Free text wish',
  noSupplier: 'No supplier',
  noPriceLimit: 'No highest price',
  oldShopPrice: 'Old shop price',
  failedPayment: 'Failed payment',
  mismatch: 'Provider mismatch',
  failedEmail: 'Failed email',
  systemError: 'Error of the system',
  receiptsOff: 'Receipt prices far from the shop price',
  noReferencePrice: 'No reference price',
}

export const passOnReason: Record<PassOnReason, string> = {
  declined: 'Declined',
  noAnswer: 'Did not answer in time',
  suspended: 'Suspended',
  cannotDeliver: 'Could not deliver',
}
