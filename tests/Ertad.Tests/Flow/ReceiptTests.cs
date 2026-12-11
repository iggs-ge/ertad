using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Check a receipt and the receipts median: TECHNICAL.md 8.14, PRODUCT M-17 and P-16, DECISIONS v5 #10, Y-9 (h).</summary>
public class ReceiptTests(TestDatabase database) : FlowTest(database)
{
    private static ReceiptInput Receipt(DateOnly day, params (Product Product, decimal Amount, decimal Paid)[] lines) =>
        new("Corner market", day, [.. lines.Select(l => new ReceiptLineInput(l.Product.Id, l.Amount, l.Paid))]);

    private Task<ReceiptCheck> Check(Home home, ReceiptInput input) => Look(home.UserId, v => ReceiptFlow.Check(v, input));

    private Task Keep(Home home, ReceiptInput input) => Run(home.Actor, async work => await ReceiptFlow.Save(work, await work.Household(home.Id), input));

    private async Task<List<PriceReport>> Reports(Product product)
    {
        await using var db = Db();
        return await db.PriceReports.AsNoTracking().Where(r => r.ProductId == product.Id).OrderBy(r => r.Id).ToListAsync();
    }

    private async Task<Dictionary<int, Contract.ShopPrice>> Recent(params Product[] products)
    {
        await using var db = Db();
        return await ShopPrices.Recent(db, Rules.Default, Calendar.Day(Clock.Now), [.. products.Select(p => p.Id)]);
    }

    /// <summary>Households with 2 orders confirmed by code each (Y-9 h): two sales of 1.50, every order handed over with its code on Sat 26 Dec, 18:00; the second sale's orders
    /// are moved to the first sale's households (test setup: <see cref="FlowTest.Sales"/> makes new households per product).</summary>
    private async Task<List<Home>> Trusted(int count)
    {
        var sales = await Sales(2, Way.Door, amounts: [.. Enumerable.Repeat(10m, count)]);
        await GoTo(At(26, 18));
        foreach (var sale in sales)
            foreach (var (_, wish) in sale.Buyers)
                await Handover(sale.Seller, wish);
        await using var db = Db();
        for (var i = 0; i < count; i++)
        {
            var (to, from) = (sales[0].Buyers[i].Home.Id, sales[1].Buyers[i].Wish.Id);
            await db.Orders.Where(o => o.WishId == from).ExecuteUpdateAsync(o => o.SetProperty(x => x.HouseholdId, to));
        }
        Assert.Equal(count * 2, await db.Orders.CountAsync(o => o.ConfirmedBy == ConfirmedBy.Code));
        return [.. sales[0].Buyers.Select(b => b.Home)];
    }

    [Fact]
    public async Task A_line_names_the_last_price_here_and_the_saving()
    {
        var sale = await Sold(Way.Door); // 1.50, delivery Sat 26 Dec, Green Hill
        var honey = await Product("Honey");
        var keti = await Household("Keti");
        var check = await Check(keti, Receipt(Calendar.Day(Clock.Now), (sale.Product, 3, 5.40m), (honey, 1, 18.00m), (sale.Product, 0.5m, 0.70m)));

        Assert.Equal(Texts.ReceiptNote, check.Note);
        Assert.False(check.Saved);
        var (line, none, less) = (check.Lines[0], check.Lines[1], check.Lines[2]);
        Assert.Equal((1.50m, D, 0.90m), (line.LastHere, line.LastDay, line.Saving));
        Assert.Equal("Here on Sat 26 Dec: 1.50 ₾ per kg. On 3 kg you would have saved 0.90 ₾.", line.Text);
        Assert.Equal((sale.Product.Id, 3m, HowOften.Once), (line.Row.Product!.Id, line.Row.Amount, line.Row.HowOften)); // "Wish for it"
        Assert.Equal(((decimal?)null, (DateOnly?)null, (decimal?)null, Texts.NotInGroupYet), (none.LastHere, none.LastDay, none.Saving, none.Text));
        Assert.Equal(-0.05m, less.Saving); // 0.5 kg for 0.70: 0.75 here
        Assert.Equal("Here on Sat 26 Dec: 1.50 ₾ per kg. On 0.5 kg it would have cost 0.05 ₾ more.", less.Text);
        Assert.Equal(1, less.Row.Amount); // rounded up to the product's step for "Wish for it"
        Assert.Equal(0.85m, check.Total);
        Assert.Empty(await Reports(sale.Product)); // check stores nothing

        // Another area has no group of it: the price is that of the household's own area.
        var river = await Check(await Household("River", RiverSide), Receipt(Calendar.Day(Clock.Now), (sale.Product, 3, 5.40m)));
        Assert.Equal((Texts.NotInGroupYet, (decimal?)null), (river.Lines[0].Text, river.Total));
    }

