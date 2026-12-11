using Ertad.Data;

namespace Ertad.Contract;

// TECHNICAL.md chapter 14.

// ---- 14.1 Home, groups, wishes, subscriptions ----
public record ToPay(int Count, DateTimeOffset Until, string Text);
/// <param name="Text">"Apples: last day to collect, today at …" (M-2.1).</param>
/// <param name="Text">Product, last day and point, without the code.</param>
/// <param name="Code">The drop's code, shown as a code chip (M-2.1).</param>
/// <param name="Calendar">"Add to my calendar" (M-11): the order page's event, up to the closing time of the last collect day (version 5.2).</param>
public record CollectLine(int OrderId, string Text, string? Code, CalendarEvent Calendar);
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
    string Header, string? FirstDelivery, HomeCaptain? Captain, HomePayer? Payer = null);
/// <param name="Text">"Dato pays for your orders, up to 200.00 ₾ in any 30 days." (M-12)</param>
public record HomePayer(string Name, string Text);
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
/// <param name="Remove">M-12.4: a row the household's payer added, not yet Ordered: one-tap Remove (P /member/wishes/{id}/remove, P /payer/h/{id}/wishes/{id}/remove).</param>
public record WishCan(bool Change, bool Limits, bool Lower, bool Leave, bool Keep, bool Pay, bool SayNo, bool WishAgain, bool Remove = false, bool ChangeWindow = false,
    bool NextSeason = false /* 8.12: ended seasonOver within nextSeasonDays: P /member/wishes/{id}/next-season */);
/// <param name="AddedBy">"Added by Dato" (M-12.4): the wish, or the subscription that made it, was added by the household's payer.</param>
/// <param name="PaidBy">"Dato pays": its order is held or taken on the payer's card.</param>
public record Wish(int Id, WishState State, Status Status, Product? Product, string? FreeText, string? FreeAmount, string? MatchedFrom, decimal? Amount, decimal? MaxPrice,
    bool AutoBuy, LimitFrom LimitFrom, DateOnly? NeededBy, DateTimeOffset? LastsUntil, WishSubscription? Subscription, WishGroup? Group, int? OrderId, WishEnd? EndReason, string? EndText,
    DateTimeOffset? EndedAt, WishCan Can, string? AddedBy = null, string? PaidBy = null, bool Bound = false,
    WindowChoice? Window = null /* a service Yes: its booked window */, string? Place = null /* a service: "14 Vine Street" */,
    List<WindowChoice>? Windows = null /* while can.changeWindow: the winner's windows with room and the booked one (POST /member/wishes/{id}/window) */);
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
    Status Status, bool CanPay, bool CanNo, bool CanLower, bool CanKeepWish, bool KeepWish, string? Result, bool Pending, NextTime? NextTime, CalendarEvent? Calendar,
    string? PaidBy = null, bool Bound = false,
    List<WindowChoice>? Windows = null /* a service: the winner's windows with room, and the chosen one even when full */, WindowChoice? ChosenWindow = null);
/// <param name="Text">"Next time buy automatically up to 2.84 (this price)" or the shop-price offer.</param>
public record NextTime(string Text);
/// <param name="Held">True when the checkout is approved and held at least one item; false when it held nothing (all refused), was declined or expired (warn tone).</param>
public record CheckoutInfo(CheckoutState State, string Text, bool Held);
/// <param name="HeldText">The label of <c>held</c>, naming whose card holds it: "Held on your test card now, not taken", "Held on Levan's card now, not taken", or "Held now, not taken: 3.40 on your test card, 16.20 on Levan's card" (version 5.1).</param>
public record PayPage(List<PayItem> Items, decimal ToPayTotal, decimal Held, List<string> Terms, CheckoutInfo? Checkout, bool NeedsAddress, string? HeldText = null);
/// <param name="WindowIndex">A service: the window chosen (8.11); null: the first with room.</param>
public record PayLine(int WishId, decimal Price, decimal Amount, Way Way, int? WindowIndex = null);
public record WindowIndexInput(int Index);
public record WorkerInput(string FirstName);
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
    bool CanRate, DateTimeOffset? RateUntil, int? Stars, string? RatingText, decimal TakenBack, OrderCaptain? Captain, CaptainClaimInfo? CaptainClaim, string? PaidBy = null,
    string? RefundTo = null, Statement? Statement = null, OrderVisit? Visit = null)
    : OrderCard(Id, Product, SupplierName, State, Status, Delivery, Total, Refunded);
