using Ertad.Data;

namespace Ertad.Contract;

// TECHNICAL.md chapter 14.

// ---- 14.1 Home, groups, wishes, subscriptions ----
public record ToPay(int Count, DateTimeOffset Until, string Text);
public record HomePage(bool IsNew, ToPay? ToPay, List<OrderCard> Deliveries, decimal SavedThisMonth, List<GroupCard> Live, List<GroupCard> Groups);
public enum GroupSort { Closing, Saving, Households }
public record JoinGroup(decimal Amount, decimal? MaxPrice, bool AutoBuy, bool Move = false);
public record SavedThing(string Text, Wish? Wish, int? SubscriptionId, string? AddedTo);
public record Saved(List<SavedThing> Things, string Note);

public record WishSubscription(int Id, string Name);
public record WishGroup(string Code, GroupState State, DateOnly Day, DateTimeOffset ClosesAt, DateTimeOffset? EndsAt, GroupPrice Price);
public record WishCan(bool Change, bool Limits, bool Lower, bool Leave, bool Keep, bool Pay, bool SayNo, bool WishAgain);
public record Wish(int Id, WishState State, Status Status, Product? Product, string? FreeText, string? FreeAmount, string? MatchedFrom, decimal? Amount, decimal? MaxPrice,
    bool AutoBuy, DateOnly? NeededBy, DateTimeOffset? LastsUntil, WishSubscription? Subscription, WishGroup? Group, int? OrderId, WishEnd? EndReason, string? EndText,
    DateTimeOffset? EndedAt, WishCan Can);
public record WishLists(List<Wish> NeedAnswer, List<Wish> Active, List<Wish> Ended);
public record ParseInput(string Text);
public record NearRow(Product Product, decimal Amount, List<string> Notes, ShopPrice? ShopPrice);
public record ListRow(string Written, Product? Product, decimal? Amount, HowOften HowOften, string FreeText, string? FreeAmount, List<NearRow> Near, decimal? MaxPrice,
    List<string> Notes, ShopPrice? ShopPrice, ExistingWish? Existing, PossibleDay? Possible);
public record PossibleDay(DateOnly? Day, DateTimeOffset? ClosesAt, string? GroupCode, DateOnly FirstDay, string Text);
public record WishInput(int? ProductId, string? FreeText, string? FreeAmount, decimal? Amount, HowOften HowOften, decimal? MaxPrice, bool AutoBuy, DateOnly? NeededBy);
public record WishRows(List<WishInput> Rows);
public record WishChange(decimal Amount, decimal? MaxPrice, bool AutoBuy, DateOnly? NeededBy);

public record BasketLine(Product Product, decimal Amount, ShopPrice? ShopPrice);
public record Basket(int Id, string Name, Rhythm Rhythm, bool Suggested, string ForText, List<BasketLine> Items, decimal About, int WithoutPrice, List<ExistingWish> AlreadyIn);
public record ItemInput(int ProductId, decimal Amount, decimal? MaxPrice, bool AutoBuy);
public enum BuyChoice { Automatic, AskMe }
public record SubscriptionInput(string Name, int? BasketId, Rhythm Rhythm, BuyChoice Buy, List<ItemInput> Items);
public record SubscriptionChange(string Name, List<ItemInput> Items);
public record SubscriptionCard(int Id, string Name, Rhythm Rhythm, SubscriptionState State, DateOnly? PausedUntil, int Products, DateOnly? NextDay, DateTimeOffset? ChangeBy, Status Status);
public record SubscriptionLine(Product Product, decimal Amount, decimal? MaxPrice, bool AutoBuy, ShopPrice? ShopPrice);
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
    Status Status, bool CanPay, bool CanNo, bool CanLower, bool CanKeepWish, bool KeepWish, string? Result);
public record CheckoutInfo(CheckoutState State, string Text);
public record PayPage(List<PayItem> Items, decimal ToPayTotal, decimal Held, List<string> Terms, CheckoutInfo? Checkout, bool NeedsAddress);
public record PayLine(int WishId, decimal Price, decimal Amount, Way Way);
public record PayInput(List<PayLine> Items);
public record KeepWishInput(bool KeepWish);
public record AmountInput(decimal Amount);
public record WayInput(Way Way);

