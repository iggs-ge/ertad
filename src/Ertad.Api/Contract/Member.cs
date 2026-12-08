using Ertad.Data;

namespace Ertad.Contract;

// TECHNICAL.md chapter 14.

// ---- 14.1 Home, groups, wishes, subscriptions ----
public record ToPay(int Count, DateTimeOffset Until, string Text);
/// <param name="Text">"Apples: last day to collect, today at …" (M-2.1).</param>
/// <param name="Text">Product, last day and point, without the code.</param>
/// <param name="Code">The drop's code, shown as a code chip (M-2.1).</param>
public record CollectLine(int OrderId, string Text, string? Code);
/// <summary>M-2.1: an order that waits for the household by a deadline: keep a new delivery way, or say whether it came.</summary>
public enum DecideKind { Keep, GotIt, Part }
/// <param name="Text">"Potatoes: Mountain Root only delivers to the door. Keep it until …, or 13.10 ₾ comes back to your card."</param>
public record DecideLine(int OrderId, DecideKind Kind, string Text, DateTimeOffset Until);
/// <param name="Collect">Pickup orders ReadyForPickup on their last collect day (M-2.1), shown first.</param>
/// <param name="Decide">Orders that wait for an answer of the household, nearest deadline first (M-2.1).</param>
/// <param name="Deliveries">The next 3 drops, without the orders in Collect and Decide.</param>
/// <param name="Header">M-2.1, G-18: "Green Hill · 21 households this week"; "Green Hill · a few neighbours" below the privacy minimum.</param>
/// <param name="FirstDelivery">A household without an order yet: "Your first delivery: about Sun 20 Dec. After that, every week on Sunday."</param>
public record HomePage(bool IsNew, ToPay? ToPay, List<CollectLine> Collect, List<DecideLine> Decide, List<DropCard> Deliveries, decimal SavedThisMonth, List<GroupCard> Live, List<GroupCard> Groups,
    string Header, string? FirstDelivery);
/// <summary>M-11: the web makes the .ics; never another household.</summary>
public record CalendarEvent(string Title, DateTimeOffset Start, DateTimeOffset End, string? Place, string Note);
public record DropOrder(int Id, Product Product, decimal Amount);
/// <summary>One delivery code: household, supplier, day, way, window or point (decision 9).</summary>
/// <param name="Text">"Sunny Pantry, Sat 12 Dec, 17–20": who and when only; the orders are their own lines, the code its own field.</param>
/// <param name="Code">The drop's code; never in Text (M-2.1).</param>
/// <param name="CodeFor">The code chip's label; null: "Your code" (captain and visit labels come with those features).</param>
public record DropCard(int Id, string SupplierName, DateOnly Day, Delivery Delivery, List<DropOrder> Orders, decimal Total, string? Code, string? CodeFor, string Text, CalendarEvent Calendar);
public enum GroupSort { Closing, Saving, Households }
public record JoinGroup(decimal Amount, decimal? MaxPrice, bool AutoBuy, LimitFrom LimitFrom, bool Move = false);
/// <summary>"Buy automatically up to" (M-3.9).</summary>
/// <param name="ShopPrice">The newest shop price within shopPriceDays: the one-tick offer. Null: the member types a limit.</param>
/// <param name="Note">Subscription rows: "Without this, your weekly milk needs a yes every week."</param>
public record AutoOffer(decimal? ShopPrice, string Text, string? Note);
public record SavedThing(string Text, Wish? Wish, int? SubscriptionId, string? AddedTo);
public record Saved(List<SavedThing> Things, string Note);

public record WishSubscription(int Id, string Name);
public record WishGroup(string Code, GroupState State, DateOnly Day, DateTimeOffset ClosesAt, DateTimeOffset? EndsAt, GroupPrice Price);
public record WishCan(bool Change, bool Limits, bool Lower, bool Leave, bool Keep, bool Pay, bool SayNo, bool WishAgain);
public record Wish(int Id, WishState State, Status Status, Product? Product, string? FreeText, string? FreeAmount, string? MatchedFrom, decimal? Amount, decimal? MaxPrice,
    bool AutoBuy, LimitFrom LimitFrom, DateOnly? NeededBy, DateTimeOffset? LastsUntil, WishSubscription? Subscription, WishGroup? Group, int? OrderId, WishEnd? EndReason, string? EndText,
    DateTimeOffset? EndedAt, WishCan Can);