public record ProblemInput(ProblemKind Kind, decimal Quantity, string Text);
public record RatingInput(int Stars, string? Text);
/// <summary>"Keep it" (P-14); null takes the household's own.</summary>
public record KeepInput(AddressInput? Address, string? Phone);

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
public record HouseholdPage(int Id, string Name, int AreaId, string AreaName, int People, bool HasBaby, bool HasPets, List<string> SaveOn, AddressInput? Address,
    string? AddressText, string? Phone, Way Prefers, Area Area, SavedCard? Card, List<HouseholdPerson> Persons, DateTimeOffset? RecoveryCodeAt, List<HouseholdHistory> History, bool AskDelivery, CaptainBox Captain,
    PayerBox Payer, HouseholdKind Kind = HouseholdKind.Home, Company? Company = null)
    : Household(Id, Name, AreaId, AreaName, Prefers, AskDelivery, Address is null ? null : Domain.Addresses.BuildingName(Address.Street, Address.Number), Captain.IsCaptain,
        Payer.Link is { State: PayerLinkState.Active }, Kind);
/// <param name="Text">"Dato pays for your orders, up to 200.00 ₾ in any 30 days." / "Waiting for Dato to accept until Wed 16 Dec, 10:00." / "Dato invited you to …"</param>
/// <param name="CanAccept">A link the payer made for this household (invited by the payer): the household accepts it.</param>
/// <param name="Id">The link shown: "Accept" sends it, so an offer that came in meanwhile is never accepted by mistake.</param>
public record PayerLinkView(PayerLinkState State, string? PayerName, decimal? Limit, string Text, bool CanAccept, bool CanEnd, int Id);
/// <summary>P /household/payer/accept: the offer the household read (<see cref="PayerLinkView.Id"/>).</summary>
public record PayerAcceptInput(int Id);
/// <param name="CanInvite">No Active link and no invitation waiting (version 5.2): "Someone pays for us from abroad" makes a link to send (M-12.1).</param>
/// <param name="Ended">No Active link, and one ended in the last 30 days: "Dato no longer pays for you since Mon 21 Dec, 10:00. …" (version 5.1).</param>
/// <param name="Holds">An Active link: where automatic yeses are held, for the Payment box and the payer section: "Automatic yeses are held on Dato's card while they fit …", "Dato has not saved a card yet, so every price is asked: …" (version 5.1).</param>
public record PayerBox(PayerLinkView? Link, bool CanInvite, string? Ended = null, string? Holds = null);
public record PayerTokenInput(decimal? Limit);
/// <param name="Address">Null clears street, number and flat; an old free-text address (no fields yet) is then kept until fields are saved (M-10.1).</param>
/// <param name="Company">A business: its company (null keeps the stored one); a home: null. The kind is fixed at sign-up (M-14).</param>
public record HouseholdInput(string Name, int People, bool HasBaby, bool HasPets, AddressInput? Address, string? Phone, Way Prefers, Company? Company = null);
/// <summary>P /household/delivery: null keeps the stored one.</summary>
public record DeliveryChoice(Way Prefers, AddressInput? Address, string? Phone);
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
    string NetText, PlusPeriod? Period, PlusReview? Review, bool CanJoin, bool NeedsCard, bool Charging, string Text, string? EndedText, string? FreeText,
    string? PayerText = null /* version 5.2, M-10.3: while a payer link is active */);

// ---- 14.4 Test provider ----
public record CheckoutLine(string Text, decimal Amount);
/// <param name="Foreign">A payer's checkout (payerCard, or a payer paying for its household): "Foreign test card", and approving needs the "3-D Secure (test)" tick (6.2).</param>
public record TestCheckout(string Id, CheckoutPurpose Purpose, string Title, List<CheckoutLine> Lines, decimal? Total, bool CanSaveCard, CheckoutState State, string ReturnPath, bool Foreign = false);
/// <param name="ThreeDs">The "3-D Secure (test)" tick; needed for a foreign test card (Foreign).</param>
public record ApproveInput(bool SaveCard, bool ThreeDs = false);
public record ReturnPathAnswer(string ReturnPath);

