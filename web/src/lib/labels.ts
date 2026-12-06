import type {
  BidState,
  CaseKind,
  Category,
  CheckoutState,
  GroupState,
  HowOften,
  OrderState,
  PassOnReason,
  PaymentKind,
  Plan,
  ProblemKind,
  ProblemState,
  RefundReason,
  StopReason,
  SubscriptionState,
  SupplierOrderState,
  SupplierState,
  Tone,
  Way,
} from '../api/types'

// One word for each thing, as in PRODUCT.md 1 and 7. Whole sentences with numbers and deadlines come from the server.

export const CATEGORIES: Category[] = ['foodBasics', 'freshProduce', 'dairyBreakfast', 'cleaning', 'baby', 'pets', 'homeElectronics']

export const categoryName: Record<Category, string> = {
  foodBasics: 'Food basics',
  freshProduce: 'Fresh fruit and vegetables',
  dairyBreakfast: 'Dairy and breakfast',
  cleaning: 'Cleaning',
  baby: 'Baby',
  pets: 'Pets',
  homeElectronics: 'Home and electronics',
}

export const howOftenName: Record<HowOften, string> = {
  once: 'Once',
  weekly: 'Every week',
  every2Weeks: 'Every 2 weeks',
  every4Weeks: 'Every 4 weeks',
}

export const wayName: Record<Way, string> = {
  door: 'To the door',
  pickup: 'Pickup',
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
  delivering: { label: 'Delivering', tone: 'good' },
  done: { label: 'Done', tone: 'good' },
  cancelled: { label: 'Cancelled', tone: 'bad' },
}

/** An Accepted or Delivering order with nothing left to deliver (`waitingForPayout`), tagged so on the supplier pages. */
export const deliveredState: StateLabel = {
  label: 'Delivered',
  tone: 'neutral',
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
}

export const refundReason: Record<RefundReason, string> = {
  shortHandover: 'Less was handed over',
  problem: 'Problem',
  notDelivered: 'Not delivered',
  supplierCancelled: 'The supplier cancelled',
  noSupplier: 'No supplier took the order',
  cancelledAfterTakeover: 'You cancelled after the supplier changed',
  belowMinimum: 'Below the supplier’s minimum',
  tooLate: 'Too late to deliver',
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
}

export const paymentKind: Record<PaymentKind, string> = {
  hold: 'Hold',
  release: 'Release',
  take: 'Take',
  refund: 'Refund',
  plusReturn: 'Plus return',
  payout: 'Payout',
  charge: 'Charge',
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
  failedEmail: 'Failed email',
  systemError: 'Error of the system',
}

export const passOnReason: Record<PassOnReason, string> = {
  declined: 'Declined',
  noAnswer: 'Did not answer in time',
  suspended: 'Suspended',
}

/** What counts as missed and as late (PRODUCT.md 7.8), shown beside the thresholds (S-1.3, S-7.3). */
export const missedAndLate = [
  'An order counts as missed if it was passed on to the next bid because you declined it or did not accept it in time, if you cancelled it, or if one of its households’ orders was not delivered.',
  'It counts as late if at least one of its households’ orders was delivered late and it is not missed.',
]