public record WishLists(List<Wish> NeedAnswer, List<Wish> Active, List<Wish> Ended);
public record ParseInput(string Text);
public record NearRow(Product Product, decimal Amount, List<string> Notes, ShopPrice? ShopPrice);
public record ListRow(string Written, Product? Product, decimal? Amount, HowOften HowOften, string FreeText, string? FreeAmount, List<NearRow> Near, decimal? MaxPrice,
    List<string> Notes, ShopPrice? ShopPrice, ExistingWish? Existing, PossibleDay? Possible, AutoOffer? Auto);
public record PossibleDay(DateOnly? Day, DateTimeOffset? ClosesAt, string? GroupCode, DateOnly FirstDay, string Text);
public record WishInput(int? ProductId, string? FreeText, string? FreeAmount, decimal? Amount, HowOften HowOften, decimal? MaxPrice, bool AutoBuy, LimitFrom LimitFrom, DateOnly? NeededBy);
public record WishRows(List<WishInput> Rows);
public record WishChange(decimal Amount, decimal? MaxPrice, bool AutoBuy, LimitFrom LimitFrom, DateOnly? NeededBy);

/// <param name="AutoPrice">The newest shop price within shopPriceDays: the offer of "Buy each item automatically up to its shop price?" (M-7).</param>
public record BasketLine(Product Product, decimal Amount, ShopPrice? ShopPrice, decimal? AutoPrice);
public record Basket(int Id, string Name, Rhythm Rhythm, bool Suggested, string ForText, List<BasketLine> Items, decimal About, int WithoutPrice, List<ExistingWish> AlreadyIn);
public record ItemInput(int ProductId, decimal Amount, decimal? MaxPrice, bool AutoBuy, LimitFrom LimitFrom);
public enum BuyChoice { Automatic, AskMe }
public record SubscriptionInput(string Name, int? BasketId, Rhythm Rhythm, BuyChoice Buy, List<ItemInput> Items);
public record SubscriptionChange(string Name, List<ItemInput> Items);
public record SubscriptionCard(int Id, string Name, Rhythm Rhythm, SubscriptionState State, DateOnly? PausedUntil, int Products, DateOnly? NextDay, DateTimeOffset? ChangeBy, Status Status);
public record SubscriptionLine(Product Product, decimal Amount, decimal? MaxPrice, bool AutoBuy, LimitFrom LimitFrom, ShopPrice? ShopPrice);
public record SubscriptionDay(DateOnly Day, DateTimeOffset ChangeBy, DateTimeOffset? SayNoUntil, bool Skipped, bool CanSkip, bool CanUnskip, List<Wish> Wishes, List<string> Unavailable);
public record SubscriptionPage(int Id, string Name, Rhythm Rhythm, SubscriptionState State, DateOnly? PausedUntil, int Products, DateOnly? NextDay, DateTimeOffset? ChangeBy, Status Status,
    bool IsOwnList, decimal About, List<SubscriptionLine> Items, List<SubscriptionDay> Days, string? LastEffect)
    : SubscriptionCard(Id, Name, Rhythm, State, PausedUntil, Products, NextDay, ChangeBy, Status);
public enum EffectAction { Skip, Pause, Cancel, Change }
public record EffectInput(EffectAction Action, DateOnly? Day = null, List<ItemInput>? Items = null);
public record Effect(string Text, List<string> Stays, List<string> StillComing, bool CanSkipDay);
public record DayInput(DateOnly Day);
public record PauseInput(DateOnly? Until);

// ---- 14.2 Pay ----
public enum PayAnswer { Asked, Yes, No }
public record PayItem(int WishId, string GroupCode, Product Product, decimal Amount, decimal Price, decimal Total, Comparison? Comparison, decimal? MaxPrice, decimal? AboveBy,
    SupplierBrief Supplier, DateOnly DeliveryDay, List<Way> Ways, Window? Window, PickupPoint? Point, Way? Way, DateTimeOffset PayUntil, PayAnswer Answer, bool Automatic,
    Status Status, bool CanPay, bool CanNo, bool CanLower, bool CanKeepWish, bool KeepWish, string? Result, bool Pending, NextTime? NextTime, CalendarEvent? Calendar);
