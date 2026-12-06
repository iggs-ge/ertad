using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>A group with the numbers that are not stored.</summary>
/// <param name="Shop">What its price is compared with: the copy made at E, before that the newest one.</param>
/// <param name="Mine">What the own household wants or gets.</param>
/// <param name="Current">The supplier that delivers now: of the supplier order, else the winner.</param>
public sealed record GroupFacts(Group Group, int Households, decimal Quantity, decimal Automatic, C.ShopPrice? Shop, decimal? Mine, List<Bid> Active, Bid? Winner, Supplier? Current,
    SupplierOrder? Order)
{
    public Auction.Terms? Leader => Auction.Leader(Active.Select(b => b.Terms), Quantity);
    public decimal? Lowest => Leader?.At(Quantity);

    public C.GroupPrice Price()
    {
        var g = Group;
        if (g.State == GroupState.Auction)
        {
            var leader = Leader;
            var lowest = leader?.At(Quantity);
            var step = leader?.Steps.Where(s => s.From > Quantity && s.Price < lowest).OrderBy(s => s.From).FirstOrDefault();
            return new C.LivePrice(lowest, Active.Count, g.Ceiling!.Value, step is null ? null : new C.NextStep(step.From, step.Price, step.From - Quantity));
        }
        if (g.Price is { } price)
            return new C.FinalPrice(price);
        return new C.NoPrice(g.OpensAt, g.WaitingFor is { } waiting ? Texts.Waiting(waiting) : $"No price yet. Suppliers bid from {Texts.Time(g.OpensAt)}.");
    }

    public static decimal? Of(C.GroupPrice price) => price switch
    {
        C.LivePrice p => p.Price,
        C.FinalPrice p => p.Price,
        _ => null,
    };

    /// <summary>G-11: before E the days D − 2 to D, from E the day and way of the supplier, named only for those who may see it.</summary>
    public string DeliveryText(bool named)
    {
        var bid = Order?.Bid ?? Winner;
        if (bid is null)
            return $"Delivery between {Texts.Day(Group.Day.AddDays(-2))} and {Texts.Day(Group.Day)}; the day and time are known after the auction";
        var ways = Texts.List(WishFlow.Ways(bid).Select(w => w == Way.Door ? $"at the door {(bid.DoorFrom is { } f ? Texts.Window(f, bid.DoorTo!.Value) : "")}".TrimEnd()
            : named && bid.PickupPoint is { } p ? $"pickup at {p.Name}" : "pickup"), "or");
        return named && Current is { } s ? $"{s.Name} delivers on {Texts.Day(bid.DeliveryDay)}, {ways}" : $"Delivery on {Texts.Day(bid.DeliveryDay)}, {ways}";
    }

    public string SupplierStateText(bool named, Rules rules) => Texts.SupplierGroupText(Group, Lowest, Active.Count, rules, StateText(named));

    public string StateText(bool named) => Texts.GroupText(Group, Lowest, Active.Count, named ? Current?.Name : null,
        Order is { State: SupplierOrderState.WaitingToAccept } o ? o.AcceptUntil ?? o.PlacedAt : null);

    public C.GroupCard Card(bool named)
    {
        var price = Price();
        return new C.GroupCard(Group.Code, Map.Product(Group.Product), Group.Area.Name, Group.Day, DeliveryText(named), Group.State, StateText(named), Group.ClosesAt, Group.EndsAt,
            Households, Quantity, price, Shop, Map.Compare(Shop, Of(price), Mine), Mine);
    }
}

public static class GroupViews
{
    private static readonly WishState[] Inside = [WishState.InGroup, WishState.Asked, WishState.Yes, WishState.No];
    private static readonly OrderState[] Paid = [OrderState.Ordered, OrderState.ReadyForPickup, OrderState.HandedOver, OrderState.NobodyHome, OrderState.Confirmed, OrderState.NotCollected,
        OrderState.PaidOut];

