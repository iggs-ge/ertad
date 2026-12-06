using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Contract;

// TECHNICAL.md chapters 15 and 16.

// ---- 15 Supplier ----
public record Usage(int Used, int Limit);
public record AuctionRow(int GroupId, string Code, Product Product, string AreaName, DateOnly Day, GroupState State, DateTimeOffset OpensAt, DateTimeOffset? EndsAt,
    int Households, decimal Quantity, decimal AutomaticAtLowest, decimal? Ceiling, decimal? Lowest, int Bids, decimal? MyPrice, bool Leading, BidState? MyBid);
public record AuctionsPage(Usage? Usage, List<AuctionRow> Coming, List<AuctionRow> Live, List<AuctionRow> Ended, string Text);
public record BidHistory(decimal Price, DateTimeOffset At, bool Mine);
public record BidView(int Id, BidState State, decimal Price, List<PriceStep> Steps, decimal? Minimum, DateOnly DeliveryDay, Window? Door, PickupPoint? PickupPoint,
    decimal CommissionPercent, DateTimeOffset PlacedAt, decimal PriceNow);
public record BidForm(decimal MaxPrice, decimal CommissionPercent, string RateText, List<DateOnly> Days, Window? Door, List<PickupPoint> Points, decimal MinimumMost);
public record AuctionPage(int GroupId, string Code, Product Product, string AreaName, DateOnly Day, GroupState State, DateTimeOffset OpensAt, DateTimeOffset? EndsAt,
    int Households, decimal Quantity, decimal AutomaticAtLowest, decimal? Ceiling, decimal? Lowest, int Bids, decimal? MyPrice, bool Leading,
    string StateText, List<BidHistory> History, BidView? MyBidView, BidForm? Form, string? CannotBid, string? Result, List<string> Rules)
{
    // "myBid" is a BidState in AuctionRow and a BidView here (TECHNICAL.md 15), so the page is its own record.
    [System.Text.Json.Serialization.JsonPropertyName("myBid")] public BidView? MyBidView { get; init; } = MyBidView;
}
public record BidInput(decimal Price, List<PriceStep> Steps, decimal? Minimum, DateOnly DeliveryDay, Window? Door, int? PickupPointId);
public record BidPreview(decimal PriceNow, decimal Total, decimal Commission, decimal Payout, List<PriceStep> RemovedSteps, string? Refusal);
public record SupplierOrderRow(int Id, int GroupId, Product Product, string AreaName, SupplierOrderState State, bool Takeover, decimal Quantity, int Households, decimal Price,
    decimal Total, decimal Commission, decimal Payout, DateOnly DeliveryDay, List<Way> Ways, DateTimeOffset? AcceptUntil, Status Status);
/// <param name="WaitingForPayout">Accepted or delivering, with every order handed over or ended: nothing left to deliver.</param>
public record SupplierOrderLists(List<SupplierOrderRow> ToAccept, List<SupplierOrderRow> Active, List<SupplierOrderRow> Past, List<SupplierOrderRow> WaitingForPayout);
public record DeliveryCan(bool Handover, bool WithoutCode, bool NobodyHome, bool Ready);
public record DeliveryRow(int OrderId, decimal Amount, Way Way, string? Household, string? Address, string? Phone, OrderState State, Status Status, decimal? Delivered,
    DateOnly? SecondTryDay, DeliveryCan Can);
public record SupplierOrderCan(bool Accept, bool Decline, bool CannotDeliver);
public record PassedOn(DateTimeOffset At, PassOnReason Reason);
public record SupplierOrderPage(int Id, int GroupId, Product Product, string AreaName, SupplierOrderState State, bool Takeover, decimal Quantity, int Households, decimal Price,
    decimal Total, decimal Commission, decimal Payout, DateOnly DeliveryDay, List<Way> Ways, DateTimeOffset? AcceptUntil, Status Status,
    Window? Window, PickupPoint? Point, List<DeliveryRow> Deliveries, SupplierOrderCan Can, string DeclineText, PassedOn? PassedOn,
    bool WaitingForPayout /* as SupplierOrderLists.WaitingForPayout: nothing left to deliver */)
    : SupplierOrderRow(Id, GroupId, Product, AreaName, State, Takeover, Quantity, Households, Price, Total, Commission, Payout, DeliveryDay, Ways, AcceptUntil, Status);
public record ReasonInput(string Reason);
public record CodeHit(int SupplierOrderId, Product Product, DeliveryRow Delivery);
public record HandoverInput(string Code, decimal Delivered);
public record SupplierProblem(int Id, int OrderId, Product Product, string Household, ProblemKind Kind, decimal Quantity, string Text, decimal RefundIfAccepted, ProblemState State,
    DateTimeOffset AnswerUntil, string? Reason, string? Decision, bool CanAnswer);
public record ProblemAnswer(bool Accept, string? Reason);
/// <param name="Waiting">Sum of the payouts in SupplierMoney.Coming, whatever days are chosen (Held: at most).</param>
public record MoneyTotals(decimal Taken, decimal Refunds, decimal Commission, decimal Payout, decimal Waiting);
/// <summary>Held: a problem of the order is open or disputed, so the payout waits for its answer or decision and may be lower by its refund.</summary>
public enum MoneyRowState { Waiting, Held, Paid, Refunded, Failed }
/// <param name="Until">Waiting: the end of the report time. Held: the answer time of an open problem, or the decision time of a disputed one.</param>
/// <param name="Held">Held only: why and until when, as the supplier reads it.</param>
public record MoneyRow(int OrderId, int SupplierOrderId, string Product, DateOnly Day, decimal Taken, decimal Refunds, decimal? Commission, decimal? Payout, MoneyRowState State,
    DateTimeOffset? Until, DateTimeOffset? PaidAt, string? Held);
