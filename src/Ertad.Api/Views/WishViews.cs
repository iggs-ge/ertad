using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

public static class WishViews
{
    private const int EndedDays = 90;
    private static readonly WishState[] OneTimeActive = [WishState.Waiting, WishState.InGroup];

    /// <summary>In the order of the query.</summary>
    public static async Task<List<C.Wish>> Load(View v, IQueryable<Wish> query)
    {
        var wishes = await query.AsNoTracking().Include(w => w.Product).Include(w => w.Subscription).ToListAsync();
        var groupIds = wishes.Where(w => w.GroupId is not null).Select(w => w.GroupId!.Value).Distinct().ToList();
        var groups = groupIds.Count == 0 ? [] : (await GroupViews.Load(v, v.Db.Groups.Where(g => groupIds.Contains(g.Id)))).ToDictionary(g => g.Group.Id);
        var ids = wishes.Select(w => w.Id).ToList();
        var orders = (await v.Db.Orders.AsNoTracking().Include(o => o.SupplierOrder!.Supplier).Include(o => o.Group).Include(o => o.PickupPoint).Where(o => ids.Contains(o.WishId)).OrderByDescending(o => o.Id).ToListAsync())
            .DistinctBy(o => o.WishId).ToDictionary(o => o.WishId);
        var tooEarly = await TooEarly(v, wishes);
        return [.. wishes.Select(w =>
        {
            var facts = w.GroupId is { } id ? groups[id] : null;
            var group = facts?.Group;
            var order = orders.GetValueOrDefault(w.Id);
            var own = order?.GroupId == w.GroupId ? order : null;
            var status = tooEarly.TryGetValue(w.Id, out var day) ? new C.Status(Tone.Warn, $"The first possible delivery day is {Texts.Day(day)}, after your date. Change your date?")
                : w.State == WishState.Ordered && own is not null ? OrderViews.Status(v, own) // as on Home and the order page: ready for pickup, nobody at home, ...
                : Texts.WishStatus(w, group, own, v.Now);
            return new C.Wish(w.Id, w.State, status, w.Product is null ? null : Map.Product(v, w.Product), w.Product is null ? w.FreeText : null, w.FreeAmount,
                w.Product is null ? null : w.FreeText, w.Amount, w.MaxPrice, w.AutoBuy, w.LimitFrom, w.NeededBy, w.LastsUntil, w.Subscription is { } s ? new C.WishSubscription(s.Id, s.Name) : null,
                facts is null ? null : new C.WishGroup(group!.Code, group.State, group.Day, group.ClosesAt, group.EndsAt, facts.Price()), order?.Id,
                w.EndReason, w.State == WishState.Ended ? w.EndText ?? Texts.EndName(w.EndReason) : null, w.EndedAt, WishFlow.Can(w, group, v.Now));
        })];
    }

    public static async Task<C.Wish> One(View v, int id) => (await Load(v, v.Db.Wishes.Where(w => w.Id == id && w.HouseholdId == v.Home!.Id))).Single();

    /// <summary>The first possible day for waiting wishes whose date is before it (W-4).</summary>
    private static async Task<Dictionary<int, DateOnly>> TooEarly(View v, List<Wish> wishes)
    {
        var waiting = wishes.Where(w => w is { State: WishState.Waiting, Product: not null, NeededBy: not null }).ToList();
        if (waiting.Count == 0 || v.Home is null)
            return [];
        var places = await Places.Load(v, [.. waiting.Select(w => w.ProductId!.Value)]);
        return waiting.Select(w => (w.Id, Place: places.Find(w.Product!, w.NeededBy))).Where(x => x.Place.Day is null).ToDictionary(x => x.Id, x => x.Place.FirstDay);
    }

    /// <summary>My list (M-7.1).</summary>
    public static async Task<C.WishLists> Lists(View v)
    {
        var from = v.Now.AddDays(-EndedDays);
        var all = await Load(v, v.Db.Wishes.Where(w => w.HouseholdId == v.Home!.Id && ((w.State != WishState.Ended && w.State != WishState.Received) || w.EndedAt >= from)).OrderBy(w => w.Id));
        var ended = all.Where(w => w.State is WishState.Ended or WishState.Received).ToList();
        var answer = all.Where(w => w.Can.Pay && w.State == WishState.Asked).ToList();
        return new C.WishLists([.. answer.OrderBy(w => w.Group!.Day).ThenBy(w => w.Id)],
            [.. all.Except(ended).Except(answer).OrderBy(w => w.Group?.Day ?? DateOnly.MaxValue).ThenBy(w => w.Product?.Name).ThenBy(w => w.Id)],
            [.. ended.OrderByDescending(w => w.EndedAt).ThenByDescending(w => w.Id)]);
    }

    // ---- Writing a list ----

    /// <summary>Rows to check before anything is saved (M-3.4).</summary>
    public static async Task<List<C.ListRow>> Rows(View v, string text)
    {
        var products = await v.Db.Products.AsNoTracking().Where(p => p.Active).OrderBy(p => p.Name).ToListAsync();
        return await Rows(v, ListParser.Parse(text, products, p => p.MostFor(v.Home?.Kind, v.Rules)));
    }