// ---- 14.5 Payer (version 5, M-12) ----
/// <param name="Text">"Tamar: 2 prices to pay by Mon 21 Dec, 20:02", or "Tamar: 34.20 ₾ left of 200.00 ₾ in the last 30 days".</param>
/// <param name="Ended">The link ended (version 5.1): "The link ended on Wed 9 Dec, 10:03. Orders already placed go on with your card, …"; only its orders and savings are read, nothing can be added or paid.</param>
/// <param name="Cap">Version 5.2: the limit that applies now: Limit, at most newPayerLimit while the payer is new (M-12.2); null for an ended link.</param>
/// <param name="LimitText">Version 5.2, the Card page: "0.00 ₾ used of 400.00 ₾ in the last 30 days." or, while new, "While you are new: 0.00 ₾ used of 150.00 ₾ in the last 30 days. Your limit of 400.00 ₾ for Tamar applies after 2 deliveries confirmed by code with no dispute."; null for an ended link.</param>
public record PayerHomeHousehold(int Id, string Name, string AreaName, decimal Limit, decimal Used, int ToPay, string Text, string? Ended = null, decimal? Cap = null, string? LimitText = null);
public record PayerInvitation(string HouseholdName, DateTimeOffset ExpiresAt);
public record PayerCard(DateTimeOffset SavedAt, bool Foreign);
/// <param name="Text">"December: you sent 84.20 ₾ and saved 12.40 ₾."</param>
public record PayerMonth(decimal Sent, decimal Saved, string Text);
public record PayerDispute(DateTimeOffset At, string HouseholdName, string Product, DisputeState State, string Text);
public record AutosStopped(DateTimeOffset Until, string Text);
/// <param name="Claims">Its own claim record (R-6): card disputes decided for it in the last recordDays, over all homes it pays for.</param>
public record PayerRecord(int Claims, List<PayerDispute> Disputes, AutosStopped? AutosStopped);
/// <param name="Invitations">Invited by a household (with this payer's email), to accept on Home.</param>
/// <param name="RecoveryAt">Version 5.2 (M-1): when the payer's recovery code was made (null: none yet); P /account/recovery-code makes a new one, shown once.</param>
public record PayerHome(string Name, List<PayerHomeHousehold> Households, List<PayerInvitation> Invitations, PayerCard? Card, bool IsNew, string? NewText, PayerMonth Month, PayerRecord Record,
    DateTimeOffset? RecoveryAt = null);
/// <param name="Text">"34.20 ₾ left of 200.00 ₾ in the last 30 days"</param>
/// <param name="Wishes">The household's list without ended rows; for the payer only can.remove and can.pay may be true.</param>
public record PayerHousehold(int Id, string Name, string AreaName, decimal Limit, decimal Used, decimal Room, string Text, List<Wish> Wishes, List<SubscriptionCard> Subscriptions,
    decimal SavedThisMonth, string? Ended = null);
/// <param name="Waiting">Ordered, not yet in a drop (waiting for the supplier, passed on, a new way to keep), as OrderLists.waiting.</param>
public record PayerOrders(List<DropCard> Coming, List<OrderMonth> Months, List<OrderCard> Waiting);
public record PayerInviteInput(string Email, decimal Limit);
public record LimitInput(decimal Limit);

