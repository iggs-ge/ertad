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
/// <param name="PassedUntil">While the order is passed on (8.4): until when other suppliers are asked.</param>
/// <param name="BySupplier">Read by a supplier: never the passed-on sentence with a name.</param>
/// <param name="LastRound">Before the auction: the price of the last ordered round of the product in the area, as members paid it.</param>
public sealed record GroupFacts(Group Group, int Households, decimal Quantity, decimal Automatic, C.ShopPrice? Shop, decimal? Mine, List<Bid> Active, Bid? Winner, Supplier? Current,
    SupplierOrder? Order, DateTimeOffset? PassedUntil = null, bool BySupplier = false, string? LastRound = null, decimal? CeilingNow = null, decimal? MoreNeeded = null, string? Record = null,
    decimal Sure = 0, decimal Maybe = 0, string? Place = null, int NoBids = 0, int Placed = 0)
{
    /// <summary>8.2, M-5.6: Open or Auction and below the trip minimum, or "had no bid" in 2 of the last 3 rounds of the product in the area.</summary>
    public bool Weak => Group.State == GroupState.Open && Group.WaitingFor == WaitingFor.MoreHouseholds
        || Group.State is GroupState.Open or GroupState.Auction && NoBids >= 2;

    /// <summary>"10 kg" while the group waits for more households (7.2), when the ceiling it would have now is known.</summary>
    public string? More => MoreNeeded is { } more ? Texts.Amount(more, Group.Product.Unit) : null;

    /// <summary>A service group waiting for households of its building or street (8.11): "3 households of the building are needed; 1 more."</summary>
    private bool ServiceWaits => Group is { State: GroupState.Open, WaitingFor: WaitingFor.MoreHouseholds, PlaceKey: not null };
    private int Least => (Group.Rules ?? Rules.Default).ServiceMinHouseholds;
    private bool ByBuilding => Group.Product.GroupsBy == GroupsBy.Building;

    /// <summary>"Visit on Sat 19 Dec, 10:00–14:00": the windows of the winner (or the supplier now) of a service group, from E on.</summary>
    public string? Windows => Group.Price is not null && (Order?.Bid ?? Winner)?.Windows is { } windows ? ServiceFlow.VisitText(windows) : null;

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
            var ceilingText = g.CeilingFromShop
                ? $"Never above {Texts.Money(g.Ceiling!.Value)}, {Texts.Number((g.Rules ?? Rules.Default).CeilingMarginPercent)} % below the shop price"
                : $"Never above {Texts.Money(g.Ceiling!.Value)}";
            return new C.LivePrice(lowest, Active.Count, g.Ceiling!.Value, ceilingText, step is null ? null : new C.NextStep(step.From, step.Price, step.From - Quantity));
        }
        if (g.Price is { } price)
            return new C.FinalPrice(price);
        return new C.NoPrice(g.OpensAt, ServiceWaits ? Texts.ServiceWaiting(Least, Households, ByBuilding)
            : g.WaitingFor is { } waiting ? Texts.Waiting(waiting, More) : $"No price yet. Suppliers bid from {Texts.Time(g.OpensAt)}.", LastRound);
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
            return Group.PlaceKey is not null
                ? $"Visit between {Texts.Day(Group.Day.AddDays(-2))} and {Texts.Day(Group.Day)}; the visit times are known after the auction"
                : $"Delivery between {Texts.Day(Group.Day.AddDays(-2))} and {Texts.Day(Group.Day)}; the day and time are known after the auction";
        if (bid.Windows is { } windows)
            return named && Current is { } by ? $"{by.Name}. {ServiceFlow.VisitText(windows)}" : ServiceFlow.VisitText(windows);
        var ways = Texts.List(WishFlow.Ways(bid).Select(w => w == Way.Door ? $"at the door {(bid.DoorFrom is { } f ? Texts.Window(f, bid.DoorTo!.Value) : "")}".TrimEnd()
            : named && bid.PickupPoint is { } p ? $"pickup at {p.Name}" : "pickup"), "or");
        return named && Current is { } s ? $"{s.Name} delivers on {Texts.Day(bid.DeliveryDay)}, {ways}" : $"Delivery on {Texts.Day(bid.DeliveryDay)}, {ways}";
    }

    public string SupplierStateText(bool named, Rules rules) => ServiceWaits ? Texts.SupplierServiceWaiting(Least, Households, ByBuilding)
        : Texts.SupplierGroupText(Group, Lowest, Active.Count, rules, StateText(named), More);

    /// <summary>Why an open group waits, for suppliers (AuctionRow.waiting); null: it opens on time.</summary>
    public string? SupplierWaiting => Group.State != GroupState.Open ? null
        : ServiceWaits ? Texts.SupplierServiceWaiting(Least, Households, ByBuilding) : Texts.SupplierWaiting(Group.WaitingFor, More);

    public string StateText(bool named) => ServiceWaits ? Texts.ServiceWaiting(Least, Households, ByBuilding) : PassedUntil is { } until
        ? named && !BySupplier && Order is { } passed ? Texts.PassedOn(passed.Supplier.Name, until) : Texts.PassedOnAnonymous(until)
        : Texts.GroupText(Group, Lowest, Active.Count, named ? Current?.Name : null,
        Order is { State: SupplierOrderState.WaitingToAccept } o ? o.AcceptUntil ?? o.PlacedAt : null, More);

    public C.GroupCard Card(View v, bool named)
    {
        var price = Price();
        var inside = v.User?.Role is Role.Supplier or Role.Admin;
        var few = !inside && PublicViews.Few(Households, v.Rules); // G-18
        return new C.GroupCard(Group.Code, Map.Product(v, Group.Product), Group.Area.Name, Group.Day, DeliveryText(named), Group.State, StateText(named), Group.ClosesAt, Group.EndsAt,
            few ? null : Households, few ? null : Quantity, inside ? Record : null, price, Shop, Map.Compare(Shop, Of(price), Mine), Mine, Group.State == GroupState.Open ? Group.WaitingFor : null,
            Place, Windows, Group.SeasonId is { } season ? v.Seasons.GetValueOrDefault(season)?.Name : null,
            Weak && !inside ? Texts.WeakGroup : null, few);
    }
}

