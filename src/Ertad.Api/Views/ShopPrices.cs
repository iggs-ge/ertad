using System.Text.RegularExpressions;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>The newest shop price of a product (P-16, TECHNICAL.md 8.14): the admin's entry or the households' receipts median, whichever is newer.
/// Every reader of the shop price (ceiling, automatic-buy offer, comparisons, weekly prices, the copy at E) goes through <see cref="Recent"/>.</summary>
public static partial class ShopPrices
{
    /// <summary>The receipts median of one product at a day: <paramref name="Median"/> null with too few households; <paramref name="Counts"/> only with an admin entry
    /// (any age) within receiptBandPercent of it.</summary>
    public sealed record Receipts(decimal? Median, int Households, DateOnly Newest, bool Counts, decimal? Admin);

    public static string Source(int households) => $"Households' receipts, {households} households";

    /// <summary>The shop price of each product usable on <paramref name="today"/>: goods within shopPriceDays, services (admin only) within referenceDays.</summary>
    public static async Task<Dictionary<int, C.ShopPrice>> Recent(AppDb db, Rules rules, DateOnly today, IReadOnlyCollection<int>? products = null)
    {
        var services = await db.Categories.AsNoTracking().Where(c => c.Kind == CategoryKind.Service).Select(c => c.Key).ToListAsync();
        var serviceIds = (await db.Products.AsNoTracking().Where(p => services.Contains(p.Category) && (products == null || products.Contains(p.Id))).Select(p => p.Id).ToListAsync()).ToHashSet();
        var admin = await Admin(db, today, products);
        var receipts = await Of(db, rules, today, products);
        var result = new Dictionary<int, C.ShopPrice>();
        foreach (var id in admin.Keys.Union(receipts.Keys))
        {
            var service = serviceIds.Contains(id);
            C.ShopPrice? best = admin.GetValueOrDefault(id) is { } a ? new(a.Price, a.Source, a.SeenOn) : null;
            if (!service && receipts.GetValueOrDefault(id) is { Counts: true, Median: { } median } r && (best is null || r.Newest > best.SeenOn))
                best = new(median, Source(r.Households), r.Newest);
            if (best is not null && best.SeenOn >= today.AddDays(-(service ? rules.ReferenceDays : rules.ShopPriceDays)))
                result[id] = best;
        }
        return result;
    }

    /// <summary>The admin's newest entry per product, of any age, not after today.</summary>
    private static async Task<Dictionary<int, ShopPrice>> Admin(AppDb db, DateOnly today, IReadOnlyCollection<int>? products) =>
        (await db.ShopPrices.AsNoTracking().Where(s => s.SeenOn <= today && (products == null || products.Contains(s.ProductId))
                && !db.ShopPrices.Any(o => o.ProductId == s.ProductId && o.SeenOn <= today && (o.SeenOn > s.SeenOn || o.SeenOn == s.SeenOn && o.Id > s.Id)))
            .ToListAsync()).ToDictionary(s => s.ProductId);

