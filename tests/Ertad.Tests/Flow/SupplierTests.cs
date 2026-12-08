using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md 8.3, 8.4, records (SU-1) and plans.</summary>
public class SupplierTests(TestDatabase database) : FlowTest(database)
{
    private async Task<(Product Product, Group Group)> AuctionAsync(string name = "Potatoes", decimal shop = 1.80m, params (decimal Amount, decimal? Max)[] wishes)
    {
        var product = await Product(name);
        await ShopPrice(product, shop);
        foreach (var (amount, max) in wishes.Length == 0 ? [(10m, (decimal?)2.00m)] : wishes)
            await Wish(await Household(), product, amount, max, auto: max is not null);
        return (product, await GroupOf(product));
    }

    [Fact]
    public async Task A_bid_above_the_ceiling_or_not_a_step_below_the_lowest_is_refused()
    {
        var (_, group) = await AuctionAsync();
        var a = await Supplier("Farm A");
        var b = await Supplier("Farm B");
        await GoTo(At(18, 21));
        group = await Now(group);
        Assert.Equal(1.71m, group.Ceiling); // the shop price less 5 % is lower than the highest price
        Assert.Equal(ErrorCode.AboveCeiling, (await Assert.ThrowsAsync<DomainException>(() => Bid(a, group, 1.72m))).Code);
        await Bid(a, group, 1.71m); // the first bid needs only the ceiling
        Assert.Equal(ErrorCode.BidTooHigh, (await Assert.ThrowsAsync<DomainException>(() => Bid(b, group, 1.70m))).Code);
        await Bid(b, group, 1.69m);
        Assert.Equal(At(20, 20), (await Now(group)).EndsAt); // not in the last minutes: no extension
    }

    [Fact]
    public async Task The_minimum_to_deliver_is_checked_against_the_automatic_amount_at_the_highest_allowed_price()
    {
        var (_, group) = await AuctionAsync(wishes: [(10, 2.00m), (10, 1.60m), (20, null)]);
        var a = await Supplier("Farm A");
        await GoTo(At(18, 21));
        var refused = await Assert.ThrowsAsync<DomainException>(() => Bid(a, group, Terms(a, 1.50m, minimum: 11)));
        Assert.Equal(ErrorCode.MinimumTooHigh, refused.Code);
        await Bid(a, group, Terms(a, 1.50m, minimum: 10)); // only the 10 kg at 2.00 buy automatically at the ceiling 1.71
    }

    [Fact]
    public async Task Pro_pays_one_point_less_fixed_at_the_first_bid()
    {
        var (_, group) = await AuctionAsync();
        var free = await Supplier("Free Farm");
        var pro = await Supplier("Pro Farm", pro: true);
        await GoTo(At(18, 21));
        Assert.Equal(5m, (await Bid(free, group, 1.70m)).CommissionPercent);
        Assert.Equal(4m, (await Bid(pro, group, 1.60m)).CommissionPercent);
        await Run(pro.Actor, async work => await PeriodFlow.ToFree(work, await work.SupplierRow(pro.Id)));
        Assert.Equal(4m, (await Bid(pro, group, 1.50m)).CommissionPercent);
    }