/// <param name="Text">"Next time buy automatically up to 2.84 (this price)" or the shop-price offer.</param>
public record NextTime(string Text);
public record CheckoutInfo(CheckoutState State, string Text);
public record PayPage(List<PayItem> Items, decimal ToPayTotal, decimal Held, List<string> Terms, CheckoutInfo? Checkout, bool NeedsAddress);
public record PayLine(int WishId, decimal Price, decimal Amount, Way Way);
public record PayInput(List<PayLine> Items);
public record KeepWishInput(bool KeepWish);
public record AmountInput(decimal Amount);
public record WayInput(Way Way);

// ---- 14.3 Orders, savings, household, Plus ----
public record OrderCard(int Id, Product Product, string? SupplierName, OrderState State, Status Status, Delivery? Delivery, decimal Total, decimal Refunded);
/// <param name="Months">Past orders by month of delivery, newest first (M-8.1, G-14).</param>
public record OrderLists(List<DropCard> Coming, List<OrderCard> Waiting, List<OrderMonth> Months);
/// <param name="Month">"December 2026".</param>
/// <param name="Total">What the household paid for them, less refunds.</param>
public record OrderMonth(string Month, int Count, decimal Total, List<OrderCard> Orders);
public record RefundRow(DateTimeOffset At, decimal Amount, decimal Quantity, RefundReason Reason, RefundState State, string Text);
public enum KeepNeed { Address, Phone }
/// <summary>"Keep it" after a takeover with another way (P-14).</summary>
/// <param name="Text">"Keep it: door, Sat 26 Dec, 17–20"</param>
/// <param name="Refund">Refunded without it.</param>
public record KeepOffer(Way Way, string Text, DateTimeOffset Until, List<KeepNeed> Needs, decimal Refund);
/// <param name="Text">R-4 sentence.</param>
public record PartOffer(decimal Quantity, decimal Refund, DateTimeOffset Until, string Text, bool CanAnswer);
/// <param name="Decision">"Decided by the rule: you had 2 refunded disputes in 90 days, so half is refunded: 1.31."</param>
/// <param name="ByTime">Accepted because the supplier did not answer in time (R-5), not by the supplier.</param>
public record ProblemRow(int Id, ProblemKind Kind, decimal Quantity, string Text, ProblemState State, List<string> Steps, decimal? Refund, PartOffer? Part, string? Decision, bool ByTime);
public record LeftCode(string Code, List<string> Products);
public record DisputeView(DisputeState State, string Text);
public record PartAnswer(bool Accept);
public record OrderPage(int Id, Product Product, string? SupplierName, OrderState State, Status Status, Delivery? Delivery, decimal Total, decimal Refunded,
    string GroupCode, decimal Amount, decimal Price, Comparison? Comparison, string? Code, int? DropId, LeftCode? LeftCode, string? ConfirmedText, CalendarEvent? Calendar,
    string? SupplierPhone, int? SupplierId, List<RefundRow> Refunds, KeepOffer? Keep, List<ProblemRow> Problems,
    bool CanGotIt, bool CanReport, List<ProblemKind> ReportKinds, decimal ReportMost, DateTimeOffset? ReportUntil, string ClaimRule, DisputeView? Dispute, bool CanCancel, DateTimeOffset? CancelUntil, decimal? CancelRefund,
    bool CanRate, DateTimeOffset? RateUntil, int? Stars, string? RatingText, decimal TakenBack)
    : OrderCard(Id, Product, SupplierName, State, Status, Delivery, Total, Refunded);
public record ProblemInput(ProblemKind Kind, decimal Quantity, string Text);
public record RatingInput(int Stars, string? Text);
/// <summary>"Keep it" (P-14); null takes the household's own.</summary>
public record KeepInput(string? Address, string? Phone);

