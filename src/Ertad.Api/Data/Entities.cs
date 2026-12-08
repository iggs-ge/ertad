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
    /// <summary>The last nightly reconciliation (6.7).</summary>
    public DateTimeOffset? ReconciledAt { get; set; }
}

/// <summary>A category (A-4): data, not code. Key camelCase as in the JSON, never changed once made.</summary>
public class Category : Row
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Georgian search words.</summary>
    public string Georgian { get; set; } = "";
    public CategoryKind Kind { get; set; }
    /// <summary>Closes D − closeDaysBeforeLongLead (Home and electronics); never repeats.</summary>
    public bool LongLead { get; set; }
    /// <summary>The drawing of its products (G-17), camelCase.</summary>
    public string Drawing { get; set; } = "letter";
    public decimal CommissionPercent { get; set; }
    /// <summary>What a new supplier may hold in this category at once (P-4a).</summary>
    public decimal NewSupplierLimit { get; set; } = 300;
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
    /// <summary>SHA-256 of the recovery code without dashes (M-1).</summary>
    public string? RecoveryHash { get; set; }
    public DateTimeOffset? RecoveryAt { get; set; }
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
    public List<string> SaveOn { get; set; } = [];
    public HouseholdKind Kind { get; set; }
    public string? CompanyName { get; set; }
    public string? CompanyCode { get; set; }
    /// <summary>A business's usual order size, in place of people.</summary>
    public string? UsualOrder { get; set; }
    public string? Street { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.Column("number")]
    public string? HouseNumber { get; set; }
    public string? Flat { get; set; }
    /// <summary>Addresses.BuildingKey and StreetKeyOf, set when street and number are (M-10.1).</summary>
    public string? BuildingKey { get; set; }
    public string? StreetKey { get; set; }
    /// <summary>The shown text, made from street, number and flat; an old free-text one stays until the fields are saved.</summary>
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public Way Prefers { get; set; }
    /// <summary>The test provider's reference of the saved test card. Never a number.</summary>
    public string? CardRef { get; set; }
    /// <summary>The fingerprint of the saved card (records follow cards, decision 16).</summary>
    public string? CardFingerprint { get; set; }
    public DateTimeOffset? CardSavedAt { get; set; }
    /// <summary>A business counts as "maybe" until then (M-14).</summary>
    public DateTimeOffset? MaybeUntil { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public DemoAnswer? DemoAnswer { get; set; }
    /// <summary>Demo: the drop of this delivery day is handed over by hand in the story, not by plan (18).</summary>
    public DateOnly? DemoByHandDay { get; set; }
    public List<User> Members { get; set; } = [];
}

public class Product : IdRow
{
    public string Name { get; set; } = "";
    /// <summary>More words for the search, also Georgian ones.</summary>
    public string SearchWords { get; set; } = "";
    public string Category { get; set; } = "";
    public Unit Unit { get; set; }
    public decimal Smallest { get; set; }
    public decimal Most { get; set; }
    /// <summary>M-14: what one household of this kind may want: a business × businessMostTimes. Shown, parsed, checked and clamped with this one helper.</summary>
    public decimal MostFor(HouseholdKind? kind, Rules rules) => kind == HouseholdKind.Business ? Most * rules.BusinessMostTimes : Most;
    public string Accept { get; set; } = "";
    public bool Active { get; set; } = true;
    /// <summary>Building or Street only for a service category.</summary>
    public GroupsBy GroupsBy { get; set; }
    public int? SeasonId { get; set; }
    public Season? Season { get; set; }
    /// <summary>Null: the category's.</summary>
    public string? Drawing { get; set; }
}

/// <summary>A seasonal event (A-9): fixed dates or days from Orthodox Easter.</summary>
public class Season : IdRow
{
    public string Name { get; set; } = "";
    public SeasonRule Rule { get; set; }
    public int? FromMonth { get; set; }
    public int? FromDay { get; set; }
    public int? ToMonth { get; set; }
    public int? ToDay { get; set; }
    public int? FromOffset { get; set; }
    public int? ToOffset { get; set; }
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
    public int? AddedByPayerId { get; set; }
}

