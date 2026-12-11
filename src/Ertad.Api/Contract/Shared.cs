using System.Text.Json.Serialization;
using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Contract;

// The records of TECHNICAL.md chapters 12 and 13, with the names of the TypeScript types. A member that a request may leave out has a default.

public record ExistingWish(int ProductId, string ProductName, decimal Amount, Unit Unit, int? WishId, DateOnly? Day, int? SubscriptionId, string? SubscriptionName);
public record Status(Tone Tone, string Text);
/// <param name="Most">For the viewer: a business member (and its payer) gets most × businessMostTimes (M-14).</param>
/// <param name="Drawing">The product's, else its category's (G-17).</param>
public record Product(int Id, string Name, string Category, Unit Unit, decimal Smallest, decimal Most, string Accept, CategoryKind Kind, GroupsBy GroupsBy, string Drawing,
    ProductSeason? Season);
/// <param name="OpensOn">The next start when not open today ("Opens on 1 Sep").</param>
public record ProductSeason(int Id, string Name, bool Open, DateOnly? OpensOn);
public record CategoryInfo(string Key, string Name, CategoryKind Kind, string Drawing);
public record ServiceWindow(DateOnly Day, TimeOnly From, TimeOnly To, int Visits);
/// <param name="Left">Visits not yet booked.</param>
/// <param name="Text">"Sat 19 Dec, 10:00–14:00"</param>
public record WindowChoice(DateOnly Day, TimeOnly From, TimeOnly To, int Visits, int Index, int Left, string Text);
/// <param name="Flat">Needed for captains and buildings; a house may leave it out.</param>
public record AddressInput(string Street, string Number, string? Flat);
public record ShopPrice(decimal Price, string Source, DateOnly SeenOn);
public record Comparison(decimal Price, string Source, DateOnly SeenOn, int? PercentBelow, decimal Difference, decimal? ForAmount);
public record Area(int Id, string Name, DateOnly NextDeliveryDay);
/// <param name="From">Tbilisi time, "17:00".</param>
public record Window(TimeOnly From, TimeOnly To);
public record PickupPoint(int Id, string Name, string Address, string Hours);
public record SupplierBrief(int Id, string Name, decimal? Rating, int Ratings, bool IsNew);
/// <param name="CollectBy">Pickup: the last collect day as the Ready status says it, "today, Mon 7 Dec, 20:00" or "Tue 8 Dec, in the opening hours".</param>
public record Delivery(Way Way, DateOnly Day, Window? Window, PickupPoint? Point, DateTimeOffset? CollectUntil, string Text, string? CollectBy);
public record Notification(int Id, NotificationKind Kind, DateTimeOffset At, string Title, List<string> Lines, string Link, bool Read);
public record CheckoutStart(string CheckoutPath);
public record ReadInput(List<int>? Ids);
public record UnreadCount(int Unread);
/// <summary>An answer without a body (204).</summary>
public record Nothing;

// ---- 13.1 Account ----
public record SessionUser(int Id, string Name, Role Role);
/// <param name="AskDelivery">Prefers door and the address or phone is missing: the list, the Join dialog and the pay page ask in place (M-3.9, M-5.7, M-6.6).</param>
/// <param name="BuildingName">"14 Vine Street" when street and number are set (8.10).</param>
/// <param name="IsCaptain">An active captain: the menu link "Captain" (M-13).</param>
/// <param name="HasPayer">An Active payer link: the menu link "Payer" (G-8, M-12).</param>
/// <param name="Kind">Home or Business (M-14), fixed at sign-up.</param>
public record Household(int Id, string Name, int AreaId, string AreaName, Way Prefers, bool AskDelivery, string? BuildingName, bool IsCaptain, bool HasPayer = false,
    HouseholdKind Kind = HouseholdKind.Home);
public record SupplierSelf(int Id, string Name, SupplierState State, Plan Plan, bool PayoutConnected);
public record Contact(string Phone, string Email);
/// <summary>D-1 one-tap sign-ins; version 5.1 adds Tamar (the household Dato pays for) and White Cow Dairy (which delivers his orders: "Paid from abroad"),
/// and Corner Cafe (a business household, M-14); Warm Home Service shows the supplier side of a service (S-9).</summary>
public enum DemoPerson { Nino, Keti, Eka, Dato, Tamar, Kartli, WhiteCow, Admin, Cafe, Office, WarmHome, MountainRoot }
public record DemoInfo(DemoPerson[] People);
public record Session(DateTimeOffset Now, DateOnly Today, SessionUser? User, Household? Household, SupplierSelf? Supplier, int Unread, Contact Help, bool PlusOn, bool PlansOn,
    DemoInfo? Demo, List<CategoryInfo> Categories, Terms Terms, PayerSelf? Payer = null);
