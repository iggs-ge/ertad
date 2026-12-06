using System.Text.Json.Serialization;
using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Contract;

// The records of TECHNICAL.md chapters 12 and 13, with the names of the TypeScript types. A member that a request may leave out has a default.

public record ExistingWish(int ProductId, string ProductName, decimal Amount, Unit Unit, int? WishId, DateOnly? Day, int? SubscriptionId, string? SubscriptionName);
public record Status(Tone Tone, string Text);
public record Product(int Id, string Name, Category Category, Unit Unit, decimal Smallest, decimal Most, string Accept);
public record ShopPrice(decimal Price, string Source, DateOnly SeenOn);
public record Comparison(decimal Price, string Source, DateOnly SeenOn, int? PercentBelow, decimal Difference, decimal? ForAmount);
public record Area(int Id, string Name, DateOnly NextDeliveryDay);
/// <param name="From">Tbilisi time, "17:00".</param>
public record Window(TimeOnly From, TimeOnly To);
public record PickupPoint(int Id, string Name, string Address, string Hours);
public record SupplierBrief(int Id, string Name, decimal? Rating, int Ratings, bool IsNew);
public record Delivery(Way Way, DateOnly Day, Window? Window, PickupPoint? Point, DateTimeOffset? CollectUntil, string Text);
public record Notification(int Id, NotificationKind Kind, DateTimeOffset At, string Title, List<string> Lines, string Link, bool Read);
public record CheckoutStart(string CheckoutPath);
public record ReadInput(List<int>? Ids);
public record UnreadCount(int Unread);
/// <summary>An answer without a body (204).</summary>
public record Nothing;

// ---- 13.1 Account ----
public record SessionUser(int Id, string Name, Role Role);
public record Household(int Id, string Name, int AreaId, string AreaName);
public record SupplierSelf(int Id, string Name, SupplierState State, Plan Plan, bool PayoutConnected);
public record Contact(string Phone, string Email);
public enum DemoPerson { Nino, Keti, Kartli, Admin }
public record DemoInfo(DemoPerson[] People);
public record Session(DateTimeOffset Now, DateOnly Today, SessionUser? User, Household? Household, SupplierSelf? Supplier, int Unread, Contact Help, bool PlusOn, bool PlansOn,
    DemoInfo? Demo);
public record NewHousehold(int AreaId, int People, bool HasBaby, bool HasPets);
public record SignUp(string Name, string Email, string Password, NewHousehold Household);
public record DoorInput(List<int> AreaIds, Window Window);
public record PointInput(int? Id, string Name, string Address, string Hours);
public record SupplierSignUp(string CompanyName, string Contact, string Phone, List<Category> Categories, List<int> AreaIds, DoorInput? Door, List<PointInput> PickupPoints,
    string CompanyCode, string Email, string Password, bool AcceptTerms);
public record SupplierProfileChange(string CompanyName, string Contact, string Phone, List<Category> Categories, List<int> AreaIds, DoorInput? Door, List<PointInput> PickupPoints,
    string Email);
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
public record StartPage(List<Area> Areas, List<GroupCard> Groups);
public record Health(string Status);
public record HitGroup(string Code, DateOnly Day, DateTimeOffset ClosesAt);
public record ProductHit(Product Product, ShopPrice? ShopPrice, HitGroup? Group, decimal? LastAmount);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(NoPrice), "none")]
[JsonDerivedType(typeof(LivePrice), "live")]
[JsonDerivedType(typeof(FinalPrice), "final")]
public abstract record GroupPrice;
public record NoPrice(DateTimeOffset OpensAt, string Text) : GroupPrice;
public record NextStep(decimal From, decimal Price, decimal Missing);
public record LivePrice(decimal? Price, int Bids, decimal Ceiling, NextStep? Next) : GroupPrice;
public record FinalPrice(decimal Price) : GroupPrice;

public record GroupCard(string Code, Product Product, string AreaName, DateOnly Day, string DeliveryText, GroupState State, string StateText, DateTimeOffset ClosesAt,
    DateTimeOffset? EndsAt, int Households, decimal Quantity, GroupPrice Price, ShopPrice? ShopPrice, Comparison? Comparison, decimal? Mine);
public enum Viewer { Visitor, OwnArea, OtherArea, Supplier, Admin }
public record Winner(SupplierBrief Supplier, DateOnly DeliveryDay, List<Way> Ways, Window? Window, PickupPoint? Point);
public enum TimelineKey { AuctionOpens, JoiningEnds, PayUntil, Ordered, Delivery }
public record TimelineStep(TimelineKey Key, string Label, DateTimeOffset? At, DateOnly? Day, bool Done);
public record GroupPage(string Code, Product Product, string AreaName, DateOnly Day, string DeliveryText, GroupState State, string StateText, DateTimeOffset ClosesAt,
    DateTimeOffset? EndsAt, int Households, decimal Quantity, GroupPrice Price, ShopPrice? ShopPrice, Comparison? Comparison, decimal? Mine,
    Viewer Viewer, string? OtherAreaText, bool CanJoin, decimal SuggestedAmount, List<Wish> MyWishes, WaitingFor? WaitingFor, StopReason? StopReason, Winner? Winner,
    List<TimelineStep> Timeline, string SharePath)
    : GroupCard(Code, Product, AreaName, Day, DeliveryText, State, StateText, ClosesAt, EndsAt, Households, Quantity, Price, ShopPrice, Comparison, Mine);
public record ProfileText(int Stars, string Text, DateOnly Day);
public record SupplierProfile(int Id, string Name, List<Category> Categories, List<string> Areas, List<Way> Ways, int Delivered, int? OnTimePercent, decimal? Rating, int Ratings,
    bool IsNew, List<ProfileText> Texts);
public record CategoryTerm(Category Category, decimal CommissionPercent);
public record PlanTerm(Plan Plan, decimal Fee, int? AuctionsPerMonth, int? Areas, decimal Reduction, string Text);
public record SupplierTerms(List<CategoryTerm> Categories, bool CommissionOn, List<PlanTerm>? Plans, string PayoutText, List<string> RefundRules, List<string> Thresholds);
