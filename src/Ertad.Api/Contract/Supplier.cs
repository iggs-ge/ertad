using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Contract;

// TECHNICAL.md chapters 15 and 16.

// ---- 15 Supplier ----
/// <param name="Counted">Counted wins this month (P-15).</param>
/// <param name="Free">Counted wins a month without a fee.</param>
/// <param name="Fees">Extra-win fees this month so far.</param>
/// <param name="Areas">Areas of the month (8.3).</param>
/// <param name="Text">S-2.2: "You won 3 auctions this month. On Free, from the 6th win 3.00 comes off its payout."</param>
public record Usage(int Counted, int Free, decimal Fees, List<string> Areas, string Text);
/// <param name="Text">"Until your 3rd delivery of 50.00 or more your auctions and open orders in Fresh fruit and vegetables can be worth up to 300.00 together; now 120.00."</param>
public record NewSupplierUse(string Category, decimal Limit, decimal Used, string Text);
public record AuctionRow(int GroupId, string Code, Product Product, string AreaName, DateOnly Day, GroupState State, DateTimeOffset OpensAt, DateTimeOffset? EndsAt,
    int Households, decimal Quantity, decimal AutomaticAtLowest, decimal? Ceiling, decimal? Lowest, int Bids, decimal? MyPrice, bool Leading, BidState? MyBid,
    bool ByPriceList, string? OverLimit, string? Record, string? Waiting /* an open group that waits: why, in place of the opening time (7.2) */, List<TripMate> Trip);
/// <summary>7.2: another open or live group of the same area, category and delivery day that the supplier may bid on. One supplier can win them all and bring them in one trip.</summary>
public record TripMate(int GroupId, Product Product, decimal Quantity, GroupState State);
/// <param name="Debt">6.6: why it cannot bid, with the way to pay.</param>
public record AuctionsPage(Usage? Usage, List<NewSupplierUse> NewSupplier, string? Debt, List<AuctionRow> Coming, List<AuctionRow> Live, List<AuctionRow> Ended, string Text);
public record BidHistory(decimal Price, DateTimeOffset At, bool Mine);
public record BidView(int Id, BidState State, decimal Price, List<PriceStep> Steps, decimal? Minimum, DateOnly DeliveryDay, Window? Door, PickupPoint? PickupPoint,
    decimal CommissionPercent, DateTimeOffset PlacedAt, decimal PriceNow, string? Totals);
/// <param name="MinPrice">BidFloor.</param>
/// <param name="AskAtOrBelow">The form asks the confirmation of P-4 at or below this price.</param>
public record BidForm(decimal MaxPrice, decimal MinPrice, decimal AskAtOrBelow, decimal CommissionPercent, string RateText, string? ExtraWinText, List<DateOnly> Days, Window? Door, List<PickupPoint> Points, decimal MinimumMost);
public record AuctionPage(int GroupId, string Code, Product Product, string AreaName, DateOnly Day, GroupState State, DateTimeOffset OpensAt, DateTimeOffset? EndsAt,
    int Households, decimal Quantity, decimal AutomaticAtLowest, decimal? Ceiling, decimal? Lowest, int Bids, decimal? MyPrice, bool Leading,
    bool ByPriceList, string? OverLimit, string? Record, string StateText, List<BidHistory> History, string? CeilingText, BidView? MyBidView, BidForm? Form, string? CannotBid, string? Result, List<string> Rules, List<TripMate> Trip)
{
    // "myBid" is a BidState in AuctionRow and a BidView here (TECHNICAL.md 15), so the page is its own record.
    [System.Text.Json.Serialization.JsonPropertyName("myBid")] public BidView? MyBidView { get; init; } = MyBidView;
}
/// <param name="Confirmed">P-4: the supplier said "Place it" to the question of confirmNeeded.</param>
public record BidInput(decimal Price, List<PriceStep> Steps, decimal? Minimum, DateOnly DeliveryDay, Window? Door, int? PickupPointId, bool Confirmed = false);
/// <param name="Fee">The extra-win fee when ExtraWinText is set.</param>
/// <param name="Confirm">The P-4 question when it would be asked.</param>
public record BidPreview(decimal PriceNow, decimal Total, decimal Commission, decimal Payout, decimal? Fee, List<PriceStep> RemovedSteps, string? Refusal, string? Confirm, string? ExtraWinText, string Totals);
/// <param name="DayOffset">0 = D, 1 = D − 1, 2 = D − 2.</param>
public record PriceRowInput(int ProductId, List<int> AreaIds, decimal Limit, bool Door, int? PickupPointId, int DayOffset, decimal? Minimum, bool On);
public record PriceRowLive(int GroupId, string AreaName, decimal? MyPrice, decimal? Lowest, bool Leading);
/// <param name="Note">Why it did not bid last (8.8).</param>
public record PriceRowView(int ProductId, List<int> AreaIds, decimal Limit, bool Door, int? PickupPointId, int DayOffset, decimal? Minimum, bool On,
    int Id, Product Product, List<string> AreaNames, Window? DoorWindow, string? Note, List<PriceRowLive> Live);
