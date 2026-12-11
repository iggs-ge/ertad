using System.Text.Json;
using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Tests.Api;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md 8.11 and 19 "Services (8.11)", S-9, Y-9 (l, m): group buying of services per building or street, visit windows, the worker's name
/// and the visit times. The auction of D (Sat 26 Dec) opens Fri 18 Dec 20:00 and ends Sun 20 Dec 20:00, answers until Mon 21 Dec 20:00; windows may be on Thu 24 to Sat 26 Dec.</summary>
public class ServiceTests(TestDatabase database) : FlowTest(database)
{
    private static readonly TimeOnly Ten = new(10, 0), Two = new(14, 0);

    private async Task<Product> Service(string name = "Boiler service", GroupsBy by = GroupsBy.Building, decimal? reference = 75.00m)
    {
        var product = new Product { Name = name, Unit = Unit.Visit, Smallest = 1, Most = 1, Category = Categories.HomeServices, Accept = "One visit", GroupsBy = by };
        await Save(product);
        if (reference is { } price)
            await ShopPrice(product, price);
        return product;
    }

    /// <summary>A household of a building of Green Hill (street, number and flat: its keys).</summary>
    private async Task<Home> Neighbour(string flat, string number = "14", string street = "Vine Street", bool card = true)
    {
        var home = await Household(card: card);
        await Run(home.Actor, async work =>
        {
            await HouseholdFlow.SetAddress(work, await work.Household(home.Id), new AddressInput(street, number, flat));
            await work.Save();
        });
        return home;
    }

    /// <summary>A supplier of services only: neither door nor pickup point (S-9).</summary>
    private Task<Seller> WarmHome() => Supplier("Warm Home Service", categories: [Categories.HomeServices], door: false, point: false, areas: [GreenHill]);

    private static BidInput Visits(decimal price, params (int Day, int Visits)[] windows) =>
        new(price, [], null, Dec(windows[0].Day), null, null, Confirmed: true, [.. windows.Select(w => new ServiceWindow(Dec(w.Day), Ten, Two, w.Visits))]);

    /// <summary>Households of 14 Vine Street that want the service automatically up to 75.00.</summary>
    private async Task<List<(Home Home, Wish Wish)>> Building(Product product, int count, bool auto = true)
    {
        var list = new List<(Home, Wish)>();
        for (var i = 0; i < count; i++)
        {
            var home = await Neighbour($"{i + 1}");
            list.Add((home, await Wish(home, product, 1, 75.00m, auto)));
        }
        return list;
    }