    [Fact]
    public async Task Save_keeps_one_report_per_household_product_and_day_without_the_name()
    {
        var product = await Product();
        var home = await Household("Keti");
        var day = Calendar.Day(Clock.Now);
        await Keep(home, Receipt(day, (product, 2, 3.00m), (product, 1, 1.80m))); // two lines of one product on one receipt: added
        var first = Assert.Single(await Reports(product));
        Assert.Equal((3m, 4.80m, 1.60m, "Corner market", GreenHill.Id), (first.Amount, first.Paid, first.UnitPrice, first.Shop, first.AreaId));
        Assert.NotNull(first.CardFingerprint);
        Assert.NotNull(first.AddressKey);

        await Keep(home, Receipt(day, (product, 3, 5.40m))); // the same day again replaces it
        var again = Assert.Single(await Reports(product));
        Assert.Equal((first.Id, 1.80m), (again.Id, again.UnitPrice));
        await Keep(home, Receipt(day.AddDays(-1), (product, 3, 5.40m)));
        Assert.Equal(2, (await Reports(product)).Count);
    }

    [Fact]
    public async Task A_receipt_is_checked_before_anything_is_shown_or_kept()
    {
        var product = await Product();
        var boiler = await Product("Boiler service", Unit.Visit, category: Categories.HomeServices);
        var home = await Household();
        var today = Calendar.Day(Clock.Now);
        async Task<string[]> Errors(ReceiptInput input)
        {
            var refused = await Refused(ErrorCode.Invalid, home.Actor, async work => await ReceiptFlow.Save(work, await work.Household(home.Id), input));
            return [.. refused.Errors!.Keys.Order()];
        }
        Assert.Equal(["seenOn"], await Errors(Receipt(today.AddDays(1), (product, 1, 1.80m))));
        Assert.Equal(["seenOn"], await Errors(Receipt(today.AddDays(-Rules.Default.ReceiptDays - 1), (product, 1, 1.80m))));
        Assert.Equal(["lines"], await Errors(Receipt(today)));
        Assert.Equal(["lines[0].productId"], await Errors(Receipt(today, (boiler, 1, 75.00m)))); // receipts never count for services
        Assert.Equal(["lines[0].amount", "lines[1].paid"], await Errors(Receipt(today, (product, 0, 1.80m), (product, 1, 1.805m))));
        Assert.Equal(["shop"], await Errors(Receipt(today, (product, 1, 1.80m)) with { Shop = " " }));
        Assert.Equal(["lines"], await Errors(Receipt(today, [.. Enumerable.Repeat((product, 1m, 1.80m), ReceiptFlow.MaxLines + 1)])));
        Assert.Empty(await Reports(product));
    }

    [Fact]
    public async Task The_receipts_median_is_the_shop_price_when_newer_and_in_band()
    {
        var homes = await Trusted(4); // clock: Sat 26 Dec, 18:00
        var onions = await Product("Onions");
        await ShopPrice(onions, 1.50m, Dec(10));
        await Keep(homes[0], Receipt(Dec(15), (onions, 2, 3.00m))); // 1.50
        await Keep(homes[1], Receipt(Dec(16), (onions, 2, 3.20m))); // 1.60
        Assert.Equal("Demo price check", (await Recent(onions))[onions.Id].Source); // 2 households: no median

        await Keep(homes[2], Receipt(Dec(17), (onions, 2, 3.40m))); // 1.70
        var shop = (await Recent(onions))[onions.Id];
        Assert.Equal((1.60m, ShopPrices.Source(3), Dec(17)), (shop.Price, shop.Source, shop.SeenOn));

        // An untrusted household (no orders confirmed by code) does not count, neither does a second report of one household (its newest counts).
        await Keep(await Household(), Receipt(Dec(18), (onions, 1, 9.99m)));
        await Keep(homes[0], Receipt(Dec(19), (onions, 2, 3.40m))); // 1.70 now
        shop = (await Recent(onions))[onions.Id];
        Assert.Equal((1.70m, ShopPrices.Source(3), Dec(19)), (shop.Price, shop.Source, shop.SeenOn));

        // Every reader goes through it: the automatic-buy offer of "Check your list" too.
        var rows = await Look(homes[3].UserId, v => WishViews.Rows(v, "onions 2 kg"));
        Assert.Equal(1.70m, rows[0].Auto!.ShopPrice);
        Assert.Equal(1.70m, (await Run(homes[3].Actor, work => GroupFlow.RecentShopPrice(work, onions.Id)))!.Price);
    }