    [Fact]
    public async Task Free_keeps_two_areas_bids_in_any_number_of_auctions_and_counts_the_areas_of_the_month()
    {
        var third = new Area { Name = "Third Hill", FirstDeliveryDay = D.AddDays(-140) };
        await Save(third);
        await Assert.ThrowsAsync<DomainException>(() => Supplier("Too Wide", areas: [GreenHill, RiverSide, third]));
        var products = new List<Product>();
        for (var i = 0; i < 11; i++)
            products.Add((await AuctionAsync($"Thing {i}")).Product);
        var river = await Product("River thing");
        await ShopPrice(river, 1.80m);
        await Wish(await Household(area: RiverSide), river, 10, 2.00m, auto: true);
        var hill = await Product("Hill thing");
        await ShopPrice(hill, 1.80m);
        await Wish(await Household(area: third), hill, 10, 2.00m, auto: true);
        var free = await Supplier("Free Farm");
        await Supplier("Hill Farm", areas: [third]); // the third area's auction opens with a supplier of its own
        await GoTo(At(18, 21));
        for (var i = 0; i < 11; i++) // lost or not won yet: never a limit (P-15 counts wins)
            await Bid(free, await GroupOf(products[i]), 1.70m);
        await Bid(free, await GroupOf(river, area: RiverSide), 1.70m);
        await Bid(free, await GroupOf(products[0]), 1.60m); // lowering stays possible
        await Run(free.Actor, async work =>
        {
            var s = await work.SupplierRow(free.Id);
            await SupplierFlow.ChangeProfile(work, s, new SupplierProfileChange(s.Name, s.Contact, s.Phone, s.Categories, [GreenHill.Id, third.Id], null,
                [.. s.PickupPoints.Select(p => new PointInput(p.Id, p.Name, p.Address, Calendar.Weekdays(p.OpenDays!.Value), p.Opens!.Value, p.Closes!.Value))], false, s.User.Email!));
        });
        var refused = await Assert.ThrowsAsync<DomainException>(() => Bid(free, GroupOf(hill, area: third).Result, 1.70m));
        Assert.Equal(ErrorCode.PlanLimit, refused.Code);
        Assert.Equal("On Free you bid in at most 2 areas a month (this month: Green Hill, River Side).", refused.Message);
    }

    [Fact]
    public async Task A_suspension_removes_the_bids_and_the_lowest_is_calculated_again()
    {
        var (_, group) = await AuctionAsync();
        var a = await Supplier("Farm A");
        var b = await Supplier("Farm B");
        await GoTo(At(18, 21));
        await Bid(a, group, 1.70m);
        await Bid(b, group, 1.60m);
        await Run(Admin, async work => await SupplierFlow.Suspend(work, await work.SupplierRow(b.Id), "Test of a suspension.", true));
        Assert.Equal(BidState.Removed, (await BidsOf(group)).Single(x => x.SupplierId == b.Id).State);
        await Bid(a, group, 1.68m); // only a step below its own 1.70 now
        Assert.Equal(ErrorCode.Suspended, (await Assert.ThrowsAsync<DomainException>(() => Bid(b, group, 1.50m))).Code);
        await GoTo(At(20, 20));
        Assert.Equal(a.Id, (await Now(group)).WinningBid!.SupplierId);
    }

    [Fact]
    public async Task Two_missed_orders_suspend_one_warns_and_a_lift_after_30_days_starts_counting_again()
    {
        var seller = await Supplier("Late Farm");
        var sales = await Sales(2, Way.Door, seller);
        await GoTo(At(27, 12));
        var supplier = await SupplierNow(seller);
        Assert.Equal(SupplierState.Suspended, supplier.State);
        Assert.Equal(At(27, 12).AddDays(30), supplier.SuspendedUntil);
        await using (var db = Db())
            Assert.True(await db.Notifications.AnyAsync(n => n.UserId == seller.UserId && n.Kind == NotificationKind.RecordWarning));
        await GoTo(At(27, 12).AddDays(30));
        supplier = await SupplierNow(seller);
        Assert.Equal((SupplierState.Active, At(27, 12).AddDays(30)), (supplier.State, supplier.CountingFrom));
        await using (var db = Db())
            Assert.Equal(0, (await SupplierFlow.Counts(db, supplier, Rules.Default, Clock.Now)).Missed);
    }

    [Fact]
    public async Task Passing_on_by_suspension_does_not_count_and_the_next_bid_is_offered()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var a = await Supplier("Farm A");
        var b = await Supplier("Farm B");
        await Wish(await Household(), product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(b, group, 1.60m);
        await Bid(a, group, 1.50m);
        await GoTo(At(21, 21));
        await Run(Admin, async work => await SupplierFlow.Suspend(work, await work.SupplierRow(a.Id), "Test of a suspension.", true));
        await using var db = Db();
        var passOn = await db.PassOns.SingleAsync();
        Assert.Equal((PassOnReason.Suspended, false), (passOn.Reason, passOn.CountsAsMissed));
        Assert.Empty(await db.RecordEvents.ToListAsync());
        Assert.Equal(BidState.Offered, (await BidsOf(group)).Single(x => x.SupplierId == b.Id).State);
    }