    /// <summary>"Approve (test)" for one service wish, with the window chosen (null: the first with room).</summary>
    private Task<string?> PayVisit(Home home, Wish wish, int? window) => Run(home.Actor, async work =>
    {
        var w = await work.Db.Wishes.Include(x => x.Group).SingleAsync(x => x.Id == wish.Id);
        var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "/pay", home.Id, items: [new CheckoutItem(w.Id, w.Group!.Price!.Value, 1, Way.Visit, WindowIndex: window)]);
        await CheckoutFlow.Approved(work, checkout, false);
        return checkout.Items!.Single().Result;
    });

    /// <summary>A sold boiler group: households of the building buy automatically, Warm Home bids 58.00 with these windows on D − 1 (Fri 25 Dec) and D, and accepts.</summary>
    private async Task<(Product Product, Group Group, Seller Seller, List<(Home Home, Wish Wish)> Buyers)> Sold(int households = 3, params (int Day, int Visits)[] windows)
    {
        var product = await Service();
        var seller = await WarmHome();
        var buyers = await Building(product, households);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), Visits(58.00m, windows.Length == 0 ? [(25, 6)] : windows));
        await GoTo(At(21, 21)); // every household said yes at once: ordered at the end of the auction
        await Accept(seller, await GroupOf(product));
        return (product, await GroupOf(product), seller, buyers);
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, JsonDefaults.Api);

    // ---- Groups by building or street ----

    [Fact]
    public async Task A_service_groups_by_building_or_street_and_needs_the_address()
    {
        var boiler = await Service();
        var pests = await Service("Pest control", GroupsBy.Street);
        var noAddress = await Household();
        var refused = await Refused(ErrorCode.AddressNeeded, noAddress.Actor, async work =>
            await WishFlow.Add(work, await work.Household(noAddress.Id), await work.Db.Products.SingleAsync(p => p.Id == boiler.Id), 1, 75.00m, true, null));
        Assert.Equal("Add your street, number and flat first.", refused.Message);

        var (a, b, other) = (await Neighbour("3"), await Neighbour("5"), await Neighbour("1", number: "16"));
        var wa = await Wish(a, boiler, 1, 75.00m, true);
        var wb = await Wish(b, boiler, 1, 75.00m, true);
        var wo = await Wish(other, boiler, 1, 75.00m, true);
        await using (var db = Db())
        {
            var groups = await db.Wishes.Where(w => w.Id == wa.Id || w.Id == wb.Id || w.Id == wo.Id).OrderBy(w => w.Id).Select(w => new { w.GroupId, w.Group!.PlaceKey, w.Group.Day }).ToListAsync();
            Assert.Equal(groups[0].GroupId, groups[1].GroupId);
            Assert.NotEqual(groups[0].GroupId, groups[2].GroupId); // the unique open key holds the place key: two open groups of one product, area and day
            Assert.Equal(groups[0].Day, groups[2].Day);
            Assert.Equal(Addresses.BuildingKey(GreenHill.Id, "Vine Street", "14"), groups[0].PlaceKey);
        }
        // Another building of the same area cannot join, and does not see the group in its list.
        var group = (await Now(wa)).Group!;
        await Refused(ErrorCode.OtherArea, other.Actor, async work => await WishFlow.Join(work, await work.Household(other.Id), await work.Group(group.Id), 1, 75.00m, true, false));
        var page = await Look(other.UserId, v => GroupViews.Page(v, group.Code));
        Assert.Equal((Viewer.OtherArea, false, "a building on Vine Street"), (page.Viewer, page.CanJoin, page.Place)); // G-18: 2 households, below publicMinHouseholds
        Assert.Equal("This group is for the households of a building on Vine Street. Wish for it and you join the group of your own building or street.", page.OtherAreaText);
        Assert.Equal("14 Vine Street", (await Look(a.UserId, v => GroupViews.Page(v, group.Code))).Place);
        Assert.DoesNotContain(await Look(other.UserId, v => GroupViews.Open(v, null, null, GroupSort.Closing)), c => c.Code == group.Code);

        // By street: 14 and 16 Vine Street are one group.
        var pa = await Wish(a, pests, 1, 60.00m, true);
        var po = await Wish(other, pests, 1, 60.00m, true);
        var street = (await Now(pa)).Group!;
        Assert.Equal(street.Id, (await Now(po)).GroupId);
        Assert.Equal("Vine Street", (await Look(a.UserId, v => GroupViews.Page(v, street.Code))).Place);
    }

    [Fact]
    public async Task A_service_group_waits_for_three_households_and_has_no_trip()
    {
        var boiler = await Service();
        await WarmHome();
        var two = await Building(boiler, 2);
        await GoTo(At(18, 21));
        var group = await GroupOf(boiler);
        Assert.Equal((GroupState.Open, WaitingFor.MoreHouseholds), (group.State, group.WaitingFor));
        var page = await Look(two[0].Home.UserId, v => GroupViews.Page(v, group.Code));
        Assert.Equal("3 households of the building are needed; 1 more. Share it?", page.StateText);
        Assert.Equal("Visit between Thu 24 Dec and Sat 26 Dec; the visit times are known after the auction", page.DeliveryText);

        var third = await Neighbour("9");
        await Join(third, group, 1, 75.00m, true);
        await GoTo(At(18, 22));
        group = await Now(group);
        Assert.Equal(GroupState.Auction, group.State);
        Assert.Equal(71.25m, group.Ceiling); // the reference price 75.00 less 5 %
    }

    [Fact]
    public async Task The_reference_price_of_a_service_may_be_older_and_without_one_the_admin_gets_a_case()
    {
        var boiler = await Service(reference: null);
        await ShopPrice(boiler, 75.00m, Dec(10).AddDays(-100)); // older than shopPriceDays, within referenceDays (180)
        var flour = await Product("Bread flour", category: Categories.FoodBasics);
        await ShopPrice(flour, 1.60m, Dec(10).AddDays(-100));
        await Run(Actor.Time, async work =>
        {
            Assert.Equal(75.00m, (await GroupFlow.RecentShopPrice(work, boiler.Id))?.Price);
            Assert.Null(await GroupFlow.RecentShopPrice(work, flour.Id));
        });

        var windows = await Service("Window cleaning", reference: null);
        var home = await Neighbour("3");
        await Wish(home, windows, 1, 40.00m, true);
        var cases = await Look(Admin.UserId, AdminViews.Cases);
        var found = Assert.Single(cases, c => c.Kind == CaseKind.NoReferencePrice);
        Assert.Contains("Window cleaning", found.Title);
        Assert.DoesNotContain(cases, c => c.Kind is CaseKind.OldShopPrice or CaseKind.NoPriceLimit && c.Title.StartsWith("Window cleaning"));
    }

    // ---- Bids with windows ----

    [Fact]
    public async Task A_service_bid_has_one_to_three_windows_checked_as_the_contract_says()
    {
        var boiler = await Service();
        var seller = await WarmHome();
        await Building(boiler, 3);
        await GoTo(At(18, 21));
        var group = await GroupOf(boiler);

        async Task<Dictionary<string, string[]>> Errors(BidInput input) => (await Refused(ErrorCode.Invalid, seller.Actor, async work =>
            await BidFlow.Place(work, await work.Group(group.Id), await work.SupplierRow(seller.Id), input))).Errors!;

        Assert.Equal(["1 to 3 visit windows"], (await Errors(Visits(60m, (25, 6)) with { Windows = [] }))["windows"]);
        Assert.Equal(["At most 4 hours"], (await Errors(Visits(60m, (25, 6)) with { Windows = [new(Dec(25), new(8, 0), new(13, 0), 6)] }))["windows[0].to"]);
        Assert.Equal(["Windows must not overlap"], (await Errors(Visits(60m, (25, 6)) with { Windows = [new(Dec(25), Ten, Two, 3), new(Dec(25), new(12, 0), new(16, 0), 3)] }))["windows[1].from"]);
        Assert.Equal(["A day from Thu 24 Dec to Sat 26 Dec"], (await Errors(Visits(60m, (23, 6))))["windows[0].day"]);
        Assert.Equal(["Your minimum can be at most 2 visits"], (await Errors(Visits(60m, (25, 2)) with { Minimum = 3 }))["minimum"]);
        Assert.Contains("door", (await Errors(Visits(60m, (25, 6)) with { Door = new Window(new(17, 0), new(20, 0)) })).Keys);

        var bid = await Bid(seller, group, Visits(60m, (26, 4), (25, 4)));
        Assert.Equal([Dec(25), Dec(26)], bid.Windows!.Select(w => w.Day)); // kept in time order: window_index counts in it
        Assert.Equal((Dec(25), (TimeOnly?)null, (int?)null), (bid.DeliveryDay, bid.DoorFrom, bid.PickupPointId)); // the delivery day is the earliest window's
    }

    // ---- The window at yes ----

    [Fact]
    public async Task Windows_are_booked_in_join_order_and_the_rest_wait_for_the_next_group()
    {
        // Y-9 m: 20 households, 2 windows of 8 → 16 yeses in join order, 4 wait for the next group.
        var boiler = await Service();
        var seller = await WarmHome();
        var homes = await Building(boiler, 19);
        var asked = await Neighbour("20");
        homes.Add((asked, await Wish(asked, boiler, 1, 75.00m))); // asked: it would pay itself, last; every window is full, so it waits too (version 5.2)
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(boiler), Visits(58.00m, (25, 8), (26, 8)));
        await GoTo(At(20, 21));

        await using (var db = Db())
        {
            var ids = homes.Select(h => h.Wish.Id).ToList();
            var wishes = await db.Wishes.AsNoTracking().Where(w => ids.Contains(w.Id)).OrderBy(w => w.JoinedGroupAt).ThenBy(w => w.Id).ToListAsync();
            Assert.Equal(Enumerable.Repeat(WishState.Yes, 16).Concat(Enumerable.Repeat(WishState.No, 4)), wishes.Select(w => w.State));
            Assert.Equal(Enumerable.Repeat((int?)0, 8).Concat(Enumerable.Repeat((int?)1, 8)), wishes.Take(16).Select(w => w.WindowIndex));
            Assert.All(wishes.Skip(16), w => Assert.Equal((true, "This supplier can visit 16 homes. Your wish waits for the next group."), (w.KeepWish, w.AskedReason)));
            var orders = await db.Orders.AsNoTracking().Where(o => ids.Contains(o.WishId)).ToListAsync();
            Assert.Equal(16, orders.Count);
            Assert.All(orders, o => Assert.Equal(Way.Visit, o.Way));
            Assert.Equal(8, orders.Count(o => (o.DeliveryDay, o.DoorFrom, o.DoorTo) == (Dec(26), Ten, Two)));
        }
        var yes = await Look(homes[0].Home.UserId, WishViews.Lists);
        var mine = yes.NeedAnswer.Concat(yes.Active).Single(w => w.Id == homes[0].Wish.Id);
        // Full for others, but its own booked visit counts as free to it (left 1, never "Full").
        Assert.Equal(("Fri 25 Dec, 10:00–14:00", 1, true), (mine.Window!.Text, mine.Window.Left, mine.Can.ChangeWindow));
        Assert.Equal("14 Vine Street", mine.Place);
        Assert.Contains(await NoticesOf(homes[0].Home), n => n.Contains("We booked Fri 25 Dec, 10:00–14:00 for you."));
        var waiting = await Look(homes[18].Home.UserId, WishViews.Lists);
        Assert.Contains(waiting.NeedAnswer.Concat(waiting.Active), w => w.Id == homes[18].Wish.Id && w.Status.Text == "This supplier can visit 16 homes. Your wish waits for the next group.");
        Fixtures.Keep("wish-lists-service", Json(yes));
        Assert.Equal("Boiler service: no visit time has room any more. Nothing is held for it.", await PayVisit(asked, homes[19].Wish, null));

        await GoTo(At(22, 21));
        await using (var db = Db())
        {
            var last = homes.Skip(16).Select(h => h.Wish.Id).ToList();
            Assert.All(await db.Wishes.AsNoTracking().Where(w => last.Contains(w.Id)).ToListAsync(), w => Assert.True(w.State is WishState.Waiting or WishState.InGroup, $"{w.State}"));
        }
    }

    [Fact]
    public async Task At_pay_the_window_is_checked_after_the_lock_and_can_be_changed_until_the_deadline()
    {
        var boiler = await Service();
        var seller = await WarmHome();
        var homes = await Building(boiler, 3, auto: false);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(boiler), Visits(58.00m, (25, 1), (26, 2)));
        await GoTo(At(20, 21));

        var pay = await Look(homes[0].Home.UserId, v => PayViews.Page(v, null));
        var item = Assert.Single(pay.Items);
        Assert.Equal([0, 1], item.Windows!.Select(w => w.Index));
        Assert.Equal(Way.Visit, item.Way);
        Assert.Contains(pay.Terms, t => t.Contains("Be at home for boiler service in the window you choose: Fri 25 Dec, 10:00–14:00 or Sat 26 Dec, 10:00–14:00"));

        Assert.Null(await PayVisit(homes[0].Home, homes[0].Wish, 0));
        // The first window is full now: the second household's choice is refused after the lock, with the windows that have room.
        Assert.Equal("Boiler service: This visit time is full. Times with room: Sat 26 Dec, 10:00–14:00. Nothing is held for it.", await PayVisit(homes[1].Home, homes[1].Wish, 0));
        var full = await Refused(ErrorCode.WindowFull, homes[1].Home.Actor, async work =>
            await ServiceFlow.Pick(work.Db, (await work.Group((await GroupOf(boiler)).Id)).WinningBid!, 0));
        Assert.Contains("Sat 26 Dec", full.Message);
        Assert.Null(await PayVisit(homes[1].Home, homes[1].Wish, null)); // none chosen (a payer): the first with room
        Assert.Equal(1, (await OrderOf(homes[1].Wish)).WindowIndex);

        var paid = Assert.Single((await Look(homes[1].Home.UserId, v => PayViews.Page(v, null))).Items);
        Assert.Equal((1, "Sat 26 Dec, 10:00–14:00"), (paid.ChosenWindow!.Index, paid.ChosenWindow.Text));
        Fixtures.Keep("pay-service", Json(await Look(homes[1].Home.UserId, v => PayViews.Page(v, null))));

        // ChangeWindow: to a full window refused; back is refused for the full one; after the deadline not at all.
        await Refused(ErrorCode.WindowFull, homes[1].Home.Actor, async work => await ServiceFlow.ChangeWindow(work, await LoadWish(work, homes[1].Wish), 0));
        await Run(homes[0].Home.Actor, async work => await ServiceFlow.ChangeWindow(work, await LoadWish(work, homes[0].Wish), 1));
        var moved = await OrderOf(homes[0].Wish);
        Assert.Equal((1, Dec(26), Ten), (moved.WindowIndex, moved.DeliveryDay, moved.DoorFrom));
        await Run(homes[1].Home.Actor, async work => await ServiceFlow.ChangeWindow(work, await LoadWish(work, homes[1].Wish), 0));
        Assert.Equal(0, (await OrderOf(homes[1].Wish)).WindowIndex);
        await GoTo(At(21, 21));
        await Refused(ErrorCode.NotPossibleNow, homes[1].Home.Actor, async work => await ServiceFlow.ChangeWindow(work, await LoadWish(work, homes[1].Wish), 1));
    }

    private static async Task<Wish> LoadWish(Work work, Wish wish)
    {
        var w = await work.Db.Wishes.Include(x => x.Product).Include(x => x.Household).SingleAsync(x => x.Id == wish.Id);
        w.Group = await work.Group(w.GroupId!.Value);
        return w;
    }

    private async Task<List<string>> NoticesOf(Home home, NotificationKind? kind = null)
    {
        await using var db = Db();
        return [.. (await db.Notifications.AsNoTracking().Where(n => n.UserId == home.UserId && (kind == null || n.Kind == kind)).ToListAsync()).SelectMany(n => n.Lines)];
    }

    // ---- The worker and the visit ----

    [Fact]
    public async Task The_worker_is_named_for_that_household_only_until_the_window_starts()
    {
        var sale = await Sold();
        var (a, b) = (sale.Buyers[0], sale.Buyers[1]);
        var order = await OrderOf(a.Wish);
        var page = await Look(sale.Seller.UserId, v => SupplierViews.OrderPage(v, order.SupplierOrderId!.Value));
        var row = page.Deliveries.Single(d => d.OrderId == order.Id);
        Assert.Equal((Way.Visit, (string?)null, (DateTimeOffset?)At(24, 10)), (row.Way, row.Worker, row.WorkerUntil));
        Assert.Equal((Dec(25), Ten, Two, 6), (row.Window!.Day, row.Window.From, row.Window.To, row.Window.Visits));

        await OnOrder(sale.Seller.Actor, a.Wish, (work, o) => ServiceFlow.NameWorker(work, o, " Giorgi "));
        await OnOrder(sale.Seller.Actor, a.Wish, (work, o) => ServiceFlow.NameWorker(work, o, "Giorgi")); // the same name: no second notice
        Assert.Equal(["Giorgi from Warm Home Service comes Fri 25 Dec, 10:00–14:00."], await NoticesOf(a.Home, NotificationKind.WorkerNamed));
        Assert.Empty(await NoticesOf(b.Home, NotificationKind.WorkerNamed));
        await Refused(ErrorCode.Invalid, sale.Seller.Actor, work => OnOrderIn(work, a.Wish, o => ServiceFlow.NameWorker(work, o, "  ")));

        var mine = await Look(a.Home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal(("Giorgi", "Giorgi from Warm Home Service comes Fri 25 Dec, 10:00–14:00. Have your code ready: the worker asks for it before starting."),
            (mine.Visit!.Worker, mine.Visit.Text));
        Fixtures.Keep("order-page-service", Json(mine));
        var home = (await Look(a.Home.UserId, OrderViews.Lists)).Coming.Single();
        Assert.Equal("Give the worker this code before the work starts", home.CodeFor);

        await GoTo(At(25, 10));
        await Refused(ErrorCode.NotPossibleNow, sale.Seller.Actor, work => OnOrderIn(work, a.Wish, o => ServiceFlow.NameWorker(work, o, "Levan")));
        Fixtures.Keep("supplier-order-page-service", Json(await Look(sale.Seller.UserId, v => SupplierViews.OrderPage(v, order.SupplierOrderId!.Value))));
    }

    private static async Task OnOrderIn(Work work, Wish wish, Func<Order, Task> action)
    {
        var id = await work.Db.Orders.Where(o => o.WishId == wish.Id).MaxAsync(o => o.Id);
        await action(await OrderFlow.Load(work, id));
    }

    [Fact]
    public async Task A_visit_arrives_in_its_window_and_late_after_it()
    {
        var sale = await Sold(4);
        var (byCode, noCode, late) = (sale.Buyers[0], sale.Buyers[1], sale.Buyers[2]);
        await GoTo(At(25, 9));
        var code = await CodeOf(byCode.Wish);
        await Refused(ErrorCode.NotPossibleNow, sale.Seller.Actor, work => OnOrderIn(work, byCode.Wish, o => OrderFlow.Handover(work, o, code, 1)));
        await Refused(ErrorCode.NotPossibleNow, sale.Seller.Actor, work => OnOrderIn(work, noCode.Wish, o => OrderFlow.WithoutCode(work, o)));

        await GoTo(At(25, 11));
        Assert.Equal(HandoverResult.Done, await Handover(sale.Seller, byCode.Wish));
        await OnOrder(sale.Seller.Actor, noCode.Wish, OrderFlow.WithoutCode);
        await GoTo(At(25, 15));
        await OnOrder(sale.Seller.Actor, late.Wish, OrderFlow.WithoutCode);

        var (o1, o2, o3) = (await OrderOf(byCode.Wish), await OrderOf(noCode.Wish), await OrderOf(late.Wish));
        Assert.Equal((OrderState.Confirmed, false), (o1.State, o1.Late));
        Assert.Equal((OrderState.HandedOver, false), (o2.State, o2.Late));
        Assert.Equal((OrderState.HandedOver, true), (o3.State, o3.Late)); // after WindowEnd
        // Y-9 l: after "Arrived by your code" no "nobody came"; without the code, "nobody came" is all or nothing.
        Assert.Equal([ProblemKind.NotFinished, ProblemKind.DoneBadly], ProblemFlow.Kinds(o1));
        Assert.Equal([ProblemKind.NoOneCame], ProblemFlow.Kinds(o2));
        var problem = await Report(noCode.Home, noCode.Wish, ProblemKind.NoOneCame, 0.5m);
        Assert.Equal(1, problem.Quantity);
        // A part of an unfinished visit can be offered.
        var part = await Report(byCode.Home, byCode.Wish, ProblemKind.NotFinished, 1);
        await OnProblem(sale.Seller.Actor, part, (work, p) => ProblemFlow.OfferPart(work, p, 0.5m));
        await GoTo(At(28, 16)); // the supplier never answered "nobody came": refunded, never confirmed by time
        Assert.Equal(OrderState.Refunded, (await OrderOf(noCode.Wish)).State);
    }

    [Fact]
    public async Task Nobody_at_home_only_inside_the_window_then_a_second_visit_the_next_day()
    {
        var sale = await Sold(4);
        var (twice, missed) = (sale.Buyers[0], sale.Buyers[1]);
        await GoTo(At(25, 9));
        await Refused(ErrorCode.NotPossibleNow, sale.Seller.Actor, work => OnOrderIn(work, twice.Wish, o => OrderFlow.NobodyHome(work, o)));
        await GoTo(At(25, 12));
        await OnOrder(sale.Seller.Actor, twice.Wish, OrderFlow.NobodyHome);
        var order = await OrderOf(twice.Wish);
        Assert.Equal((OrderState.NobodyHome, (DateOnly?)Dec(26)), (order.State, order.SecondTryDay));
        Assert.Contains(await NoticesOf(twice.Home, NotificationKind.NobodyHome), n => n.Contains("The second visit is Sat 26 Dec, 10:00–14:00."));
        await Refused(ErrorCode.NotPossibleNow, sale.Seller.Actor, work => OnOrderIn(work, twice.Wish, o => OrderFlow.NobodyHome(work, o))); // not again in the first window

        await GoTo(At(26, 11));
        await OnOrder(sale.Seller.Actor, twice.Wish, OrderFlow.NobodyHome);
        Assert.Equal(OrderState.NotCollected, (await OrderOf(twice.Wish)).State);
        Assert.Equal([ProblemKind.WasAtHome], ProblemFlow.Kinds(await OrderOf(twice.Wish)));

        // No arrival by LateUntil (the next day 12:00): not delivered, refunded.
        await GoTo(At(26, 12, 1));
        Assert.Equal(OrderState.Refunded, (await OrderOf(missed.Wish)).State);
    }

    // ---- Price lists ----

    [Fact]
    public async Task A_service_row_of_a_price_list_bids_its_windows_on_the_days_offered()
    {
        var boiler = await Service();
        var seller = await WarmHome();
        await Run(seller.Actor, async work =>
        {
            var s = await work.SupplierRow(seller.Id);
            var invalid = await Assert.ThrowsAsync<DomainException>(() => PriceListFlow.SaveRow(work, s, null, new PriceRowInput(boiler.Id, [GreenHill.Id], 52.20m, true, null, 0, null, true)));
            Assert.Contains("windows", invalid.Errors!.Keys);
            await PriceListFlow.SaveRow(work, s, null, new PriceRowInput(boiler.Id, [GreenHill.Id], 52.20m, false, null, 0, null, true,
                [new PriceRowWindow(1, Ten, Two, 6), new PriceRowWindow(2, Ten, Two, 2)]));
            var late = await Assert.ThrowsAsync<DomainException>(() => PriceListFlow.SaveRow(work, s, null, new PriceRowInput(boiler.Id, [GreenHill.Id], 52.20m, false, null, 0, null, false,
                [new PriceRowWindow(3, Ten, Two, 6)])));
            Assert.Equal(["Choose the day of the group, or one or two days before it."], late.Errors!["windows[0].dayOffset"]);
        });
        await Building(boiler, 3);
        await GoTo(At(18, 21));
        var bid = Assert.Single(await BidsOf(await GroupOf(boiler)));
        Assert.Equal((71.25m, Dec(24)), (bid.Price, bid.DeliveryDay)); // the ceiling: no other bid and no last win
        Assert.Equal([(Dec(24), 2), (Dec(25), 6)], bid.Windows!.Select(w => (w.Day, w.Visits)));
        var list = await Look(seller.UserId, SupplierViews.PriceList);
        Assert.Equal(2, list.Rows.Single().Windows!.Count);
        Fixtures.Keep("price-list-service", Json(list));
        var auction = await Look(seller.UserId, v => SupplierViews.AuctionPage(v, bid.GroupId));
        Assert.Equal("14 Vine Street", auction.Place);
        Fixtures.Keep("auction-page-service", Json(auction));
    }

    [Fact]
    public async Task The_group_page_names_the_place_and_the_windows_from_the_end()
    {
        var sale = await Sold(3, (25, 2), (26, 2));
        var page = await Look(sale.Buyers[0].Home.UserId, v => GroupViews.Page(v, sale.Group.Code));
        Assert.Equal(("14 Vine Street", "Visit on Fri 25 Dec, 10:00–14:00 or Sat 26 Dec, 10:00–14:00"), (page.Place, page.Windows));
        Fixtures.Keep("group-page-service", Json(page));
        Assert.Equal("Visit", page.Timeline.Last().Label); // not "Delivery"
    }

    // ---- Tester's findings, version 5.1 ----

    [Fact]
    public async Task A_visit_reads_as_a_visit_and_the_worker_can_be_named_only_while_it_is_to_come()
    {
        var sale = await Sold();
        var a = sale.Buyers[0];
        var order = await OrderOf(a.Wish);
        // A supplier of services only signs up without door or pickup and shows "visit" as its way.
        Assert.Equal([Way.Visit], (await Look(null, v => SupplierViews.Profile(v, sale.Seller.Id))).Ways);

        var page = await Look(a.Home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal("Fri 25 Dec, 10:00–14:00 at your home", page.Delivery!.Text);
        Assert.EndsWith("Warm Home Service comes Fri 25 Dec, 10:00–14:00 at your home. The worker's first name follows the day before.", page.Status.Text);
        var row = (await Look(sale.Seller.UserId, v => SupplierViews.OrderPage(v, order.SupplierOrderId!.Value))).Deliveries.Single(d => d.OrderId == order.Id);
        Assert.True(row.Can.NameWorker);

        await OnOrder(sale.Seller.Actor, a.Wish, (work, o) => ServiceFlow.NameWorker(work, o, "Nika"));
        page = await Look(a.Home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.EndsWith("Warm Home Service comes Fri 25 Dec, 10:00–14:00 at your home. Your worker is Nika.", page.Status.Text);

        await GoTo(At(25, 11));
        Assert.Equal(HandoverResult.Done, await Handover(sale.Seller, a.Wish));
        row = (await Look(sale.Seller.UserId, v => SupplierViews.OrderPage(v, order.SupplierOrderId!.Value))).Deliveries.Single(d => d.OrderId == order.Id);
        Assert.Equal((false, "Nika", (DateTimeOffset?)null), (row.Can.NameWorker, row.Worker, row.WorkerUntil));
        // A visit still to come of another household can no longer be named once its window started either.
        row = (await Look(sale.Seller.UserId, v => SupplierViews.OrderPage(v, order.SupplierOrderId!.Value))).Deliveries.First(d => d.OrderId != order.Id);
        Assert.False(row.Can.NameWorker);
    }

    [Fact]
    public async Task After_no_one_came_is_reported_the_visit_is_not_asked_about_and_the_rule_reads_once()
    {
        var sale = await Sold();
        var a = sale.Buyers[0];
        await GoTo(At(25, 11));
        await OnOrder(sale.Seller.Actor, a.Wish, OrderFlow.WithoutCode);
        var order = await OrderOf(a.Wish);
        var page = await Look(a.Home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.True(page.CanGotIt);
        Assert.StartsWith("Warm Home Service says the worker came. Did the worker come?", page.Status.Text);

        var problem = await Report(a.Home, a.Wish, ProblemKind.NoOneCame, 1);
        page = await Look(a.Home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal((false, "You reported that no one came. The visit does not count as done while your report is open."), (page.CanGotIt, page.Status.Text));
        Assert.Empty(await Look(a.Home.UserId, OrderViews.Decide));
        await Refused(ErrorCode.NotPossibleNow, a.Home.Actor, work => OnOrderIn(work, a.Wish, o => OrderFlow.GotIt(work, o)));

        await OnProblem(sale.Seller.Actor, problem, (work, p) => ProblemFlow.Dispute(work, p, "The worker was there."));
        await using (var db = Db())
            await GoTo((await db.Problems.SingleAsync(p => p.Id == problem.Id)).DecideUntil!.Value.AddMinutes(1));
        var decided = Assert.Single((await Look(a.Home.UserId, v => OrderViews.Page(v, order.Id))).Problems);
        Assert.Equal((ProblemState.Decided, (string?)null), (decided.State, decided.Decision));
        Assert.Single(decided.Steps, s => s.StartsWith("Decided by the rule"));
    }

    [Fact]
    public async Task Pay_names_the_first_time_with_room_and_my_list_offers_the_times_to_move_to()
    {
        var boiler = await Service();
        var seller = await WarmHome();
        var homes = await Building(boiler, 3, auto: false);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(boiler), Visits(58.00m, (25, 1), (26, 2)));
        await GoTo(At(20, 21));
        Assert.Null(await PayVisit(homes[0].Home, homes[0].Wish, 0)); // Fri 25 Dec is full now

        var item = Assert.Single((await Look(homes[1].Home.UserId, v => PayViews.Page(v, null))).Items);
        Assert.Equal((Dec(26), (WindowChoice?)null), (item.DeliveryDay, item.ChosenWindow));
        // The full window is shown to another household with 0 left (not choosable), not left out; the sentence names only the times with room.
        Assert.Equal([(0, 0), (1, 2)], item.Windows!.Select(w => (w.Index, w.Left)));

        var mine = (await Look(homes[0].Home.UserId, WishViews.Lists)).Active.Single(w => w.Id == homes[0].Wish.Id);
        Assert.True(mine.Can.ChangeWindow);
        // Its own booked window is never full to it (its visit counts as free): Fri 25 Dec reads 1 left, not "Full".
        Assert.Equal([(0, 1), (1, 2)], mine.Windows!.Select(w => (w.Index, w.Left)));
        var own = (await Look(homes[0].Home.UserId, v => PayViews.Page(v, null))).Items.Single();
        Assert.Equal((0, 1), (own.ChosenWindow!.Index, own.ChosenWindow.Left));
    }

    [Fact]
    public async Task Service_groups_of_two_buildings_on_one_day_are_no_trip_for_the_supplier()
    {
        var boiler = await Service();
        var seller = await WarmHome();
        await Building(boiler, 3);
        for (var i = 0; i < 3; i++)
            await Wish(await Neighbour($"{i + 1}", number: "16"), boiler, 1, 75.00m, true);
        await GoTo(At(18, 21));
        var page = await Look(seller.UserId, SupplierViews.AuctionsPage);
        Assert.Equal(2, page.Live.Count);
        Assert.All(page.Live, r => Assert.Empty(r.Trip));
        Assert.Empty((await Look(seller.UserId, v => SupplierViews.AuctionPage(v, page.Live[0].GroupId))).Trip);
    }

    // ---- Tester's findings, version 5.1, second round ----

    [Fact]
    public async Task A_visit_is_confirmed_whole_by_the_code_and_reads_as_a_visit_after_it()
    {
        var sale = await Sold(4);
        var (a, twice) = (sale.Buyers[0], sale.Buyers[1]);
        await OnOrder(sale.Seller.Actor, a.Wish, (work, o) => ServiceFlow.NameWorker(work, o, "Giorgi"));
        await GoTo(At(25, 11));
        // S-9.4, Y-9: a part of a visit only through "Not finished"; the code never confirms 0.5 visits.
        var part = await Refused(ErrorCode.Invalid, sale.Seller.Actor, work => OnOrderIn(work, a.Wish, async o => await OrderFlow.Handover(work, o, await CodeOf(a.Wish), 0.5m)));
        Assert.Contains("delivered", part.Errors!.Keys);
        var order = await OrderOf(a.Wish);
        Assert.Equal((OrderState.Ordered, (decimal?)null), (order.State, order.Delivered));
        Assert.Equal(HandoverResult.Done, await Handover(sale.Seller, a.Wish));
        order = await OrderOf(a.Wish);
        Assert.Equal((OrderState.Confirmed, (decimal?)1), (order.State, order.Delivered));
        // After the visit the worker is history: named in the text, so the page does not say "Giorgi comes".
        var visit = (await Look(a.Home.UserId, v => OrderViews.Page(v, order.Id))).Visit!;
        Assert.Equal("Visit on Fri 25 Dec, 10:00–14:00. Worker: Giorgi.", visit.Text);

        // Nobody at home twice reads as a visit, not as goods "not collected".
        await OnOrder(sale.Seller.Actor, twice.Wish, OrderFlow.NobodyHome);
        await GoTo(At(26, 11));
        await OnOrder(sale.Seller.Actor, twice.Wish, OrderFlow.NobodyHome);
        var missed = await OrderOf(twice.Wish);
        var page = await Look(twice.Home.UserId, v => OrderViews.Page(v, missed.Id));
        Assert.StartsWith("Nobody was at home for both visits, so the work was not done.", page.Status.Text);
        Assert.Equal("Nobody was at home for both visits.", (await Look(twice.Home.UserId, WishViews.Lists)).Ended.Single(w => w.Id == twice.Wish.Id).EndText);
        var row = (await Look(sale.Seller.UserId, v => SupplierViews.OrderPage(v, missed.SupplierOrderId!.Value))).Deliveries.Single(d => d.OrderId == missed.Id);
        Assert.Equal("Nobody at home twice.", row.Status.Text);
    }

    [Fact]
    public async Task The_suppliers_own_bid_shows_its_windows()
    {
        var boiler = await Service();
        var seller = await WarmHome();
        await Building(boiler, 3);
        await GoTo(At(18, 21));
        var group = await GroupOf(boiler);
        await Bid(seller, group, Visits(58.00m, (25, 2), (26, 6)));
        var mine = (await Look(seller.UserId, v => SupplierViews.AuctionPage(v, group.Id))).MyBidView!;
        Assert.Equal([(Dec(25), Ten, Two, 2), (Dec(26), Ten, Two, 6)], mine.Windows!.Select(w => (w.Day, w.From, w.To, w.Visits)));
    }

    // ---- Version 5.2: services with visit windows finished ----

    [Fact]
    public async Task When_the_last_visit_is_paid_the_asked_rows_end_as_no_and_wait_for_the_next_group()
    {
        // S-9.1, 8.11: an asked row whose every window is full has no dead Pay button: it ends as No, kept for the next group.
        var boiler = await Service();
        var seller = await WarmHome();
        var homes = await Building(boiler, 3, auto: false);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(boiler), Visits(52.00m, (25, 1), (26, 1)));
        await GoTo(At(20, 21));

        // The pay terms of a visit say what happens to a visit, not to goods.
        var terms = (await Look(homes[2].Home.UserId, v => PayViews.Page(v, null))).Terms;
        Assert.Contains(terms, t => t.Contains("If nobody is at home for both visits, the work is not done and the money is not returned."));
        Assert.Contains(terms, t => t.StartsWith("If no one comes, or the work is not finished or done badly, you get the money back"));
        Assert.DoesNotContain(terms, t => t.Contains("do not collect") || t.Contains("the goods"));

        Assert.Null(await PayVisit(homes[0].Home, homes[0].Wish, 0));
        Assert.Equal(WishState.Asked, (await Now(homes[2].Wish)).State); // one window still has room
        Assert.Null(await PayVisit(homes[1].Home, homes[1].Wish, 1));

        var last = await Now(homes[2].Wish);
        Assert.Equal((WishState.No, true, "This supplier can visit 2 homes. Your wish waits for the next group."), (last.State, last.KeepWish, last.AskedReason));
        var pay = await Look(homes[2].Home.UserId, v => PayViews.Page(v, null));
        var item = Assert.Single(pay.Items);
        Assert.Equal((PayAnswer.No, false, 0m), (item.Answer, item.CanPay, pay.ToPayTotal));
        Assert.Equal("This supplier can visit 2 homes. Your wish waits for the next group.", item.Status.Text);
        Assert.All(item.Windows!, w => Assert.Equal(0, w.Left));
        Assert.DoesNotContain(pay.Terms, t => t.Contains("in the window you choose: ;"));
        Assert.Contains(await NoticesOf(homes[2].Home, NotificationKind.NotOrdered), n => n.Contains("This supplier can visit 2 homes. Your wish waits for the next group."));
        Fixtures.Keep("pay-service-full", Json(pay));
        Assert.Equal("Boiler service: no visit time has room any more. Nothing is held for it.", await PayVisit(homes[2].Home, homes[2].Wish, null));

        await GoTo(At(22, 21));
        Assert.True((await Now(homes[2].Wish)).State is WishState.Waiting or WishState.InGroup); // in the next group
    }

    [Fact]
    public async Task A_service_group_offers_only_the_visit_and_no_captain_sentence()
    {
        var boiler = await Service();
        await WarmHome();
        var captain = await Neighbour("30");
        await Run(captain.Actor, async work => await CaptainFlow.Start(work, await work.Household(captain.Id)));
        var homes = await Building(boiler, 3);
        var code = (await GroupOf(boiler)).Code;
        var page = await Look(homes[0].Home.UserId, v => GroupViews.Page(v, code));
        Assert.Null(page.JoinText); // captains do not hand on visits
        Assert.Equal([Way.Visit], page.Ways.Select(w => w.Way));
    }

    [Fact]
    public async Task The_bid_money_counts_at_most_the_visits_of_its_windows()
    {
        var boiler = await Service();
        var seller = await WarmHome();
        await Building(boiler, 4);
        for (var i = 0; i < 4; i++)
            await Wish(await Neighbour($"{10 + i}"), boiler, 1, 75.00m, false);
        await GoTo(At(18, 21));
        var group = await GroupOf(boiler);
        await Bid(seller, group, Visits(58.00m, (25, 7)));
        var totals = (await Look(seller.UserId, v => SupplierViews.AuctionPage(v, group.Id))).MyBidView!.Totals!;
        Assert.Contains("At 7 visits (your windows' room; 8 visits wanted), if every interested household pays: 406.00", totals);
        Assert.DoesNotContain("At 8 visits", totals);
        Assert.Equal([1m, 1m], Texts.Capped([1m, 1m, 1m], 2));
        Assert.Equal([1m, 1m, 1m], Texts.Capped([1m, 1m, 1m], null));
    }

    [Fact]
    public async Task No_one_came_in_the_window_after_arrived_without_code_refunds_and_counts_on_the_public_profile()
    {
        var sale = await Sold();
        var a = sale.Buyers[0];
        await GoTo(At(25, 11));
        await OnOrder(sale.Seller.Actor, a.Wish, OrderFlow.WithoutCode);
        var order = await OrderOf(a.Wish);
        var page = await Look(a.Home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal((true, true), (page.CanGotIt, page.ReportKinds.Contains(ProblemKind.NoOneCame)));

        var problem = await Report(a.Home, a.Wish, ProblemKind.NoOneCame, 1);
        await OnProblem(sale.Seller.Actor, problem, (work, p) => ProblemFlow.Accept(work, p));
        order = await OrderOf(a.Wish);
        Assert.Equal((OrderState.Refunded, order.Total), (order.State, order.Refunded));
        // The public profile counts the missed visit: on time is no longer 100 % (7.8).
        var profile = await Look(null, v => SupplierViews.Profile(v, sale.Seller.Id));
        Assert.Equal(0, profile.OnTimePercent);
    }
}
