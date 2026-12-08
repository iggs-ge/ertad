using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>Public numbers from Ertad's own orders, never a name (M-16, G-18; TECHNICAL 13.2 "Start line and weekly prices").</summary>
public static class PublicViews
{
    /// <summary>The privacy minimum (G-18): a public number about households only from publicMinHouseholds on.</summary>
    public static bool Few(int households, Rules rules) => households < rules.PublicMinHouseholds;

    /// <summary>The last full week, Monday to Sunday, before today.</summary>
    public static (DateOnly From, DateOnly To) LastWeek(DateOnly today)
    {
        var dow = (int)today.DayOfWeek; // Sunday 0
        var sunday = today.AddDays(-(dow == 0 ? 7 : dow));
        return (sunday.AddDays(-6), sunday);
    }

    /// <summary>M-1.1: orders of the last 30 days of the area (without one: the area with the most such households), goods with a group shop price;
    /// null below the privacy minimum or below 1 %.</summary>
    public static async Task<C.StartLine?> StartLine(View v, int? areaId)
    {
        var from = v.Today.AddDays(-30);
        var goods = v.Categories.Values.Where(c => c.Kind == CategoryKind.Goods).Select(c => c.Key).ToList();
        var orders = await v.Db.Orders.AsNoTracking()
            .Where(o => o.ConfirmedAt != null && o.State != OrderState.Refunded && o.DeliveryDay >= from && o.DeliveryDay <= v.Today && o.Amount - o.RefundedQuantity > 0
                && o.Group.ShopPrice != null && goods.Contains(o.Group.Product.Category) && (areaId == null || o.Group.AreaId == areaId))
            .Select(o => new { o.Group.AreaId, Area = o.Group.Area.Name, o.HouseholdId, o.Price, Shop = o.Group.ShopPrice!.Value, Kept = o.Amount - o.RefundedQuantity }).ToListAsync();
        var area = orders.GroupBy(o => (o.AreaId, o.Area)).OrderByDescending(a => a.Select(o => o.HouseholdId).Distinct().Count()).ThenBy(a => a.Key.AreaId).FirstOrDefault();
        if (area is null)
            return null;
        var households = area.Select(o => o.HouseholdId).Distinct().Count();
        if (Few(households, v.Rules) || Money.PercentLess(area.Sum(o => o.Shop * o.Kept), area.Sum(o => o.Price * o.Kept)) is not { } percent)
            return null;
        return new C.StartLine($"Last 30 days: {households} households in {area.Key.Area} paid on average {percent} % less than the shop price.", area.Key.AreaId);
    }

    /// <summary>M-1.1: the first delivery day a wish made now can still reach (its joining has not closed), then the weekly rhythm.</summary>
    public static string FirstDelivery(View v, Area area)
    {
        var day = Calendar.DeliveryDays(area.FirstDeliveryDay, v.Today).First(d => Calendar.ClosesAt(d, false, v.Rules) > v.Now);
        return $"Your first delivery: about {Texts.Day(day)}. After that, every week on {day.DayOfWeek}.";
    }

    /// <summary>G /prices: what an area paid per product last week against the shop price, goods only, only rows with enough households.</summary>
    public static async Task<C.PricesPage> Prices(View v, int? areaId)
    {
        var areas = await GroupViews.Areas(v);
        var area = areas.FirstOrDefault(a => a.Id == areaId) ?? areas.FirstOrDefault() ?? throw DomainException.NotFound();
        var (from, to) = LastWeek(v.Today);
        var goods = v.Categories.Values.Where(c => c.Kind == CategoryKind.Goods).Select(c => c.Key).ToList();
        var orders = await v.Db.Orders.AsNoTracking()
            .Where(o => o.Group.AreaId == area.Id && o.TakenAt != null && o.State != OrderState.Refunded && o.DeliveryDay >= from && o.DeliveryDay <= to
                && o.Amount - o.RefundedQuantity > 0 && goods.Contains(o.Group.Product.Category))
            .Select(o => new { o.Group.ProductId, o.HouseholdId, o.Price, Kept = o.Amount - o.RefundedQuantity }).ToListAsync();
        var products = orders.GroupBy(o => o.ProductId).Where(p => !Few(p.Select(o => o.HouseholdId).Distinct().Count(), v.Rules)).ToList();
        var ids = products.Select(p => p.Key).ToList();
        var rows = await v.Db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        var oldest = to.AddDays(-v.Rules.ShopPriceDays);
        var shops = (await v.Db.ShopPrices.AsNoTracking().Where(s => ids.Contains(s.ProductId) && s.SeenOn <= to && s.SeenOn >= oldest)
                .OrderByDescending(s => s.SeenOn).ThenByDescending(s => s.Id).ToListAsync())
            .DistinctBy(s => s.ProductId).ToDictionary(s => s.ProductId, s => new C.ShopPrice(s.Price, s.Source, s.SeenOn));
        var list = products.Select(p =>
            {
                var paid = Money.Half(p.Sum(o => o.Price * o.Kept) / p.Sum(o => o.Kept));
                var shop = shops.GetValueOrDefault(p.Key);
                return new C.WeekPrice(Map.Product(v, rows[p.Key]), paid, shop, shop is null ? null : Money.PercentLess(shop.Price, paid), p.Select(o => o.HouseholdId).Distinct().Count());
            })
            .OrderBy(r => r.Product.Name).ToList();
        return new C.PricesPage(areas, area.Id, new C.Week(from, to), list,
            list.Count == 0 ? $"No product had {v.Rules.PublicMinHouseholds} or more households last week." : null);
    }
}