public static class GroupViews
{
    private static readonly WishState[] Inside = [WishState.InGroup, WishState.Asked, WishState.Yes, WishState.No];
    private static readonly OrderState[] Paid = [OrderState.Ordered, OrderState.ReadyForPickup, OrderState.HandedOver, OrderState.NobodyHome, OrderState.Confirmed, OrderState.NotCollected,
        OrderState.PaidOut];

    /// <summary>"Last price: 1.53 ₾ per kg (Sun 22 Nov)" per open group whose product was ordered in its area before: what Ertad saved there, from real prices only.
    /// Dated by the day its auction ended, the day the price was made: its delivery day can still be ahead.</summary>
    private static async Task<Dictionary<int, string>> LastRounds(View v, List<Group> open)
    {
        if (open.Count == 0)
            return [];
        var products = open.Select(g => g.ProductId).Distinct().ToList();
        var areas = open.Select(g => g.AreaId).Distinct().ToList();
        var past = await v.Db.Groups.AsNoTracking().Where(g => products.Contains(g.ProductId) && areas.Contains(g.AreaId) && g.Price != null && g.EndsAt <= v.Now
                && (g.State == GroupState.Ordered || g.State == GroupState.Done))
            .Select(g => new { g.ProductId, g.AreaId, g.Day, EndsAt = g.EndsAt!.Value, Price = g.Price!.Value }).ToListAsync();
        var result = new Dictionary<int, string>();
        foreach (var g in open)
            if (past.Where(p => p.ProductId == g.ProductId && p.AreaId == g.AreaId && p.Day < g.Day).MaxBy(p => p.EndsAt) is { } last)
                result[g.Id] = $"Last price: {Texts.PricePer(last.Price, g.Product.Unit)} ({Texts.Day(Calendar.Day(last.EndsAt))})";
        return result;
    }