// ---- 14.3 Orders, savings, household, Plus ----
public record OrderCard(int Id, Product Product, string? SupplierName, OrderState State, Status Status, Delivery? Delivery, decimal Total, decimal Refunded);
public record OrderLists(List<OrderCard> Coming, List<OrderCard> Past);
public record RefundRow(DateTimeOffset At, decimal Amount, decimal Quantity, RefundReason Reason, string Text);
public record ProblemRow(int Id, ProblemKind Kind, decimal Quantity, string Text, ProblemState State, List<string> Steps, decimal? Refund);
public record OrderPage(int Id, Product Product, string? SupplierName, OrderState State, Status Status, Delivery? Delivery, decimal Total, decimal Refunded,
    string GroupCode, decimal Amount, decimal Price, Comparison? Comparison, string? Code, string? SupplierPhone, int? SupplierId, List<RefundRow> Refunds, List<ProblemRow> Problems,
    bool CanGotIt, bool CanReport, List<ProblemKind> ReportKinds, decimal ReportMost, DateTimeOffset? ReportUntil, bool CanCancel, DateTimeOffset? CancelUntil, decimal? CancelRefund,
    bool CanRate, DateTimeOffset? RateUntil, int? Stars, string? RatingText)
    : OrderCard(Id, Product, SupplierName, State, Status, Delivery, Total, Refunded);
public record ProblemInput(ProblemKind Kind, decimal Quantity, string Text);
public record RatingInput(int Stars, string? Text);

/// <param name="Saved">Order savings and Plus returns paid out in the month, without Plus fees, so no bar is ever made negative by the fee.</param>
/// <param name="PlusFees">Plus fees paid in the month (0 or less), shown as its own row.</param>
public record MonthSaved(string Month, decimal Saved, decimal PlusFees);
public record CategorySaved(Category Category, decimal Saved);
public record SavingsPage(decimal ThisMonth, decimal Total, List<MonthSaved> Months, List<CategorySaved> Categories, decimal PlusReturns, decimal PlusFees, decimal CostMore,
    int NotCompared, List<string> Method);
public enum SavingsKind { Order, PlusReturn, PlusFee }
public record SavingsLine(SavingsKind Kind, int? OrderId, DateOnly Date, string Name, Category? Category, decimal? Amount, Unit? Unit, decimal? Price, ShopPrice? ShopPrice,
    decimal? Saved);

public record HouseholdPerson(int Id, string Name, bool IsOwner, bool IsMe, DateOnly Since, bool CanRemove);
public record HouseholdHistory(DateTimeOffset At, string Who, string Text);
public record SavedCard(DateTimeOffset SavedAt);
public record HouseholdPage(int Id, string Name, int AreaId, string AreaName, int People, bool HasBaby, bool HasPets, List<Category> SaveOn, string? Address, string? Phone,
    Way Prefers, Area Area, SavedCard? Card, List<HouseholdPerson> Persons, List<HouseholdHistory> History)
    : Household(Id, Name, AreaId, AreaName);
public record HouseholdInput(string Name, int People, bool HasBaby, bool HasPets, string? Address, string? Phone, Way Prefers);
public record SaveOnInput(List<Category> Categories);
public record LinkAnswer(string Path, DateTimeOffset ExpiresAt);
public record AreaChoice(int AreaId);
public record AreaSubscription(int Id, string Name, DateOnly? OldDay, DateOnly? NewDay, List<string> Ordered);
public record AreaChange(string? Refused, List<string> Texts, List<AreaSubscription> Subscriptions);
public record AccountInfo(string? Refused, List<string> Texts);
public record CardInput(string? ReturnPath);
public record PlusMember(DateOnly Since, DateTimeOffset PaidUntil, bool Renews);
public record PlusPage(decimal Fee, decimal ReturnPercent, PlusMember? Member, decimal Paid, decimal GotBack, bool CanJoin, bool NeedsCard, string Text, string? EndedText);

// ---- 14.4 Test provider ----
public record CheckoutLine(string Text, decimal Amount);
public record TestCheckout(string Id, CheckoutPurpose Purpose, string Title, List<CheckoutLine> Lines, decimal? Total, bool CanSaveCard, CheckoutState State, string ReturnPath);
public record ApproveInput(bool SaveCard);
public record ReturnPathAnswer(string ReturnPath);