/// <summary>A payer abroad (M-12): the households of its Active links.</summary>
public record PayerSelf(int Id, List<PayerHouseholdBrief> Households, bool CardSaved);
public record PayerHouseholdBrief(int Id, string Name, string AreaName);
/// <param name="Token">The household's invitation (/send-home/:token): accepted in the same run.</param>
public record PayerSignUp(string Name, string Email, string Password, string? Token = null);
/// <summary>G /payer-invitations/{token}: never the address or members.</summary>
public record PayerInvitationView(string HouseholdName, string AreaName, string InvitedBy, DateTimeOffset ExpiresAt);
/// <summary>The present admin-editable rules /how states (M-10.4), so the help page never promises old numbers.</summary>
public record Terms(int AnswerHours, int ReportHours, int SupplierAnswerHours, int PartAnswerHours, int ConfirmWithoutCodeHours, int CancelAfterTakeoverHours,
    int HandOnHours, int CollectDays, int DecideDays, string ClaimRule);
/// <param name="People">A business: 1.</param>
/// <param name="Company">A business only (M-14).</param>
public record NewHousehold(int AreaId, int People, bool HasBaby, bool HasPets, HouseholdKind Kind = HouseholdKind.Home, Company? Company = null);
/// <param name="Code">9 digits, format checked, unique among households.</param>
/// <param name="UsualOrder">"about 20 l milk and 25 kg flour a week", in place of people.</param>
public record Company(string Name, string Code, string UsualOrder);
/// <summary>M-14: the printable statement of a business's order. Ertad makes no tax document; the supplier issues its own invoice.</summary>
/// <param name="Day">The delivery day.</param>
/// <param name="Total">What was kept: the total less refunds.</param>
public record Statement(DateOnly Day, string Product, decimal Amount, Unit Unit, decimal UnitPrice, decimal Total, string Supplier, string Company, string CompanyCode);
public record SignUp(string Name, string Email, string Password, NewHousehold Household);
public record DoorInput(List<int> AreaIds, Window Window);
/// <param name="OpenDays">1+ (S-1.1).</param>
/// <param name="Opens">Before Closes.</param>
public record PointInput(int? Id, string Name, string Address, List<Weekday> OpenDays, TimeOnly Opens, TimeOnly Closes);
/// <param name="AutoAccept">S-7.4; the sign-up form sends true.</param>
public record SupplierSignUp(string CompanyName, string Contact, string Phone, List<string> Categories, List<int> AreaIds, DoorInput? Door, List<PointInput> PickupPoints,
    bool AutoAccept, string CompanyCode, string Email, string Password, bool AcceptTerms);
public record SupplierProfileChange(string CompanyName, string Contact, string Phone, List<string> Categories, List<int> AreaIds, DoorInput? Door, List<PointInput> PickupPoints,
    bool AutoAccept, string Email);
/// <param name="RecoveryCode">"k7Qm-2xTp-9bWe", shown once (M-1).</param>
public record SignedUp(Session Session, string RecoveryCode);
public record RecoverInput(string Email, string Code, string Password);
public record CodeAnswer(string Code);
public record SignIn(string Email, string Password);
public record EmailInput(string Email);
public record TextAnswer(string Text);
public record DemoSignIn(DemoPerson As);
public record JoinAccount(string Token, string Name, string Email, string Password);
public record TokenInput(string Token);
public record NewPassword(string Token, string Password);
public record PersonName(string Name);
public record Leaving(string HouseholdName, string? Refused, List<string> Texts);
public record InvitationView(string InvitedBy, string HouseholdName, List<string> Shared, DateTimeOffset ExpiresAt, bool AlreadyMember, Leaving? Leaving);

// ---- 13.2 Visitor ----
/// <param name="Line">M-1.1: "Last 30 days: 19 households in Green Hill paid on average 16 % less than the shop price."; null below the privacy minimum or 1 %.</param>
/// <param name="FirstDelivery">"Your first delivery: about Sun 20 Dec. After that, every week on Sunday." for the chosen or the first area.</param>
public record StartPage(List<Area> Areas, List<GroupCard> Groups, StartLine? Line, string? FirstDelivery);
public record StartLine(string Text, int AreaId);
public record Health(string Status);
public record HitGroup(string Code, DateOnly Day, DateTimeOffset ClosesAt);
public record ProductHit(Product Product, ShopPrice? ShopPrice, HitGroup? Group, decimal? LastAmount);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(NoPrice), "none")]
[JsonDerivedType(typeof(LivePrice), "live")]
[JsonDerivedType(typeof(FinalPrice), "final")]
public abstract record GroupPrice;
/// <param name="LastRound">An open group whose product had an ordered round in the area before: "Last price: 1.53 ₾ per kg (Sun 22 Nov)" (the newest winning price, not the newest round), dated by the end of that auction. All-inclusive, as members pay.</param>
public record NoPrice(DateTimeOffset OpensAt, string Text, string? LastRound = null) : GroupPrice;
public record NextStep(decimal From, decimal Price, decimal Missing);
/// <param name="CeilingText">"Never above 1.60", or with groups.ceiling_from_shop "Never above 1.71, 5 % below the shop price" (M-5.2).</param>
public record LivePrice(decimal? Price, int Bids, decimal Ceiling, string CeilingText, NextStep? Next) : GroupPrice;
public record FinalPrice(decimal Price) : GroupPrice;

