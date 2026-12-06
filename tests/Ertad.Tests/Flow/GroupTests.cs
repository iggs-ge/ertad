using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Endpoints;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md 8.2 and 8.4: how groups stop or end, the end of a supplier order, bids at the same time, and the demo clock.</summary>
public class GroupTests(TestDatabase database) : FlowTest(database)
{
    private async Task<(Product Product, List<(Home Home, Wish Wish)> Buyers)> WishesAsync(int households, decimal amount = 10)
    {
        var product = await Product($"Product {Guid.NewGuid():N}"[..20]);
        await ShopPrice(product, 1.80m);
        var buyers = new List<(Home, Wish)>();
        for (var i = 0; i < households; i++)
        {
            var home = await Household();
            buyers.Add((home, await Wish(home, product, amount, 2.00m, auto: true)));
        }
        return (product, buyers);
    }

    private async Task<List<Payment>> PaymentsOfGroup(Group group)
    {
        await using var db = Db();
        return await db.Payments.AsNoTracking().Where(p => db.Orders.Any(o => o.Id == p.OrderId && o.GroupId == group.Id)).OrderBy(p => p.Id).ToListAsync();
    }

    private async Task<List<Notification>> NoticesOf(Home home)
    {
        await using var db = Db();
        return await db.Notifications.AsNoTracking().Where(n => n.HouseholdId == home.Id).OrderBy(n => n.Id).ToListAsync();
    }

    [Fact]
    public async Task Below_the_minimum_the_money_is_refunded_once_and_the_wishes_wait_once()
    {
        var (product, buyers) = await WishesAsync(3);
        var seller = await Supplier("Minimum Farm");
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, Terms(seller, 1.50m, minimum: 30));
        await GoTo(At(21, 12));
        await SayNo(buyers[2].Home, buyers[2].Wish); // 20 kg paid, the minimum is 30
        await GoTo(At(21, 21));
        group = await Now(group);
        Assert.Equal((GroupState.Stopped, StopReason.BelowMinimum), (group.State, group.StopReason));
        Assert.False(await Db().SupplierOrders.AnyAsync(s => s.GroupId == group.Id));

