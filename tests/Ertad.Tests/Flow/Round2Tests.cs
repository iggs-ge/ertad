using Ertad.Contract;
using Ertad.Data;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Version 3, round 2 of the backend findings (DECISIONS.md "Version 3, cycle 3, backend").</summary>
public class Round2Tests(TestDatabase database) : FlowTest(database)
{
    private async Task SetRules(Func<Rules, Rules> change)
    {
        await using var db = Db();
        var settings = await db.Settings.SingleAsync();
        settings.Rules = change(settings.Rules);
        await db.SaveChangesAsync();
    }

    private async Task<List<Notification>> Told(NotificationKind kind, int userId)
    {
        await using var db = Db();
        return await db.Notifications.AsNoTracking().Where(n => n.Kind == kind && n.UserId == userId).OrderBy(n => n.Id).ToListAsync();
    }

    private sealed record Branch(Group Group, Seller Kartli, Seller Mountain, Home Door, Wish DoorWish, Home Pickup, Wish PickupWish);

    /// <summary>Kartli wins at 1.50 with door and pickup, delivery Sat 26 Dec; Mountain Root (door only) lost at 1.55.</summary>
    private async Task<Branch> Accepted()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var kartli = await Supplier("Kartli Fields");
        var mountain = await Supplier("Mountain Root", point: false);
        var door = await Household(prefers: Way.Door);
        var pickup = await Household(prefers: Way.Pickup);
        var doorWish = await Wish(door, product, 10, 2.00m, auto: true);
        var pickupWish = await Wish(pickup, product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(mountain, group, Terms(mountain, 1.55m, pickup: false));
        await Bid(kartli, group, 1.50m);
        await GoTo(At(21, 21));
        await Accept(kartli, group);
        return new Branch(group, kartli, mountain, door, doorWish, pickup, pickupWish);
    }

    private async Task TakenOver(Branch b, DateTimeOffset givenUp, DateTimeOffset taken)
    {
        await GoTo(givenUp);
        await OnSupplierOrder(b.Kartli, b.Group, (work, so, _) => SupplierOrderFlow.CannotDeliver(work, so, "Our truck broke down."));
        await GoTo(taken);
        await Accept(b.Mountain, b.Group);
    }

    // ---- the day before, while a new way waits for "Keep it" ----

    [Fact]
    public async Task An_order_that_waits_for_keep_it_is_told_the_day_before_only_once_kept_with_the_new_way()
    {
        var b = await Accepted();
        await TakenOver(b, At(24, 12), At(24, 17)); // the last takeover the 24 hours allow; keep it until noon the day before
        Assert.Equal(At(25, 12), (await OrderOf(b.PickupWish)).CancelUntil);
        await GoTo(At(25, 10, 5));
        Assert.Single(await Told(NotificationKind.Tomorrow, b.Door.UserId));
        Assert.Empty(await Told(NotificationKind.Tomorrow, b.Pickup.UserId)); // not the old pickup point of Kartli Fields
        var supplier = Assert.Single(await Told(NotificationKind.DeliveryTomorrow, b.Mountain.UserId)).Lines.Single();
        Assert.Contains("Of these, 1 household (10 kg) can still drop out until Fri 25 Dec, 12:00.", supplier);

        await GoTo(At(25, 10, 30));
        await OnOrder(b.Pickup.Actor, b.PickupWish, (work, o) => OrderFlow.Keep(work, o, null, null));
        await GoTo(At(25, 10, 35));
        var told = Assert.Single(await Told(NotificationKind.Tomorrow, b.Pickup.UserId)).Lines.Single();
        Assert.StartsWith("Potatoes, Mountain Root:", told);
        Assert.DoesNotContain("Market Street", told);
    }


    // ---- passed on, and refunded after a takeover ----

