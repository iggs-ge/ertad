namespace Ertad.Data;

// Stored as text with these names, sent as camelCase (TECHNICAL.md 7 and 12.3).

public enum Role { Member, Payer, Supplier, Admin }
/// <summary>The keys of the seeded categories (A-4). Categories are data (`categories`); keys are camelCase as in the JSON.</summary>
public static class Categories
{
    public const string FoodBasics = "foodBasics", FreshProduce = "freshProduce", DairyBreakfast = "dairyBreakfast", Cleaning = "cleaning", Baby = "baby", Pets = "pets",
        HomeElectronics = "homeElectronics", HomeServices = "homeServices", FuelWater = "fuelWater", FeastsSchool = "feastsSchool";
    /// <summary>G-17: the drawings a category or product may have; "letter" is the neutral tile.</summary>
    public static readonly string[] Drawings = ["grains", "rootVeg", "fruit", "honey", "dairy", "eggs", "cleaning", "baby", "pets", "electronics", "fuel", "water", "feast", "school", "service", "letter"];
}
public enum CategoryKind { Goods, Service }
public enum GroupsBy { Area, Building, Street }
public enum HouseholdKind { Home, Business }
public enum HandOn { Code, NoCode }
public enum PayerLinkState { Invited, Active, Ended }
public enum LinkSide { Payer, Household }
public enum CaptainEnd { Stopped, Claims, NoCodes, Misses }
public enum SeasonRule { Fixed, Easter }
public enum DisputeKind { Fraud, NotReceived }
/// <summary>M3: cubic metres (firewood, PRODUCT 13).</summary>
public enum Unit { Kg, L, Pack, Piece, Visit, M3 }
public enum Rhythm { Weekly, Every2Weeks, Every4Weeks }
public enum HowOften { Once, Weekly, Every2Weeks, Every4Weeks }
public enum BasketFor { Everyone, Baby, Pets, Cleaning, DairyBreakfast, FreshProduce }
/// <summary>Captain: door delivery to the building's captain (M-13.2); Visit: a service window (S-9).</summary>
public enum Way { Door, Pickup, Captain, Visit }
public enum WishState { Waiting, InGroup, Asked, Yes, No, Ordered, Received, Ended }
public enum WishEnd { Cancelled, LeftGroup, SaidNo, NoAnswer, GroupStopped, DatePassed, CannotGet, Refunded, NotCollected, Skipped, MovedArea, SeasonOver }
public enum GroupState { Open, Auction, Answering, Ordered, Done, Stopped }
public enum StopReason { NoSupplier, NoPriceLimit, NoWishes, NoValidBid, NobodyPaid, BelowMinimum, SupplierFailed, TooLate, TooSmall }
public enum WaitingFor { NoSupplier, NoPriceLimit, MoreHouseholds }
public enum BidState { Active, Won, Lost, Offered, TookOver, Declined, Removed }
public enum SupplierOrderState { WaitingToAccept, Accepted, Delivering, Done, Cancelled }
public enum PassOnReason { Declined, NoAnswer, Suspended, CannotDeliver }
public enum OrderState { Held, Released, Ordered, ReadyForPickup, HandedOver, NobodyHome, Confirmed, NotCollected, PaidOut, Refunded }
public enum RefundReason { ShortHandover, Problem, NotDelivered, NoSupplier, CancelledAfterTakeover, WayNotKept, BelowMinimum, TooLate, CaptainMiss }
/// <summary>What the household reads of one refund (TECHNICAL.md 6.3, R-8).</summary>
public enum RefundState { Done, OnItsWay, Delayed }
public enum ProblemKind { Missing, Damaged, Wrong, BadQuality, DidNotGet, WasAtHome, GoodsNotThere, NoOneCame, NotFinished, DoneBadly }
public enum ProblemState { Open, PartOffered, Accepted, Disputed, Decided }
/// <summary>Who or which rule decided a disputed problem (R-6, R-9).</summary>
public enum DecidedBy { Admin, ClaimRecord, SupplierRecord, CardDispute, Captain }
public enum ConfirmedBy { Code, GotIt, Time, AfterClaim, Captain }
/// <summary>Where a highest price came from (P-3, M-3.9, M-6.7).</summary>
public enum LimitFrom { Typed, ShopPrice, LastPrice }
public enum Weekday { Mon, Tue, Wed, Thu, Fri, Sat, Sun }
public enum SubscriptionState { Active, Paused, Cancelled }
public enum SupplierState { Active, Suspended }
public enum RecordKind { Missed, Late }
public enum WarnedFor { Missed, Late, Rating }
public enum Plan { Free, Pro }
public enum PeriodKind { Pro, Plus }
public enum PeriodState { Active, Ended, Failed }
/// <summary>PlusReturn: only rows from before cycle 5 (history; the Plus return is now a part of the daily payout).</summary>
public enum PaymentKind { Hold, Release, Take, Move, Refund, PlusReturn, Payout, Charge, Answer }
public enum PaymentState { Pending, Succeeded, Failed }
public enum ChargeKind { ExtraWinFee, CardDispute, DisputeReturned, EarlySettle }
public enum DisputeState { Open, ForHousehold, ForSupplier }
public enum CheckoutPurpose { Pay, SaveCard, Pro, PayoutAccount, Debt, PayerCard }
public enum CheckoutState { Open, Approved, Declined, Expired }
public enum MethodKind { Card, PayoutAccount }
public enum MessageState { Waiting, Sent, Failed, NotSent }
public enum ActorKind { Member, Payer, Supplier, Admin, Time }
public enum Tone { Neutral, Good, Warn, Bad }
public enum CaseKind { DisputedProblem, PasswordRequest, FreeText, NoSupplier, NoPriceLimit, OldShopPrice, FailedPayment, Mismatch, FailedEmail, SystemError, ReceiptsOff, NoReferencePrice }
public enum NotificationKind
{
    // member
    AuctionOpened, PayNeeded, YesForYou, PayReminder, Paid, Ordered, SupplierChanged, NotOrdered, Refunded, Tomorrow, ReadyForPickup, HandedOverWithoutCode,
    NobodyHome, NotCollected, ProblemAnswered, PaidOut, SubscriptionSoon, WishEnding, FreeTextAnswered, PlusCharged, PlusFailed,
    SupplierGaveUp, LastDayToCollect, RefundDelayed, PlusReview, CodeUsed, PartOffered, DisputeDecided,
    // member, version 5
    PayerInvited, PayerAdded, PayerEnded, WithCaptain, HandedOn, CaptainNotHome, CaptainEnded, FreePlus, HandOnAgain, CaptainRecord, WorkerNamed, SeasonOver,
    // payer
    PayerMonth,
    // supplier
    AuctionsOpened, Outbid, AuctionWon, AuctionLost, OrderToAccept, TakeoverOffered, DeliveryTomorrow, ProblemReported, ProblemDecided, SupplierPaid,
    RecordWarning, Suspended, Lifted, PlanCharged, PlanFailed,
    AcceptedAutomatically, AuctionsForYou, PayoutFailed, PriceListBid, CardDispute,
}
/// <summary>The planned answer of a seeded household (product 13, D-3).</summary>
public enum DemoAnswer { Pay, No, None }
