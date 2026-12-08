using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Backend findings of the review of round 2 (DECISIONS.md "Version 3, cycle 4, backend").</summary>
public class Round3Tests(TestDatabase database) : FlowTest(database)
{
    private async Task<List<Notification>> Told(NotificationKind kind, int userId)
    {
        await using var db = Db();
        return await db.Notifications.AsNoTracking().Where(n => n.Kind == kind && n.UserId == userId).ToListAsync();
    }

    [Fact]
    public async Task Auctions_opened_tells_suppliers_the_quantity_and_the_households()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Kartli Fields");
        await Wish(await Household(), product, 10, 2.00m);
        await Wish(await Household(), product, 4, 2.00m);
        await GoTo(At(18, 21));
        var line = Assert.Single(Assert.Single(await Told(NotificationKind.AuctionsOpened, seller.UserId)).Lines);
        Assert.Equal("Potatoes, Green Hill, 14 kg for 2 households, delivery Sat 26 Dec: ceiling 1.71 ₾ per kg, ends Sun 20 Dec, 20:00.", line);
    }

    private sealed record Branch(Group Group, Seller Kartli, Seller Valley, Home Door, Wish DoorWish, Home Pickup, Wish PickupWish);

    /// <summary>Kartli wins at 1.50 with door and pickup on Sat 26; Valley Harvest (pickup only) lost at 1.55 on <paramref name="valleyDay"/>.
    /// Kartli cannot deliver on Tue 22, 09:00 and Valley Harvest takes over at 11:00.</summary>
    private async Task<Branch> TakenOverByPickupOnly(DateOnly valleyDay)
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var kartli = await Supplier("Kartli Fields");
        var valley = await Supplier("Valley Harvest", door: false);
        var door = await Household(prefers: Way.Door);
        var pickup = await Household(prefers: Way.Pickup);
        var doorWish = await Wish(door, product, 10, 2.00m, auto: true);
        var pickupWish = await Wish(pickup, product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(valley, group, Terms(valley, 1.55m, day: valleyDay, door: false));
        await Bid(kartli, group, 1.50m);
        await GoTo(At(21, 21));
        await Accept(kartli, group);
        await GoTo(At(22, 9));
        await OnSupplierOrder(kartli, group, (work, so, _) => SupplierOrderFlow.CannotDeliver(work, so, "Our truck broke down."));
        await GoTo(At(22, 11));
        await Accept(valley, group);
        return new Branch(group, kartli, valley, door, doorWish, pickup, pickupWish);
    }

    [Fact]
    public async Task A_pickup_only_takeover_on_the_same_day_moves_door_orders_to_its_pickup_and_the_household_may_cancel()
    {
        var b = await TakenOverByPickupOnly(D);
        var door = await OrderOf(b.DoorWish);
        Assert.Equal((Way.Pickup, (Way?)null, b.Valley.PointId, At(22, 23)), (door.Way, door.NewWay, door.PickupPointId, door.CancelUntil));
        var told = (await Told(NotificationKind.SupplierChanged, b.Door.UserId)).Single().Lines.Single();
        Assert.StartsWith("Potatoes: Valley Harvest took over and only has pickup. Collect at Valley Harvest shop, 5 Market Street (hours: Every day 9:00–20:00) from Sat 26 Dec", told);
        Assert.EndsWith("You can cancel with a full refund until Tue 22 Dec, 23:00.", told);
        var page = await Look(b.Door.UserId, v => OrderViews.Page(v, door.Id));
        Assert.Null(page.Keep);
        Assert.Equal(Way.Pickup, page.Delivery!.Way);

        // The door household cancels; the pickup household does nothing and stays ordered after the cancel time. Kartli still reads what it passed on.
        await GoTo(At(22, 20));
        await OnOrder(b.Door.Actor, b.DoorWish, OrderFlow.CancelAfterTakeover);
        await GoTo(At(23, 0));
        Assert.Equal((OrderState.Refunded, OrderState.Ordered), ((await OrderOf(b.DoorWish)).State, (await OrderOf(b.PickupWish)).State));
        var so = await SupplierOrderOf(b.Group);
        var gone = await Look(b.Kartli.UserId, v => SupplierViews.OrderPage(v, so.Id));
        Assert.Equal((20m, 2), (gone.Quantity, gone.Households));
        var taker = await Look(b.Valley.UserId, v => SupplierViews.OrderPage(v, so.Id));
        Assert.Equal((10m, 1), (taker.Quantity, taker.Households));
    }

    [Fact]
    public async Task A_pickup_only_takeover_on_an_earlier_day_asks_to_keep_it_with_the_day_and_the_hours()
    {
        var b = await TakenOverByPickupOnly(Dec(25));
        var door = await OrderOf(b.DoorWish);
        Assert.Equal((Way.Door, (Way?)Way.Pickup), (door.Way, door.NewWay));
        const string keep = "Keep it: collect at Valley Harvest shop, 5 Market Street (hours: Every day 9:00–20:00) from Fri 25 Dec, once we tell you it is ready";
        Assert.Equal(keep, (await Look(b.Door.UserId, v => OrderViews.Page(v, door.Id))).Keep!.Text);
        Assert.Contains($"{keep}. Tap it by Tue 22 Dec, 23:00.", (await Told(NotificationKind.SupplierChanged, b.Door.UserId)).Single().Lines.Single());
    }

    [Fact]
    public async Task A_point_closed_on_Sundays_moves_the_last_day_to_collect_to_Monday()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var kartli = await Supplier("Kartli Fields");
        await using (var db = Db())
            await db.PickupPoints.Where(p => p.Id == kartli.PointId).ExecuteUpdateAsync(p => p.SetProperty(x => x.Hours, "Mon–Sat 9:00–19:00").SetProperty(x => x.OpenDays, Calendar.EveryDay & ~OpenDays.Sun));
        var home = await Household(prefers: Way.Pickup);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(kartli, group, Terms(kartli, 1.50m, day: Dec(25)));
        await GoTo(At(21, 21));
        await Accept(kartli, group);
        await GoTo(At(25, 9));
        await OnOrder(kartli.Actor, wish, OrderFlow.Ready);
        var order = await OrderOf(wish);
        var page = await Look(home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal(Calendar.StartOf(Dec(29)), page.Delivery!.CollectUntil); // D + 2 is Sun 27, closed
        Assert.Contains("Collect by Mon 28 Dec", page.Status.Text);

        await GoTo(At(27, 12));
        Assert.False((await OrderOf(wish)).LastDayTold);
        await GoTo(At(28, 10));
        Assert.True((await OrderOf(wish)).LastDayTold);
        // On the last day the order says "today" and what is lost after it, as the Orders card does (review of cycle 5).
        var last = (await Look(home.UserId, v => OrderViews.Page(v, order.Id))).Status.Text;
        Assert.StartsWith("Ready for pickup. Collect by today, Mon 28 Dec", last);
        Assert.EndsWith("After that the money is not returned.", last);
        Assert.DoesNotContain("today", page.Status.Text);
        await GoTo(At(28, 23, 59));
        Assert.Equal(OrderState.ReadyForPickup, (await OrderOf(wish)).State);
        await GoTo(At(29, 0));
        Assert.Equal(OrderState.NotCollected, (await OrderOf(wish)).State);
    }

    /// <summary>D-3: the price lists of suppliers that act by plan replace the standing bids of cycle 4; they are switched on at S + 7, 00:00 and bid in live auctions at once.</summary>
    [Fact]
    public async Task In_the_demo_the_price_lists_of_suppliers_that_act_by_plan_are_switched_on_at_S_plus_7()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        await Wish(await Household(), product, 10, 2.00m);
        var mountain = await Supplier("Mountain Root");
        var kartli = await Supplier("Kartli Fields"); // acts by hand: its row that is off stays off
        await using (var db = Db())
        {
            await db.Settings.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDemo, true).SetProperty(x => x.SeededOn, Dec(13)));
            await db.Suppliers.Where(s => s.Id == mountain.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.DemoAccepts, true));
            db.PriceRows.AddRange(new PriceRow { SupplierId = mountain.Id, ProductId = product.Id, AreaIds = [GreenHill.Id], LimitPrice = 1.50m, Door = true, SavedAt = At(13, 10) },
                new PriceRow { SupplierId = kartli.Id, ProductId = product.Id, AreaIds = [GreenHill.Id], LimitPrice = 1.40m, Door = true, SavedAt = At(13, 10) });
            await db.SaveChangesAsync();
        }
        Assert.Equal(At(20, 0), Ertad.Worker.Ticker.DemoPriceListsOn(Dec(13)));
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        Assert.Empty(await BidsOf(group)); // before S + 7 the rows are off
        await GoTo(At(20, 0));
        var bid = Assert.Single(await BidsOf(group));
        Assert.Equal((mountain.Id, 1.71m), (bid.SupplierId, bid.Price)); // the ceiling: no other bid
        await using (var db = Db())
            Assert.False(await db.PriceRows.Where(r => r.SupplierId == kartli.Id).Select(r => r.On).SingleAsync());
    }
}
