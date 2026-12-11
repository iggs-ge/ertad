using Ertad.Contract;
using Ertad.Data;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Version 3, next cycle (DECISIONS.md "Version 3, cycle 2"): minimum group value, winning price instead of an old shop price, Plus cap, pickup wording,
/// supplier numbers after orders leave, and the first groups a new household sees.</summary>
public class Version3NextTests(TestDatabase database) : FlowTest(database)
{
    private async Task SetRules(Func<Rules, Rules> change)
    {
        await using var db = Db();
        var settings = await db.Settings.SingleAsync();
        settings.Rules = change(settings.Rules);
        await db.SaveChangesAsync();
    }

    private async Task<List<Notification>> Told(NotificationKind kind, int household)
    {
        await using var db = Db();
        return await db.Notifications.AsNoTracking().Where(n => n.Kind == kind && n.HouseholdId == household).OrderBy(n => n.Id).ToListAsync();
    }

    // ---- minimum group value (7.2) ----

    [Fact]
    public async Task A_group_worth_less_than_the_minimum_waits_for_households_without_a_case_and_opens_once_enough_join()
    {
        await SetRules(r => r with { MinGroupValue = 30 });
        var product = await Product("Small potatoes");
        await ShopPrice(product, 1.80m); // ceiling 1.71
        await Supplier("Kartli Fields");
        await Wish(await Household(), product, 10, 2.00m, auto: true); // 17.10 at the ceiling
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        Assert.Equal((GroupState.Open, (WaitingFor?)WaitingFor.MoreHouseholds), (group.State, group.WaitingFor));
        Assert.DoesNotContain(await Look(Admin.UserId, AdminViews.Cases), c => c.Kind is CaseKind.NoPriceLimit or CaseKind.NoSupplier);
        await Wish(await Household(), product, 10, 2.00m, auto: true); // 34.20
        await GoTo(At(18, 22));
        group = await Now(group);
        Assert.Equal((GroupState.Auction, (WaitingFor?)null, 1.71m), (group.State, group.WaitingFor, group.Ceiling));
    }

    [Fact]
    public async Task A_group_still_too_small_at_the_close_stops_and_its_one_time_wish_waits_for_the_next_group()
    {
        await SetRules(r => r with { MinGroupValue = 30 });
        var product = await Product("Small onions");
        await ShopPrice(product, 1.80m);
        await Supplier("Kartli Fields");
        var home = await Household();
        var wish = await Wish(home, product, 2, 2.00m, auto: true);
        await GoTo(C.AddMinutes(1));
        await using var db = Db();
        var stopped = await db.Groups.AsNoTracking().SingleAsync(g => g.ProductId == product.Id && g.Day == D);
        Assert.Equal((GroupState.Stopped, (StopReason?)StopReason.TooSmall), (stopped.State, stopped.StopReason));
        Assert.NotEqual(stopped.Id, (await Now(wish)).GroupId);
        Assert.Contains("Too few households joined for a supplier to make the trip.", Assert.Single(await Told(NotificationKind.NotOrdered, home.Id)).Lines.Single());
    }

    // ---- the last winning price instead of an old shop price (P-3) ----

    [Fact]
    public async Task Without_a_recent_shop_price_the_last_winning_price_of_the_area_plus_the_margin_caps_the_ceiling_and_no_case_is_made()
    {
        var known = await Product("Known honey");
        var unknown = await Product("Unknown honey");
        await using (var db = Db())
        {
            db.Add(new Group
            {
                Code = "won1", ProductId = known.Id, AreaId = GreenHill.Id, Day = Dec(5), State = GroupState.Done, OpensAt = At(1, 20), ClosesAt = At(3, 20), EndsAt = At(3, 20),
                Price = 1.50m, QuantityAtEnd = 20,
            });
            await db.SaveChangesAsync();
        }
        await Supplier("Kartli Fields");
        await Wish(await Household(), known, 30, 2.00m, auto: true);
        await Wish(await Household(), unknown, 30, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(known);
        Assert.Equal((GroupState.Auction, 1.57m, false, (decimal?)null), (group.State, group.Ceiling, group.CeilingFromShop, group.ShopPrice)); // 1.50 + 5 %, below the middle 2.00
        Assert.Equal(2.00m, (await GroupOf(unknown)).Ceiling);
        var cases = (await Look(Admin.UserId, AdminViews.Cases)).Where(c => c.Kind == CaseKind.OldShopPrice).ToList();
        Assert.Equal([unknown.Id], cases.Select(c => c.Id));
    }

    // ---- Plus cap (P-18) ----

    [Fact]
    public async Task The_plus_returns_of_a_period_stop_at_the_cap_and_the_page_says_it()
    {
        await SetRules(r => r with { PlusCapFees = 1 }); // cap 2.00
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Kartli Fields");
        var home = await Household();
        await Run(home.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(home.Id)));
        var wish = await Wish(home, product, 100, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.50m);
        await GoTo(At(21, 21));
        await Accept(seller, group);
        var plus = await Look(home.UserId, HouseholdViews.Plus);
        Assert.Equal("0.00 ₾ returned, 2.00 ₾ coming after delivery", plus.Period!.Text); // 1.5 % of 150.00 is 2.25
        Assert.Contains("up to 2.00 ₾ per 30 days", plus.Text);
        await GoTo(At(26, 18));
        await Handover(seller, wish);
        await GoTo(At(28, 20, 1));
        Assert.Equal(2.00m, (await OrderOf(wish)).PlusReturn);
    }

