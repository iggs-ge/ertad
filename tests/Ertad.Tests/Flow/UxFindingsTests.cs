using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Server parts of the web findings of version 3 (DECISIONS.md "Version 3, UX findings").</summary>
public class UxFindingsTests(TestDatabase database) : FlowTest(database)
{
    [Fact]
    public async Task A_takeover_at_night_waits_until_noon_for_keep_it_and_home_asks_for_it_first_without_the_old_pickup()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var kartli = await Supplier("Kartli Fields");
        var mountain = await Supplier("Mountain Root", point: false);
        var pickup = await Household(prefers: Way.Pickup);
        var wish = await Wish(pickup, product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(mountain, group, Terms(mountain, 1.55m, pickup: false));
        await Bid(kartli, group, 1.50m);
        await GoTo(At(21, 21));
        await Accept(kartli, group);
        await GoTo(At(22, 20));
        await OnSupplierOrder(kartli, group, (work, so, _) => SupplierOrderFlow.CannotDeliver(work, so, "Our truck broke down."));
        await GoTo(At(22, 21));
        await Accept(mountain, group);

        var order = await OrderOf(wish);
        Assert.Equal((Way.Door, At(23, 12)), (order.NewWay!.Value, order.CancelUntil!.Value)); // 12 h would end Wed 09:00

        var home = await Look(pickup.UserId, HouseholdViews.Home);
        var decide = Assert.Single(home.Decide);
        Assert.Equal((order.Id, DecideKind.Keep, At(23, 12)), (decide.OrderId, decide.Kind, decide.Until));
        Assert.StartsWith($"{product.Name}: Mountain Root only delivers", decide.Text);
        Assert.DoesNotContain(home.Deliveries, d => d.Orders.Any(o => o.Id == order.Id)); // waiting for "Keep it": in no drop card
        Assert.Null((await Look(pickup.UserId, v => OrderViews.Page(v, order.Id))).Delivery);

        await OnOrder(pickup.Actor, wish, (work, o) => OrderFlow.Keep(work, o, null, null));
        home = await Look(pickup.UserId, HouseholdViews.Home);
        Assert.Empty(home.Decide);
        Assert.Equal(Way.Door, home.Deliveries.Single(d => d.Orders.Any(o => o.Id == order.Id)).Delivery.Way);
    }

    [Fact]
    public async Task An_open_group_shows_the_price_of_the_last_ordered_round_of_its_product_in_its_area()
    {
        var sale = await Sold(Way.Door);
        var next = await Household();
        await Wish(next, sale.Product, 5);
        var open = await GroupOf(sale.Product, D.AddDays(7));
        var page = await Look(next.UserId, v => GroupViews.Page(v, open.Code));
        var price = Assert.IsType<NoPrice>(page.Price);
        Assert.Equal("Last price: 1.50 ₾ per kg (Sun 20 Dec)", price.LastRound); // the day its auction ended, not its delivery day (Sat 26), still ahead
    }

    [Fact]
    public async Task Sell_shows_open_demand_per_area_and_category_without_prices()
    {
        var product = await Product();
        await Wish(await Household(), product, 10, 2.00m);
        await Wish(await Household(), product, 4);
        var demand = await Look(null, SupplierViews.Demand);
        var row = Assert.Single(demand.Rows);
        Assert.Equal(("Green Hill", Categories.FreshProduce, 1, 2, 0), (row.Area, row.Category, row.Groups, row.Households, row.NoBid));
    }
}