    /// <summary>"Order again" (M-8.8).</summary>
    public static async Task<List<C.ListRow>> Again(View v, int orderId)
    {
        if (!await v.Db.Orders.AnyAsync(o => o.Id == orderId && o.HouseholdId == v.Home!.Id))
            throw DomainException.NotFound();
        var order = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).SingleAsync(o => o.Id == orderId);
        var product = order.Group.Product;
        return !product.Active ? [] : await Rows(v, [new ParsedRow(product.Name, product, Math.Min(Money.RoundUpTo(order.Amount, product.Smallest), product.MostFor(v.Home!.Kind, v.Rules)), HowOften.Once, product.Name, null, null, [], [])]);
    }

    private static async Task<List<C.ListRow>> Rows(View v, List<ParsedRow> rows)
    {
        List<int> ids = [.. rows.SelectMany(r => r.Near.Select(n => n.Product.Id).Append(r.Product?.Id ?? 0)).Where(id => id > 0).Distinct()];
        var shop = await Map.RecentShopPrices(v, ids);
        var existing = await Existing(v, ids);
        var places = await Places.Load(v, ids);
        return [.. rows.Select(r => new C.ListRow(r.Written, r.Product is null ? null : Map.Product(v, r.Product), r.Amount, r.HowOften, r.FreeText, r.FreeAmount,
            [.. r.Near.Select(n => new C.NearRow(Map.Product(v, n.Product), n.Amount, n.Notes, shop.GetValueOrDefault(n.Product.Id)))], r.MaxPrice, r.Notes,
            r.Product is null ? null : shop.GetValueOrDefault(r.Product.Id),
            r.Product is null ? null : existing.FirstOrDefault(e => e.ProductId == r.Product.Id && (r.HowOften == HowOften.Once) == (e.WishId is not null)),
            r.Product is null || r.HowOften != HowOften.Once ? null : places.Possible(r.Product, null),
            r.Product is null ? null : Map.AutoOffer(r.Product, shop.GetValueOrDefault(r.Product.Id), r.HowOften)))];
    }

    /// <summary>Where these products are already: one-time wishes, and active or paused subscriptions.</summary>
    public static async Task<List<C.ExistingWish>> Existing(View v, IReadOnlyCollection<int> products)
    {
        var wishes = await v.Db.Wishes.Where(w => w.HouseholdId == v.Home!.Id && w.SubscriptionId == null && OneTimeActive.Contains(w.State) && products.Contains(w.ProductId!.Value)).OrderBy(w => w.Id)
            .Select(w => new C.ExistingWish(w.ProductId!.Value, w.Product!.Name, w.Amount!.Value, w.Product.Unit, w.Id, w.Day, null, null)).ToListAsync();
        return [.. wishes, .. await v.Db.Subscriptions.Where(s => s.HouseholdId == v.Home!.Id && s.State != SubscriptionState.Cancelled).OrderBy(s => s.Id)
            .SelectMany(s => s.Items, (s, i) => new { s, i }).Where(x => products.Contains(x.i.ProductId))
            .Select(x => new C.ExistingWish(x.i.ProductId, x.i.Product.Name, x.i.Amount, x.i.Product.Unit, null, null, x.s.Id, x.s.Name)).ToListAsync()];
    }

    public static async Task<C.PossibleDay> Possible(View v, int productId, DateOnly? neededBy)
    {
        var product = await v.Db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == productId) ?? throw DomainException.NotFound();
        return (await Places.Load(v, [productId])).Possible(product, neededBy);
    }
}

/// <summary>Which group a wish would come to, for the area of the own household.</summary>
public sealed record Places(View V, List<OpenGroup> Open)
{
    public static async Task<Places> Load(View v, IReadOnlyCollection<int> products) => new(v, [.. (await v.Db.Groups
        .Where(g => (g.State == GroupState.Open || g.State == GroupState.Auction) && g.AreaId == v.Home!.AreaId && products.Contains(g.ProductId))
        .Select(g => new { g.Id, g.Code, g.ProductId, g.AreaId, g.Day, g.EndsAt, g.ClosesAt }).ToListAsync())
        .Select(g => new OpenGroup(g.Id, g.Code, g.ProductId, g.AreaId, g.Day, g.EndsAt ?? g.ClosesAt))]);

    public Place Find(Product product, DateOnly? neededBy) => Placement.Find(product, V.Categories.GetValueOrDefault(product.Category)?.LongLead == true, V.Home!.Area, Open, neededBy, V.Now, V.Rules);

    public C.PossibleDay Possible(Product product, DateOnly? neededBy)
    {
        var place = Find(product, neededBy);
        var closes = place.Day is { } d ? place.Group?.JoinUntil ?? Calendar.ClosesAt(d, V.Categories.GetValueOrDefault(product.Category)?.LongLead == true, V.Rules) : (DateTimeOffset?)null;
        var text = place.Day is not { } day ? $"The first possible delivery day is {Texts.Day(place.FirstDay)}. Change your date?"
            : place.Group is { } group ? $"There is a group for {Texts.Day(day)}. Joining until {Texts.Time(group.JoinUntil)}."
            : $"We start a group for {Texts.Day(day)}. Others can join until {Texts.Time(closes!.Value)}.";
        return new C.PossibleDay(place.Day, closes, place.Group?.Code, place.FirstDay, text);
    }
}