    /// <summary>In the order of the query.</summary>
    public static async Task<List<GroupFacts>> Load(View v, IQueryable<Group> query)
    {
        var groups = await query.AsNoTracking().Include(g => g.Product).Include(g => g.Area).Include(g => g.WinningBid!.Supplier).Include(g => g.WinningBid!.PickupPoint).ToListAsync();
        var ids = groups.Select(g => g.Id).ToList();
        var wishes = (await v.Db.Wishes.Where(w => ids.Contains(w.GroupId!.Value) && Inside.Contains(w.State))
            .Select(w => new { Group = w.GroupId!.Value, w.State, w.HouseholdId, Amount = w.Amount ?? 0, w.AutoBuy, w.MaxPrice }).ToListAsync()).ToLookup(w => w.Group);
        // Ordered: the money was taken, also when it was refunded later (the group's ordered quantity stays what it was).
        var orders = (await v.Db.Orders.Where(o => ids.Contains(o.GroupId) && (Paid.Contains(o.State) || o.State == OrderState.Refunded && o.TakenAt != null)).Select(o => new { o.GroupId, o.HouseholdId, o.Amount, o.State }).ToListAsync()).ToLookup(o => o.GroupId);
        var active = (await v.Db.Bids.AsNoTracking().Where(b => ids.Contains(b.GroupId) && b.State == BidState.Active).ToListAsync()).ToLookup(b => b.GroupId);
        var supplierOrders = (await v.Db.SupplierOrders.AsNoTracking().Include(s => s.Supplier).Include(s => s.Bid.PickupPoint).Where(s => ids.Contains(s.GroupId)).ToListAsync())
            .ToDictionary(s => s.GroupId);
        var shop = await Map.RecentShopPrices(v, [.. groups.Select(g => g.ProductId).Distinct()]);

        return [.. groups.Select(g =>
        {
            var so = supplierOrders.GetValueOrDefault(g.Id);
            var copy = g.ShopPrice is not null ? Map.ShopPrice(g.ShopPrice, g.ShopSource, g.ShopSeenOn) : g.Price is null ? shop.GetValueOrDefault(g.ProductId) : null;
            if (g.State is GroupState.Ordered or GroupState.Done)
            {
                var paid = orders[g.Id].ToList();
                return new GroupFacts(g, paid.Select(o => o.HouseholdId).Distinct().Count(), paid.Sum(o => o.Amount), 0, copy, Sum(paid.Where(o => o.HouseholdId == v.Home?.Id && o.State != OrderState.Refunded).Select(o => o.Amount)),
                    [], g.WinningBid, so?.Supplier ?? g.WinningBid?.Supplier, so);
            }
            var counted = wishes[g.Id].Where(w => g.State is GroupState.Open or GroupState.Auction ? w.State == WishState.InGroup : w.State != WishState.InGroup).ToList();
            var facts = new GroupFacts(g, counted.Select(w => w.HouseholdId).Distinct().Count(), g.State == GroupState.Answering ? g.QuantityAtEnd ?? 0 : counted.Sum(w => w.Amount), 0, copy,
                Sum(counted.Where(w => w.HouseholdId == v.Home?.Id).Select(w => w.Amount)), [.. active[g.Id]], g.WinningBid, so?.Supplier ?? g.WinningBid?.Supplier, so);
            // P-8 at the lowest price, else at the ceiling; before the opening at the ceiling it would have now (P-3). After the end nothing buys automatically any more.
            var at = g.State switch
            {
                GroupState.Auction => facts.Lowest ?? g.Ceiling,
                GroupState.Open => Money.Ceiling(copy?.Price, [.. counted.Where(w => w.MaxPrice is not null).Select(w => (w.MaxPrice!.Value, w.Amount))]),
                _ => null,
            };
            return facts with { Automatic = at is { } price ? Auction.AutoQuantity(counted.Select(w => (w.Amount, w.MaxPrice, w.AutoBuy)), price) : 0 };
        })];
    }

    private static decimal? Sum(IEnumerable<decimal> amounts) => amounts.Sum() is var sum and > 0 ? sum : null;

    /// <summary>The supplier's name, way and point from E on: own area, admin, and the winner or current supplier (section 10).</summary>
    public static bool Named(View v, GroupFacts facts) => facts.Group.Price is not null && v.User is { } user && (user.Role == Role.Admin
        || (user.Role == Role.Member && v.Home?.AreaId == facts.Group.AreaId)
        || (user.Role == Role.Supplier && v.Supplier is { } s && (facts.Winner?.SupplierId == s.Id || facts.Current?.Id == s.Id)));