    [Fact]
    public async Task A_left_out_extreme_report_neither_counts_as_a_household_nor_dates_the_median()
    {
        var homes = await Trusted(5);
        var onions = await Product("Onions");
        await ShopPrice(onions, 1.50m, Dec(10));
        await Keep(homes[0], Receipt(Dec(15), (onions, 1, 1.50m)));
        await Keep(homes[1], Receipt(Dec(16), (onions, 1, 1.45m)));
        await Keep(homes[2], Receipt(Dec(17), (onions, 1, 1.55m)));
        await Keep(homes[3], Receipt(Dec(18), (onions, 1, 1.50m)));
        await Keep(homes[4], Receipt(Dec(20), (onions, 1, 0.10m))); // more than 40 % below the first median: left out
        var shop = (await Recent(onions))[onions.Id];
        Assert.Equal((1.50m, ShopPrices.Source(4), Dec(18)), (shop.Price, shop.Source, shop.SeenOn));
    }

    [Fact]
    public async Task Linked_households_and_shared_cards_or_flats_do_not_make_the_median()
    {
        var homes = await Trusted(4);
        var onions = await Product("Onions");
        await ShopPrice(onions, 1.50m, Dec(10));
        await using (var db = Db())
        {
            // homes[0] shares the phone of the supplier of fresh produce (Records.Linked); homes[1] lives in the flat of homes[2].
            var seller = await db.Suppliers.FirstAsync();
            await db.Households.Where(h => h.Id == homes[0].Id).ExecuteUpdateAsync(h => h.SetProperty(x => x.Phone, seller.Phone));
            var flat = await db.Households.Where(h => h.Id == homes[2].Id).Select(h => h.Address).SingleAsync();
            await db.Households.Where(h => h.Id == homes[1].Id).ExecuteUpdateAsync(h => h.SetProperty(x => x.Address, flat));
        }
        await Keep(homes[0], Receipt(Dec(15), (onions, 1, 1.60m)));
        await Keep(homes[1], Receipt(Dec(16), (onions, 1, 1.60m)));
        await Keep(homes[2], Receipt(Dec(17), (onions, 1, 1.60m)));
        await Keep(homes[3], Receipt(Dec(18), (onions, 1, 1.60m)));
        await using var look = Db();
        var receipts = (await ShopPrices.Of(look, Rules.Default, Calendar.Day(Clock.Now), [onions.Id]))[onions.Id];
        Assert.Equal((2, (decimal?)null), (receipts.Households, receipts.Median)); // homes[2] and homes[3]: too few
        Assert.Equal("Demo price check", (await Recent(onions))[onions.Id].Source);
    }

    [Fact]
    public async Task Out_of_band_or_without_an_admin_price_the_receipts_do_not_count_and_are_a_case()
    {
        var homes = await Trusted(3);
        var onions = await Product("Onions");
        var honey = await Product("Honey");
        await ShopPrice(onions, 1.50m, Dec(10));
        foreach (var (home, i) in homes.Select((h, i) => (h, i)))
        {
            await Keep(home, Receipt(Dec(15 + i), (onions, 1, 2.00m))); // 2.00: 33 % above 1.50
            await Keep(home, Receipt(Dec(15 + i), (honey, 1, 18.00m))); // no admin entry ever
        }
        Assert.Equal("Demo price check", (await Recent(onions))[onions.Id].Source);
        Assert.False((await Recent(honey)).ContainsKey(honey.Id));
        await Wish(homes[0], onions, 2);
        await Wish(homes[0], honey, 1, 20.00m);
        var cases = (await Look(null, AdminViews.Cases)).Where(c => c.Kind == CaseKind.ReceiptsOff).OrderBy(c => c.Id).ToList();
        Assert.Equal([onions.Id, honey.Id], cases.Select(c => c.Id));
        Assert.Contains("more than 25 % away", cases[0].Text);
        Assert.Contains("No shop price was ever entered", cases[1].Text);

        await ShopPrice(onions, 1.80m, Dec(11)); // within 25 % of 2.00 now; the receipts are newer
        Assert.Equal((2.00m, ShopPrices.Source(3)), ((await Recent(onions))[onions.Id].Price, (await Recent(onions))[onions.Id].Source));
        Assert.DoesNotContain((await Look(null, AdminViews.Cases)), c => c.Kind == CaseKind.ReceiptsOff && c.Id == onions.Id);
    }
}