public record PriceListPage(List<PriceRowView> Rows, List<Product> Products, string Text, string? ExtraWinText);
public record OnInput(bool On);
public record SupplierOrderRow(int Id, int GroupId, Product Product, string AreaName, SupplierOrderState State, bool Takeover, decimal Quantity, int Households, decimal Price,
    decimal? Total, decimal? Commission, decimal? Payout, DateOnly DeliveryDay, List<Way> Ways, DateTimeOffset? AcceptUntil, Status Status);
/// <param name="WaitingForPayout">Accepted or delivering, with every order handed over or ended: nothing left to deliver.</param>
public record SupplierOrderLists(List<SupplierOrderRow> ToAccept, List<SupplierOrderRow> Active, List<SupplierOrderRow> Past, List<SupplierOrderRow> WaitingForPayout);
public record DeliveryCan(bool Handover, bool WithoutCode, bool NobodyHome, bool Ready);
/// <param name="AddressFrom">Door, before AddressFrom(day): "Address and phone from Fri 25 Dec, 10:00" (10).</param>
public record DeliveryRow(int OrderId, int? DropId, decimal Amount, Way Way, string? Household, string? Address, string? Phone, DateTimeOffset? AddressFrom, OrderState State, Status Status, decimal? Delivered,
    DateOnly? SecondTryDay, DeliveryCan Can);
public record SupplierOrderCan(bool Accept, bool Decline, bool CannotDeliver);
/// <param name="Text">8.4: what really happened, never the name of the supplier that took over.</param>
public record PassedOn(DateTimeOffset At, PassOnReason Reason, string Text);
public record SupplierOrderPage(int Id, int GroupId, Product Product, string AreaName, SupplierOrderState State, bool Takeover, decimal Quantity, int Households, decimal Price,
    decimal? Total, decimal? Commission, decimal? Payout, DateOnly DeliveryDay, List<Way> Ways, DateTimeOffset? AcceptUntil, Status Status,
    Window? Window, PickupPoint? Point, List<DeliveryRow> Deliveries, SupplierOrderCan Can, string DeclineText, PassedOn? PassedOn,
    bool WaitingForPayout /* as SupplierOrderLists.WaitingForPayout: nothing left to deliver */,
    string? OfferText /* S-4.1: takeover offer only */)
    : SupplierOrderRow(Id, GroupId, Product, AreaName, State, Takeover, Quantity, Households, Price, Total, Commission, Payout, DeliveryDay, Ways, AcceptUntil, Status);
public record ReasonInput(string Reason);
public record CodeHitOrder(int OrderId, Product Product, decimal Amount, OrderState State);
/// <param name="Orders">The drop's orders not yet handed over; nothing ticked (S-4.3).</param>
public record CodeHit(int DropId, string Household, DateOnly Day, Way Way, Window? Window, PickupPoint? Point, List<CodeHitOrder> Orders);
public record HandoverItem(int OrderId, decimal Delivered);
public record HandoverInput(string Code, List<HandoverItem> Items);
/// <param name="Left">The unticked orders, now a new drop with a new code the household has.</param>
public record HandoverDone(string Text, CodeHit? Left);
public record DropListOrder(int OrderId, int SupplierOrderId, Product Product, decimal Amount, OrderState State, bool SecondTry, DeliveryCan Can);
public record DropListDrop(int DropId, string Household, Way Way, Window? Window, PickupPoint? Point, string? Address, string? Phone, DateTimeOffset? AddressFrom, List<DropListOrder> Orders);
public record DropList(DateOnly Day, List<DateOnly> Days, List<DropListDrop> Drops);
public record SupplierPart(decimal Quantity, decimal Refund, DateTimeOffset Until);
/// <param name="Decision">"Decided by the household's claim record: half refunded, 1.31" (never the count).</param>
/// <param name="ByTime">Accepted because this supplier did not answer in time (R-5).</param>
public record SupplierProblem(int Id, int OrderId, Product Product, string Household, ProblemKind Kind, decimal Quantity, string Text, decimal RefundIfAccepted, ProblemState State,
    DateTimeOffset AnswerUntil, string? Reason, string? Decision, bool CanAnswer, bool CanOfferPart, SupplierPart? Part, bool ByTime);