    public static async Task<C.StartPage> Start(View v)
    {
        var groups = await Load(v, v.Db.Groups.Where(g => (g.State == GroupState.Open || g.State == GroupState.Auction) && (g.EndsAt ?? g.ClosesAt) > v.Now));
        var best = groups.Where(g => g.Quantity > 0).OrderBy(g => g.Group.State != GroupState.Auction).ThenByDescending(g => g.Households).ThenBy(g => g.Group.ClosesAt).ThenBy(g => g.Group.Id).Take(3);
        return new C.StartPage(await Areas(v), [.. best.Select(g => g.Card(false))]);
    }

    public static async Task<List<C.Area>> Areas(View v) => [.. (await v.Db.Areas.AsNoTracking().OrderBy(a => a.Id).ToListAsync()).Select(a => Map.Area(a, v.Today))];

    /// <summary>Open and Auction groups of the own area (M-4).</summary>
    public static async Task<List<C.GroupCard>> Open(View v, Category? category, string? text, C.GroupSort sort)
    {
        var cards = (await Load(v, v.Db.Groups.Where(g => (g.State == GroupState.Open || g.State == GroupState.Auction) && (g.EndsAt ?? g.ClosesAt) > v.Now && g.AreaId == v.Home!.AreaId
            && (category == null || g.Product.Category == category)).OrderBy(g => g.ClosesAt).ThenBy(g => g.Product.Name))).Where(g => g.Quantity > 0).ToList();
        if (!string.IsNullOrWhiteSpace(text))
        {
            var found = ProductSearch.Find(cards.Select(c => c.Group.Product).DistinctBy(p => p.Id), text).Select(p => p.Id).ToHashSet();
            cards = [.. cards.Where(c => found.Contains(c.Group.ProductId))];
        }
        var result = cards.Select(c => c.Card(true));
        return [.. sort switch
        {
            C.GroupSort.Saving => result.OrderByDescending(c => c.Comparison?.PercentBelow ?? 0),
            C.GroupSort.Households => result.OrderByDescending(c => c.Households),
            _ => result,
        }];
    }

    public static async Task<C.GroupPage> Page(View v, string code)
    {
        var facts = (await Load(v, v.Db.Groups.Where(g => g.Code == code))).SingleOrDefault() ?? throw DomainException.NotFound();
        var g = facts.Group;
        var viewer = v.User?.Role switch
        {
            Role.Admin => C.Viewer.Admin,
            Role.Supplier => C.Viewer.Supplier,
            Role.Member when v.Home is not null => v.Home.AreaId == g.AreaId ? C.Viewer.OwnArea : C.Viewer.OtherArea,
            _ => C.Viewer.Visitor,
        };
        var named = Named(v, facts);
        var card = facts.Card(named);
        var open = g.State is GroupState.Open or GroupState.Auction && v.Now < g.JoinUntil;
        var mine = v.Home is null ? [] : await WishViews.Load(v, v.Db.Wishes.Where(w => w.GroupId == g.Id && w.HouseholdId == v.Home.Id).OrderBy(w => w.Id));
        mine = [.. mine.GroupBy(w => w.Subscription?.Id).Select(same => same.Last())];
        var last = v.Home is null ? [] : await LastAmounts(v, [g.ProductId]);
        C.Winner? winner = null;
        var shown = facts.Order?.Bid ?? facts.Winner;
        if (named && shown is { } bid)
        {
            var briefs = await SupplierViews.Briefs(v, [bid.SupplierId]);
            winner = new C.Winner(briefs[bid.SupplierId], bid.DeliveryDay, WishFlow.Ways(bid), Map.Window(bid.DoorFrom, bid.DoorTo), Map.Point(bid.PickupPoint));
        }
        return new C.GroupPage(card.Code, card.Product, card.AreaName, card.Day, card.DeliveryText, card.State,
            g.State is GroupState.Open or GroupState.Auction && !open ? "Joining has ended. The auction is being closed now." : card.StateText,
            card.ClosesAt, card.EndsAt, card.Households, card.Quantity, card.Price, card.ShopPrice, card.Comparison, card.Mine,
            viewer, viewer == C.Viewer.OtherArea ? $"This group is in {g.Area.Name}, you are in {v.Home!.Area.Name}." : null,
            CanJoin: open && viewer is C.Viewer.Visitor or C.Viewer.OwnArea && mine.All(w => w.Subscription is not null || w.State != WishState.InGroup),
            SuggestedAmount: last.GetValueOrDefault(g.ProductId, g.Product.Smallest), mine, g.State == GroupState.Open ? g.WaitingFor : null, g.StopReason, winner,
            Timeline(g, facts.Order), $"/g/{g.Code}");
    }

