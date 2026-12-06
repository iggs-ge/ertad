using Ertad.Domain;

namespace Ertad.Data;

// The tables of TECHNICAL.md chapter 7. Only the classes in Flow/ change a State.

public abstract class Row
{
    public DateTimeOffset CreatedAt { get; set; }
}

public abstract class IdRow : Row
{
    public int Id { get; set; }
}

public class Settings : IdRow
{
    public Rules Rules { get; set; } = Rules.Default;
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public long ClockOffsetSeconds { get; set; }
    public bool IsDemo { get; set; }
    public DateOnly? SeededOn { get; set; }
    public DateTimeOffset? LastTickAt { get; set; }
}

public class CategoryRate : Row
{
    public Category Key { get; set; }
    public decimal CommissionPercent { get; set; }
}

public class Area : IdRow
{
    public string Name { get; set; } = "";
    public DateOnly FirstDeliveryDay { get; set; }
}

public class User : IdRow
{
    public string Name { get; set; } = "";
    public string? Email { get; set; }
    public string? PasswordHash { get; set; }
    public Role Role { get; set; }
    public int? HouseholdId { get; set; }
    public Household? Household { get; set; }
    public DateTimeOffset? JoinedHouseholdAt { get; set; }
    /// <summary>Raised to sign out all browsers.</summary>
    public int SessionNumber { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

public class PasswordLink : IdRow
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public string TokenHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}

/// <summary>"Forgot password": a case for the admin (M-1).</summary>
public class PasswordRequest : IdRow
{
    public string Email { get; set; } = "";
    public DateTimeOffset? DoneAt { get; set; }
}

public class Invitation : IdRow
{
    public int HouseholdId { get; set; }
    public Household Household { get; set; } = null!;
    public int InvitedBy { get; set; }
    public User InvitedByUser { get; set; } = null!;
    public string TokenHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}

public class Household : IdRow
{
    public string Name { get; set; } = "";
    public int AreaId { get; set; }
    public Area Area { get; set; } = null!;
    public int People { get; set; }
    public bool HasBaby { get; set; }
    public bool HasPets { get; set; }
    public List<Category> SaveOn { get; set; } = [];
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public Way Prefers { get; set; }
    /// <summary>The test provider's reference of the saved test card. Never a number.</summary>
    public string? CardRef { get; set; }
    public DateTimeOffset? CardSavedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public DemoAnswer? DemoAnswer { get; set; }
    public List<User> Members { get; set; } = [];
}

public class Product : IdRow
{
    public string Name { get; set; } = "";
    /// <summary>More words for the search, also Georgian ones.</summary>
    public string SearchWords { get; set; } = "";
    public Category Category { get; set; }
    public Unit Unit { get; set; }
    public decimal Smallest { get; set; }
    public decimal Most { get; set; }
    public string Accept { get; set; } = "";
    public bool Active { get; set; } = true;
}

public class ShopPrice : IdRow
{
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Price { get; set; }
    public string Source { get; set; } = "";
    public DateOnly SeenOn { get; set; }
}

public class Basket : IdRow
{
    public string Name { get; set; } = "";
    public Rhythm Rhythm { get; set; }
    public BasketFor SuggestFor { get; set; }
    public int Sort { get; set; }
    public List<BasketItem> Items { get; set; } = [];
}

public class BasketItem : IdRow
{
    public int BasketId { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Amount { get; set; }
    public bool PerPerson { get; set; }
}

public class Subscription : IdRow
{
    public int HouseholdId { get; set; }
    public Household Household { get; set; } = null!;
    public string Name { get; set; } = "";
    public Rhythm Rhythm { get; set; }
    public int? BasketId { get; set; }
    /// <summary>"My weekly list" and so on, made by "I want".</summary>
    public bool IsOwnList { get; set; }
    public SubscriptionState State { get; set; }
    public DateOnly? PausedUntil { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public List<SubscriptionItem> Items { get; set; } = [];
    public List<SubscriptionDay> Days { get; set; } = [];
}

public class SubscriptionItem : IdRow
{
    public int SubscriptionId { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Amount { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool AutoBuy { get; set; }
}

public class SubscriptionDay : Row
{
    public int SubscriptionId { get; set; }
    public DateOnly Day { get; set; }
    public DateTimeOffset? WishesMadeAt { get; set; }
    public DateTimeOffset? SkippedAt { get; set; }
    public DateTimeOffset? ToldAt { get; set; }
}

public class Wish : IdRow
{
    public int HouseholdId { get; set; }
    public Household Household { get; set; } = null!;
    public int? MadeBy { get; set; }
    public int? ProductId { get; set; }
    public Product? Product { get; set; }
    public string? FreeText { get; set; }
    public string? FreeAmount { get; set; }
    public int? SubscriptionId { get; set; }
    public Subscription? Subscription { get; set; }
    public int? GroupId { get; set; }
    public Group? Group { get; set; }
    public DateTimeOffset? JoinedGroupAt { get; set; }
    public DateOnly? Day { get; set; }
    public decimal? Amount { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool AutoBuy { get; set; }
    public DateOnly? NeededBy { get; set; }
    public DateTimeOffset? LastsUntil { get; set; }
    /// <summary>The <see cref="LastsUntil"/> that was announced.</summary>
    public DateTimeOffset? EndingToldFor { get; set; }
    public WishState State { get; set; }
    /// <summary>Why an automatic wish was asked all the same (product 7.1).</summary>
    public string? AskedReason { get; set; }
    /// <summary>"Keep my wish for the next group" with a no (one-time wishes only).</summary>
    public bool KeepWish { get; set; } = true;
    /// <summary>The way chosen for the order.</summary>
    public Way? Way { get; set; }
    /// <summary>A stop for no supplier or no price limit is told once (7.2).</summary>
    public StopReason? StopToldFor { get; set; }
    public WishEnd? EndReason { get; set; }
    public string? EndText { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public DemoAnswer? DemoAnswer { get; set; }
}

public class Group : IdRow
{
    public string Code { get; set; } = "";
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int AreaId { get; set; }
    public Area Area { get; set; } = null!;
    public DateOnly Day { get; set; }
    public GroupState State { get; set; }
    public DateTimeOffset OpensAt { get; set; }
    public DateTimeOffset ClosesAt { get; set; }
    /// <summary>The real end: C, or later by anti-sniping (E).</summary>
    public DateTimeOffset? EndsAt { get; set; }
    /// <summary>The copy of the rules when the auction opened (A-7).</summary>
    public Rules? Rules { get; set; }
    public decimal? Ceiling { get; set; }
    public decimal? CommissionPercent { get; set; }
    /// <summary>The suppliers that may bid, fixed at the opening.</summary>
    public List<int> Eligible { get; set; } = [];
    public WaitingFor? WaitingFor { get; set; }
    public decimal? QuantityAtEnd { get; set; }
    public int? WinningBidId { get; set; }
    public Bid? WinningBid { get; set; }
    /// <summary>The winning price P. Never changes.</summary>
    public decimal? Price { get; set; }
    public DateTimeOffset? AnswerUntil { get; set; }
    public DateTimeOffset? RemindedAt { get; set; }
    public decimal? ShopPrice { get; set; }
    public string? ShopSource { get; set; }
    public DateOnly? ShopSeenOn { get; set; }
    public DateTimeOffset? OrderedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public StopReason? StopReason { get; set; }

    /// <summary>The joining end: E in the auction, C before.</summary>
    public DateTimeOffset JoinUntil => EndsAt ?? ClosesAt;
}

public class Supplier : IdRow
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public string Name { get; set; } = "";
    public string CompanyCode { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Phone { get; set; } = "";
    public List<Category> Categories { get; set; } = [];
    public List<int> AreaIds { get; set; } = [];
    public List<int> DoorAreaIds { get; set; } = [];
    public TimeOnly? DoorFrom { get; set; }
    public TimeOnly? DoorTo { get; set; }
    public string? PayoutRef { get; set; }
    /// <summary>The saved test payment method for Pro (S-6).</summary>
    public string? CardRef { get; set; }
    public DateTimeOffset? CardSavedAt { get; set; }
    public DateTimeOffset TermsAt { get; set; }
    public SupplierState State { get; set; }
    public DateTimeOffset? SuspendedUntil { get; set; }
    public string? SuspendedReason { get; set; }
    public bool SuspendedByAdmin { get; set; }
    /// <summary>Records count from here (after sign-up and after each lift).</summary>
    public DateTimeOffset CountingFrom { get; set; }
    public WarnedFor? WarnedFor { get; set; }
    /// <summary>Demo: accepts its orders 1 h after placement.</summary>
    public bool DemoAccepts { get; set; }
    public List<PickupPoint> PickupPoints { get; set; } = [];
}

public class PickupPoint : IdRow
{
    public int SupplierId { get; set; }
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string Hours { get; set; } = "";
    public bool Active { get; set; } = true;
}

public class Bid : IdRow
{
    public int GroupId { get; set; }
    public Group Group { get; set; } = null!;
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public BidState State { get; set; }
    public decimal Price { get; set; }
    public List<PriceStep> Steps { get; set; } = [];
    public decimal? Minimum { get; set; }
    public DateOnly DeliveryDay { get; set; }
    public TimeOnly? DoorFrom { get; set; }
    public TimeOnly? DoorTo { get; set; }
    public int? PickupPointId { get; set; }
    public PickupPoint? PickupPoint { get; set; }
    public decimal CommissionPercent { get; set; }
    public long Seq { get; set; }
    public DateTimeOffset FirstAt { get; set; }
    public DateTimeOffset PlacedAt { get; set; }
    public DateTimeOffset? OfferedAt { get; set; }
    public DateTimeOffset? OfferUntil { get; set; }
    public DateTimeOffset? AnsweredAt { get; set; }
    public string? RemovedReason { get; set; }
    public DateTimeOffset? OutbidToldAt { get; set; }

    public bool HasDoor => DoorFrom is not null;
    public Auction.Terms Terms => new(Id, Price, [.. Steps], Minimum, Seq);
    public decimal At(decimal q) => Money.PriceAt(Price, Steps, q);
}

public class BidVersion : IdRow
{
    public int BidId { get; set; }
    public decimal Price { get; set; }
    public List<PriceStep> Steps { get; set; } = [];
    public DateTimeOffset At { get; set; }
}

public class SupplierOrder : IdRow
{
    public int GroupId { get; set; }
    public Group Group { get; set; } = null!;
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public int BidId { get; set; }
    public Bid Bid { get; set; } = null!;
    public SupplierOrderState State { get; set; }
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public DateTimeOffset PlacedAt { get; set; }
    public DateTimeOffset? AcceptUntil { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public DateTimeOffset? DeliveringAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public RefundReason? CancelReason { get; set; }
    /// <summary>What the supplier wrote with "I cannot deliver".</summary>
    public string? CancelText { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public bool ToldDayBefore { get; set; }
}

public class PassOn : IdRow
{
    public int SupplierOrderId { get; set; }
    public int SupplierId { get; set; }
    public int BidId { get; set; }
    public PassOnReason Reason { get; set; }
    public bool CountsAsMissed { get; set; }
    public DateTimeOffset At { get; set; }
}

public class Order : IdRow
{
    public int WishId { get; set; }
    public Wish Wish { get; set; } = null!;
    public int HouseholdId { get; set; }
    public Household Household { get; set; } = null!;
    public int GroupId { get; set; }
    public Group Group { get; set; } = null!;
    public int? SupplierOrderId { get; set; }
    public SupplierOrder? SupplierOrder { get; set; }
    public OrderState State { get; set; }
    public decimal Amount { get; set; }
    public decimal Price { get; set; }
    public decimal Total { get; set; }
    public Way Way { get; set; }
    public TimeOnly? DoorFrom { get; set; }
    public TimeOnly? DoorTo { get; set; }
    public int? PickupPointId { get; set; }
    public PickupPoint? PickupPoint { get; set; }
    public DateOnly? DeliveryDay { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Code { get; set; }
    public int WrongCodes { get; set; }
    public int HoldNumber { get; set; }
    public string? HoldRef { get; set; }
    public string? TakeRef { get; set; }
    /// <summary>The household had Plus when the money was taken (P-18).</summary>
    public bool Plus { get; set; }
    public DateTimeOffset? TakenAt { get; set; }
    public decimal Refunded { get; set; }
    public decimal RefundedQuantity { get; set; }
    public decimal? Delivered { get; set; }
    public DateTimeOffset? HandedOverAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public DateTimeOffset? NobodyHomeAt { get; set; }
    public DateOnly? SecondTryDay { get; set; }
    public DateTimeOffset? ReadyAt { get; set; }
    public DateTimeOffset? NotCollectedAt { get; set; }
    public bool Late { get; set; }
    public DateTimeOffset? ReportUntil { get; set; }
    public DateTimeOffset? CancelUntil { get; set; }
    public decimal? Commission { get; set; }
    public decimal? Payout { get; set; }
    public decimal? PlusReturn { get; set; }
    public DateTimeOffset? PaidOutAt { get; set; }
    public int? Stars { get; set; }
    public string? RatingText { get; set; }
    public DateTimeOffset? RatedAt { get; set; }
    public bool ToldDayBefore { get; set; }
    public DateTimeOffset? EndedAt { get; set; }

    public decimal Kept => Total - Refunded;
    public bool IsEnded => State is OrderState.PaidOut or OrderState.Refunded or OrderState.Released;
}

public class Problem : IdRow
{
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int HouseholdId { get; set; }
    public ProblemKind Kind { get; set; }
    public decimal Quantity { get; set; }
    public string Text { get; set; } = "";
    public ProblemState State { get; set; }
    public DateTimeOffset AnswerUntil { get; set; }
    public string? SupplierReason { get; set; }
    public DateTimeOffset? AnsweredAt { get; set; }
    public DateTimeOffset? DecideUntil { get; set; }
    public decimal? DecidedQuantity { get; set; }
    public string? AdminReason { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public decimal? Refund { get; set; }
}

public class RecordEvent : IdRow
{
    public int SupplierId { get; set; }
    public int SupplierOrderId { get; set; }
    public RecordKind Kind { get; set; }
    public DateTimeOffset At { get; set; }
}

public class Period : IdRow
{
    public PeriodKind Kind { get; set; }
    public int? SupplierId { get; set; }
    public int? HouseholdId { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public decimal Fee { get; set; }
    public bool Renew { get; set; }
    public PeriodState State { get; set; }
}

public class Payment : IdRow
{
    public string Key { get; set; } = "";
    public PaymentKind Kind { get; set; }
    public PaymentState State { get; set; }
    public decimal Amount { get; set; }
    public int? OrderId { get; set; }
    public int? SupplierId { get; set; }
    public int? HouseholdId { get; set; }
    public int? PeriodId { get; set; }
    public int? ProblemId { get; set; }
    /// <summary>For refunds: why and for how much of the product.</summary>
    public RefundReason? Reason { get; set; }
    public decimal? Quantity { get; set; }
    public string? ProviderRef { get; set; }
    public string? Error { get; set; }
    public int? RetryOf { get; set; }
}

/// <summary>One visit of the hosted page of the test provider.</summary>
public class Checkout : Row
{
    public string Id { get; set; } = "";
    public CheckoutPurpose Purpose { get; set; }
    public int UserId { get; set; }
    public int? HouseholdId { get; set; }
    public int? SupplierId { get; set; }
    public List<CheckoutItem>? Items { get; set; }
    public decimal? Amount { get; set; }
    public CheckoutState State { get; set; }
    public string ReturnPath { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? DoneAt { get; set; }
}

public sealed record CheckoutItem(int WishId, decimal Price, decimal Amount, Way Way, string? Result = null);

public class TestProviderMethod : Row
{
    public string Ref { get; set; } = "";
    public MethodKind Kind { get; set; }
    /// <summary>"household:3", "supplier:5"</summary>
    public string Owner { get; set; } = "";
    public DateTimeOffset? RemovedAt { get; set; }
}

public class TestProviderOp : Row
{
    public string Key { get; set; } = "";
    public PaymentKind Kind { get; set; }
    public string? MethodRef { get; set; }
    public string? ParentRef { get; set; }
    public decimal Amount { get; set; }
    public string Ref { get; set; } = "";
    public bool Ok { get; set; }
    public string? Error { get; set; }
}

public class Notification : IdRow
{
    public int UserId { get; set; }
    public int? HouseholdId { get; set; }
    public NotificationKind Kind { get; set; }
    public DateOnly? Day { get; set; }
    public string Title { get; set; } = "";
    public List<string> Lines { get; set; } = [];
    public string Link { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}

/// <summary>The email copy of a supplier notification.</summary>
public class Message : IdRow
{
    public int SupplierId { get; set; }
    public int? NotificationId { get; set; }
    public string? ToEmail { get; set; }
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public MessageState State { get; set; }
    public int Tries { get; set; }
    public DateTimeOffset? NextTryAt { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset? SentAt { get; set; }
}

public class History : IdRow
{
    public int? GroupId { get; set; }
    public int? HouseholdId { get; set; }
    public int? OrderId { get; set; }
    public int? SupplierId { get; set; }
    public ActorKind ActorKind { get; set; }
    public int? ActorUserId { get; set; }
    public User? ActorUser { get; set; }
    public string Text { get; set; } = "";
}

public class RequestLog : Row
{
    public string Scope { get; set; } = "";
    public string Key { get; set; } = "";
    public int Status { get; set; }
    /// <summary>Encrypted, because some answers hold a secret link.</summary>
    public string Body { get; set; } = "";
}

public class JobError : Row
{
    public string Key { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTimeOffset At { get; set; }
}

/// <summary>A planned bid of a seeded supplier (product 13).</summary>
public class DemoBid : IdRow
{
    public int GroupId { get; set; }
    public int SupplierId { get; set; }
    public DateTimeOffset At { get; set; }
    public decimal Price { get; set; }
    public List<PriceStep> Steps { get; set; } = [];
    public decimal? Minimum { get; set; }
    public DateOnly DeliveryDay { get; set; }
    public bool Door { get; set; }
    public int? PickupPointId { get; set; }
    public DateTimeOffset? DoneAt { get; set; }
}
