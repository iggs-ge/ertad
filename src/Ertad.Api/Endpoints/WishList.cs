using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Household = Ertad.Data.Household;
using Product = Ertad.Data.Product;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Endpoints;

/// <summary>Saves the checked rows of "I want" (M-3.4 to M-3.7). All or nothing, because it is one writer run.</summary>
public static class WishList
{
    public static async Task<Saved> Save(Work work, Household home, Call.Look look, List<WishInput> rows)
    {
        var ids = rows.Select(r => r.ProductId).OfType<int>().ToList();
        var products = await work.Db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        Check(rows, products, await work.CategoryRows(), work.Today, p => p.MostFor(home.Kind, work.Rules));
        for (var i = 0; i < rows.Count; i++)
            if (rows[i].ProductId is { } productId)
                rows[i] = rows[i] with { LimitFrom = await WishFlow.CheckLimitFrom(work, productId, LimitFrom.Typed, null, rows[i].MaxPrice, rows[i].LimitFrom, rows[i].AutoBuy, $"rows[{i}].") };

        // What repeats is added once for each rhythm, so that a list is changed one time.
        var lists = new Dictionary<HowOften, Subscription>();
        foreach (var same in rows.Where(r => r.HowOften != HowOften.Once).GroupBy(r => r.HowOften))
            lists[same.Key] = await SubscriptionFlow.AddToOwnList(work, home, RhythmOf(same.Key), [.. same.Select(r => new ItemInput(r.ProductId!.Value, r.Amount!.Value, r.MaxPrice, r.AutoBuy, r.LimitFrom))]);
        var made = new List<int?>();
        foreach (var row in rows)
            made.Add(row.HowOften != HowOften.Once ? null : row.ProductId is { } id
                ? (await WishFlow.Add(work, home, products[id], row.Amount!.Value, row.MaxPrice, row.AutoBuy, row.NeededBy, row.LimitFrom)).Id
                : (await WishFlow.AddFreeText(work, home, row.FreeText!.Trim(), Validation.Trim(row.FreeAmount), row.MaxPrice, row.NeededBy)).Id);

        var v = await look();
        var things = new List<SavedThing>();
        foreach (var (row, id) in rows.Zip(made))
        {
            if (id is not null)
            {
                var wish = await WishViews.One(v, id.Value);
                things.Add(new SavedThing(wish.Status.Text, wish, null, null));
                continue;
            }
            var list = lists[row.HowOften];
            var inGroup = await v.Db.Wishes.Where(w => w.SubscriptionId == list.Id && w.ProductId == row.ProductId && w.State == WishState.InGroup).OrderBy(w => w.Day).Select(w => (int?)w.Id).FirstOrDefaultAsync();
            var now = inGroup is null ? null : await WishViews.One(v, inGroup.Value);
            things.Add(new SavedThing(now?.Status.Text ?? WhyNoWish(list, home, work.Now), now, list.Id, list.Name));
        }
        return new Saved(things, MemberEndpoints.NotByEmail);
    }

    private static Rhythm RhythmOf(HowOften often) => often switch { HowOften.Weekly => Rhythm.Weekly, HowOften.Every2Weeks => Rhythm.Every2Weeks, _ => Rhythm.Every4Weeks };

    private static string WhyNoWish(Subscription list, Household home, DateTimeOffset now)
    {
        if (list.State == SubscriptionState.Paused)
            return $"\"{list.Name}\" is paused{(list.PausedUntil is { } until ? $" until {Texts.Day(until)}." : ". Nothing comes until you resume it.")}";
        var days = SubscriptionFlow.NextDays(list, home.Area, now).Take(52).ToList();
        if (days.Where(d => list.Days.All(x => x.Day != d || x.SkippedAt is null)).Select(d => (DateOnly?)d).FirstOrDefault() is not { } day)
            return $"It is in \"{list.Name}\".";
        var skipped = days[0] == day ? "" : $"{Texts.Day(days[0])} is skipped. ";
        var makes = Calendar.MakeWishesAt(day, false, Rules.Default);
        return now < makes ? $"{skipped}It comes with the delivery of {Texts.Day(day)}. Its group opens on {Texts.Time(makes)}."
            : $"{skipped}It comes with the delivery after {Texts.Day(day)}.";
    }

    private static void Check(List<WishInput> rows, Dictionary<int, Product> products, IReadOnlyDictionary<string, Category> categories, DateOnly today, Func<Product, decimal> most) => Validation.Run(v =>
    {
        v.Check(rows.Count is > 0 and <= Validation.MaxRows, "rows", $"Write 1 to {Validation.MaxRows} things.");
        foreach (var (i, row) in rows.Index())
        {
            var path = $"rows[{i}].";
            var once = row.HowOften == HowOften.Once;
            v.Check(once || row.NeededBy is null, path + "neededBy", "A date is only possible for things that you want once.");
            v.Check(row.NeededBy is null || row.NeededBy >= today, path + "neededBy", "Choose a day that is not over.");
            if (row.ProductId is not { } id)
            {
                v.Text(row.FreeText, path + "freeText", Validation.MaxFreeText);
                v.OptionalText(row.FreeAmount, path + "freeAmount", Validation.MaxName);
                v.Check(once, path + "howOften", "Things that are not in the catalogue yet can be wished for once.");
                v.Check(!row.AutoBuy, path + "autoBuy", "We can buy automatically only when the product is known.");
                v.Check(row.LimitFrom == LimitFrom.Typed, path + "maxPrice", "A shop price is only known for a product.");
                v.Price(row.MaxPrice, path + "maxPrice");
                continue;
            }
            v.Check(row.FreeText is null, path + "freeText", "Choose a product or write a text, not both.");
            if (!v.Check(products.TryGetValue(id, out var product) && product.Active, path + "productId", "We do not offer this product."))
                continue;
            if (!once)
                v.Repeats(product!, categories, path + "howOften");
            v.Check(rows.Take(i).All(r => r.ProductId != id || (r.HowOften == HowOften.Once) != once), path + "productId", "This product is there twice.");
            if (v.Check(row.Amount is not null, path + "amount", "Enter an amount."))
                v.AmountOf(product!, row.Amount!.Value, path + "amount", most(product!));
            v.HighestPrice(row.MaxPrice, row.AutoBuy, path);
        }
    });
}