public record ProInfo(decimal Fee, DateTimeOffset PaidUntil, bool Renews);
public record ChargeRow(DateTimeOffset At, decimal Amount, PaymentState State);
/// <param name="Coming">Handed over, payout still to come, whenever the money was taken; commission and payout as they will be without a refund (Held: at most).</param>
/// <param name="PaidOut">Payouts made in the chosen days, whenever the money was taken, newest first; PaidOutTotal is their sum.</param>
public record SupplierMoney(DateOnly From, DateOnly To, MoneyTotals Totals, List<MoneyRow> Orders, Plan Plan, bool PlansOn, ProInfo? Pro, decimal ProFee, List<ChargeRow> Charges,
    SavedCard? Card, List<MoneyRow> Coming, List<MoneyRow> PaidOut, decimal PaidOutTotal);
public record PlanInput(Plan Plan);
public record PlanAnswer(CheckoutStart? Checkout, SupplierMoney Money);
public record SuspendedView(string Reason, DateTimeOffset Until, bool ByAdmin, string Lifts);
public record RecordView(SupplierState State, Tone Tone, int Missed, int Late, int LateOf, decimal? Rating, int Ratings, List<string> Thresholds, string? Warning,
    SuspendedView? Suspended);
public record SupplierOwnProfile(string CompanyName, string Contact, string Phone, List<Category> Categories, List<int> AreaIds, DoorInput? Door, List<PointInput> PickupPoints,
    string CompanyCode, string Email, bool PayoutConnected, Plan Plan, SupplierProfile Public, RecordView Record);

// ---- 16 Admin ----
public enum NumberKey { HouseholdsWithOrder, GroupsOrdered, GroupsStopped, BidsPerAuction, SuppliersActive, SuppliersSuspended, Taken, Refunded, PaidOut, Saved }
public enum NumberUnit { Number, Money }
public record OverviewNumber(NumberKey Key, string Label, decimal Value, NumberUnit Unit, string How);
public record StopCount(StopReason Reason, int Count);
public record Revenue(decimal Commission, decimal Plans, decimal PlusFees, decimal PlusReturns, decimal Total, string How);
public record Overview(DateOnly From, DateOnly To, List<OverviewNumber> Numbers, List<StopCount> Stops, Revenue Revenue);
public record CaseProblem(int OrderId, string Product, string Household, string SupplierName, decimal Quantity, decimal RefundIfAll, string HouseholdText, string SupplierReason);
public record CaseWish(string FreeText, string? FreeAmount, string Household, string AreaName);
public record Case(CaseKind Kind, int Id, DateTimeOffset At, string Title, string Text, DateTimeOffset? RefundsBy, string? Link, CaseProblem? Problem, CaseWish? Wish,
    string? Email = null /* password request: the email that asked */);
public record DecideInput(decimal? Quantity, string Reason);
public record MatchInput(int ProductId, decimal Amount);
public record AdminSupplierRow(int Id, string Name, string CompanyCode, Plan Plan, SupplierState State, RecordView Record, DateOnly Joined);
public record AdminBid(int GroupId, string Product, string AreaName, DateOnly Day, BidState State, decimal Price, DateTimeOffset At);
public record AdminHistory(DateTimeOffset At, string Text);
public record AdminSupplier(int Id, string Name, string CompanyCode, Plan Plan, SupplierState State, RecordView Record, DateOnly Joined,
    string Contact, string Email, string Phone, SupplierProfile Profile, bool PayoutConnected, List<AdminBid> Bids, List<SupplierOrderRow> Orders, List<AdminHistory> History)
    : AdminSupplierRow(Id, Name, CompanyCode, Plan, State, Record, Joined);
public record CategoryRow(Category Category, decimal CommissionPercent, int Products);
public record PercentInput(decimal CommissionPercent);
public record AreaInput(string Name, DateOnly FirstDeliveryDay);
public record AreaRow(int Id, string Name, DateOnly FirstDeliveryDay, bool FirstDayFixed, int Households, int Suppliers);
public record PaymentRow(int Id, PaymentKind Kind, PaymentState State, decimal Amount, string Key, string? Reference, string? Error, DateTimeOffset At, int? OrderId,
    int? SupplierId, string? SupplierName, string? Household, bool CanRetry, string Provider);
public record SettingsInput(Rules Rules, string Phone, string Email);
public record SettingsPage(Rules Rules, string Phone, string Email, bool EmailSetUp, string Note);
public record ProductInput(string Name, string SearchWords, Category Category, Unit Unit, decimal Smallest, decimal Most, string Accept, bool Active);
public record ProductRow(string Name, string SearchWords, Category Category, Unit Unit, decimal Smallest, decimal Most, string Accept, bool Active,
    int Id, bool UnitFixed, ShopPrice? ShopPrice, bool ShopPriceIsOld, int OpenGroups);
public record ShopPriceInput(decimal Price, string Source, DateOnly SeenOn);
public record ShopPriceRow(decimal Price, string Source, DateOnly SeenOn, int Id, bool CanRemove);
public record BasketItemInput(int ProductId, decimal Amount, bool PerPerson);
public record BasketInput(string Name, Rhythm Rhythm, List<BasketItemInput> Items);
public record BasketRowItem(Product Product, decimal Amount, bool PerPerson);
public record BasketRow(int Id, string Name, Rhythm Rhythm, BasketFor SuggestFor, List<BasketRowItem> Items);
public enum ClockStep { Hour, Day, NextEvent }
public record ClockInput(ClockStep To);
public record ClockAnswer(DateTimeOffset Now, string Text);
