using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>One look at the database: one time, one person, one snapshot. The classes in Views/ fill the records of the contract from it.</summary>
/// <param name="Home">The household of the signed-in member, with its area.</param>
/// <param name="Supplier">The supplier of the signed-in supplier user.</param>
public sealed record View(AppDb Db, DateTimeOffset Now, Settings Settings, bool EmailSetUp, User? User, Household? Home, Supplier? Supplier)
{
    public DateOnly Today => Calendar.Day(Now);
    public Rules Rules => Settings.Rules;

    public static async Task<View> LoadAsync(AppDb db, DateTimeOffset now, bool emailSetUp, int? userId)
    {
        var settings = await db.Settings.AsNoTracking().SingleAsync();
        var user = userId is null ? null : await db.Users.AsNoTracking().Include(u => u.Household!.Area).SingleOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);
        var supplier = user?.Role == Role.Supplier ? await db.Suppliers.AsNoTracking().Include(s => s.PickupPoints).SingleOrDefaultAsync(s => s.UserId == user.Id) : null;
        return new View(db, now, settings, emailSetUp && !settings.IsDemo, user, user?.Household, supplier);
    }
}

/// <summary>Rows that look the same everywhere.</summary>
public static class Map
{
    public static C.Product Product(Product p) => new(p.Id, p.Name, p.Category, p.Unit, p.Smallest, p.Most, p.Accept);

    public static C.Area Area(Area a, DateOnly today) => new(a.Id, a.Name, Calendar.DeliveryDays(a.FirstDeliveryDay, today).First());

    public static C.Household Household(View v) => new(v.Home!.Id, v.Home.Name, v.Home.AreaId, v.Home.Area.Name);

    public static C.ShopPrice? ShopPrice(decimal? price, string? source, DateOnly? seenOn) => price is { } p ? new(p, source!, seenOn!.Value) : null;

    public static C.Comparison? Compare(C.ShopPrice? shop, decimal? price, decimal? amount) => shop is null || price is not { } p ? null
        : new(shop.Price, shop.Source, shop.SeenOn, Money.PercentBelow(shop.Price, p), shop.Price - p, amount is { } a ? Money.Saving(shop.Price, p, a) : null);

    public static C.Window? Window(TimeOnly? from, TimeOnly? to) => from is { } f && to is { } t ? new(f, t) : null;

    public static C.PickupPoint? Point(PickupPoint? p) => p is null ? null : new(p.Id, p.Name, p.Address, p.Hours);

    /// <summary>The newest shop price of each product, if it may be used for a comparison (P-16).</summary>
    public static async Task<Dictionary<int, C.ShopPrice>> RecentShopPrices(View v, IReadOnlyCollection<int>? products = null)
    {
        var from = v.Today.AddDays(-v.Rules.ShopPriceDays);
        var rows = await v.Db.ShopPrices.AsNoTracking().Where(s => s.SeenOn >= from && (products == null || products.Contains(s.ProductId))).OrderByDescending(s => s.SeenOn).ThenByDescending(s => s.Id).ToListAsync();
        return rows.DistinctBy(s => s.ProductId).ToDictionary(s => s.ProductId, s => new C.ShopPrice(s.Price, s.Source, s.SeenOn));
    }

    public static string Who(ActorKind kind, string? user) => kind switch
    {
        ActorKind.Time => "By time",
        ActorKind.Supplier => "Supplier",
        ActorKind.Admin => "Ertad",
        _ => string.IsNullOrEmpty(user) ? "A former member" : user,
    };
}