    [Fact]
    public async Task The_supplier_that_passed_on_sees_passed_on_and_the_refunded_household_no_old_pickup_point()
    {
        var b = await Accepted();
        await TakenOver(b, At(22, 9), At(22, 11));
        var row = Assert.Single((await Look(b.Kartli.UserId, SupplierViews.OrderLists)).Past);
        Assert.Equal((SupplierOrderState.WaitingToAccept, false), (row.State, row.Takeover)); // "Passed on", not the taker's Accepted
        Assert.StartsWith("Passed on Tue 22 Dec, 09:00.", row.Status.Text);

        await GoTo(At(22, 23)); // the pickup household did not keep door delivery
        var card = Assert.Single(Assert.Single((await Look(b.Pickup.UserId, OrderViews.Lists)).Months).Orders);
        Assert.Equal((OrderState.Refunded, "Mountain Root"), (card.State, card.SupplierName));
        Assert.Null(card.Delivery);
        Assert.NotNull(Assert.Single((await Look(b.Door.UserId, OrderViews.Lists)).Coming).Delivery);
    }

    // ---- waiting for more households, and the trip (7.2) ----

    [Fact]
    public async Task A_small_group_rides_along_with_its_trip_and_a_waiting_one_says_how_much_is_missing_without_a_past_time()
    {
        await SetRules(r => r with { MinGroupValue = 30 });
        var potatoes = await Product("Potatoes");
        var onions = await Product("Onions");
        var rice = await Product("Rice", category: Categories.FoodBasics);
        foreach (var p in new[] { potatoes, onions, rice })
            await ShopPrice(p, 1.80m); // ceiling 1.71
        var seller = await Supplier("Kartli Fields");
        var home = await Household();
        await Wish(home, potatoes, 20, 2.00m, auto: true); // 34.20
        await Wish(home, onions, 2, 2.00m, auto: true); // 3.42, the same trip
        await Wish(home, rice, 2, 2.00m, auto: true); // 3.42, alone in its category
        await GoTo(At(18, 21));
        Assert.Equal(GroupState.Auction, (await GroupOf(onions)).State);
        var waiting = await GroupOf(rice);
        Assert.Equal((GroupState.Open, (WaitingFor?)WaitingFor.MoreHouseholds), (waiting.State, waiting.WaitingFor));

        const string more = "about 16 kg more"; // (30.00 − 3.42) / 1.71 = 15.5
        var coming = Assert.Single((await Look(seller.UserId, SupplierViews.AuctionsPage)).Coming);
        Assert.Equal($"Waiting for more households. Bidding opens once the group is big enough for a trip, {more}.", coming.Waiting);
        var page = await Look(seller.UserId, v => SupplierViews.AuctionPage(v, waiting.Id));
        Assert.Equal((coming.Waiting, page.StateText), (page.CannotBid, page.CannotBid)); // said once
        var group = await Look(home.UserId, v => GroupViews.Page(v, waiting.Code));
        Assert.Equal($"Waiting for more households. Suppliers bid once the group is big enough for a trip, {more}. Share it?", Assert.IsType<NoPrice>(group.Price).Text);
        Assert.Equal(("Auction opens once enough households join", (DateTimeOffset?)null), (group.Timeline[0].Label, group.Timeline[0].At));
    }

    [Fact]
    public async Task Suppliers_see_which_auctions_ride_along_in_the_same_trip()
    {
        await SetRules(r => r with { MinGroupValue = 30 });
        var potatoes = await Product("Potatoes");
        var onions = await Product("Onions");
        var rice = await Product("Rice", category: Categories.FoodBasics);
        foreach (var p in new[] { potatoes, onions, rice })
            await ShopPrice(p, 1.80m);
        var seller = await Supplier("Kartli Fields");
        var home = await Household();
        await Wish(home, potatoes, 20, 2.00m, auto: true);
        await Wish(home, onions, 2, 2.00m, auto: true);
        await Wish(home, rice, 20, 2.00m, auto: true); // another category: another trip
        await GoTo(At(18, 21));

        var live = (await Look(seller.UserId, SupplierViews.AuctionsPage)).Live;
        var small = live.Single(r => r.Product.Id == onions.Id);
        var mate = Assert.Single(small.Trip);
        Assert.Equal((potatoes.Id, 20m, GroupState.Auction), (mate.Product.Id, mate.Quantity, mate.State));
        Assert.Equal(onions.Id, Assert.Single(live.Single(r => r.Product.Id == potatoes.Id).Trip).Product.Id);
        Assert.Empty(live.Single(r => r.Product.Id == rice.Id).Trip);
        var page = await Look(seller.UserId, v => SupplierViews.AuctionPage(v, small.GroupId));
        Assert.Equal(mate, Assert.Single(page.Trip));
    }

