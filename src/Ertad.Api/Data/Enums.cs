namespace Ertad.Data;

// Stored as text with these names, sent as camelCase (TECHNICAL.md 7 and 12.3).

public enum Role { Member, Supplier, Admin }
public enum Category { FoodBasics, FreshProduce, DairyBreakfast, Cleaning, Baby, Pets, HomeElectronics }
public enum Unit { Kg, L, Pack, Piece }
public enum Rhythm { Weekly, Every2Weeks, Every4Weeks }
public enum HowOften { Once, Weekly, Every2Weeks, Every4Weeks }
public enum BasketFor { Everyone, Baby, Pets, Cleaning, DairyBreakfast, FreshProduce }
public enum Way { Door, Pickup }
public enum WishState { Waiting, InGroup, Asked, Yes, No, Ordered, Received, Ended }
public enum WishEnd { Cancelled, LeftGroup, SaidNo, NoAnswer, GroupStopped, DatePassed, CannotGet, Refunded, NotCollected, Skipped, MovedArea }
public enum GroupState { Open, Auction, Answering, Ordered, Done, Stopped }
public enum StopReason { NoSupplier, NoPriceLimit, NoWishes, NoValidBid, NobodyPaid, BelowMinimum, SupplierFailed, TooLate }
public enum WaitingFor { NoSupplier, NoPriceLimit }
public enum BidState { Active, Won, Lost, Offered, TookOver, Declined, Removed }
public enum SupplierOrderState { WaitingToAccept, Accepted, Delivering, Done, Cancelled }
public enum PassOnReason { Declined, NoAnswer, Suspended }
public enum OrderState { Held, Released, Ordered, ReadyForPickup, HandedOver, NobodyHome, Confirmed, NotCollected, PaidOut, Refunded }
public enum RefundReason { ShortHandover, Problem, NotDelivered, SupplierCancelled, NoSupplier, CancelledAfterTakeover, BelowMinimum, TooLate }
public enum ProblemKind { Missing, Damaged, Wrong, BadQuality, DidNotGet, WasAtHome, GoodsNotThere }
public enum ProblemState { Open, Accepted, Disputed, Decided }
public enum SubscriptionState { Active, Paused, Cancelled }
public enum SupplierState { Active, Suspended }
public enum RecordKind { Missed, Late }
public enum WarnedFor { Missed, Late, Rating }
public enum Plan { Free, Pro }
public enum PeriodKind { Pro, Plus }
public enum PeriodState { Active, Ended, Failed }
public enum PaymentKind { Hold, Release, Take, Refund, PlusReturn, Payout, Charge }
public enum PaymentState { Succeeded, Failed }
public enum CheckoutPurpose { Pay, SaveCard, Pro, PayoutAccount }
public enum CheckoutState { Open, Approved, Declined, Expired }
public enum MethodKind { Card, PayoutAccount }
public enum MessageState { Waiting, Sent, Failed, NotSent }
public enum ActorKind { Member, Supplier, Admin, Time }
public enum Tone { Neutral, Good, Warn, Bad }
public enum CaseKind { DisputedProblem, PasswordRequest, FreeText, NoSupplier, NoPriceLimit, OldShopPrice, FailedPayment, FailedEmail, SystemError }
public enum NotificationKind
{
    // member
    AuctionOpened, PayNeeded, YesForYou, PayReminder, Paid, Ordered, SupplierChanged, NotOrdered, Refunded, Tomorrow, ReadyForPickup, HandedOverWithoutCode,
    NobodyHome, NotCollected, ProblemAnswered, PaidOut, SubscriptionSoon, WishEnding, FreeTextAnswered, PlusCharged, PlusFailed,
    // supplier
    AuctionsOpened, Outbid, AuctionWon, AuctionLost, OrderToAccept, TakeoverOffered, DeliveryTomorrow, ProblemReported, ProblemDecided, SupplierPaid,
    RecordWarning, Suspended, Lifted, PlanCharged, PlanFailed,
}
/// <summary>The planned answer of a seeded household (product 13, D-3).</summary>
public enum DemoAnswer { Pay, No, None }