    /// <summary>8.14: the receipts median per good with reports of the last receiptDays days. Only households with 2 or more orders confirmed by code that are linked to
    /// no supplier of the product's category count; one report per household (its newest), and of reports sharing an address key or a card fingerprint only the newest.</summary>
    public static async Task<Dictionary<int, Receipts>> Of(AppDb db, Rules rules, DateOnly today, IReadOnlyCollection<int>? products = null)
    {
        var from = today.AddDays(-rules.ReceiptDays);
        var services = await db.Categories.AsNoTracking().Where(c => c.Kind == CategoryKind.Service).Select(c => c.Key).ToListAsync();
        var reports = await db.PriceReports.AsNoTracking().Where(r => r.SeenOn >= from && r.SeenOn <= today && (products == null || products.Contains(r.ProductId)))
            .Join(db.Products.Where(p => !services.Contains(p.Category)), r => r.ProductId, p => p.Id, (r, p) => new { Report = r, p.Category })
            .ToListAsync();
        if (reports.Count == 0)
            return [];
        var homeIds = reports.Select(r => r.Report.HouseholdId).Distinct().ToList();
        var confirmed = (await db.Orders.Where(o => homeIds.Contains(o.HouseholdId) && o.ConfirmedBy == ConfirmedBy.Code).GroupBy(o => o.HouseholdId)
            .Where(g => g.Count() >= 2).Select(g => g.Key).ToListAsync()).ToHashSet();
        var linked = await LinkedCategories(db, [.. confirmed]);
        var admin = await Admin(db, today, [.. reports.Select(r => r.Report.ProductId).Distinct()]);
        var result = new Dictionary<int, Receipts>();
        foreach (var product in reports.Where(r => confirmed.Contains(r.Report.HouseholdId) && !linked[r.Report.HouseholdId].Contains(r.Category))
            .Select(r => r.Report).GroupBy(r => r.ProductId))
        {
            var used = new List<PriceReport>();
            foreach (var r in product.OrderByDescending(r => r.SeenOn).ThenByDescending(r => r.Id))
                if (!used.Any(u => u.HouseholdId == r.HouseholdId || r.AddressKey is not null && u.AddressKey == r.AddressKey
                        || r.CardFingerprint is not null && u.CardFingerprint == r.CardFingerprint))
                    used.Add(r);
            // The households and the date come only from the reports the median is made of: a left-out extreme report must not keep it recent or swell the count.
            var kept = Money.ReceiptsKept(used, u => u.UnitPrice, rules);
            decimal? median = kept.Count > 0 ? Money.Half(Money.Median([.. kept.Select(u => u.UnitPrice)])) : null;
            var counted = kept.Count > 0 ? kept : used;
            var price = admin.GetValueOrDefault(product.Key)?.Price;
            result[product.Key] = new(median, counted.Count, counted.Max(u => u.SeenOn),
                median is { } m && price is { } p && Money.InBand(m, p, rules.ReceiptBandPercent), price);
        }
        return result;
    }

    /// <summary>Records.Linked (decision 16) as the categories of the suppliers each household is linked to: the same phone (digits only), its address key or address
    /// equal to a pickup point's address (lower case, spaces collapsed), or a card fingerprint of the household (own card or an order not paid by a payer) equal to the supplier's.</summary>
    private static async Task<ILookup<int, string>> LinkedCategories(AppDb db, IReadOnlyCollection<int> homeIds)
    {
        var homes = await db.Households.AsNoTracking().Where(h => homeIds.Contains(h.Id))
            .Select(h => new { h.Id, h.Phone, h.BuildingKey, h.Flat, h.Address, h.CardFingerprint }).ToListAsync();
        var cards = (await db.Orders.Where(o => homeIds.Contains(o.HouseholdId) && o.PayerId == null && o.CardFingerprint != null)
            .Select(o => new { o.HouseholdId, Card = o.CardFingerprint! }).Distinct().ToListAsync()).ToLookup(o => o.HouseholdId, o => o.Card);
        var suppliers = await db.Suppliers.AsNoTracking().Select(s => new { s.Id, s.Phone, s.CardFingerprint, s.Categories }).ToListAsync();
        var points = (await db.PickupPoints.AsNoTracking().Select(p => new { p.SupplierId, p.Address }).ToListAsync()).ToLookup(p => p.SupplierId, p => Plain(p.Address));
        return homes.SelectMany(h =>
        {
            var phone = Digits(h.Phone);
            var places = new[] { Addresses.AddressKey(h.BuildingKey, h.Flat, h.Address), Plain(h.Address) }.Where(x => !string.IsNullOrEmpty(x)).ToList();
            var own = cards[h.Id].Append(h.CardFingerprint).Where(c => c is not null).ToList();
            return suppliers.Where(s => phone.Length > 0 && Digits(s.Phone) == phone || s.CardFingerprint is { } f && own.Contains(f) || points[s.Id].Any(places.Contains))
                .SelectMany(s => s.Categories).Select(c => (h.Id, Category: c));
        }).ToLookup(x => x.Id, x => x.Category);
    }

    private static string Digits(string? text) => new([.. (text ?? "").Where(char.IsDigit)]);
    private static string Plain(string? text) => Spaces().Replace(text ?? "", " ").Trim().ToLowerInvariant();

    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
}