    [Fact]
    public async Task A_takeover_skips_a_later_day_a_missing_way_and_a_high_minimum_then_everything_is_refunded()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var winner = await Supplier("Winner Farm");
        var later = await Supplier("Later Farm");
        var noDoor = await Supplier("Pickup Farm");
        var big = await Supplier("Big Farm");
        var home = await Household(prefers: Way.Door);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(big, group, Terms(big, 1.70m, day: Dec(25), minimum: 10));
        await Bid(noDoor, group, Terms(noDoor, 1.65m, door: false));
        await Bid(later, group, 1.60m);
        await Bid(winner, group, Terms(winner, 1.50m, day: Dec(25)));
        await GoTo(At(21, 21));
        await GoTo(At(22, 7));
        await Decline(winner, group);
        // Later Farm delivers on 26, after the winner's 25; Pickup Farm has no door; Big Farm's minimum is 10 and 10 are paid: offered.
        var bids = await BidsOf(group);
        Assert.True(bids.Single(x => x.SupplierId == big.Id).State == BidState.Offered, string.Join(", ", bids.Select(x => $"{x.SupplierId} {x.Price} {x.State} {x.DeliveryDay} {x.DoorFrom} {x.PickupPointId} {x.Minimum}")));
        Assert.Equal(BidState.Lost, bids.Single(x => x.SupplierId == later.Id).State);
        await Decline(big, group);
        Assert.Equal(SupplierOrderState.Cancelled, (await SupplierOrderOf(group)).State);
        Assert.Equal(OrderState.Refunded, (await OrderOf(wish)).State);
    }

    [Fact]
    public async Task Pro_by_the_hosted_page_renews_and_a_failed_charge_makes_it_free()
    {
        var seller = await Supplier("Pro Farm");
        await Run(seller.Actor, async work =>
        {
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.Pro, "/supplier/money", supplierId: seller.Id, amount: 49);
            await CheckoutFlow.Approved(work, checkout, false);
        });
        await using (var db = Db())
        {
            Assert.Equal(Plan.Pro, await BidFlow.PlanOf(db, seller.Id, Clock.Now));
            Assert.Equal(49m, await db.Payments.Where(p => p.Kind == PaymentKind.Charge && p.SupplierId == seller.Id).SumAsync(p => p.Amount));
        }
        await GoTo(Clock.Now.AddDays(30).AddMinutes(1));
        await using (var db = Db())
            Assert.Equal(98m, await db.Payments.Where(p => p.Kind == PaymentKind.Charge && p.SupplierId == seller.Id && p.State == PaymentState.Succeeded).SumAsync(p => p.Amount));
        await Run(seller.Actor, async work => await SupplierFlow.RemoveCard(work, await work.SupplierRow(seller.Id)));
        await GoTo(Clock.Now.AddDays(30).AddMinutes(1));
        await using (var db = Db())
            Assert.Equal(Plan.Free, await BidFlow.PlanOf(db, seller.Id, Clock.Now));
    }

    [Fact]
    public async Task Declining_the_hosted_page_keeps_free()
    {
        var seller = await Supplier("Free Farm");
        await Run(seller.Actor, async work => await CheckoutFlow.Declined(work, await CheckoutFlow.Start(work, CheckoutPurpose.Pro, "/supplier/money", supplierId: seller.Id, amount: 49)));
        await using var db = Db();
        Assert.Equal(Plan.Free, await BidFlow.PlanOf(db, seller.Id, Clock.Now));
        Assert.Empty(await db.Payments.ToListAsync());
    }
}