        var payments = await PaymentsOfGroup(group);
        Assert.DoesNotContain(payments, p => p.Kind == PaymentKind.Payout);
        foreach (var (home, wish) in buyers.Take(2))
        {
            var order = await OrderOf(wish);
            Assert.Equal((OrderState.Refunded, 15.00m), (order.State, order.Refunded));
            var mine = payments.Where(p => p.OrderId == order.Id).Select(p => p.Kind).ToList();
            Assert.Equal([PaymentKind.Hold, PaymentKind.Take, PaymentKind.Refund], mine); // refunded once, the taken hold is not released
            var now = await Now(wish);
            Assert.True(now.State is WishState.Waiting or WishState.InGroup && now.GroupId != group.Id, $"{now.State} in {now.GroupId}");
            var notices = await NoticesOf(home);
            Assert.Single(notices, n => n.Kind == NotificationKind.NotOrdered);
            Assert.All(notices.SelectMany(n => n.Lines), line => Assert.DoesNotContain("Nothing was taken", line));
            Assert.Contains(notices.SelectMany(n => n.Lines), line => line.Contains("refunded in full"));
        }
        await using var db = Db();
        Assert.Single(await db.Wishes.Where(w => w.HouseholdId == buyers[0].Home.Id && w.ProductId == product.Id).ToListAsync()); // the wish waits once, not twice
    }

    [Fact]
    public async Task An_auction_without_bids_stops_and_its_wishes_wait_for_the_next_group()
    {
        var (product, buyers) = await WishesAsync(2);
        await Supplier("Silent Farm");
        await GoTo(At(20, 21));
        var group = await GroupOf(product);
        Assert.Equal((GroupState.Stopped, StopReason.NoValidBid), (group.State, group.StopReason));
        await using var db = Db();
        Assert.False(await db.Orders.AnyAsync(o => o.GroupId == group.Id));
        foreach (var (home, wish) in buyers)
        {
            var now = await Now(wish);
            Assert.True(now.State is WishState.Waiting or WishState.InGroup && now.GroupId != group.Id, $"{now.State} in {now.GroupId}");
            Assert.Contains((await NoticesOf(home)).SelectMany(n => n.Lines), line => line.Contains("No supplier made a bid. Nothing was taken."));
        }
    }

    /// <summary>Handed over at once after the accept: paid out before the delivery day, so the supplier order ends when the day starts.</summary>
    [Fact]
    public async Task A_supplier_order_whose_orders_all_ended_before_the_day_is_done_at_its_start()
    {
        var sale = await Sold(Way.Door);
        await Handover(sale.Seller, sale.Buyers[0].Wish);
        await GoTo(At(24, 12));
        Assert.Equal(OrderState.PaidOut, (await OrderOf(sale.Buyers[0].Wish)).State);
        Assert.Equal(SupplierOrderState.Accepted, (await SupplierOrderOf(sale.Group)).State);
        await GoTo(At(26, 1));
        Assert.Equal(SupplierOrderState.Done, (await SupplierOrderOf(sale.Group)).State);
        Assert.Equal(GroupState.Done, (await Now(sale.Group)).State);
    }

    [Fact]
    public async Task All_orders_refunded_before_the_day_end_the_supplier_order_and_the_group_at_its_start()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var first = await Supplier("First Farm");
        var later = await Supplier("Later Farm");
        var home = await Household();
        var wish = await Wish(home, product, 5, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(later, group, Terms(later, 1.60m, day: Dec(25)));
        await Bid(first, group, 1.50m);
        await GoTo(At(21, 21));
        await Decline(first, group);
        await Accept(later, group);
        await OnOrder(home.Actor, wish, OrderFlow.CancelAfterTakeover); // the terms changed: the only order is refunded
        Assert.Equal(SupplierOrderState.Accepted, (await SupplierOrderOf(group)).State);
        await GoTo(At(25, 1));
        Assert.Equal(SupplierOrderState.Done, (await SupplierOrderOf(group)).State);
        Assert.Equal(GroupState.Done, (await Now(group)).State);
    }

    [Fact]
    public async Task A_price_or_minimum_the_database_cannot_hold_is_refused_as_a_field()
    {
        var (product, _) = await WishesAsync(1);
        var seller = await Supplier("Careful Farm");
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        foreach (var (input, field) in new[]
                 {
                     (Terms(seller, 0m), "price"), (Terms(seller, -1m), "price"), (Terms(seller, 1.495m), "price"),
                     (Terms(seller, 1.50m, minimum: -5), "minimum"), (Terms(seller, 1.50m, minimum: 0), "minimum"), (Terms(seller, 1.50m, minimum: 1.2345m), "minimum"),
                     (Terms(seller, 1.50m, steps: new PriceStep(20.0005m, 1.40m)), "steps"),
                 })
        {
            var refused = await Refused(ErrorCode.Invalid, seller.Actor, async work => await BidFlow.Place(work, await work.Group(group.Id), await work.SupplierRow(seller.Id), input));
            Assert.True(field == "steps" || refused.Errors!.ContainsKey(field), $"{input}: {string.Join(", ", refused.Errors?.Keys.ToList() ?? [])}");
        }
        Assert.Empty(await BidsOf(group));
    }

    /// <summary>Concurrency (TECHNICAL.md 19): the lock orders bids, so each accepted bid is a step below the lowest before it.</summary>
    [Fact]
    public async Task Twenty_bids_at_the_same_time_each_beat_the_lowest_before_it()
    {
        var (product, _) = await WishesAsync(2);
        var sellers = new List<Seller>();
        for (var i = 0; i < 20; i++)
            sellers.Add(await Supplier($"Rush Farm {i}"));
        await GoTo(At(19, 12));
        var group = await GroupOf(product);
        var prices = Enumerable.Range(0, 20).Select(i => 1.80m - i % 7 * 0.01m - i / 7 * 0.03m).ToList();
        var results = await Task.WhenAll(sellers.Select((s, i) => Task.Run(async () =>
        {
            try
            {
                await Bid(s, group, prices[i]);
                return true;
            }
            catch (DomainException e) when (e.Code == ErrorCode.BidTooHigh)
            {
                return false;
            }
        })));
        Assert.Contains(true, results);
        var bids = (await BidsOf(group)).OrderBy(b => b.Seq).ToList();
        Assert.Equal(results.Count(r => r), bids.Count);
        for (var i = 1; i < bids.Count; i++)
        {
            var lowest = bids.Take(i).Min(b => b.Price);
            Assert.True(bids[i].Price <= lowest - Money.MinStep(lowest, Rules.Default.MinStepPercent), $"{bids[i].Price} after {lowest}");
        }
    }

    /// <summary>Planned accepts of orders placed milliseconds apart in one run, while real time goes on: each happens, none comes after its deadline.</summary>
    [Fact]
    public async Task The_demo_clock_does_not_pass_over_planned_accepts_a_few_milliseconds_apart()
    {
        await using (var db = Db())
            await db.Settings.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDemo, true));
        var seller = await Supplier("Planned Farm");
        await using (var db = Db())
            await db.Suppliers.Where(s => s.Id == seller.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.DemoAccepts, true));
        var products = new List<Product>();
        for (var i = 0; i < 3; i++)
            products.Add((await WishesAsync(1)).Product);
        await GoTo(At(18, 21));
        foreach (var product in products)
            await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(21, 20, 30)); // placed at 20:00, the end of the answers
        await using (var db = Db())
            for (var i = 0; i < products.Count; i++)
            {
                var groupId = (await GroupOf(products[i])).Id;
                var placed = At(21, 20).AddMilliseconds(200 + 1500 * i); // one run placed them; slow, so a little apart
                await db.SupplierOrders.Where(s => s.GroupId == groupId).ExecuteUpdateAsync(s => s.SetProperty(x => x.PlacedAt, placed));
            }
        Assert.Empty(await Db().SupplierOrders.Where(s => s.SupplierId == seller.Id && s.State != SupplierOrderState.WaitingToAccept).ToListAsync());
        Clock.Speed = 300; // a slow database: real time goes on during each run
        for (var i = 0; i < 3; i++)
            await DemoClock.JumpAsync(AppClock, Ticker, Writer, ClockStep.NextEvent);
        await DemoClock.JumpAsync(AppClock, Ticker, Writer, ClockStep.Day);
        Clock.Speed = 0;
        await using var check = Db();
        var orders = await check.SupplierOrders.AsNoTracking().Where(s => s.SupplierId == seller.Id).OrderBy(s => s.PlacedAt).ToListAsync();
        Assert.Equal(3, orders.Count);
        Assert.True(orders.Select(o => o.PlacedAt).Distinct().Count() > 1, "the orders should be placed at different times");
        Assert.All(orders, o => Assert.True(o.AcceptedAt is not null && o.State is SupplierOrderState.Accepted or SupplierOrderState.Delivering, $"{o.Id}: {o.State}"));
        Assert.False(await check.PassOns.AnyAsync());
    }
}