/// <param name="Record">8.2: "Last 3 rounds: 1 ordered, 2 had no bid"; null without a round in 90 days.</param>
public record GroupCard(string Code, Product Product, string AreaName, DateOnly Day, string DeliveryText, GroupState State, string StateText, DateTimeOffset ClosesAt,
    DateTimeOffset? EndsAt, int? Households, decimal? Quantity, string? Record, GroupPrice Price, ShopPrice? ShopPrice, Comparison? Comparison, decimal? Mine, WaitingFor? WaitingFor,
    string? Place = null, string? Windows = null, string? Season = null /* 8.12: the event's mark, "New Year feast" */,
    string? Weak = null /* 8.2, M-5.6: members and visitors only */, bool Few = false /* G-18: Households and Quantity null below publicMinHouseholds, but for suppliers and admin */);
public enum Viewer { Visitor, OwnArea, OtherArea, Supplier, Admin }
public record Winner(SupplierBrief Supplier, DateOnly DeliveryDay, List<Way> Ways, Window? Window, PickupPoint? Point);
public enum TimelineKey { AuctionOpens, JoiningEnds, PayUntil, Ordered, Delivery }
public record TimelineStep(TimelineKey Key, string Label, DateTimeOffset? At, DateOnly? Day, bool Done);
public record GroupPage(string Code, Product Product, string AreaName, DateOnly Day, string DeliveryText, GroupState State, string StateText, DateTimeOffset ClosesAt,
    DateTimeOffset? EndsAt, int? Households, decimal? Quantity, string? Record, GroupPrice Price, ShopPrice? ShopPrice, Comparison? Comparison, decimal? Mine,
    Viewer Viewer, string? OtherAreaText, bool CanJoin, decimal SuggestedAmount, List<Wish> MyWishes, WaitingFor? WaitingFor, StopReason? StopReason, AutoOffer? Auto,
    Winner? Winner, List<TimelineStep> Timeline, string SharePath, string? JoinText, List<WayChoice> Ways, string? Place = null, string? Windows = null, string? Season = null,
    string? Weak = null, bool Few = false)
    : GroupCard(Code, Product, AreaName, Day, DeliveryText, State, StateText, ClosesAt, EndsAt, Households, Quantity, Record, Price, ShopPrice, Comparison, Mine, WaitingFor, Place, Windows, Season, Weak, Few);
public record ProfileText(int Stars, string Text, DateOnly Day);
public record SupplierProfile(int Id, string Name, List<string> Categories, List<string> Areas, List<Way> Ways, int Delivered, int? OnTimePercent, decimal? Rating, int Ratings,
    bool IsNew, List<ProfileText> Texts);
public record PlanTerm(Plan Plan, decimal Fee, int? WinsPerMonth, int? Areas, decimal Reduction, string Text);
/// <summary>Public (S-1.3): no commission rate in it (G-12).</summary>
/// <param name="PayoutText">S-1.3 in full, with "not with Ertad" and the captain hand-on.</param>
/// <param name="EarlyText">P-22: when early payout can be switched on, how much, the fee, and what a refund larger than the order holds means.</param>
/// <param name="NoDirectDeals">"No direct deals with households met through Ertad."</param>
/// <param name="NewSupplierText">P-4a.</param>
public record SupplierTerms(bool CommissionOn, List<PlanTerm>? Plans, string PayoutText, string NewSupplierText, List<string> RefundRules, List<string> Thresholds,
    string EarlyText, string NoDirectDeals);
/// <summary>Public demand on /sell (S-1.1): per area and category the open groups, their households, and the groups that stopped in the last 30 days because no supplier bid. No prices (G-12).</summary>
public record DemandRow(string Area, string Category, int Groups, int Households, int NoBid);
public record SellDemand(List<DemandRow> Rows, int NoBidDays);

/// <summary>Monday to Sunday.</summary>
public record Week(DateOnly From, DateOnly To);
/// <param name="Paid">Average per unit, weighted by the amount kept.</param>
public record WeekPrice(Product Product, decimal Paid, ShopPrice? ShopPrice, int? PercentLess, int Households);
/// <summary>G /prices (M-16): the last full week of one area, only rows with publicMinHouseholds or more households, no names.</summary>
public record PricesPage(List<Area> Areas, int AreaId, Week Week, List<WeekPrice> Rows, string? Empty);
/// <summary>G /share/{code} (M-15): a public page of one group for Viber and Facebook groups; numbers only from publicMinHouseholds on (G-18), never a name.</summary>
public record SharePage(string Code, Product Product, string Place, int? Households, decimal? Quantity, bool Few, string EndsText, string? LastText, string Text, string Link,
    string CardPath, string PreviewNote);
/// <summary>A way a join may prefer here (GroupPage.ways); captain: "Collect from your building's captain (flat 3)" (M-13.2).</summary>
public record WayChoice(Way Way, string Text);