    /// <summary>8.2 record line (M-4): the up to 3 newest ended rounds (Done or Stopped, ended in the last 90 days) of the same product and area, by result.</summary>
    public static async Task<Dictionary<int, string>> Records(AppDb db, DateTimeOffset now, List<Group> groups) =>
        (await Rounds(db, now, groups)).Where(r => Texts.RecordLine(r.Value) is not null).ToDictionary(r => r.Key, r => Texts.RecordLine(r.Value)!);

    /// <summary>The results of the up to 3 newest ended rounds per group, newest first ("ordered", "had no bid", …).</summary>
    private static async Task<Dictionary<int, List<string>>> Rounds(AppDb db, DateTimeOffset now, List<Group> groups)
    {
        if (groups.Count == 0)
            return [];
        var products = groups.Select(g => g.ProductId).Distinct().ToList();
        var areas = groups.Select(g => g.AreaId).Distinct().ToList();
        var from = now.AddDays(-90);
        var ended = await db.Groups.AsNoTracking().Where(g => products.Contains(g.ProductId) && areas.Contains(g.AreaId) && g.EndedAt >= from
                && (g.State == GroupState.Done || g.State == GroupState.Stopped))
            .Select(g => new { g.Id, g.ProductId, g.AreaId, g.EndedAt, g.State, g.StopReason }).ToListAsync();
        return groups.ToDictionary(g => g.Id, g => ended.Where(e => e.ProductId == g.ProductId && e.AreaId == g.AreaId && e.Id != g.Id).OrderByDescending(e => e.EndedAt)
            .ThenByDescending(e => e.Id).Take(3).Select(e => Texts.RoundResult(e.State, e.StopReason)).ToList());
    }

    /// <summary>The newest winning price per open group, as GroupFlow.LastWin, for the ceiling it would have now.</summary>
    private static async Task<Dictionary<int, decimal>> LastWins(View v, List<Group> open)
    {
        if (open.Count == 0)
            return [];
        var products = open.Select(g => g.ProductId).Distinct().ToList();
        var areas = open.Select(g => g.AreaId).Distinct().ToList();
        var from = v.Now.AddDays(-GroupFlow.LastWinDays);
        var won = await v.Db.Groups.AsNoTracking().Where(g => products.Contains(g.ProductId) && areas.Contains(g.AreaId) && g.Price != null && g.EndsAt >= from
                && (g.State == GroupState.Ordered || g.State == GroupState.Done))
            .Select(g => new { g.ProductId, g.AreaId, g.EndsAt, Price = g.Price!.Value }).ToListAsync();
        var result = new Dictionary<int, decimal>();
        foreach (var g in open)
            if (won.Where(w => w.ProductId == g.ProductId && w.AreaId == g.AreaId).MaxBy(w => w.EndsAt) is { } last)
                result[g.Id] = last.Price;
        return result;
    }

