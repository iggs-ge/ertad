using Ertad.Data;
using Ertad.Domain;
using Ertad.Worker;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Version 5 review round 3, backend: handovers by plan only for the seed's suppliers, and the presenter's drop handed over by plan at 20:00 when the hand step was skipped (D-3).</summary>
public class Version5Round3Tests(TestDatabase database) : FlowTest(database)
{
    [Fact]
    public async Task Handovers_by_plan_wait_for_the_presenter_until_20_and_leave_suppliers_signed_up_in_the_demo_alone()
    {
        var sale = await Sold(Way.Door, amounts: [10, 6]);
        var seeded = D.AddDays(-12); // a made-up seed day before the delivery
        var (presenter, other) = (sale.Buyers[0].Home.Id, sale.Buyers[1].Home.Id);
        await using (var db = Db())
        {
            await db.Households.Where(h => h.Id == presenter).ExecuteUpdateAsync(h => h.SetProperty(x => x.DemoByHandDay, D));
            await db.Suppliers.Where(x => x.Id == sale.Seller.Id).ExecuteUpdateAsync(x => x.SetProperty(y => y.DemoAccepts, false).SetProperty(y => y.CreatedAt, Calendar.At(seeded, new TimeOnly(9, 0))));
        }
        await GoTo(At(26, 12));
        async Task<List<int>> Plan(DateTimeOffset at)
        {
            await using var db = Db();
            return (await Ticker.ByPlan(db, at, seeded).Select(o => o.HouseholdId).ToListAsync()).Order().ToList();
        }
        Assert.Empty(await Plan(At(26, 17, 59)));
        Assert.Equal([other], await Plan(At(26, 18, 30))); // the presenter's drop waits for the hand
        Assert.Equal([other], await Plan(At(26, 19, 59)));
        Assert.Equal(new[] { presenter, other }.Order(), await Plan(At(26, 20))); // skipped: handed over by plan before the day ends (no missed, no late mark)
        await using (var db = Db()) // a supplier a visitor signed up after the seed acts by hand
            await db.Suppliers.Where(x => x.Id == sale.Seller.Id).ExecuteUpdateAsync(x => x.SetProperty(y => y.CreatedAt, Calendar.At(seeded, Seed.Demo.SeedTime).AddMinutes(5)));
        Assert.Empty(await Plan(At(26, 20)));
    }

    /// <summary>M-1.1 and M-2.1: the start page's 30-day line and first delivery, and Home's area header, each only from the privacy minimum on (G-18).</summary>
    [Fact]
    public async Task The_start_line_and_the_home_header_count_households_from_the_privacy_minimum()
    {
        var sale = await Sold(Way.Door, amounts: [10, 6, 4]); // 1.50 against the shop's 1.80
        var start = await Look(null, v => Views.GroupViews.Start(v));
        Assert.Null(start.Line); // nothing delivered yet
        Assert.Equal("Your first delivery: about Sat 2 Jan. After that, every week on Saturday.", start.FirstDelivery); // joining for 26 Dec has closed
        var home = await Look(sale.Buyers[0].Home.UserId, Views.HouseholdViews.Home);
        Assert.Equal($"{GreenHill.Name} · 3 households this week", home.Header);
        Assert.Null(home.FirstDelivery); // it has an order

        await GoTo(At(26, 18));
        foreach (var (_, wish) in sale.Buyers.Take(2))
            await Handover(sale.Seller, wish);
        await GoTo(At(27, 10));
        Assert.Null((await Look(null, v => Views.GroupViews.Start(v))).Line); // 2 households: below the minimum
        await Handover(sale.Seller, sale.Buyers[2].Wish);
        var line = (await Look(null, v => Views.GroupViews.Start(v, GreenHill.Id))).Line;
        Assert.Equal(new Contract.StartLine($"Last 30 days: 3 households in {GreenHill.Name} paid on average 16 % less than the shop price.", GreenHill.Id), line);
        await GoTo(At(29, 10));
        var neighbour = await Household();
        Assert.Equal($"{GreenHill.Name} · a few neighbours", (await Look(neighbour.UserId, Views.HouseholdViews.Home)).Header); // a new week: nothing running, nothing delivered
    }

    /// <summary>M-15, G-18: the share page and its picture card carry counts only from the privacy minimum on, and never a household or the supplier.</summary>
    [Fact]
    public async Task The_share_page_and_card_show_counts_only_from_the_privacy_minimum()
    {
        var sale = await Sold(Way.Door, amounts: [10, 6, 4]);
        var code = sale.Group.Code;
        var page = await Look(null, v => Views.ShareViews.Page(v, code, "http://127.0.0.1:5090"));
        Assert.Equal((3, 20m, false, "shop 1.80 ₾"), (page.Households, page.Quantity, page.Few, page.LastText));
        Assert.Equal($"http://127.0.0.1:5090/s/{code}", page.Link);
        Assert.Equal($"/api/share/{code}/card.svg", page.CardPath);
        Assert.StartsWith($"{sale.Product.Name}, {GreenHill.Name} · 20 kg · 3 households · ", page.Text);
        Assert.EndsWith($" · shop 1.80 ₾ · {page.Link}", page.Text);
        var svg = await Look(null, v => Views.ShareViews.Card(v, code));
        Assert.StartsWith("<svg", svg);
        Assert.Contains("20 kg · 3 households", svg);
        foreach (var hidden in sale.Buyers.Select(b => b.Home.Name).Append(sale.Seller.Name))
        {
            Assert.DoesNotContain(hidden, svg);
            Assert.DoesNotContain(hidden, page.Text);
        }

        await Assert.ThrowsAsync<DomainException>(() => Look(null, v => Views.ShareViews.Page(v, "nothing", "")));
    }

    [Fact]
    public async Task A_share_page_below_the_privacy_minimum_says_a_few_neighbours()
    {
        var small = await Sold(Way.Door, amounts: [10, 6]);
        var few = await Look(null, v => Views.ShareViews.Page(v, small.Group.Code, ""));
        Assert.Equal((null, null, true), (few.Households, few.Quantity, few.Few));
        Assert.Contains(" · a few neighbours · ", few.Text);
        Assert.Contains("a few neighbours", await Look(null, v => Views.ShareViews.Card(v, small.Group.Code)));
    }
}
