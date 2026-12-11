using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Version 5 review round 2, backend: the code is a field of its own (M-2.1), past orders by month (M-8.1, G-14), no round history on household cards (M-4).</summary>
public class Version5Round2Tests(TestDatabase database) : FlowTest(database)
{
    [Fact]
    public async Task The_code_is_never_in_a_sentence_on_the_drop_card_or_the_last_day_to_collect()
    {
        var sale = await Sold(Way.Pickup);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 10));
        var drop = Assert.Single((await Look(home.UserId, OrderViews.Lists)).Coming);
        Assert.NotNull(drop.Code);
        Assert.Null(drop.CodeFor); // "Your code"
        Assert.DoesNotContain(drop.Code!, drop.Text.Replace(" ", ""));
        Assert.DoesNotContain("Code", drop.Text);
        // Who and when only: the products stand under it as their own lines (web review round 3).
        Assert.Equal($"{drop.SupplierName}, {Texts.Day(drop.Day)}", drop.Text);
        Assert.All(drop.Orders, o => Assert.DoesNotContain(o.Product.Name, drop.Text, StringComparison.OrdinalIgnoreCase));

        await OnOrder(sale.Seller.Actor, wish, OrderFlow.Ready);
        var last = Calendar.LastCollectDay(D, Rules.Default, null);
        await GoTo(Calendar.At(last, new TimeOnly(10, 0)));
        var collect = Assert.Single((await Look(home.UserId, HouseholdViews.Home)).Collect);
        Assert.Equal(drop.Code, collect.Code);
        Assert.DoesNotContain("Code", collect.Text);
        Assert.Contains(": last day to collect, today at ", collect.Text);
    }

    /// <summary>7.8: a pickup order made ready on its delivery day and collected with the code on a later collect day does not make the supplier late
    /// (the demo's apples of S − 2, collected by Nino at S, gave Kartli Fields a late mark).</summary>
    [Fact]
    public async Task A_pickup_order_collected_on_a_later_day_is_not_late()
    {
        var sale = await Sold(Way.Pickup);
        var (_, wish) = sale.Buyers[0];
        var day = (await OrderOf(wish)).DeliveryDay!.Value;
        await GoTo(Calendar.At(day, new TimeOnly(10, 0)));
        await OnOrder(sale.Seller.Actor, wish, OrderFlow.Ready);
        await GoTo(Calendar.At(day.AddDays(1), new TimeOnly(12, 0)));
        Assert.Equal(HandoverResult.Done, await Handover(sale.Seller, wish));
        Assert.False((await OrderOf(wish)).Late);
    }

    [Fact]
    public async Task Past_orders_come_by_month_with_their_count_and_total()
    {
        var sale = await Sold(Way.Door, amounts: [10, 6]);
        await GoTo(At(26, 18));
        foreach (var (_, wish) in sale.Buyers)
            await Handover(sale.Seller, wish);
        await GoTo(At(29, 12));
        var (home, _) = sale.Buyers[0];
        var lists = await Look(home.UserId, OrderViews.Lists);
        Assert.Empty(lists.Coming);
        var month = Assert.Single(lists.Months);
        Assert.Equal(("December 2026", 1), (month.Month, month.Count));
        var order = Assert.Single(month.Orders);
        Assert.Equal(order.Total - order.Refunded, month.Total);
    }

    [Fact]
    public async Task Household_group_cards_carry_no_round_history()
    {
        var sale = await Sold(Way.Door);
        var (home, _) = sale.Buyers[0];
        Assert.All(await Look(home.UserId, v => GroupViews.Open(v, null, null, Contract.GroupSort.Closing)), c => Assert.Null(c.Record));
    }

    /// <summary>8.2, M-5.6: "weak" for members and visitors when the product had no bid in 2 of its last 3 rounds in the area, or the group waits for more
    /// households; never for suppliers or the admin, who read the record line instead.</summary>
    [Fact]
    public async Task A_group_whose_product_had_no_bid_twice_is_weak_for_households_only()
    {
        var potatoes = await Product();
        await ShopPrice(potatoes, 1.80m);
        var homes = new List<Home>();
        for (var i = 0; i < 3; i++)
            homes.Add(await Household());
        foreach (var home in homes)
            await Wish(home, potatoes, 10, 1.60m);
        var group = (await Now(await Wish(await Household(), potatoes, 10, 1.60m))).Group!;
        var card = Assert.Single(await Look(homes[0].UserId, v => GroupViews.Open(v, null, null, Contract.GroupSort.Closing)));
        Assert.Null(card.Weak);

        var stopped = new[] { StopReason.NoValidBid, StopReason.NoSupplier };
        foreach (var (reason, i) in stopped.Select((r, i) => (r, i)))
            await Save(new Group { Code = $"past{i}", ProductId = potatoes.Id, AreaId = group.AreaId, Day = D.AddDays(-14 * (i + 1)), State = GroupState.Stopped, StopReason = reason,
                OpensAt = At(1, 20), ClosesAt = At(2, 20), EndedAt = At(2 + i, 20) });
        card = Assert.Single(await Look(homes[0].UserId, v => GroupViews.Open(v, null, null, Contract.GroupSort.Closing)));
        Assert.Equal(Texts.WeakGroup, card.Weak);
        Assert.Equal(Texts.WeakGroup, (await Look(null, v => GroupViews.Page(v, group.Code))).Weak);
        Assert.Null((await Look(Admin.UserId, v => GroupViews.Page(v, group.Code))).Weak);
        Assert.Equal("Last 2 rounds: 2 had no bid", (await Look(Admin.UserId, v => GroupViews.Page(v, group.Code))).Record);
    }

    /// <summary>G-18 on cards and pages: below publicMinHouseholds members and visitors get no count and no quantity, only `few`; suppliers and the admin get both.</summary>
    [Fact]
    public async Task A_group_below_the_privacy_minimum_shows_a_few_neighbours_to_households()
    {
        var potatoes = await Product();
        await ShopPrice(potatoes, 1.80m);
        var (a, b) = (await Household(), await Household());
        await Wish(a, potatoes, 10, 1.60m);
        var group = (await Now(await Wish(b, potatoes, 4, 1.60m))).Group!;
        var card = Assert.Single(await Look(a.UserId, v => GroupViews.Open(v, null, null, Contract.GroupSort.Closing)));
        Assert.Equal((true, (int?)null, (decimal?)null, 10m), (card.Few, card.Households, card.Quantity, card.Mine));
        var page = await Look(null, v => GroupViews.Page(v, group.Code));
        Assert.Equal((true, (int?)null, (decimal?)null), (page.Few, page.Households, page.Quantity));
        page = await Look(Admin.UserId, v => GroupViews.Page(v, group.Code));
        Assert.Equal((false, (int?)2, (decimal?)14m), (page.Few, page.Households, page.Quantity));

        await Wish(await Household(), potatoes, 1, 1.60m);
        card = Assert.Single(await Look(a.UserId, v => GroupViews.Open(v, null, null, Contract.GroupSort.Closing)));
        Assert.Equal((false, (int?)3, (decimal?)15m), (card.Few, card.Households, card.Quantity));
    }

    /// <summary>M-5.7: the join amount is the per-person basket amount × the household's people, rounded up to the step; without such a basket the smallest.</summary>
    [Fact]
    public async Task The_join_amount_is_the_basket_amount_per_person_times_the_people()
    {
        var (potatoes, honey) = (await Product(smallest: 1), await Product("Honey", smallest: 0.5m));
        await ShopPrice(potatoes, 1.80m);
        await Save(new Basket { Name = "Vegetables", Rhythm = Rhythm.Weekly, SuggestFor = BasketFor.FreshProduce, Items = [new BasketItem { ProductId = potatoes.Id, Amount = 0.75m, PerPerson = true }] },
            new Basket { Name = "Breakfast", Rhythm = Rhythm.Weekly, SuggestFor = BasketFor.DairyBreakfast, Items = [new BasketItem { ProductId = honey.Id, Amount = 2, PerPerson = false }] });
        var group = (await Now(await Wish(await Household(), potatoes, 10, 1.60m))).Group!;
        var honeyGroup = (await Now(await Wish(await Household(), honey, 1, 9m))).Group!;
        var two = await Household(); // 2 people
        Assert.Equal(2m, (await Look(two.UserId, v => GroupViews.Page(v, group.Code))).SuggestedAmount); // 0.75 × 2 = 1.5, up to the step of 1
        Assert.Equal(0.5m, (await Look(two.UserId, v => GroupViews.Page(v, honeyGroup.Code))).SuggestedAmount); // not per person: the smallest
        Assert.Equal(1m, (await Look(null, v => GroupViews.Page(v, group.Code))).SuggestedAmount); // a visitor: the smallest
    }

    [Fact]
    public async Task This_weeks_prices_show_what_an_area_paid_only_with_enough_households_and_no_names()
    {
        var sale = await Sold(Way.Door, amounts: [10, 6, 4]);
        await GoTo(At(26, 18));
        foreach (var (_, wish) in sale.Buyers)
            await Handover(sale.Seller, wish);
        await GoTo(At(28, 9)); // Monday: the last full week is Mon 21 to Sun 27 Dec
        var page = await Look(null, v => PublicViews.Prices(v, null));
        Assert.Equal((new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 27)), (page.Week.From, page.Week.To));
        var row = Assert.Single(page.Rows);
        Assert.Equal((1.50m, 3), (row.Paid, row.Households));
        Assert.Null(page.Empty);

        await using (var db = Db())
            await db.Orders.Where(o => o.HouseholdId == sale.Buyers[2].Home.Id).ExecuteUpdateAsync(
                s => s.SetProperty(o => o.State, OrderState.Refunded));
        page = await Look(null, v => PublicViews.Prices(v, null));
        Assert.Empty(page.Rows); // 2 households are below publicMinHouseholds (G-18)
        Assert.Equal("No product had 3 or more households last week.", page.Empty);
    }

    /// <summary>Found by the D-6 demo walk: a pickup order ready on the delivery day could not be collected after D + 1, 12:00 (the door limit), though R-7 lets the
    /// household collect until the end of its last collect day; it then ended Not collected.</summary>
    [Fact]
    public async Task A_ready_pickup_order_can_be_collected_until_its_last_collect_day_ends()
    {
        var sale = await Sold(Way.Pickup);
        var (_, wish) = sale.Buyers[0];
        await GoTo(At(26, 10));
        await OnOrder(sale.Seller.Actor, wish, OrderFlow.Ready);
        var last = Calendar.LastCollectDay(D, Rules.Default, null);
        Assert.True(last > D.AddDays(1));
        await GoTo(Calendar.At(last, new TimeOnly(15, 0))); // after the door limit of D + 1, 12:00
        Assert.Equal(HandoverResult.Done, await Handover(sale.Seller, wish));
        Assert.Equal(OrderState.Confirmed, (await OrderOf(wish)).State);
    }
}