public class SubscriptionItem : IdRow
{
    public int SubscriptionId { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Amount { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool AutoBuy { get; set; }
    /// <summary>Where MaxPrice came from (M-3.9, M-6.7); copied to the wishes it makes.</summary>
    public LimitFrom LimitFrom { get; set; }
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
    /// <summary>Where MaxPrice came from: a shop-price or last-price limit counts with the ceiling margin (P-3).</summary>
    public LimitFrom LimitFrom { get; set; }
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
    /// <summary>Added by the household's payer (M-12.4).</summary>
    public int? AddedByPayerId { get; set; }
    /// <summary>A business wish counted in Q1 at E (M-14).</summary>
    public bool? CountedAtEnd { get; set; }
    /// <summary>A counted business wish that became Yes at E: no No, no lower (P-10).</summary>
    public bool Bound { get; set; }
    /// <summary>A service Yes: its window (S-9.1).</summary>
    public int? WindowIndex { get; set; }
}

public class Group : IdRow
{
    public string Code { get; set; } = "";
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int AreaId { get; set; }
    public Area Area { get; set; } = null!;
    /// <summary>A service group's building_key or street_key (7.2).</summary>
    public string? PlaceKey { get; set; }
    public int? SeasonId { get; set; }
    public DateOnly Day { get; set; }
    public GroupState State { get; set; }
    public DateTimeOffset OpensAt { get; set; }
    public DateTimeOffset ClosesAt { get; set; }
    /// <summary>The real end: C, or later by anti-sniping (E).</summary>
    public DateTimeOffset? EndsAt { get; set; }
    /// <summary>The copy of the rules when the auction opened (A-7).</summary>
    public Rules? Rules { get; set; }
    /// <summary>The minimum commission per order of this group's copy (P-12; 0 for groups opened before version 5).</summary>
    public decimal MinCommission() => (Rules ?? Data.Rules.Default).MinCommission;
    public decimal? Ceiling { get; set; }
    /// <summary>(a) of P-3, the shop price less the margin, was the lower one.</summary>
    public bool CeilingFromShop { get; set; }
    public decimal? CommissionPercent { get; set; }
    public WaitingFor? WaitingFor { get; set; }
    public decimal? QuantityAtEnd { get; set; }
    public int? WinningBidId { get; set; }
    public Bid? WinningBid { get; set; }
    /// <summary>The winning price P. Never changes.</summary>
    public decimal? Price { get; set; }
    public DateTimeOffset? AnswerUntil { get; set; }
    /// <summary>EndAnswers planned the takes (8.2); FinishTakes waits for them until this + 1 h.</summary>
    public DateTimeOffset? TakesPlannedAt { get; set; }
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
    public List<string> Categories { get; set; } = [];
    public List<int> AreaIds { get; set; } = [];
    public List<int> DoorAreaIds { get; set; } = [];
    public TimeOnly? DoorFrom { get; set; }
    public TimeOnly? DoorTo { get; set; }
    public string? PayoutRef { get; set; }
    /// <summary>The saved test payment method for Pro (S-6).</summary>
    public string? CardRef { get; set; }
    public string? CardFingerprint { get; set; }
    /// <summary>P-22: paid early at handover for a fee.</summary>
    public bool EarlyPayout { get; set; }
    public DateTimeOffset? CardSavedAt { get; set; }
    public DateTimeOffset TermsAt { get; set; }
    public SupplierState State { get; set; }
    public DateTimeOffset? SuspendedUntil { get; set; }
    public string? SuspendedReason { get; set; }
    public bool SuspendedByAdmin { get; set; }
    /// <summary>Records count from here (after sign-up and after each lift).</summary>
    public DateTimeOffset CountingFrom { get; set; }
    public WarnedFor? WarnedFor { get; set; }
    /// <summary>A won order is accepted when it is placed (S-7.4).</summary>
    public bool AutoAccept { get; set; } = true;
    /// <summary>Demo: accepts its orders 1 h after placement.</summary>
    public bool DemoAccepts { get; set; }
    public List<PickupPoint> PickupPoints { get; set; } = [];
}

public class PickupPoint : IdRow
{
    public int SupplierId { get; set; }
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    /// <summary>Made by Calendar.HoursText from the ticks; shown to households.</summary>
    public string Hours { get; set; } = "";
    /// <summary>Null only until converted at start (8.7).</summary>
    public OpenDays? OpenDays { get; set; }
    public TimeOnly? Opens { get; set; }
    public TimeOnly? Closes { get; set; }
    /// <summary>False after the one-time conversion until the supplier saves its profile.</summary>
    public bool DaysChecked { get; set; } = true;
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
    /// <summary>E of the auction it won (P-15 counts wins by it).</summary>
    public DateTimeOffset? WonAt { get; set; }
    public DateTimeOffset? OfferedAt { get; set; }
    public DateTimeOffset? OfferUntil { get; set; }
    public DateTimeOffset? AnsweredAt { get; set; }
    public string? RemovedReason { get; set; }
    public DateTimeOffset? OutbidToldAt { get; set; }
    /// <summary>Placed by this price-list row; null = by hand.</summary>
    public int? PriceRowId { get; set; }
    /// <summary>A service bid's windows (S-9.1); DeliveryDay is the latest window day.</summary>
    public List<BidWindow>? Windows { get; set; }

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
    public DateTimeOffset? EndedAt { get; set; }
    public bool ToldDayBefore { get; set; }
}

public class PassOn : IdRow
{
    public int SupplierOrderId { get; set; }
    public int SupplierId { get; set; }
    public int BidId { get; set; }
    public PassOnReason Reason { get; set; }
    /// <summary>What the supplier wrote with "I cannot deliver".</summary>
    public string? Text { get; set; }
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
    public int? DropId { get; set; }
    public Drop? Drop { get; set; }
    public int HoldNumber { get; set; }
    public string? HoldRef { get; set; }
    public string? TakeRef { get; set; }
    /// <summary>The supplier whose held account has its money (P-9, P-14).</summary>
    public int? HeldBy { get; set; }
    /// <summary>The household had Plus when the money was taken (P-18).</summary>
    public bool Plus { get; set; }
    public DateTimeOffset? TakenAt { get; set; }
    public decimal Refunded { get; set; }
    public decimal RefundedQuantity { get; set; }
    /// <summary>d of an open or household-won card dispute before payout (6.6).</summary>
    public decimal Disputed { get; set; }
    public decimal? Delivered { get; set; }
    public DateTimeOffset? HandedOverAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public ConfirmedBy? ConfirmedBy { get; set; }
    /// <summary>Orders confirmed by the same code handover (7.8).</summary>
    public int? HandoverCount { get; set; }
    public DateTimeOffset? NobodyHomeAt { get; set; }
    public DateOnly? SecondTryDay { get; set; }
    public DateTimeOffset? ReadyAt { get; set; }
    public DateTimeOffset? NotCollectedAt { get; set; }
    public bool Late { get; set; }
    public DateTimeOffset? ReportUntil { get; set; }
    public DateTimeOffset? CancelUntil { get; set; }
    /// <summary>The way a takeover would deliver, waiting for "Keep it" until CancelUntil (P-14). Only while Ordered.</summary>
    public Way? NewWay { get; set; }
    public decimal? Commission { get; set; }
    public decimal? Payout { get; set; }
    public decimal? PlusReturn { get; set; }
    public int? PayoutId { get; set; }
    public DateTimeOffset? PaidOutAt { get; set; }
    /// <summary>The rating time starts here (M-8.6).</summary>
    public DateTimeOffset? RateFrom { get; set; }
    public int? Stars { get; set; }
    public string? RatingText { get; set; }
    public DateTimeOffset? RatedAt { get; set; }
    public bool ToldDayBefore { get; set; }
    /// <summary>The 10:00 reminder of the last collect day was sent (M-2.1).</summary>
    public bool LastDayTold { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    // ---- version 5 ----
    /// <summary>Paid from that payer's card (M-12).</summary>
    public int? PayerId { get; set; }
    public string? CardFingerprint { get; set; }
    public bool Foreign { get; set; }
    public bool ThreeDs { get; set; }
    public int? WindowIndex { get; set; }
    public string? WorkerName { get; set; }
    public int? CaptainId { get; set; }
    /// <summary>The neighbour's own code for the captain (M-13.3).</summary>
    public string? HandOnCode { get; set; }
    public DateTimeOffset? HandOnUntil { get; set; }
    public DateTimeOffset? HandedOnAt { get; set; }
    public HandOn? HandOn { get; set; }
    public int HandOnWrongCodes { get; set; }
    /// <summary>The captain was not at home twice: refunded by Ertad (M-13.6).</summary>
    public bool CaptainMiss { get; set; }
    /// <summary>Refunded from Ertad's own balance, not in Refunded (the supplier's kept stays whole).</summary>
    public decimal ErtadRefunded { get; set; }
    public decimal? EarlyAmount { get; set; }
    public decimal? EarlyFee { get; set; }
    public int? EarlyPayoutId { get; set; }
    public DateTimeOffset? EarlySettledAt { get; set; }

    public decimal Kept => Total - Refunded - Disputed;
    public bool IsEnded => State is OrderState.PaidOut or OrderState.Refunded or OrderState.Released || (State == OrderState.NotCollected && PaidOutAt != null);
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
    /// <summary>A part the supplier offered (R-4).</summary>
    public decimal? PartQuantity { get; set; }
    public DateTimeOffset? PartUntil { get; set; }
    public DateTimeOffset? DecideUntil { get; set; }
    public decimal? DecidedQuantity { get; set; }
    public DecidedBy? DecidedBy { get; set; }
    public string? AdminReason { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public decimal? Refund { get; set; }
    /// <summary>A captain claim (R-10): never refunded, counts on the captain.</summary>
    public bool CaptainClaim { get; set; }
    public int? CaptainId { get; set; }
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
    /// <summary>A captain's free period (M-13.4): fee 0.</summary>
    public bool Waived { get; set; }
    public bool Renew { get; set; }
    public PeriodState State { get; set; }
    /// <summary>Plus: its returns were compared with the fee (M-10.3).</summary>
    public DateTimeOffset? ReviewedAt { get; set; }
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
    public int? PayoutId { get; set; }
    public int? CardDisputeId { get; set; }
    public int? ChargeId { get; set; }
    /// <summary>The row this one waits for (6.3).</summary>
    public int? AfterId { get; set; }
    /// <summary>The queue set it before its first call (6.4).</summary>
    public DateTimeOffset? CalledAt { get; set; }
    public string? ProviderRef { get; set; }
    public string? Error { get; set; }
    public int? RetryOf { get; set; }
    /// <summary>Root only: tries of the chain, 1 at the first call (R-8).</summary>
    public int Tries { get; set; } = 1;
    /// <summary>Pending: the next call. Failed root: the next automatic try; null when none is planned.</summary>
    public DateTimeOffset? NextTryAt { get; set; }
}

/// <summary>One visit of the hosted page of the test provider.</summary>
public class Checkout : Row
{
    public string Id { get; set; } = "";
    public CheckoutPurpose Purpose { get; set; }
    public int UserId { get; set; }
    public int? HouseholdId { get; set; }
    public int? SupplierId { get; set; }
    /// <summary>A payer paying for HouseholdId, or saving its card.</summary>
    public int? PayerId { get; set; }
    /// <summary>Debt: the supplier charge it pays.</summary>
    public int? ChargeId { get; set; }
    public List<CheckoutItem>? Items { get; set; }
    public decimal? Amount { get; set; }
    public CheckoutState State { get; set; }
    public string ReturnPath { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? DoneAt { get; set; }
}

public sealed record CheckoutItem(int WishId, decimal Price, decimal Amount, Way Way, string? Result = null, int? WindowIndex = null);

public class TestProviderMethod : Row
{
    public string Ref { get; set; } = "";
    public MethodKind Kind { get; set; }
    /// <summary>"household:3", "supplier:5"</summary>
    public string Owner { get; set; } = "";
    /// <summary>"tpf_" + 20: the same card always gives the same one.</summary>
    public string Fingerprint { get; set; } = "";
    public bool Foreign { get; set; }
    public bool ThreeDs { get; set; }
    public DateTimeOffset? RemovedAt { get; set; }
}

public class TestProviderOp : Row
{
    public string Key { get; set; } = "";
    public TestOpKind Kind { get; set; }
    public string? MethodRef { get; set; }
    public string? ParentRef { get; set; }
    /// <summary>The held account that holds it (Take, Move, accountMoved); null for a dispute after payout: Ertad's balance.</summary>
    public string? AccountRef { get; set; }
    public PayoutSplit? Split { get; set; }
    /// <summary>Answer: the delivery record sent.</summary>
    public string? Record { get; set; }
    /// <summary>Out of Ertad's own balance, never a held account (captain miss).</summary>
    public bool FromErtad { get; set; }
    public DisputeKind? DisputeKind { get; set; }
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

/// <summary>The kinds of the test provider's book: the payment kinds and its own (6.2).</summary>
public enum TestOpKind { Hold, Release, Take, Move, Refund, PlusReturn, Payout, Charge, Answer, Dispute, DisputeReturned, AccountMoved }

/// <summary>The split of one payout (6.1): Supplier + Ertad + sum(Returns) leaves the held account.</summary>
public sealed record PayoutSplit(decimal Supplier, decimal Ertad, List<CardReturn> Returns);
/// <summary>A Plus return to the card of that take.</summary>
public sealed record CardReturn(string TakeRef, decimal Amount);

/// <summary>Pickup open days (S-1.1); never 0.</summary>
[Flags]
public enum OpenDays : short { Mon = 1, Tue = 2, Wed = 4, Thu = 8, Fri = 16, Sat = 32, Sun = 64 }

/// <summary>One delivery code: household, supplier, day, way and window or point (decision 9).</summary>
public class Drop : IdRow
{
    public int HouseholdId { get; set; }
    public int SupplierId { get; set; }
    public DateOnly DeliveryDay { get; set; }
    public Way Way { get; set; }
    public TimeOnly? DoorFrom { get; set; }
    public TimeOnly? DoorTo { get; set; }
    public int? PickupPointId { get; set; }
    public string Code { get; set; } = "";
    public int WrongCodes { get; set; }
    /// <summary>Its code confirmed a handover.</summary>
    public DateTimeOffset? UsedAt { get; set; }
    /// <summary>The drop its unticked orders moved to at that handover (8.5).</summary>
    public int? NextDropId { get; set; }
    /// <summary>No order of it in a code state any more.</summary>
    public DateTimeOffset? ClosedAt { get; set; }
    public bool ToldDayBefore { get; set; }
    /// <summary>A captain drop: the orders of the building's neighbours (M-13).</summary>
    public int? CaptainId { get; set; }
}

/// <summary>A standing bid of a supplier (S-8).</summary>
public class PriceRow : IdRow
{
    public int SupplierId { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public List<int> AreaIds { get; set; } = [];
    /// <summary>Its lowest price, never shown to others.</summary>
    public decimal LimitPrice { get; set; }
    public bool Door { get; set; }
    public int? PickupPointId { get; set; }
    /// <summary>0 = D, 1 = D − 1, 2 = D − 2.</summary>
    public short DayOffset { get; set; }
    public decimal? Minimum { get; set; }
    public bool On { get; set; }
    public DateTimeOffset SavedAt { get; set; }
    /// <summary>Why it did not bid last.</summary>
    public string? Note { get; set; }
    public DateTimeOffset? NoteAt { get; set; }
    /// <summary>A service row's windows (S-8.1).</summary>
    public List<RowWindow>? Windows { get; set; }
}

public sealed record BidWindow(DateOnly Day, TimeOnly From, TimeOnly To, int Visits);
public sealed record RowWindow(short DayOffset, TimeOnly From, TimeOnly To, int Visits);

/// <summary>One payout per supplier and Tbilisi day of its 20:00 (6.5).</summary>
public class Payout : IdRow
{
    public int SupplierId { get; set; }
    public DateOnly Day { get; set; }
    public DateTimeOffset At { get; set; }
    public int Orders { get; set; }
    public decimal SupplierAmount { get; set; }
    public decimal ErtadAmount { get; set; }
    public decimal ReturnsAmount { get; set; }
    public List<ChargeAmount> Covered { get; set; } = [];
    public List<ChargeAmount> GivenBack { get; set; } = [];
    public DateTimeOffset? DoneAt { get; set; }
}

public sealed record ChargeAmount(int ChargeId, decimal Amount);

/// <summary>What a supplier owes: extra-win fees and card-dispute shares; DisputeReturned (below 0) is given back (6.5).</summary>
public class SupplierCharge : IdRow
{
    public int SupplierId { get; set; }
    public ChargeKind Kind { get; set; }
    public int? SupplierOrderId { get; set; }
    public int? CardDisputeId { get; set; }
    /// <summary>EarlySettle: its order.</summary>
    public int? OrderId { get; set; }
    public decimal Amount { get; set; }
    public decimal Covered { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public decimal Owed => Amount - Covered;
}

/// <summary>A chargeback reported by the provider (6.6).</summary>
public class CardDispute : IdRow
{
    public int OrderId { get; set; }
    public int SupplierId { get; set; }
    public int HouseholdId { get; set; }
    public string ProviderRef { get; set; } = "";
    /// <summary>What the bank took back.</summary>
    public decimal Asked { get; set; }
    /// <summary>d: what the provider took (6.6).</summary>
    public decimal Amount { get; set; }
    public decimal Commission { get; set; }
    public decimal Share { get; set; }
    public bool AfterPayout { get; set; }
    public DisputeState State { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public bool CountsHousehold { get; set; }
    public bool CountsMissed { get; set; }
    public DisputeKind Kind { get; set; } = DisputeKind.NotReceived;
    /// <summary>Decided for the supplier by the provider at once (3-D Secure liability shift).</summary>
    public bool Shifted { get; set; }
    public int? PayerId { get; set; }
    public bool CountsPayer { get; set; }
    /// <summary>d came from Ertad's balance (captain drop).</summary>
    public bool FromErtad { get; set; }
}

/// <summary>A payer abroad (M-12).</summary>
public class Payer : IdRow
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public string? CardRef { get; set; }
    public string? CardFingerprint { get; set; }
    public DateTimeOffset? CardSavedAt { get; set; }
}

public class PayerLink : IdRow
{
    /// <summary>Null while a household's invitation waits for a payer.</summary>
    public int? PayerId { get; set; }
    public Payer? Payer { get; set; }
    public int HouseholdId { get; set; }
    public Household Household { get; set; } = null!;
    public PayerLinkState State { get; set; }
    public LinkSide InvitedBy { get; set; }
    public string? TokenHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public decimal MonthlyLimit { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public LinkSide? EndedBy { get; set; }
}

/// <summary>A building captain (M-13).</summary>
public class Captain : IdRow
{
    public int HouseholdId { get; set; }
    public Household Household { get; set; } = null!;
    public int AreaId { get; set; }
    public string BuildingKey { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }
    /// <summary>Start of the present 30-day captain period (M-13.4).</summary>
    public DateTimeOffset PeriodFrom { get; set; }
    /// <summary>Earned Plus periods not yet used.</summary>
    public int FreePeriods { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public CaptainEnd? EndReason { get; set; }
}

/// <summary>A household's typed receipt line (M-17); never shown with the household.</summary>
public class PriceReport : IdRow
{
    public int HouseholdId { get; set; }
    public int ProductId { get; set; }
    public int AreaId { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public decimal Paid { get; set; }
    public string? Shop { get; set; }
    public DateOnly SeenOn { get; set; }
    public string? CardFingerprint { get; set; }
    public string? AddressKey { get; set; }
}

/// <summary>A difference between the provider's book and the payments (Y-8): a case.</summary>
public class ReconcileMismatch : IdRow
{
    public string Key { get; set; } = "";
    public string? ProviderRef { get; set; }
    public string Text { get; set; } = "";
    public DateTimeOffset? DoneAt { get; set; }
}