    // ---- the ceiling can rise after a win (P-3) ----

    [Fact]
    public async Task Without_a_shop_price_the_ceiling_can_rise_above_the_last_win_up_to_the_households_limits()
    {
        var honey = await Product("Honey");
        await using (var db = Db())
        {
            db.Add(new Group { Code = "won1", ProductId = honey.Id, AreaId = GreenHill.Id, Day = Dec(5), State = GroupState.Done, OpensAt = At(1, 20), ClosesAt = At(3, 20), EndsAt = At(3, 20), Price = 1.50m, QuantityAtEnd = 20 });
            await db.SaveChangesAsync();
        }
        await Supplier("Kartli Fields");
        await Wish(await Household(), honey, 30, 1.55m, auto: true);
        await GoTo(At(18, 21));
        Assert.Equal(1.55m, (await GroupOf(honey)).Ceiling); // the households' limit, above the last win of 1.50 (the win plus 5 % would be 1.57)
    }

    // ---- a problem refunded by time ----

    [Fact]
    public async Task A_problem_nobody_decided_in_time_is_decided_by_the_claim_record_and_does_not_say_Ertad_decided()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        var problem = await Report(home, wish, ProblemKind.Missing, 2);
        await OnProblem(sale.Seller.Actor, problem, (work, p) => ProblemFlow.Dispute(work, p, "All was there."));
        await GoTo(At(29, 19)); // decideDays = 3 (R-6)
        var member = (await Told(NotificationKind.ProblemAnswered, home.UserId)).Last().Lines.Single();
        Assert.Equal($"{sale.Product.Name}: Decided by the rule: you had 0 refunded disputes in 90 days, so what you claimed is refunded: 3.00 ₾.", member);
        var supplier = Assert.Single(await Told(NotificationKind.ProblemDecided, sale.Seller.UserId));
        Assert.Equal($"Problem decided: {sale.Product.Name}", supplier.Title);
        Assert.Contains("decided by the household's claim record", supplier.Lines.Single());
        Assert.DoesNotContain("Ertad decided", supplier.Lines.Single());
        var order = (await OrderOf(wish)).Id;
        var row = Assert.Single((await Look(home.UserId, v => OrderViews.Page(v, order))).Problems);
        Assert.StartsWith("Decided by the rule: you had 0 refunded disputes in 90 days", row.Steps.Last());
        Assert.Equal(DecidedBy.ClaimRecord, (await Run(Actor.Time, async w => await w.Db.Problems.SingleAsync(p => p.Id == problem.Id))).DecidedBy);
    }

    // ---- admin cases ----

    [Fact]
    public async Task Admin_cases_have_their_own_titles_one_case_per_product_and_a_stable_since()
    {
        var honey = await Product("Honey");
        var jam = await Product("Jam");
        await Supplier("Kartli Fields");
        await Wish(await Household(), honey, 5); // no highest price, no shop price
        await Wish(await Household(), jam, 30, 2.00m, auto: true); // runs, but no shop price
        await GoTo(At(18, 21));
        var cases = await Look(Admin.UserId, AdminViews.Cases);
        var limit = Assert.Single(cases, c => c.Kind == CaseKind.NoPriceLimit);
        Assert.Equal("Honey, Green Hill: no highest price and no shop price", limit.Title);
        var old = Assert.Single(cases, c => c.Kind == CaseKind.OldShopPrice); // not Honey a second time
        Assert.Equal(jam.Id, old.Id);
        await GoTo(At(18, 23));
        Assert.Equal(old.At, Assert.Single(await Look(Admin.UserId, AdminViews.Cases), c => c.Kind == CaseKind.OldShopPrice).At);
        Assert.True(old.At < At(18, 21));
    }
}