/// <param name="Rule">How a dispute is decided (R-6), without any household's count.</param>
public record SupplierProblems(List<SupplierProblem> Rows, string Rule, string LostText);
public enum ProblemAnswerKind { Accept, Part, Dispute }
public record ProblemAnswer(ProblemAnswerKind Answer, decimal? Quantity, string? Reason);
/// <param name="Waiting">Sum of the payouts in SupplierMoney.Coming, whatever days are chosen (Held: at most).</param>
public record MoneyTotals(decimal Taken, decimal Refunds, decimal Commission, decimal Payout, decimal Fees, decimal Disputes, decimal Waiting);
/// <summary>Held: a problem of the order is open or disputed, so the payout waits for its answer or decision and may be lower by its refund.</summary>
public enum MoneyRowState { Waiting, Held, Paid, Refunded, Failed }
/// <param name="Until">Waiting: the end of the report time. Held: the answer time of an open problem, or the decision time of a disputed one.</param>
/// <param name="Held">Held only: why and until when, as the supplier reads it.</param>
/// <param name="Disputes">Card disputes taken from this order before payout (6.6), net of those decided for the supplier: Taken − Refunds − Disputes − Commission = Payout.</param>
public record MoneyRow(int OrderId, int SupplierOrderId, string Product, DateOnly Day, decimal Taken, decimal Refunds, decimal Disputes, decimal? Commission, decimal? Payout, MoneyRowState State,
    DateTimeOffset? Until, DateTimeOffset? PaidAt, string? Held);
public record ProInfo(decimal Fee, DateTimeOffset PaidUntil, bool Renews);
public record ChargeRow(DateTimeOffset At, decimal Amount, PaymentState State);
/// <param name="At">The 20:00 it is due; null: "when the problem ends" or while handed over without code.</param>
/// <param name="Text">"Tue 5 Jan, 20:00: 46.80 for 4 orders"</param>
public record ComingPayout(DateTimeOffset? At, decimal Amount, List<MoneyRow> Orders, string Text);
public record PayoutRow(DateTimeOffset At, decimal Supplier, int Orders, decimal Covered, PaymentState State);
/// <param name="Text">"Card dispute, Potatoes, Sat 26 Dec: −9.96"</param>
public record OwedRow(DateTimeOffset At, ChargeKind Kind, decimal Amount, decimal Covered, string Text);
/// <param name="Text">"Pay 9.96 now"</param>
public record DebtView(int ChargeId, decimal Amount, DateTimeOffset Since, string Text);
/// <param name="Coming">Nearest first, whatever From and To say.</param>
/// <param name="Payouts">In From..To, newest first.</param>
/// <param name="PaidOut">Orders paid out in From..To (by paid_out_at), newest first; PaidOutTotal is their sum.</param>
/// <param name="PayoutFailed">S-6: "Payout failed: connect your payout account again. We try again by ourselves on Tue 29 Dec, 18:25."</param>
/// <param name="Charges">The Pro charges.</param>
/// <param name="Owed">Open charges and those of From..To.</param>
/// <param name="ProCompare">On Free: "Last 30 days on Pro: 49.00 for the plan, 21.00 less in fees and 15.60 less commission."</param>
public record SupplierMoney(DateOnly From, DateOnly To, MoneyTotals Totals, List<MoneyRow> Orders, string? PayoutFailed, Plan Plan, bool PlansOn, ProInfo? Pro, decimal ProFee, List<ChargeRow> Charges,
    SavedCard? Card, List<ComingPayout> Coming, List<PayoutRow> Payouts, List<MoneyRow> PaidOut, decimal PaidOutTotal, List<OwedRow> Owed, DebtView? Debt, string? ProCompare, bool ProCharging);
public record PlanInput(Plan Plan);
public record PlanAnswer(CheckoutStart? Checkout, SupplierMoney Money);
public record SuspendedView(string Reason, DateTimeOffset Until, bool ByAdmin, string Lifts);
/// <param name="LostTo">Households it lost disputes to in 90 days (R-6).</param>
public record RecordView(SupplierState State, Tone Tone, int Missed, int Late, int LateOf, decimal? Rating, int Ratings, int LostTo, string? Debt, List<string> Thresholds, string? Warning,
    SuspendedView? Suspended);