    // ---- pickup wording (product 12) ----

    [Fact]
    public async Task A_pickup_order_says_where_and_when_to_collect_never_that_the_supplier_brings_it()
    {
        var sale = await Sold(Way.Pickup);
        var (home, wish) = sale.Buyers[0];
        var ordered = Assert.Single(await Told(NotificationKind.Ordered, home.Id)).Lines.Single();
        Assert.DoesNotContain("brings it", ordered);
        Assert.Contains("Collect at ", ordered);
        Assert.Contains("(hours: ", ordered);
        Assert.Contains("from Sat 26 Dec, once we tell you it is ready", ordered);
        var order = await OrderOf(wish);
        var status = (await Look(home.UserId, v => OrderViews.Page(v, order.Id))).Status.Text;
        Assert.StartsWith("Ordered. 15.00 ₾ paid. Collect at ", status);
        await GoTo(At(25, 21));
        var tomorrow = Assert.Single(await Told(NotificationKind.Tomorrow, home.Id)).Lines.Single();
        Assert.Contains("(hours: ", tomorrow);
        Assert.Contains("once we tell you it is ready", tomorrow);
    }

    // ---- supplier numbers ----

    [Fact]
    public async Task A_not_collected_order_paid_out_is_no_payout_to_come_in_all_delivered()
    {
        var sale = await Sold(Way.Pickup, amounts: [10, 10]);
        var (_, gone) = sale.Buyers[0];
        var (home, held) = sale.Buyers[1];
        await GoTo(At(26, 9));
        await OnOrder(sale.Seller.Actor, gone, OrderFlow.Ready);
        await OnOrder(sale.Seller.Actor, held, OrderFlow.Ready);
        await GoTo(At(26, 18));
        await Handover(sale.Seller, held);
        await GoTo(At(28, 17));
        var problem = await Report(home, held, ProblemKind.Damaged, 1);
        await OnProblem(sale.Seller.Actor, problem, (work, p) => ProblemFlow.Dispute(work, p, "It was fine."));
        await using (var db = Db()) // an admin decision time past the payout of the other order (R-6 would decide on Thu 31, 17:00)
            await db.Problems.Where(p => p.Id == problem.Id).ExecuteUpdateAsync(p => p.SetProperty(x => x.DecideUntil, At(33, 17)));
        await GoTo(At(31, 20, 1));
        var order = await OrderOf(gone);
        Assert.Equal(OrderState.NotCollected, order.State);
        Assert.NotNull(order.PaidOutAt);
        var so = await SupplierOrderOf(sale.Group);
        var status = (await Look(sale.Seller.UserId, v => SupplierViews.OrderPage(v, so.Id))).Status.Text;
        Assert.DoesNotContain("is being made", status);
        Assert.DoesNotContain("comes by", status);
        Assert.Contains("A payout of at most ", status); // only the held order
    }

    // ---- the first groups of a new household (M-2.1) ----

    [Fact]
    public async Task Home_shows_the_groups_with_the_most_households_first_when_they_close_together()
    {
        var names = new[] { "Apricots", "Beans", "Cabbage", "Dill" };
        foreach (var name in names)
        {
            var product = await Product(name);
            await ShopPrice(product, 1.80m);
            for (var i = 0; i < (name == "Dill" ? 3 : 1); i++)
                await Wish(await Household(), product, 10, 2.00m);
        }
        var keti = await Household();
        var home = await Look(keti.UserId, HouseholdViews.Home);
        Assert.Equal("Dill", home.Groups.First().Product.Name);
    }
}