// ---- 14.6 Captain (version 5, M-13) ----
/// <summary>Home for a captain: the next captain drop with the captain code, or what is left to hand on.</summary>
/// <param name="Text">"Tomorrow: 4 flats' potatoes, 41 kg, 17–20. Your captain code: 615 204"</param>
public record HomeCaptain(string Text, string Link);
/// <param name="Name">"Eka, flat 3": the captain's first name and flat, never more.</param>
/// <param name="HandOnCode">The neighbour's own code for the captain, until handed on.</param>
/// <param name="Text">"With your captain" / "Handed on by your code at 19:02" / "Handed on without code. Not received? Tell us by …"</param>
/// <param name="CanOwnDoor">After "Nobody at home" at the captain's, before the second-try day: P /orders/{id}/own-door.</param>
public record OrderCaptain(string Name, string? HandOnCode, string Text, bool CanOwnDoor);
/// <summary>OrderPage.captainClaim: an order confirmed by a captain code (R-10). A problem of one of these kinds is a captain claim: the problem form shows
/// the text before sending, in place of the supplier's answer time, the refund by time and the claim record.</summary>
public record CaptainClaimInfo(List<ProblemKind> Kinds, string Text);
/// <param name="CaptainOfBuilding">"Eka, flat 3": the building's captain (the household itself when it is).</param>
/// <param name="Why">Why it cannot start: address, taken, a business, or the 90-day rule.</param>
public record CaptainBox(bool IsCaptain, string? CaptainOfBuilding, bool CanStart, string? Why);
/// <param name="Text">"3 of 4 neighbours, 214.00 of 300.00 ₾"</param>
/// <param name="NotCounted">Version 5.2: "Flats 15 and 17 do not count toward free Plus: two households on one flat, or one card used by two households, count for neither." or null</param>
public record CaptainProgress(int Neighbours, int NeededNeighbours, decimal Sum, decimal NeededSum, string Text, string? NotCounted);
/// <param name="Flat">"flat 5"</param>
/// <param name="HandedOn">"by code at 19:02" / "without code"; null while it is still to hand on.</param>
/// <param name="Until">The end of the hand-on time while it is with the captain.</param>
/// <param name="Text">The flat's status in words: "Coming", "With you: hand on by Sun 20 Dec, 19:00", "Handed on by code at 19:02", "Refunded by Ertad: not at home twice" (M-13.3, M-13.6).</param>
/// <param name="DemoCode">Demo only (version 5.1, PRODUCT 13 story step 6): the neighbour's own hand-on code while the order is with the captain, so the presenter can hand on;
/// the neighbours are no one-tap people. Always null outside the demo.</param>
public record CaptainOrder(int Id, string Flat, string Product, decimal Amount, Unit Unit, OrderState State, string? HandedOn, DateTimeOffset? Until, string Text, string? DemoCode = null);
/// <param name="CaptainCode">Until used.</param>
/// <param name="WasHomeUntil">A drop missed twice, not yet reported: "Were you at home? Tell us by …".</param>
/// <param name="Text">The drop's status in words: "Confirmed with your captain code at 18:10", "Not at home twice: your neighbours were refunded by Ertad. It counts on your record.",
/// "You said you were at home. The supplier answers by …", and the answer.</param>
public record CaptainDrop(int Id, string SupplierName, DateOnly Day, Window? Window, string? CaptainCode, DateTimeOffset? WasHomeUntil, List<CaptainOrder> Orders, string Text);
/// <param name="Active">False: the role ended; the page stays for drops still to hand on or report.</param>
public record CaptainPage(string Building, DateOnly Since, bool Active, CaptainProgress Progress, int FreePeriods, List<CaptainDrop> Drops, string Rule);
/// <summary>G /captain, P /captain/hand-on, P /captain/was-home (version 5.2): never a 404 for "not captain".</summary>
/// <param name="Page">Null when the household is not captain and nothing is left with it to hand on, to receive or to report on.</param>
/// <param name="Text">With a null page: "You are not your building's captain now. …"; else null.</param>
public record CaptainAnswer(CaptainPage? Page, string? Text);
public record HandOnInput(int OrderId, string Code);
public record WasHomeInput(int DropId, string Text);
/// <summary>A service order (8.11): its window, the worker's first name once named, and the sentence for the order page.</summary>
public record OrderVisit(WindowChoice Window, string? Worker, string Text);

// ---- 14.7 Receipts (version 5, M-17) ----

/// <param name="Paid">The line total on the receipt.</param>
public record ReceiptLineInput(int ProductId, decimal Amount, decimal Paid);
/// <summary>Only the typed lines: the photo never leaves the browser (8.14).</summary>
public record ReceiptInput(string Shop, DateOnly SeenOn, List<ReceiptLineInput> Lines);
/// <param name="LastHere">The newest price of a group of the product in the household's area, Ordered or Done, within 90 days.</param>
/// <param name="LastDay">The delivery day of that group.</param>
/// <param name="Saving">Paid minus what the amount cost there; below 0 it would have cost more.</param>
/// <param name="Text">"Here on Sat 12 Dec: 1.31 ₾ per kg. On 3 kg you would have saved 1.47 ₾." or "Not in a group yet".</param>
/// <param name="Row">"Wish for it" and "Add to my subscription" (14.1).</param>
public record ReceiptLine(Product Product, decimal Amount, decimal Paid, decimal? LastHere, DateOnly? LastDay, decimal? Saving, string Text, ListRow Row);
/// <param name="Total">The sum of the savings of lines with a price here; null without any.</param>
/// <param name="Saved">True after P /receipts.</param>
public record ReceiptCheck(List<ReceiptLine> Lines, decimal? Total, bool Saved, string Note);