/// <param name="Saved">Order savings and Plus returns paid out in the month, without Plus fees, so no bar is ever made negative by the fee.</param>
/// <param name="PlusFees">Plus fees paid in the month (0 or less), shown as its own row.</param>
public record MonthSaved(string Month, decimal Saved, decimal PlusFees);
public record CategorySaved(string Category, decimal Saved);
/// <param name="NotCollected">Orders not collected: never a saving (P-17).</param>
public record SavingsPage(decimal ThisMonth, int NotCollected, decimal Total, List<MonthSaved> Months, List<CategorySaved> Categories, decimal PlusReturns, decimal PlusFees, decimal CostMore,
    int NotCompared, List<string> Method);
public enum SavingsKind { Order, PlusReturn, PlusFee }
public record SavingsLine(SavingsKind Kind, int? OrderId, DateOnly Date, string Name, string? Category, decimal? Amount, Unit? Unit, decimal? Price, ShopPrice? ShopPrice,
    decimal? Saved, bool NotCollected);

public record HouseholdPerson(int Id, string Name, bool IsOwner, bool IsMe, DateOnly Since, bool CanRemove, bool CanMakeLink);
public record HouseholdHistory(DateTimeOffset At, string Who, string Text);
public record SavedCard(DateTimeOffset SavedAt);
public record HouseholdPage(int Id, string Name, int AreaId, string AreaName, int People, bool HasBaby, bool HasPets, List<string> SaveOn, string? Address, string? Phone,
    Way Prefers, Area Area, SavedCard? Card, List<HouseholdPerson> Persons, DateTimeOffset? RecoveryCodeAt, List<HouseholdHistory> History, bool AskDelivery)
    : Household(Id, Name, AreaId, AreaName, Prefers, AskDelivery);
public record HouseholdInput(string Name, int People, bool HasBaby, bool HasPets, string? Address, string? Phone, Way Prefers);
/// <summary>P /household/delivery: null keeps the stored one.</summary>
public record DeliveryChoice(Way Prefers, string? Address, string? Phone);
public record SaveOnInput(List<string> Categories);
public record LinkAnswer(string Path, DateTimeOffset ExpiresAt);
public record AreaChoice(int AreaId);
public record AreaSubscription(int Id, string Name, DateOnly? OldDay, DateOnly? NewDay, List<string> Ordered);
public record AreaChange(string? Refused, List<string> Texts, List<AreaSubscription> Subscriptions);
public record AccountInfo(string? Refused, List<string> Texts);
public record CardInput(string? ReturnPath);
public record PlusMember(DateOnly Since, DateTimeOffset PaidUntil, bool Renews);
/// <param name="Text">"1.10 returned, 0.90 coming after delivery"</param>
public record PlusPeriod(DateOnly From, DateOnly To, decimal Returned, decimal Coming, string Text);
/// <param name="Text">"Your Plus period 21 Nov to 20 Dec returned 1.10 for a fee of 2.00. Stop Plus?"</param>
public record PlusReview(string Text);
/// <param name="ReturnPercent">Of what the household pays, never of a commission (G-12).</param>
/// <param name="PaysOffFrom">Money.PaysOffFrom: 134.</param>
/// <param name="Last30Days">Kept amount of the household's orders taken in the last 30 days (5).</param>
/// <param name="Period">The present period.</param>
/// <param name="Review">The newest reviewed period below its fee, while Plus renews.</param>
public record PlusPage(decimal Fee, decimal ReturnPercent, PlusMember? Member, decimal PaysOffFrom, decimal Last30Days, string PaysOffText, decimal Paid, decimal GotBack,
    string NetText, PlusPeriod? Period, PlusReview? Review, bool CanJoin, bool NeedsCard, bool Charging, string Text, string? EndedText);

// ---- 14.4 Test provider ----
public record CheckoutLine(string Text, decimal Amount);
public record TestCheckout(string Id, CheckoutPurpose Purpose, string Title, List<CheckoutLine> Lines, decimal? Total, bool CanSaveCard, CheckoutState State, string ReturnPath);
public record ApproveInput(bool SaveCard);
public record ReturnPathAnswer(string ReturnPath);