    /// <summary>Past steps have their real time, coming ones the planned one.</summary>
    private static List<C.TimelineStep> Timeline(Group g, SupplierOrder? so)
    {
        var stopped = g.State == GroupState.Stopped;
        var opened = g.Rules is not null;
        var ended = g.Price is not null;
        var result = new List<C.TimelineStep>
        {
            new(C.TimelineKey.AuctionOpens, opened ? "Auction opened" : "Auction opens", g.OpensAt, null, opened),
            new(C.TimelineKey.JoiningEnds, ended || stopped ? "Joining ended" : "Joining until", stopped && !ended ? g.EndedAt : g.EndsAt ?? g.ClosesAt, null, ended || stopped),
        };
        if (stopped && !ended)
            return result;
        var answerUntil = g.AnswerUntil ?? Calendar.In(g.EndsAt ?? g.ClosesAt, (g.Rules ?? Rules.Default).AnswerHours);
        result.Add(new C.TimelineStep(C.TimelineKey.PayUntil, "Pay until", answerUntil, null, g.State is not (GroupState.Open or GroupState.Auction or GroupState.Answering)));
        if (stopped)
            return result;
        result.Add(new C.TimelineStep(C.TimelineKey.Ordered, "Ordered", so?.AcceptedAt ?? g.OrderedAt ?? answerUntil, null, so?.AcceptedAt is not null));
        result.Add(new C.TimelineStep(C.TimelineKey.Delivery, "Delivery", null, so?.Bid.DeliveryDay ?? g.WinningBid?.DeliveryDay ?? g.Day, g.State == GroupState.Done));
        return result;
    }

    /// <summary>What the household ordered last of each product.</summary>
    public static async Task<Dictionary<int, decimal>> LastAmounts(View v, IReadOnlyCollection<int> products) =>
        (await v.Db.Orders.Where(o => o.HouseholdId == v.Home!.Id && products.Contains(o.Group.ProductId) && o.TakenAt != null).OrderByDescending(o => o.Id)
            .Select(o => new { o.Group.ProductId, o.Amount, o.Group.Product.Smallest }).ToListAsync())
            .DistinctBy(l => l.ProductId).Where(l => l.Amount % l.Smallest == 0).ToDictionary(l => l.ProductId, l => l.Amount);

    /// <summary>The search of "I want" (M-3.1).</summary>
    public static async Task<List<C.ProductHit>> Products(View v, string? text, Category? category, int limit)
    {
        var all = await v.Db.Products.AsNoTracking().Where(p => p.Active && (category == null || p.Category == category)).OrderBy(p => p.Name).ToListAsync();
        var found = (string.IsNullOrWhiteSpace(text) ? all : ProductSearch.Find(all, text)).Take(limit).ToList();
        var ids = found.Select(p => p.Id).ToList();
        var shop = await Map.RecentShopPrices(v, ids);
        var groups = v.Home is null ? [] : await v.Db.Groups.Where(g => g.AreaId == v.Home.AreaId && (g.State == GroupState.Open || g.State == GroupState.Auction)
                && (g.EndsAt ?? g.ClosesAt) > v.Now && ids.Contains(g.ProductId)).OrderBy(g => g.Day)
            .Select(g => new { g.ProductId, Hit = new C.HitGroup(g.Code, g.Day, g.EndsAt ?? g.ClosesAt) }).ToListAsync();
        var last = v.Home is null ? [] : await LastAmounts(v, ids);
        return [.. found.Select(p => new C.ProductHit(Map.Product(p), shop.GetValueOrDefault(p.Id), groups.FirstOrDefault(g => g.ProductId == p.Id)?.Hit, last.TryGetValue(p.Id, out var amount) ? amount : null))];
    }
}