public record RateRow(string Category, decimal CommissionPercent);
/// <param name="Rates">Its categories at its present plan (Money.Rate, P-12, S-7.1); empty while commission is off.</param>
public record SupplierOwnProfile(string CompanyName, string Contact, string Phone, List<string> Categories, List<int> AreaIds, DoorInput? Door, List<PointInput> PickupPoints,
    bool AutoAccept, string CompanyCode, string Email, bool PayoutConnected, Plan Plan, List<int> DaysToCheck, DateTimeOffset? RecoveryCodeAt, List<RateRow> Rates, SupplierProfile Public,
    RecordView Record);

// ---- 16 Admin ----
public enum NumberKey { HouseholdsWithOrder, GroupsOrdered, GroupsStopped, BidsPerAuction, PriceListBidsPerAuction, SuppliersActive, SuppliersSuspended, Taken, StillHeld, Refunded,
    PaidOut, CardDisputes, DebtsOwed, OperationsPerOrder, Saved }
public enum NumberUnit { Number, Money }
public record OverviewNumber(NumberKey Key, string Label, decimal Value, NumberUnit Unit, string How);
public record StopCount(StopReason Reason, int Count);
/// <param name="Week">Monday of the week.</param>
public record WeekStop(DateOnly Week, StopReason Reason, int Count);
public record Revenue(decimal Commission, decimal ExtraWinFees, decimal Plans, decimal PlusFees, decimal PlusReturns, decimal DisputesReversed, decimal Total, string How);
public record Overview(DateOnly From, DateOnly To, List<OverviewNumber> Numbers, List<StopCount> Stops, List<WeekStop> StopsByWeek, Revenue Revenue);
/// <param name="Part">A declined part: the decision is never below it.</param>
/// <param name="ByRule">What AutoDecide gives at RefundsBy: "On Fri 11 Dec, 13:00 the claim record refunds half: 1.31".</param>
public record CaseProblem(int OrderId, string Product, string Household, string SupplierName, decimal Quantity, decimal RefundIfAll, string HouseholdText, string SupplierReason,
    decimal? Part, string ByRule);
public record CaseWish(string FreeText, string? FreeAmount, string Household, string AreaName);
/// <param name="RefundsBy">When the case answers itself if the admin does nothing: a disputed problem by AutoDecide, a free text wish by FreeTextByTime; else null (the case needs the admin).</param>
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
/// <param name="Lowest">Lowest rate the Plus rule allows while Plus is on: plusReturnPercent + proReduction.</param>
/// <param name="MinCommission">Read only: the Rules' minimum per household order (P-12); not per category.</param>
/// <param name="GroupsBy">Read only: how new products of the category group (goods by area, services by building).</param>
public record CategoryRow(string Key, string Name, CategoryKind Kind, string Drawing, decimal CommissionPercent, decimal NewSupplierLimit, decimal MinCommission, bool LongLead,
    GroupsBy GroupsBy, int Products, decimal? Lowest);
/// <summary>A-4. POST: key (null = made from the name), name, kind, drawing, rate, limit, long lead. PUT: kind and key are ignored. minCommission and groupsBy are not taken.</summary>
public record CategoryInput(decimal CommissionPercent, decimal NewSupplierLimit, string? Key = null, string? Name = null, CategoryKind? Kind = null, string? Drawing = null,
    bool? LongLead = null);
public record AreaInput(string Name, DateOnly FirstDeliveryDay);
public record AreaRow(int Id, string Name, DateOnly FirstDeliveryDay, bool FirstDayFixed, int Households, int Suppliers);
public record PaymentRow(int Id, PaymentKind Kind, PaymentState State, decimal Amount, string Key, string? Reference, string? Error, DateTimeOffset At, int? OrderId,
    int? SupplierId, string? SupplierName, string? Household, bool CanRetry, int Tries, DateTimeOffset? NextTryAt, string Provider, DateOnly? PayoutDay, bool CanDispute, int? DisputeId);
/// <param name="Ours">Ertad's books.</param>
/// <param name="Provider">TestProvider.Balance.</param>
public record HeldRow(int SupplierId, string SupplierName, decimal Ours, decimal Provider);
/// <param name="Ertad">Ertad's balance in the provider's book (6.2): no order's money before payout ever reaches it.</param>
public record PaymentsPage(List<PaymentRow> Rows, List<HeldRow> Held, decimal Ertad);
public record DisputeInput(decimal Amount);
public record DisputeDecision(bool ForSupplier);
public record SettingsInput(Rules Rules, string Phone, string Email);
public record SettingsPage(Rules Rules, string Phone, string Email, bool EmailSetUp, string Note);
public record ProductInput(string Name, string SearchWords, string Category, Unit Unit, decimal Smallest, decimal Most, string Accept, bool Active);
public record ProductRow(string Name, string SearchWords, string Category, Unit Unit, decimal Smallest, decimal Most, string Accept, bool Active,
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