    /// <summary>In the order of the query.</summary>
    public static async Task<List<GroupFacts>> Load(View v, IQueryable<Group> query)
    {
        var groups = await query.AsNoTracking().Include(g => g.Product).Include(g => g.Area).Include(g => g.WinningBid!.Supplier).Include(g => g.WinningBid!.PickupPoint).ToListAsync();
        var ids = groups.Select(g => g.Id).ToList();
        var wishes = (await v.Db.Wishes.Where(w => ids.Contains(w.GroupId!.Value) && Inside.Contains(w.State))
            .Select(w => new { w.Id, Group = w.GroupId!.Value, w.State, w.HouseholdId, Amount = w.Amount ?? 0, w.AutoBuy, w.MaxPrice, w.LimitFrom, w.Household.Kind,
                Card = w.Household.CardRef != null || v.Db.PayerLinks.Any(l => l.HouseholdId == w.HouseholdId && l.State == PayerLinkState.Active) })
            .ToListAsync()).ToLookup(w => w.Group);
        // Chapter 5, M-14: a business amount counts in Q only while it is "sure".
        var maybe = await BusinessFlow.Maybe(v.Db, v.Rules, v.Now, [.. groups.Where(g => g.State is GroupState.Open or GroupState.Auction).Select(g => g.Id)]);
        // Ordered: the money was taken, also when it was refunded later (the group's ordered quantity stays what it was).
        var orders = (await v.Db.Orders.Where(o => ids.Contains(o.GroupId) && (Paid.Contains(o.State) || o.State == OrderState.Refunded && o.TakenAt != null)).Select(o => new { o.GroupId, o.HouseholdId, o.Amount, o.State }).ToListAsync()).ToLookup(o => o.GroupId);
        var active = (await v.Db.Bids.AsNoTracking().Where(b => ids.Contains(b.GroupId) && b.State == BidState.Active).ToListAsync()).ToLookup(b => b.GroupId);
        var supplierOrders = (await v.Db.SupplierOrders.AsNoTracking().Include(s => s.Supplier).Include(s => s.Bid.PickupPoint).Where(s => ids.Contains(s.GroupId)).ToListAsync())
            .ToDictionary(s => s.GroupId);
        var shop = await Map.RecentShopPrices(v, [.. groups.Select(g => g.ProductId).Distinct()]);
        var passed = new Dictionary<int, DateTimeOffset>();
        foreach (var so in supplierOrders.Values.Where(s => s.State == SupplierOrderState.WaitingToAccept))
            if (await SupplierOrderFlow.AskingUntil(v.Db, so, groups.Single(g => g.Id == so.GroupId).Rules ?? v.Rules) is { } until)
                passed[so.GroupId] = until;
        var bySupplier = v.Supplier is not null;
        var rounds = await LastRounds(v, groups.Where(g => g.State == GroupState.Open).ToList());
        var wins = await LastWins(v, groups.Where(g => g.State == GroupState.Open && !shop.ContainsKey(g.ProductId)).ToList());

        List<GroupFacts> list = [.. groups.Select(g =>
        {
            var so = supplierOrders.GetValueOrDefault(g.Id);
            var copy = g.ShopPrice is not null ? Map.ShopPrice(g.ShopPrice, g.ShopSource, g.ShopSeenOn) : g.Price is null ? shop.GetValueOrDefault(g.ProductId) : null;
            if (g.State is GroupState.Ordered or GroupState.Done)
            {
                var paid = orders[g.Id].ToList();
                return new GroupFacts(g, paid.Select(o => o.HouseholdId).Distinct().Count(), paid.Sum(o => o.Amount), 0, copy, Sum(paid.Where(o => o.HouseholdId == v.Home?.Id && o.State != OrderState.Refunded).Select(o => o.Amount)),
                    [], g.WinningBid, so?.Supplier ?? g.WinningBid?.Supplier, so, passed.TryGetValue(g.Id, out var until) ? until : null, bySupplier);
            }
            var inside = wishes[g.Id].Where(w => g.State is GroupState.Open or GroupState.Auction ? w.State == WishState.InGroup : w.State != WishState.InGroup).ToList();
            var counted = inside.Where(w => !maybe.Contains(w.Id)).ToList();
            var sure = inside.Where(w => w.Kind == HouseholdKind.Business ? !maybe.Contains(w.Id) : w.AutoBuy && w.Card).Sum(w => w.Amount);
            var facts = new GroupFacts(g, inside.Select(w => w.HouseholdId).Distinct().Count(), g.State == GroupState.Answering ? g.QuantityAtEnd ?? 0 : counted.Sum(w => w.Amount), 0, copy,
                Sum(inside.Where(w => w.HouseholdId == v.Home?.Id).Select(w => w.Amount)), [.. active[g.Id]], g.WinningBid, so?.Supplier ?? g.WinningBid?.Supplier, so, null, bySupplier)
            { Sure = sure, Maybe = inside.Sum(w => w.Amount) - sure };
            // P-8 at the lowest price, else at the ceiling; before the opening at the ceiling it would have now (P-3). After the end nothing buys automatically any more.
            var at = g.State switch
            {
                GroupState.Auction => facts.Lowest ?? g.Ceiling,
                GroupState.Open => GroupFlow.CeilingOf(copy?.Price, copy is null && wins.TryGetValue(g.Id, out var win) ? win : null,
                    [.. inside.Where(w => w.MaxPrice is not null).Select(w => (w.MaxPrice!.Value, w.Amount, w.LimitFrom))], v.Rules.CeilingMarginPercent),
                _ => null,
            };
            // PRODUCT 7.2, 13: an open goods group with no ceiling basis (no shop price, last win or highest price) asks "Add yours?" before its opening time
            // passes, not only once T found it; the read copy only (AsNoTracking), GroupFlow.Open stores it at T.
            if (g.State == GroupState.Open && at is null && g.WaitingFor is null && v.Categories.GetValueOrDefault(g.Product.Category)?.Kind != CategoryKind.Service)
                g.WaitingFor = WaitingFor.NoPriceLimit;
            return facts with { Automatic = at is { } price ? Auction.AutoQuantity(counted.Select(w => (w.Amount, w.MaxPrice, w.AutoBuy)), price) : 0, LastRound = rounds.GetValueOrDefault(g.Id),
                CeilingNow = at };
        })];
        var ended = await Rounds(v.Db, v.Now, groups);
        var places = await Places(v, list);
        // S-3.1: an ended auction counts every bid placed in it (won, lost, offered, price-list rows included), not only the Active ones it no longer has.
        var endedIds = groups.Where(g => g.State is not (GroupState.Open or GroupState.Auction)).Select(g => g.Id).ToList();
        var placed = endedIds.Count == 0 ? [] : await v.Db.Bids.Where(b => endedIds.Contains(b.GroupId)).GroupBy(b => b.GroupId)
            .Select(x => new { x.Key, N = x.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        list = [.. list.Select(f => f with { Record = Texts.RecordLine(ended[f.Group.Id]), Place = places.GetValueOrDefault(f.Group.Id),
            NoBids = ended[f.Group.Id].Count(r => r == "had no bid"), Placed = f.Group.State is GroupState.Open or GroupState.Auction ? f.Active.Count : placed.GetValueOrDefault(f.Group.Id) })];
        return await WithMoreNeeded(v, list);
    }

    /// <summary>The place of each service group (8.11): "14 Vine Street", "Vine Street"; a building of fewer than publicMinHouseholds households reads
    /// "a building on Vine Street" for anybody but its own households, suppliers and admin (G-18).</summary>
    private static async Task<Dictionary<int, string>> Places(View v, List<GroupFacts> list)
    {
        var result = new Dictionary<int, string>();
        foreach (var f in list.Where(f => f.Group.PlaceKey is not null))
        {
            var own = v.Home is { } home && (home.BuildingKey == f.Group.PlaceKey || home.StreetKey == f.Group.PlaceKey) || v.User?.Role is Role.Supplier or Role.Admin;
            if (await ServiceFlow.PlaceName(v.Db, f.Group, !own && PublicViews.Few(f.Households, v.Rules)) is { } name)
                result[f.Group.Id] = name;
        }
        return result;
    }

    /// <summary>7.2: how much more a group waiting for more households needs for its trip; only these few groups pay for the trip value.</summary>
    private static async Task<List<GroupFacts>> WithMoreNeeded(View v, List<GroupFacts> list)
    {
        for (var i = 0; i < list.Count; i++)
        {
            var (f, g) = (list[i], list[i].Group);
            list[i] = f with
            {
                MoreNeeded = g.State == GroupState.Open && g.WaitingFor == WaitingFor.MoreHouseholds
                    ? GroupFlow.MoreNeeded(f.CeilingNow, await GroupFlow.TripValue(v.Db, v.Rules, v.Now, g), v.Rules.MinGroupValue, g.Product.Smallest) : null,
            };
        }
        return list;
    }

    private static decimal? Sum(IEnumerable<decimal> amounts) => amounts.Sum() is var sum and > 0 ? sum : null;

    /// <summary>The supplier's name, way and point from E on: own area, admin, and the winner or current supplier (section 10).</summary>
    public static bool Named(View v, GroupFacts facts) => facts.Group.Price is not null && v.User is { } user && (user.Role == Role.Admin
        || (user.Role == Role.Member && v.Home?.AreaId == facts.Group.AreaId)
        || (user.Role == Role.Supplier && v.Supplier is { } s && (facts.Winner?.SupplierId == s.Id || facts.Current?.Id == s.Id)));

    public static async Task<C.StartPage> Start(View v, int? areaId = null)
    {
        var groups = await Load(v, v.Db.Groups.Where(g => (g.State == GroupState.Open || g.State == GroupState.Auction) && (g.EndsAt ?? g.ClosesAt) > v.Now));
        var best = groups.Where(g => g.Quantity > 0).OrderBy(g => g.Group.State != GroupState.Auction).ThenBy(g => g.Group.WaitingFor is not null).ThenByDescending(g => g.Households).ThenBy(g => g.Group.ClosesAt).ThenBy(g => g.Group.Id).Take(3);
        var areas = await Areas(v);
        var area = areas.FirstOrDefault(a => a.Id == areaId) ?? areas.FirstOrDefault();
        var first = area is null ? null : await v.Db.Areas.AsNoTracking().SingleAsync(a => a.Id == area.Id);
        return new C.StartPage(areas, [.. best.Select(g => g.Card(v, false))], await PublicViews.StartLine(v, areaId), first is null ? null : PublicViews.FirstDelivery(v, first));
    }

    public static async Task<List<C.Area>> Areas(View v) => [.. (await v.Db.Areas.AsNoTracking().OrderBy(a => a.Id).ToListAsync()).Select(a => Map.Area(a, v.Today))];

    /// <summary>Open and Auction groups of the own area (M-4).</summary>
    public static async Task<List<C.GroupCard>> Open(View v, string? category, string? text, C.GroupSort sort)
    {
        // 8.11: a service group only for the households of its building or street
        var (building, street) = (v.Home!.BuildingKey, v.Home.StreetKey);
        var cards = (await Load(v, v.Db.Groups.Where(g => (g.State == GroupState.Open || g.State == GroupState.Auction) && (g.EndsAt ?? g.ClosesAt) > v.Now && g.AreaId == v.Home!.AreaId
            && (g.PlaceKey == null || g.PlaceKey == building || g.PlaceKey == street)
            && (category == null || g.Product.Category == category)).OrderBy(g => g.ClosesAt).ThenBy(g => g.Product.Name))).Where(g => g.Quantity > 0).ToList();
        if (!string.IsNullOrWhiteSpace(text))
        {
            var found = ProductSearch.Find(cards.Select(c => c.Group.Product).DistinctBy(p => p.Id), text).Select(p => p.Id).ToHashSet();
            cards = [.. cards.Where(c => found.Contains(c.Group.ProductId))];
        }
        var result = cards.Select(c => c.Card(v, true));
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
            Role.Member when v.Home is not null => v.Home.AreaId == g.AreaId && (g.PlaceKey is null || g.PlaceKey == v.Home.BuildingKey || g.PlaceKey == v.Home.StreetKey)
                ? C.Viewer.OwnArea : C.Viewer.OtherArea,
            _ => C.Viewer.Visitor,
        };
        var named = Named(v, facts);
        var (captainText, ways) = await CaptainViews.Ways(v, facts.Order?.Bid ?? facts.Winner, g.Product.GroupsBy != GroupsBy.Area);
        var card = facts.Card(v, named);
        var open = g.State is GroupState.Open or GroupState.Auction && v.Now < g.JoinUntil;
        var mine = v.Home is null ? [] : await WishViews.Load(v, v.Db.Wishes.Where(w => w.GroupId == g.Id && w.HouseholdId == v.Home.Id).OrderBy(w => w.Id));
        mine = [.. mine.GroupBy(w => w.Subscription?.Id).Select(same => same.Last())];
        var last = v.Home is null ? [] : await LastAmounts(v, [g.ProductId]);
        string? businessText = null;
        if (open && v.Home is { Kind: HouseholdKind.Business } home && home.AreaId == g.AreaId)
        {
            // M-14: the amount it has in the group, else the one it would join with; the card that would hold it.
            var inGroup = mine.Where(w => w.State == WishState.InGroup).Sum(w => w.Amount ?? 0);
            var cardSaved = v.ActivePayerId is { } payerId ? await v.Db.Payers.AnyAsync(p => p.Id == payerId && p.CardRef != null) : home.CardRef is not null;
            var stopped = v.ActivePayerId is { } stopId && await PayerFlow.StoppedUntil(v.Db, stopId, v.Rules, v.Now) is not null;
            businessText = BusinessFlow.JoinText(home, v.Now, inGroup > 0 ? inGroup : last.GetValueOrDefault(g.ProductId, g.Product.Smallest), g.Product.Unit,
                v.PayerName(v.ActivePayerId), cardSaved, stopped);
        }
        var joinText = businessText is null ? captainText : captainText is null ? businessText : $"{businessText} {captainText}";
        C.Winner? winner = null;
        var shown = facts.Order?.Bid ?? facts.Winner;
        if (named && shown is { } bid && facts.PassedUntil is null)
        {
            var briefs = await SupplierViews.Briefs(v, [bid.SupplierId]);
            winner = new C.Winner(briefs[bid.SupplierId], bid.DeliveryDay, WishFlow.Ways(bid), Map.Window(bid.DoorFrom, bid.DoorTo), Map.Point(bid.PickupPoint));
        }
        return new C.GroupPage(card.Code, card.Product, card.AreaName, card.Day, card.DeliveryText, card.State,
            g.State is GroupState.Open or GroupState.Auction && !open ? "Joining has ended. The auction is being closed now." : card.StateText,
            card.ClosesAt, card.EndsAt, card.Households, card.Quantity, facts.Record, card.Price, card.ShopPrice, card.Comparison, card.Mine,
            viewer, viewer != C.Viewer.OtherArea ? null : v.Home!.AreaId == g.AreaId ? $"This group is for the households of {facts.Place ?? "another building"}. Wish for it and you join the group of your own building or street."
                : $"This group is in {g.Area.Name}, you are in {v.Home!.Area.Name}.",
            CanJoin: open && viewer is C.Viewer.Visitor or C.Viewer.OwnArea && mine.All(w => w.Subscription is not null || w.State != WishState.InGroup),
            SuggestedAmount: await Suggested(v, g.Product, last), mine, g.State == GroupState.Open ? g.WaitingFor : null, g.StopReason,
            viewer == C.Viewer.OwnArea && open ? Map.AutoOffer(g.Product, (await Map.RecentShopPrices(v, [g.ProductId])).GetValueOrDefault(g.ProductId), HowOften.Once) : null, winner,
            Timeline(g, facts.Order), $"/g/{g.Code}", joinText, ways, card.Place, card.Windows, card.Season, card.Weak, card.Few);
    }

    /// <summary>Past steps have their real time, coming ones the planned one.</summary>
    private static List<C.TimelineStep> Timeline(Group g, SupplierOrder? so)
    {
        var stopped = g.State == GroupState.Stopped;
        var opened = g.Rules is not null;
        var ended = g.Price is not null;
        var result = new List<C.TimelineStep>
        {
            // A waiting group has no opening time: the planned one may have passed (7.2).
            !opened && g.State == GroupState.Open && g.WaitingFor is { } waiting
                ? new(C.TimelineKey.AuctionOpens, waiting switch
                {
                    WaitingFor.MoreHouseholds => "Auction opens once enough households join",
                    WaitingFor.NoPriceLimit => "Auction opens once someone gives a highest price",
                    _ => "Auction opens once a supplier serves it",
                }, null, null, false)
                : new(C.TimelineKey.AuctionOpens, opened ? "Auction opened" : "Auction opens", g.OpensAt, null, opened),
            new(C.TimelineKey.JoiningEnds, ended || stopped ? "Joining ended" : "Joining until", stopped && !ended ? g.EndedAt : g.EndsAt ?? g.ClosesAt, null, ended || stopped),
        };
        if (stopped && !ended)
            return result;
        var answerUntil = g.AnswerUntil ?? Calendar.In(g.EndsAt ?? g.ClosesAt, (g.Rules ?? Rules.Default).AnswerHours);
        result.Add(new C.TimelineStep(C.TimelineKey.PayUntil, "Pay until", answerUntil, null, g.State is not (GroupState.Open or GroupState.Auction or GroupState.Answering)));
        if (stopped)
            return result;
        result.Add(new C.TimelineStep(C.TimelineKey.Ordered, "Ordered", so?.AcceptedAt ?? g.OrderedAt ?? answerUntil, null, so?.AcceptedAt is not null));
        result.Add(new C.TimelineStep(C.TimelineKey.Delivery, g.PlaceKey is null ? "Delivery" : "Visit", null, so?.Bid.DeliveryDay ?? g.WinningBid?.DeliveryDay ?? g.Day, g.State == GroupState.Done));
        return result;
    }

    /// <summary>What the household ordered last of each product.</summary>
    /// <summary>M-5.7: a household's amount from a basket that has the product per person (potatoes 1 kg × 2 people = 2 kg), rounded up to the product's
    /// step and capped at its most; a business, or a product in no per-person basket, its last amount; else the smallest.</summary>
    private static async Task<decimal> Suggested(View v, Product product, Dictionary<int, decimal> last)
    {
        if (v.Home is { Kind: not HouseholdKind.Business, People: > 0 } home
            && await v.Db.Baskets.SelectMany(b => b.Items).Where(i => i.ProductId == product.Id && i.PerPerson).Select(i => (decimal?)i.Amount).MinAsync() is { } each)
            return Math.Min(Money.RoundUpTo(each * home.People, product.Smallest), product.MostFor(home.Kind, v.Rules));
        return last.GetValueOrDefault(product.Id, product.Smallest);
    }

    public static async Task<Dictionary<int, decimal>> LastAmounts(View v, IReadOnlyCollection<int> products) =>
        (await v.Db.Orders.Where(o => o.HouseholdId == v.Home!.Id && products.Contains(o.Group.ProductId) && o.TakenAt != null).OrderByDescending(o => o.Id)
            .Select(o => new { o.Group.ProductId, o.Amount, o.Group.Product.Smallest }).ToListAsync())
            .DistinctBy(l => l.ProductId).Where(l => l.Amount % l.Smallest == 0).ToDictionary(l => l.ProductId, l => l.Amount);

    /// <summary>The search of "I want" (M-3.1).</summary>
    public static async Task<List<C.ProductHit>> Products(View v, string? text, string? category, int limit)
    {
        var all = await v.Db.Products.AsNoTracking().Where(p => p.Active && (category == null || p.Category == category)).OrderBy(p => p.Name).ToListAsync();
        var found = (string.IsNullOrWhiteSpace(text) ? all : ProductSearch.Find(all, text)).Take(limit).ToList();
        var ids = found.Select(p => p.Id).ToList();
        var shop = await Map.RecentShopPrices(v, ids);
        var groups = v.Home is null ? [] : await v.Db.Groups.Where(g => g.AreaId == v.Home.AreaId && (g.State == GroupState.Open || g.State == GroupState.Auction)
                && (g.EndsAt ?? g.ClosesAt) > v.Now && ids.Contains(g.ProductId)).OrderBy(g => g.Day)
            .Select(g => new { g.ProductId, Hit = new C.HitGroup(g.Code, g.Day, g.EndsAt ?? g.ClosesAt) }).ToListAsync();
        var last = v.Home is null ? [] : await LastAmounts(v, ids);
        return [.. found.Select(p => new C.ProductHit(Map.Product(v, p), shop.GetValueOrDefault(p.Id), groups.FirstOrDefault(g => g.ProductId == p.Id)?.Hit, last.TryGetValue(p.Id, out var amount) ? amount : null))];
    }
}
