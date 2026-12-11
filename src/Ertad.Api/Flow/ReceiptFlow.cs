using Ertad.Data;
using Ertad.Domain;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Flow;

/// <summary>Check a receipt (TECHNICAL.md 8.14, PRODUCT M-17, DECISIONS v5 #10). The household types the lines beside its photo; the photo stays in the browser,
/// no endpoint takes a file. Check is read only; Save keeps each line as a shop-price report without the household's name, for the receipts median (P-16).</summary>
public static class ReceiptFlow
{
    public const int MaxLines = 30;

    /// <summary>The lines with the price here and the saving the household would have had, each with a "Wish for it" row (14.7).</summary>
    public static async Task<C.ReceiptCheck> Check(View v, C.ReceiptInput input, bool saved = false)
    {
        var home = v.Home!;
        var products = await Valid(v.Db, v.Rules, v.Today, input);
        var ids = products.Keys.ToList();
        var from = v.Now.AddDays(-GroupFlow.LastWinDays);
        var last = (await v.Db.Groups.AsNoTracking().Where(g => ids.Contains(g.ProductId) && g.AreaId == home.AreaId && g.Price != null && g.EndsAt >= from
                && (g.State == GroupState.Ordered || g.State == GroupState.Done))
            .Select(g => new { g.Id, g.ProductId, Price = g.Price!.Value, g.Day, g.EndsAt }).ToListAsync())
            .OrderByDescending(g => g.EndsAt).ThenByDescending(g => g.Id).DistinctBy(g => g.ProductId).ToDictionary(g => g.ProductId);
        var rows = await WishViews.Rows(v, [.. input.Lines.Select(l => (l, p: products[l.ProductId])).Select(x =>
            new ParsedRow(x.p.Name, x.p, Math.Min(Money.RoundUpTo(x.l.Amount, x.p.Smallest), x.p.MostFor(home.Kind, v.Rules)), HowOften.Once, x.p.Name, null, null, [], []))]);
        var lines = input.Lines.Select((l, i) =>
        {
            var p = products[l.ProductId];
            var row = rows[i];
            if (last.GetValueOrDefault(p.Id) is not { } g)
                return new C.ReceiptLine(Map.Product(v, p), l.Amount, l.Paid, null, null, null, Texts.NotInGroupYet, row);
            var saving = l.Paid - Money.Line(g.Price, l.Amount);
            return new C.ReceiptLine(Map.Product(v, p), l.Amount, l.Paid, g.Price, g.Day, saving, Texts.ReceiptLine(g.Day, g.Price, p.Unit, l.Amount, saving), row);
        }).ToList();
        var priced = lines.Where(l => l.Saving is not null).ToList();
        return new C.ReceiptCheck(lines, priced.Count == 0 ? null : priced.Sum(l => l.Saving!.Value), saved, Texts.ReceiptNote);
    }

    /// <summary>One shop-price report per household, product and day: a second replaces the first; lines of one product on one receipt are added together.</summary>
    public static async Task Save(Work work, Household home, C.ReceiptInput input)
    {
        await Valid(work.Db, work.Rules, work.Today, input);
        var shop = input.Shop.Trim();
        var addressKey = Addresses.AddressKey(home.BuildingKey, home.Flat, home.Address);
        foreach (var line in input.Lines.GroupBy(l => l.ProductId))
        {
            var (amount, paid) = (line.Sum(l => l.Amount), line.Sum(l => l.Paid));
            var report = await work.Db.PriceReports.SingleOrDefaultAsync(r => r.HouseholdId == home.Id && r.ProductId == line.Key && r.SeenOn == input.SeenOn);
            if (report is null)
                work.Db.Add(report = new PriceReport { HouseholdId = home.Id, ProductId = line.Key, SeenOn = input.SeenOn });
            (report.AreaId, report.Amount, report.Paid, report.UnitPrice, report.Shop, report.CardFingerprint, report.AddressKey) =
                (home.AreaId, amount, paid, Money.UnitPrice(paid, amount), shop, home.CardFingerprint, addressKey);
        }
        await work.Save();
    }

    /// <summary>11.2: shop 1..80, the day within the last receiptDays days, 1 to 30 lines of active goods with an amount and a price.</summary>
    private static async Task<Dictionary<int, Product>> Valid(AppDb db, Rules rules, DateOnly today, C.ReceiptInput input)
    {
        var lines = input.Lines ?? [];
        var ids = lines.Select(l => l.ProductId).Distinct().ToList();
        var services = await db.Categories.AsNoTracking().Where(c => c.Kind == CategoryKind.Service).Select(c => c.Key).ToListAsync();
        var products = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id) && p.Active).ToDictionaryAsync(p => p.Id);
        Validation.Run(v =>
        {
            v.Text(input.Shop, "shop");
            v.Check(input.SeenOn <= today && input.SeenOn >= today.AddDays(-rules.ReceiptDays), "seenOn",
                $"Use the day on the receipt, from the last {rules.ReceiptDays} days and not after today.");
            v.Check(lines.Count is > 0 and <= MaxLines, "lines", lines.Count == 0 ? "Add at least one line." : $"Use at most {MaxLines} lines.");
            foreach (var (l, i) in lines.Select((l, i) => (l, i)))
            {
                var path = $"lines[{i}].";
                if (v.Check(products.TryGetValue(l.ProductId, out var p), path + "productId", "Choose a product from the list."))
                    v.Check(!services.Contains(p!.Category), path + "productId", "Receipts are for goods. A service has the reference price the admin enters.");
                if (v.Amount(l.Amount, path + "amount") && v.Price(l.Paid, path + "paid"))
                    v.Check(Money.UnitPrice(l.Paid, l.Amount) > 0, path + "paid", "The price per unit is below 0.01.");
            }
        });
        return products;
    }
}
