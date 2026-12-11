using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Building captain: TECHNICAL.md 8.10, product M-13.1 to M-13.6 and R-10.</summary>
public class CaptainTests(TestDatabase database) : FlowTest(database)
{
    private sealed record Building(Home Captain, List<Home> Neighbours);

    private sealed record CaptainSale(Building Building, Seller Seller, Group Group, List<Wish> Wishes);

    private Task Address(Home home, string flat, string number = "14") =>
        Run(home.Actor, async work => await HouseholdFlow.SetAddress(work, await work.Household(home.Id), new AddressInput("Vine Street", number, flat)));

    private Task<Captain> Start(Home home) => Run(home.Actor, async work => await CaptainFlow.Start(work, await work.Household(home.Id)));

    /// <summary>Eka (flat 3) is captain; the neighbours of flats 5, 7, … collect from her.</summary>
    private async Task<Building> BuildingWith(int neighbours)
    {
        var captain = await Household("Eka Beridze");
        await Address(captain, "3");
        await Start(captain);
        var homes = new List<Home>();
        for (var i = 0; i < neighbours; i++)
        {
            var home = await Household();
            await Address(home, $"{5 + 2 * i}");
            await Run(home.Actor, async work => await HouseholdFlow.SetDelivery(work, await work.Household(home.Id), new DeliveryChoice(Way.Captain, null, null)));
            homes.Add(home);
        }
        return new Building(captain, homes);
    }

    /// <summary>The neighbours buy 10 kg each with "buy automatically"; a supplier with door delivery wins and accepts; delivery on D (26 Dec).</summary>
    private async Task<CaptainSale> Sold(Building building, decimal amount = 10)
    {
        var product = await Product($"Captain product {Guid.NewGuid():N}"[..24]);
        await ShopPrice(product, 1.80m);
        var wishes = new List<Wish>();
        foreach (var home in building.Neighbours)
            wishes.Add(await Wish(home, product, amount, 2.00m, auto: true));
        var seller = await Supplier($"Captain seller {Guid.NewGuid():N}"[..22]);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(21, 21));
        var group = await GroupOf(product);
        await Accept(seller, group);
        return new CaptainSale(building, seller, group, wishes);
    }

    private async Task<Captain> CaptainOf(Home home)
    {
        await using var db = Db();
        return await db.Captains.AsNoTracking().OrderByDescending(c => c.Id).FirstAsync(c => c.HouseholdId == home.Id);
    }

    private async Task<Household> HouseholdNow(Home home)
    {
        await using var db = Db();
        return await db.Households.AsNoTracking().SingleAsync(h => h.Id == home.Id);
    }

    private Task HandOn(Home captain, Wish wish, string? code = null) => OnOrder(captain.Actor, wish, async (work, o) =>
    {
        Assert.Equal(HandoverResult.Done, await CaptainFlow.HandOn(work, await work.Household(captain.Id), o.Id, code ?? o.HandOnCode!));
    });

    // ---- M-13.1 ----

    [Fact]
    public async Task Starting_needs_a_flat_and_a_building_without_a_captain()
    {
        var noFlat = await Household();
        Assert.Equal(ErrorCode.AddressNeeded, (await Refused(ErrorCode.AddressNeeded, noFlat.Actor, async work => await CaptainFlow.Start(work, await work.Household(noFlat.Id)))).Code);
        var building = await BuildingWith(1);
        var other = await Household();
        await Address(other, "8");
        var taken = await Refused(ErrorCode.CaptainTaken, other.Actor, async work => await CaptainFlow.Start(work, await work.Household(other.Id)));
        Assert.Contains("Eka, flat 3", taken.Message);
        // The captain cannot move to another building while captain; a neighbour in another building loses "Collect from my captain".
        await Assert.ThrowsAsync<DomainException>(() => Address(building.Captain, "3", "16"));
        await Address(building.Neighbours[0], "5", "16");
        Assert.Equal(Way.Door, (await HouseholdNow(building.Neighbours[0])).Prefers);
        // Only with a captain of the own building.
        var invalid = await Refused(ErrorCode.Invalid, other.Actor, async work => await HouseholdFlow.SetDelivery(work, await work.Household(noFlat.Id), new DeliveryChoice(Way.Captain, null, null)));
        Assert.Equal(ErrorCode.Invalid, invalid.Code);
    }

    // ---- M-13.2, M-13.3 ----

    [Fact]
    public async Task One_captain_drop_one_captain_code_and_each_neighbour_hands_on_with_its_own_code()
    {
        var building = await BuildingWith(2);
        var sale = await Sold(building);
        var captainHome = await HouseholdNow(building.Captain);
        var orders = new List<Order>();
        foreach (var wish in sale.Wishes)
            orders.Add(await OrderOf(wish));
        Assert.All(orders, o => Assert.Equal((Way.Captain, OrderState.Ordered, captainHome.Address), (o.Way, o.State, o.Address)));
        Assert.Single(orders.Select(o => o.DropId).Distinct());
        Assert.NotEqual(orders[0].HandOnCode, orders[1].HandOnCode);
        await using (var db = Db())
        {
            var drop = await db.Drops.SingleAsync(d => d.Id == orders[0].DropId);
            Assert.Equal((building.Captain.Id, (await CaptainOf(building.Captain)).Id), (drop.HouseholdId, drop.CaptainId!.Value));
        }
        // The neighbour sees its own code for the captain, never the captain code.
        var page = await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, orders[0].Id));
        Assert.Null(page.Code);
        Assert.Equal(("Eka, flat 3", orders[0].HandOnCode), (page.Captain!.Name, page.Captain.HandOnCode));

        // The supplier gives the whole drop with the captain code: confirmed by the captain, the supplier's part is done.
        await GoTo(At(26, 18));
        Assert.Equal(HandoverResult.Done, await Handover(sale.Seller, sale.Wishes[0]));
        var first = await OrderOf(sale.Wishes[0]);
        Assert.Equal((OrderState.Confirmed, ConfirmedBy.Captain, Calendar.HandOnUntil(At(26, 18), Rules.Default)), (first.State, first.ConfirmedBy, first.HandOnUntil!.Value));
        Assert.Null(first.ReportUntil);
        Assert.Equal(OrderState.Confirmed, (await OrderOf(sale.Wishes[1])).State);
        // Outside the demo the captain never sees a neighbour's code.
        Assert.All((await Look(building.Captain.UserId, CaptainViews.Page))!.Drops[0].Orders, o => Assert.Equal((true, (string?)null), (o.Until is not null, o.DemoCode)));
        Assert.Contains((await Look(building.Neighbours[0].UserId, OrderViews.Lists)).Coming, c => c.Code == first.HandOnCode && c.CodeFor == "Give your captain this code");

        // A wrong code counts; the right one hands on.
        await GoTo(At(26, 19));
        Assert.Equal(HandoverResult.WrongCode, await OnOrder(building.Captain.Actor, sale.Wishes[0], async (work, o) =>
            await CaptainFlow.HandOn(work, await work.Household(building.Captain.Id), o.Id, o.HandOnCode == "000000" ? "111111" : "000000")));
        await HandOn(building.Captain, sale.Wishes[0]);
        first = await OrderOf(sale.Wishes[0]);
        Assert.Equal((Data.HandOn.Code, 1, At(26, 19)), (first.HandOn!.Value, first.HandOnWrongCodes, first.HandedOnAt!.Value));
        Assert.Equal(Calendar.In(At(26, 19), Rules.Default.ReportHours), first.ReportUntil);
        // After the neighbour's own code, "I did not get it" is not offered.
        Assert.DoesNotContain(ProblemKind.DidNotGet, ProblemFlow.Kinds(first));

        // The other one is handed on without code when the time ends (worker), and the payout waits for the report time.
        await GoTo(first.HandOnUntil!.Value);
        var second = await OrderOf(sale.Wishes[1]);
        Assert.Equal(Data.HandOn.NoCode, second.HandOn);
        Assert.Contains(ProblemKind.DidNotGet, ProblemFlow.Kinds(second));
        await GoTo(second.ReportUntil!.Value.AddDays(1));
        Assert.Equal(OrderState.PaidOut, (await OrderOf(sale.Wishes[1])).State);
    }

    // ---- R-10 ----

    [Fact]
    public async Task A_claim_after_the_captain_code_counts_on_the_captain_and_two_flats_end_the_role()
    {
        var building = await BuildingWith(3);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await Handover(sale.Seller, sale.Wishes[0]);
        var until = (await OrderOf(sale.Wishes[0])).HandOnUntil!.Value;
        await GoTo(until); // nobody handed on with a code
        var problem = await Report(building.Neighbours[0], sale.Wishes[0], ProblemKind.DidNotGet, 10);
        Assert.Equal((ProblemState.Decided, 0m, DecidedBy.Captain, true), (problem.State, problem.Refund!.Value, problem.DecidedBy!.Value, problem.CaptainClaim));
        Assert.Equal(0m, (await OrderOf(sale.Wishes[0])).Refunded);
        Assert.Null((await CaptainOf(building.Captain)).EndedAt);
        // The supplier never sees it and gets no record.
        var supplierProblems = await Look(sale.Seller.UserId, SupplierViews.Problems);
        Assert.Empty(supplierProblems.Rows);

        await Report(building.Neighbours[1], sale.Wishes[1], ProblemKind.Missing, 2);
        var captain = await CaptainOf(building.Captain);
        Assert.Equal(CaptainEnd.Claims, captain.EndReason);
        Assert.All(building.Neighbours, h => Assert.Equal(Way.Door, HouseholdNow(h).Result.Prefers));
        // 90 days: no new start before the last claim is old.
        var again = await Refused(ErrorCode.NotPossibleNow, building.Captain.Actor, async work => await CaptainFlow.Start(work, await work.Household(building.Captain.Id)));
        Assert.Contains("start again", again.Message);
        await using var db = Db();
        Assert.Empty(await db.RecordEvents.Where(r => r.SupplierId == sale.Seller.Id && r.Kind == RecordKind.Missed).ToListAsync());
    }

    [Fact]
    public async Task A_card_dispute_after_the_captain_code_is_decided_for_the_supplier_and_a_bank_turn_is_paid_by_Ertad()
    {
        var building = await BuildingWith(1);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await Handover(sale.Seller, sale.Wishes[0]);
        var order = await OrderOf(sale.Wishes[0]);
        var held = await Run(Actor.Time, work => work.Payments.Test.Balance(work.Db.Suppliers.Single(x => x.Id == sale.Seller.Id).PayoutRef!));
        var dispute = await Run(Admin, work => DisputeFlow.Open(work, order.Id, 15m));
        Assert.Equal(DisputeState.ForSupplier, dispute.State);
        Assert.Equal(held, await Run(Actor.Time, work => work.Payments.Test.Balance(work.Db.Suppliers.Single(x => x.Id == sale.Seller.Id).PayoutRef!)));
        var ertad = await Run(Actor.Time, work => work.Payments.Test.ErtadBalance());
        await Run(Admin, async work => { await DisputeFlow.Decide(work, dispute.Id, forSupplier: false); return 0; });
        Assert.Equal(ertad - 15.00m, await Run(Actor.Time, work => work.Payments.Test.ErtadBalance()));
        await using var db = Db();
        Assert.True((await db.CardDisputes.SingleAsync()).FromErtad);
        Assert.True((await db.Problems.SingleAsync()).CaptainClaim);
        Assert.Empty(await db.SupplierCharges.Where(c => c.SupplierId == sale.Seller.Id).ToListAsync());
    }

    // ---- M-13.6 ----

    [Fact]
    public async Task Nobody_at_the_captains_twice_refunds_from_Ertad_and_the_supplier_is_paid()
    {
        var building = await BuildingWith(2);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.NobodyHome);
        Assert.All(sale.Wishes, w => Assert.Equal((OrderState.NobodyHome, Dec(27)), (OrderOf(w).Result.State, OrderOf(w).Result.SecondTryDay!.Value)));
        Assert.True((await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, OrderOf(sale.Wishes[0]).Result.Id))).Captain!.CanOwnDoor);

        var before = await Run(Actor.Time, work => work.Payments.Test.ErtadBalance());
        await GoTo(At(27, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.NobodyHome);
        foreach (var wish in sale.Wishes)
        {
            var order = await OrderOf(wish);
            Assert.Equal((OrderState.NotCollected, true, 15.00m, 0m), (order.State, order.CaptainMiss, order.ErtadRefunded, order.Refunded));
            Assert.Empty(ProblemFlow.Kinds(order));
            var page = await Look(order.HouseholdId == building.Neighbours[0].Id ? building.Neighbours[0].UserId : building.Neighbours[1].UserId, v => OrderViews.Page(v, order.Id));
            Assert.Equal((OrderState.Refunded, 15.00m), (page.State, page.Refunded));
        }
        Assert.Equal(before - 30.00m, await Run(Actor.Time, work => work.Payments.Test.ErtadBalance()));
        var captainPage = (await Look(building.Captain.UserId, CaptainViews.Page))!;
        Assert.StartsWith("Nobody was at home for both tries: your neighbours were refunded by Ertad. It counts on your record.", captainPage.Drops[0].Text);
        Assert.All(captainPage.Drops[0].Orders, o => Assert.Equal("Refunded by Ertad: not at home twice", o.Text));
        Assert.All(sale.Wishes, w => Assert.Empty(Look(building.Neighbours[sale.Wishes.IndexOf(w)].UserId, v => OrderViews.Page(v, OrderOf(w).Result.Id)).Result.Problems));
        await using (var db = Db())
        {
            var claim = await db.Problems.SingleAsync(p => p.CaptainId != null);
            Assert.Equal((DecidedBy.Captain, ProblemKind.WasAtHome, true), (claim.DecidedBy!.Value, claim.Kind, claim.CaptainClaim));
            Assert.Empty(await db.RecordEvents.Where(r => r.SupplierId == sale.Seller.Id).ToListAsync());
        }
        // Paid out to the supplier as not collected, after the report time.
        await GoTo(At(30, 21));
        var paid = await OrderOf(sale.Wishes[0]);
        Assert.Equal((15.00m, 0m), (paid.Commission!.Value + paid.Payout!.Value, paid.PlusReturn!.Value));
    }

    [Fact]
    public async Task The_captain_says_it_was_at_home_and_an_accepted_answer_moves_the_money_to_Ertad()
    {
        var building = await BuildingWith(1);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.NobodyHome);
        await GoTo(At(27, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.NobodyHome);
        var order = await OrderOf(sale.Wishes[0]);
        await GoTo(At(27, 20, 30));
        await Run(building.Captain.Actor, async work => await CaptainFlow.WasHome(work, await work.Household(building.Captain.Id), order.DropId!.Value, "I was at home all evening."));
        int problemId;
        await using (var db = Db())
            problemId = await db.Problems.Where(p => p.State == ProblemState.Open && p.HouseholdId == building.Captain.Id).Select(p => p.Id).SingleAsync();
        Assert.Contains(await Look(sale.Seller.UserId, SupplierViews.Problems) is var page ? page.Rows : [], p => p.Id == problemId && p.Household == "The building's captain (1 flat)");
        Assert.Contains("You said you were at home. ", (await Look(building.Captain.UserId, CaptainViews.Page))!.Drops[0].Text);
        Assert.Contains("answers by", (await Look(building.Captain.UserId, CaptainViews.Page))!.Drops[0].Text);
        await Run(sale.Seller.Actor, async work => await ProblemFlow.Accept(work, await ProblemFlow.Load(work, problemId)));
        await using (var db = Db())
        {
            Assert.Equal(15.00m, (await db.Problems.SingleAsync(p => p.Id == problemId)).Refund);
            Assert.False((await db.Problems.SingleAsync(p => p.DecidedBy == DecidedBy.Captain)).CaptainClaim); // no longer on the captain's record
        }
        Assert.Equal(0m, (await OrderOf(sale.Wishes[0])).Refunded); // the neighbour has its money from Ertad already
        Assert.Contains("it was accepted", (await Look(building.Captain.UserId, CaptainViews.Page))!.Drops[0].Text);
        var coming = (await Look(sale.Seller.UserId, v => SupplierViews.Money(v, null, null))).Coming.SelectMany(c => c.Orders).Single(r => r.OrderId == order.Id);
        Assert.Equal(0m, coming.Payout);
        Assert.StartsWith("15.00 ₾ to Ertad: the building's captain was at home", coming.Note);
        await GoTo(At(30, 21));
        var paid = await OrderOf(sale.Wishes[0]);
        Assert.Equal((0m, 0m), (paid.Payout!.Value, paid.Commission!.Value));
        await using (var db = Db())
            Assert.Equal(15.00m, (await db.Payouts.SingleAsync(p => p.SupplierId == sale.Seller.Id)).ErtadAmount);
        // "Together" names the 15.00 that went to Ertad, so its sum still reaches the payout (5.1 findings).
        var together = (await Look(sale.Seller.UserId, v => SupplierViews.Money(v, null, null))).Totals;
        Assert.Equal(15.00m, together.Back);
        Assert.Equal(together.Payout, together.Taken - together.Refunds - together.Disputes - together.NotPaidOut - together.Back - together.Commission);
    }

    [Fact]
    public async Task After_nobody_at_home_a_neighbour_may_take_the_second_try_to_its_own_door()
    {
        var building = await BuildingWith(2);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.NobodyHome);
        await GoTo(At(26, 21));
        await OnOrder(building.Neighbours[0].Actor, sale.Wishes[0], (work, o) => CaptainFlow.OwnDoor(work, o, null, null));
        var moved = await OrderOf(sale.Wishes[0]);
        var neighbour = await HouseholdNow(building.Neighbours[0]);
        Assert.Equal((Way.Door, (int?)null, neighbour.Address), (moved.Way, moved.CaptainId, moved.Address));
        Assert.NotEqual((await OrderOf(sale.Wishes[1])).DropId, moved.DropId);
        // The second try at the captain's leaves it alone; at its own door it is a normal handover with its own code.
        await GoTo(At(27, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[1], OrderFlow.NobodyHome);
        Assert.Equal(OrderState.NobodyHome, (await OrderOf(sale.Wishes[0])).State);
        Assert.Equal(HandoverResult.Done, await Handover(sale.Seller, sale.Wishes[0]));
        Assert.Equal(ConfirmedBy.Code, (await OrderOf(sale.Wishes[0])).ConfirmedBy);
    }

    // ---- 8.10: the role ends ----

    [Fact]
    public async Task When_the_role_ends_ordered_neighbours_choose_their_own_door_or_get_a_full_refund()
    {
        var building = await BuildingWith(2);
        var sale = await Sold(building);
        await Run(Actor.Time, async work => await CaptainFlow.End(work, await work.Db.Captains.SingleAsync(c => c.HouseholdId == building.Captain.Id && c.EndedAt == null), CaptainEnd.Misses));
        var order = await OrderOf(sale.Wishes[0]);
        Assert.Equal((Way.Door, (int?)null), (order.NewWay!.Value, order.DropId));
        var page = await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id));
        Assert.StartsWith("Your captain's role ended. Keep it until", page.Status.Text);
        Assert.Equal(Way.Door, page.Keep!.Way);
        await OnOrder(building.Neighbours[0].Actor, sale.Wishes[0], (work, o) => OrderFlow.Keep(work, o, null, null));
        var kept = await OrderOf(sale.Wishes[0]);
        Assert.Equal((Way.Door, (Way?)null), (kept.Way, kept.NewWay));
        await GoTo(order.CancelUntil!.Value);
        var other = await OrderOf(sale.Wishes[1]);
        Assert.Equal((OrderState.Refunded, 15.00m), (other.State, other.Refunded));
        Assert.All(building.Neighbours, h => Assert.Equal(Way.Door, HouseholdNow(h).Result.Prefers));
    }

    // ---- M-13.4 ----

    [Fact]
    public async Task Four_counted_neighbours_and_300_earn_a_free_Plus_period_that_waives_the_fee()
    {
        var building = await BuildingWith(4);
        await using (var db = Db())
            await db.Categories.ExecuteUpdateAsync(c => c.SetProperty(x => x.NewSupplierLimit, 100000m)); // a new supplier's limit is not what this is about
        var seller = await Supplier("Free Plus seller");
        var products = new List<Product>();
        foreach (var name in new[] { "Door one", "Door two", "Through Eka" })
        {
            var product = await Product(name);
            await ShopPrice(product, 1.80m);
            products.Add(product);
        }
        var wishes = new List<(Home Home, Wish One, Wish Two, Wish Captain)>();
        foreach (var home in building.Neighbours)
            wishes.Add((home, await Wish(home, products[0], 1, 2.00m), await Wish(home, products[1], 1, 2.00m), await Wish(home, products[2], 50, 2.00m)));
        await GoTo(At(18, 21));
        foreach (var product in products)
            await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(20, 21));
        foreach (var (home, one, two, captain) in wishes)
            Assert.All(await Pay(home, (one, 1, Way.Door), (two, 1, Way.Door), (captain, 50, Way.Captain)), Assert.Null);
        await GoTo(At(21, 21));
        foreach (var product in products)
            await Accept(seller, await GroupOf(product));
        // Two earlier orders of each neighbour at its own door, confirmed by its own code; one of them paid a week earlier (two ISO weeks).
        await GoTo(At(26, 18));
        foreach (var (_, one, two, _) in wishes)
        {
            Assert.Equal(HandoverResult.Done, await Handover(seller, one));
            Assert.Equal(HandoverResult.Done, await Handover(seller, two));
        }
        var firstGroup = (await GroupOf(products[0])).Id;
        await using (var db = Db())
        {
            await db.Orders.Where(o => o.GroupId == firstGroup).ExecuteUpdateAsync(o => o.SetProperty(x => x.TakenAt, x => x.TakenAt!.Value.AddDays(-7)));
            await db.Captains.Where(c => c.HouseholdId == building.Captain.Id).ExecuteUpdateAsync(c => c.SetProperty(x => x.PeriodFrom, At(26, 18, 30)));
        }
        await GoTo(At(26, 18, 40));
        Assert.Equal(HandoverResult.Done, await Handover(seller, wishes[0].Captain));
        await GoTo(At(26, 19));
        foreach (var (_, _, _, captain) in wishes.Take(3))
            await HandOn(building.Captain, captain);
        var row = await CaptainOf(building.Captain);
        Assert.Equal((3, 225.00m), await Run(Actor.Time, work => CaptainFlow.Progress(work.Db, row, row.PeriodFrom)));
        var page = (await Look(building.Captain.UserId, CaptainViews.Page))!;
        Assert.Equal("3 of 4 neighbours, 225.00 ₾ of 300.00 ₾", page.Progress.Text);
        await HandOn(building.Captain, wishes[3].Captain);
        Assert.Equal((4, 300.00m), await Run(Actor.Time, work => CaptainFlow.Progress(work.Db, row, row.PeriodFrom)));

        await GoTo(At(26, 18, 30).AddDays(CaptainFlow.PeriodDays));
        row = await CaptainOf(building.Captain);
        Assert.Equal((1, At(26, 18, 30).AddDays(CaptainFlow.PeriodDays)), (row.FreePeriods, row.PeriodFrom));
        Assert.Contains("are free", (await Look(building.Captain.UserId, HouseholdViews.Plus)).FreeText); // said before the join (M-13.4)
        await Run(building.Captain.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(building.Captain.Id)));
        await using (var db = Db())
        {
            var period = await db.Periods.SingleAsync(p => p.HouseholdId == building.Captain.Id);
            Assert.Equal((0m, true), (period.Fee, period.Waived));
            Assert.Equal(0, (await db.Captains.SingleAsync(c => c.HouseholdId == building.Captain.Id)).FreePeriods);
            Assert.Empty(await db.Payments.Where(p => p.HouseholdId == building.Captain.Id && p.Kind == PaymentKind.Charge).ToListAsync());
        }
        Assert.Null((await Look(building.Captain.UserId, HouseholdViews.Plus)).FreeText);
    }

    [Fact]
    public async Task A_neighbour_with_the_captains_card_does_not_count()
    {
        var building = await BuildingWith(1);
        await Run(building.Neighbours[0].Actor, async work =>
        {
            var home = await work.Household(building.Neighbours[0].Id);
            home.CardFingerprint = (await work.Household(building.Captain.Id)).CardFingerprint;
            await work.Save();
        });
        var row = await CaptainOf(building.Captain);
        Assert.Equal((0, 0m), await Run(Actor.Time, work => CaptainFlow.Progress(work.Db, row, row.PeriodFrom)));
    }

    // ---- R-10 texts (review of 5.1) ----

    [Fact]
    public async Task A_claim_reads_as_a_captain_claim_before_and_after_sending_and_the_captain_is_told()
    {
        var building = await BuildingWith(2);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await Handover(sale.Seller, sale.Wishes[0]);
        var order = await OrderOf(sale.Wishes[0]);
        Assert.Contains("With your captain since 18:00", (await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id))).Captain!.Text);
        Assert.DoesNotContain("Eka", (await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id))).Captain!.Text); // the name stands on its own field
        await GoTo(order.HandOnUntil!.Value); // both handed on without code: a drop without codes
        var page = await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal([ProblemKind.Missing, ProblemKind.DidNotGet], page.CaptainClaim!.Kinds);
        Assert.Contains("counts on your captain's record", page.CaptainClaim.Text);
        var captainPage = (await Look(building.Captain.UserId, CaptainViews.Page))!;
        Assert.All(captainPage.Drops[0].Orders, o => Assert.Equal(("without code", "Handed on without code"), (o.HandedOn, o.Text)));
        Assert.StartsWith("Confirmed with your captain code at 18:00.", captainPage.Drops[0].Text);

        await Report(building.Neighbours[0], sale.Wishes[0], ProblemKind.DidNotGet, 10);
        var steps = (await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id))).Problems.Single().Steps;
        Assert.DoesNotContain(steps, x => x.Contains("supplier answers"));
        Assert.Contains("Ertad cannot refund it", steps[1]);
        await using var db = Db();
        var told = (await db.Notifications.Where(n => n.UserId == building.Captain.UserId && n.Kind == NotificationKind.CaptainRecord).OrderBy(n => n.Id).ToListAsync())
            .SelectMany(n => n.Lines).ToList();
        Assert.Equal(2, told.Count);
        Assert.Contains("no neighbour of this drop gave a code", told[0]);
        Assert.Contains("did not get it", told[1]);
        Assert.Contains("1 flat in 90 days", told[1]);
        Assert.DoesNotContain(told, l => l.Contains(building.Neighbours[0].Name));
    }

    [Fact]
    public async Task Drops_without_codes_are_told_by_drop_and_a_NoCodes_end_lets_the_captain_start_again_at_once()
    {
        // 5.1 findings: the note named one flat for a whole drop, a second drop of the same moment read "3 of 2", and the end said 90 days without a claim.
        var building = await BuildingWith(2);
        var sellers = new List<Seller>();
        var products = new List<Product>();
        var wishes = new List<List<Wish>>();
        foreach (var name in new[] { "Milk", "Yoghurt", "Carrots" })
        {
            var product = await Product(name);
            await ShopPrice(product, 1.80m);
            products.Add(product);
            var list = new List<Wish>();
            foreach (var home in building.Neighbours)
                list.Add(await Wish(home, product, 10, 2.00m, auto: true));
            wishes.Add(list);
            sellers.Add(await Supplier($"{name} Farm"));
        }
        await GoTo(At(18, 21));
        for (var i = 0; i < 3; i++)
            await Bid(sellers[i], await GroupOf(products[i]), 1.50m);
        await GoTo(At(21, 21));
        for (var i = 0; i < 3; i++)
            await Accept(sellers[i], await GroupOf(products[i]));
        await GoTo(At(26, 18));
        await Handover(sellers[0], wishes[0][0]);
        await GoTo(At(26, 19));
        await Handover(sellers[1], wishes[1][0]);
        await Handover(sellers[2], wishes[2][0]);
        await GoTo((await OrderOf(wishes[0][0])).HandOnUntil!.Value); // the milk drop lapses: 1 of 2
        Assert.Null((await CaptainOf(building.Captain)).EndedAt);
        await GoTo((await OrderOf(wishes[1][0])).HandOnUntil!.Value); // yoghurt and carrots lapse at the same moment
        Assert.Equal(CaptainEnd.NoCodes, (await CaptainOf(building.Captain)).EndReason);

        await using (var db = Db())
        {
            var told = (await db.Notifications.Where(n => n.UserId == building.Captain.UserId && n.Kind == NotificationKind.CaptainRecord).OrderBy(n => n.Id).ToListAsync())
                .SelectMany(n => n.Lines).ToList();
            Assert.Equal(3, told.Count);
            Assert.StartsWith("Your Milk Farm drop of Sat 26 Dec (flats 5, 7; milk): the hand-on time ended and no neighbour of this drop gave a code.", told[0]);
            Assert.EndsWith("1 of 2 drops without codes.", told[0]);
            Assert.EndsWith("2 of 2 drops without codes, so your captain role ends.", told[1]);
            Assert.EndsWith("no neighbour of this drop gave a code.", told[2]); // the role had ended: no count
            Assert.DoesNotContain(told, l => l.Contains("3 of 2") || l.Contains(building.Neighbours[0].Name));
            var ended = Assert.Single(await db.Notifications.Where(n => n.UserId == building.Captain.UserId && n.Kind == NotificationKind.CaptainEnded).Select(n => n.Lines).ToListAsync());
            Assert.Contains("You can start again at any time", ended[0]);
            Assert.DoesNotContain("90 days", ended[0]);
        }
        // M-13.5: no captain claim in the record, so a new start is allowed at once, as the notice says.
        await Start(building.Captain);
        Assert.Null((await CaptainOf(building.Captain)).EndedAt);
    }

    [Fact]
    public async Task The_pay_page_says_the_captain_money_rule_for_a_captain_way()
    {
        var building = await BuildingWith(1);
        var home = building.Neighbours[0];
        var product = await Product("Captain milk", Unit.L);
        await ShopPrice(product, 1.80m);
        var wish = await Wish(home, product, 2, 2.00m);
        var seller = await Supplier("Captain milk seller");
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(20, 21));
        var terms = (await Look(home.UserId, v => PayViews.Page(v, null))).Terms[1];
        Assert.Contains("or collect from your captain Eka, flat 3 with your own code", terms);
        Assert.Contains("Through your captain: if your captain is not at home twice, Ertad refunds you in full.", terms);
        Assert.Contains(CaptainFlow.JoinRule, terms);
        Assert.All(await Pay(home, (wish, 2, Way.Captain)), Assert.Null);
        terms = (await Look(home.UserId, v => PayViews.Page(v, null))).Terms[1];
        Assert.StartsWith("Collect captain milk from your captain Eka, flat 3", terms);
        Assert.DoesNotContain("Be at home", terms);
        Assert.DoesNotContain("the money is not returned", terms);
        Assert.Contains("If your captain is not at home twice, Ertad refunds you in full.", terms);
    }

    [Fact]
    public async Task Two_drops_missed_twice_end_the_role_and_the_ordered_drop_left_is_asked_door_or_refund()
    {
        var building = await BuildingWith(1);
        var home = building.Neighbours[0];
        var sellers = new List<Seller>();
        var products = new List<Product>();
        var wishes = new List<Wish>();
        foreach (var name in new[] { "Miss one", "Miss two", "Still ordered" })
        {
            var product = await Product(name);
            await ShopPrice(product, 1.80m);
            products.Add(product);
            wishes.Add(await Wish(home, product, 10, 2.00m, auto: true));
            sellers.Add(await Supplier($"{name} seller"));
        }
        await GoTo(At(18, 21));
        for (var i = 0; i < 3; i++)
            await Bid(sellers[i], await GroupOf(products[i]), 1.50m);
        await GoTo(At(21, 21));
        for (var i = 0; i < 3; i++)
            await Accept(sellers[i], await GroupOf(products[i]));
        Assert.All(wishes, w => Assert.Equal(Way.Captain, OrderOf(w).Result.Way));
        var later = await OrderOf(wishes[2]); // the third supplier comes on Tue 29 Dec
        await using (var db0 = Db())
        {
            await db0.Orders.Where(o => o.Id == later.Id).ExecuteUpdateAsync(o => o.SetProperty(x => x.DeliveryDay, Dec(29)));
            await db0.Drops.Where(d => d.Id == later.DropId).ExecuteUpdateAsync(d => d.SetProperty(x => x.DeliveryDay, Dec(29)));
        }
        await GoTo(At(26, 18));
        for (var i = 0; i < 2; i++)
            await OnOrder(sellers[i].Actor, wishes[i], OrderFlow.NobodyHome);
        await GoTo(At(27, 18));
        await OnOrder(sellers[0].Actor, wishes[0], OrderFlow.NobodyHome);
        Assert.Null((await CaptainOf(building.Captain)).EndedAt);
        await OnOrder(sellers[1].Actor, wishes[1], OrderFlow.NobodyHome);
        Assert.Equal(CaptainEnd.Misses, (await CaptainOf(building.Captain)).EndReason);
        // The third supplier has not come yet: the neighbour chooses its own door or a full refund (M-13.1).
        var left = await OrderOf(wishes[2]);
        Assert.Equal((Way.Door, (int?)null), (left.NewWay!.Value, left.DropId));
        await using var db = Db();
        Assert.Contains(await db.Notifications.Where(n => n.UserId == building.Captain.UserId && n.Kind == NotificationKind.CaptainEnded).Select(n => n.Lines).ToListAsync(),
            l => l[0].Contains("not at home twice for 2 captain drops") && l[0].Contains("You can start again on ") && !l[0].Contains("at any time"));
        // M-13.5: the misses are captain claims in her record, so no new start for 90 days.
        Assert.Contains("start again on", (await Refused(ErrorCode.NotPossibleNow, building.Captain.Actor, async work => await CaptainFlow.Start(work, await work.Household(building.Captain.Id)))).Message);
        // The admin sees why she cannot start again (version 5.2).
        var admin = (await Look(Admin.UserId, v => AdminViews.Household(v, building.Captain.Id))).CaptainText!;
        Assert.Contains("ended by rule, 2 captain drops missed twice. Captain claims in 90 days: 2; can start again on ", admin);
    }

    // ---- Version 5.1: the admin and the supplier see the captain money (A-1, R-9, M-13.6) ----

    [Fact]
    public async Task A_captain_dispute_shows_its_household_button_and_Ertad_pays_it_on_the_order_and_the_overview()
    {
        var building = await BuildingWith(1);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await Handover(sale.Seller, sale.Wishes[0]);
        var order = await OrderOf(sale.Wishes[0]);
        var dispute = await Run(Admin, work => DisputeFlow.Open(work, order.Id, 15m));
        var take = (await Look(Admin.UserId, v => AdminViews.Payments(v, null, 200))).Single(r => r.Kind == PaymentKind.Take && r.OrderId == order.Id);
        Assert.Equal((dispute.Id, true, false), (take.DisputeId!.Value, take.DisputeCaptain, take.CanDispute));
        Ertad.Tests.Api.Fixtures.Keep("payments-captain-dispute", System.Text.Json.JsonSerializer.Serialize(
            await Look(Admin.UserId, v => AdminViews.PaymentsPage(v, new Ertad.Payments.TestProvider(v.Db), null, 200)), Ertad.Config.JsonDefaults.Api));
        await Assert.ThrowsAsync<DomainException>(() => Run(Admin, async work => { await DisputeFlow.Decide(work, 99999, forSupplier: false); return 0; }));
        var before = await Look(Admin.UserId, v => AdminViews.Overview(v, null, null));

        await Run(Admin, async work => { await DisputeFlow.Decide(work, dispute.Id, forSupplier: false); return 0; });
        take = (await Look(Admin.UserId, v => AdminViews.Payments(v, null, 200))).Single(r => r.Kind == PaymentKind.Take && r.OrderId == order.Id);
        Assert.Equal(((int?)null, false, false), (take.DisputeId, take.DisputeCaptain, take.CanDispute));
        // Version 5.2 (tester): one card dispute per captain order; a second one would let Ertad pay the same order again.
        await Assert.ThrowsAsync<DomainException>(() => Run(Admin, work => DisputeFlow.Open(work, order.Id, 15m)));
        var page = await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal("With your captain. Your bank took back 15.00 ₾: Ertad paid it, not the supplier.", page.Status.Text);
        Assert.Equal(15.00m, page.Refunded); // by Ertad
        Assert.StartsWith("Your bank decided the card dispute for you: 15.00 ₾ went back to your card. Ertad paid it", page.Dispute!.Text);
        Assert.Equal(["Your bank decided the card dispute for you: 15.00 ₾ went back to your card. Ertad paid it from its own money, not the supplier. It counts on your captain's record."],
            Assert.Single(page.Problems).Steps);
        Ertad.Tests.Api.Fixtures.Keep("order-page-captain-dispute", System.Text.Json.JsonSerializer.Serialize(page, Ertad.Config.JsonDefaults.Api));
        var after = await Look(Admin.UserId, v => AdminViews.Overview(v, null, null));
        Assert.Equal(before.Revenue.CaptainRefunds - 15.00m, after.Revenue.CaptainRefunds);
        Assert.Equal(before.Revenue.Total - 15.00m, after.Revenue.Total);
        Assert.Equal(1, after.Numbers.Single(n => n.Key == NumberKey.Captains).Value);
        var ertad = await Run(Actor.Time, work => work.Payments.Test.ErtadBalance());
        Assert.Equal(Math.Max(0, -ertad), after.ErtadOwes);
        Assert.Equal(after.ErtadOwes, (await Look(Admin.UserId, v => AdminViews.PaymentsPage(v, new Ertad.Payments.TestProvider(v.Db), null, 200))).ErtadOwes);
    }

    [Fact]
    public async Task A_captain_miss_is_paid_by_Ertad_in_the_overview_and_the_admin_sees_the_captain_household()
    {
        var building = await BuildingWith(2);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.NobodyHome);
        await GoTo(At(27, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.NobodyHome);
        var overview = await Look(Admin.UserId, v => AdminViews.Overview(v, null, null));
        Assert.Equal(-30.00m, overview.Revenue.CaptainRefunds);
        Assert.True(overview.ErtadOwes >= 30.00m); // nothing paid out yet: Ertad's balance is below 0
        var captain = await Look(Admin.UserId, v => AdminViews.Household(v, building.Captain.Id));
        Assert.Equal((true, HouseholdKind.Home), (captain.Captain, captain.Kind));
        Assert.Matches(@"^Captain of .+ since .+. Captain claims in 90 days: 1.$", captain.CaptainText); // the miss is a captain claim (version 5.2)
        Assert.Null((await Look(Admin.UserId, v => AdminViews.Household(v, building.Neighbours[0].Id))).CaptainText);
        Assert.False((await Look(Admin.UserId, v => AdminViews.Household(v, building.Neighbours[0].Id))).Captain);
        await Assert.ThrowsAsync<DomainException>(() => Look(Admin.UserId, v => AdminViews.Household(v, 999999)));
    }

    [Fact]
    public async Task The_captains_report_is_one_supplier_problem_for_the_drop_and_accepting_it_answers_every_flat()
    {
        var building = await BuildingWith(2);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.NobodyHome);
        await GoTo(At(27, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.NobodyHome);
        var order = await OrderOf(sale.Wishes[0]);
        await GoTo(At(27, 20, 30));
        await Run(building.Captain.Actor, async work => await CaptainFlow.WasHome(work, await work.Household(building.Captain.Id), order.DropId!.Value, "I was at home all evening."));
        var row = Assert.Single((await Look(sale.Seller.UserId, SupplierViews.Problems)).Rows);
        Assert.Equal(("The building's captain (2 flats)", 30.00m), (row.Household, row.RefundIfAccepted));
        Assert.Equal(["5", "7"], row.CaptainDrop!.Flats.Select(f => f.Flat));
        Ertad.Tests.Api.Fixtures.Keep("supplier-problems-captain", System.Text.Json.JsonSerializer.Serialize(await Look(sale.Seller.UserId, SupplierViews.Problems), Ertad.Config.JsonDefaults.Api));
        Assert.Equal(Dec(26), row.CaptainDrop.Day);
        Assert.StartsWith("You agree the captain was at home. 30.00 ₾ of your payout for this drop goes to Ertad, which refunded the neighbours of 2 flats already", row.CaptainDrop.AcceptText);
        Assert.DoesNotContain("household gets", row.CaptainDrop.AcceptText);

        await Run(sale.Seller.Actor, async work =>
        {
            foreach (var report in await CaptainFlow.DropReports(work, await ProblemFlow.Load(work, row.Id)))
                await ProblemFlow.Accept(work, report);
            return 0;
        });
        await using (var db = Db())
            Assert.All(await db.Problems.Where(p => p.HouseholdId == building.Captain.Id && p.DecidedBy != DecidedBy.Captain).ToListAsync(),
                p => Assert.Equal((ProblemState.Accepted, 15.00m), (p.State, p.Refund!.Value)));
        var done = await Look(sale.Seller.UserId, v => SupplierViews.ProblemRow(v, row.Id));
        Assert.Equal((ProblemState.Accepted, 30.00m), (done.State, done.RefundIfAccepted));
    }

    [Fact]
    public async Task After_nobody_at_home_and_own_door_the_delivery_line_reads_the_second_try()
    {
        var building = await BuildingWith(1);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.NobodyHome);
        await GoTo(At(26, 21));
        await OnOrder(building.Neighbours[0].Actor, sale.Wishes[0], (work, o) => CaptainFlow.OwnDoor(work, o, null, null));
        var page = await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, OrderOf(sale.Wishes[0]).Result.Id));
        Assert.Equal((Way.Door, Dec(27)), (page.Delivery!.Way, page.Delivery.Day));
        Assert.Contains("Sun 27 Dec", page.Delivery.Text);
        var card = Assert.Single((await Look(building.Neighbours[0].UserId, OrderViews.Lists)).Coming);
        Assert.Equal(Dec(27), card.Day);
        Assert.Equal($"{card.SupplierName}, Sun 27 Dec, 17–20", card.Text);
        Assert.Equal(Calendar.At(Dec(27), new TimeOnly(17, 0)), card.Calendar.Start);
    }

    [Fact]
    public async Task Handed_over_without_code_on_a_captain_drop_tells_the_captain_and_a_claim_goes_to_the_supplier()
    {
        var building = await BuildingWith(1);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.WithoutCode);
        var order = await OrderOf(sale.Wishes[0]);
        Assert.Equal(OrderState.HandedOver, order.State);
        var page = await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id));
        Assert.Contains("without the captain code", page.Captain!.Text);
        Assert.Contains(ProblemKind.DidNotGet, page.ReportKinds);
        Assert.Equal("Handed to you without your captain code: give it to the flat", (await Look(building.Captain.UserId, CaptainViews.Page))!.Drops[0].Orders[0].Text);
        await using (var db = Db())
            Assert.Contains(await db.Notifications.Where(n => n.UserId == building.Captain.UserId).Select(n => n.Title).ToListAsync(), t => t == "Left with you without your captain code");
        await OnOrder(building.Neighbours[0].Actor, sale.Wishes[0], async (work, o) => await ProblemFlow.Report(work, o, ProblemKind.DidNotGet, o.Amount, "Never came."));
        await using (var db = Db())
        {
            var problem = await db.Problems.SingleAsync(p => p.OrderId == order.Id);
            Assert.Equal((ProblemState.Open, false, (DecidedBy?)null), (problem.State, problem.CaptainClaim, problem.DecidedBy));
        }
        Assert.Contains((await Look(sale.Seller.UserId, SupplierViews.Problems)).Rows, r => r.OrderId == order.Id && r.CaptainDrop == null);
    }

    // ---- Version 5.2: the captain page after a stop, "not captain", the neighbour's status, one flat ----

    [Fact]
    public async Task A_captain_who_stops_keeps_her_page_for_drops_on_their_way_also_after_starting_again()
    {
        var building = await BuildingWith(3);
        await Address(building.Neighbours[2], "12"); // flats 5, 7, 12: sorted as numbers, not as text
        var sale = await Sold(building);
        Assert.Equal("You are not your building's captain.", (await Look(building.Neighbours[0].UserId, CaptainViews.Answer)).Text);
        await Run(building.Captain.Actor, async work => await CaptainFlow.Stop(work, await work.Household(building.Captain.Id)));

        // M-13.1: drops already ordered stay with her: the page, its captain code and Home's line stay while the drop is Ordered.
        var answer = await Look(building.Captain.UserId, CaptainViews.Answer);
        Assert.Null(answer.Text);
        Assert.False(answer.Page!.Active);
        var drop = Assert.Single(answer.Page.Drops);
        Assert.NotNull(drop.CaptainCode);
        Assert.Equal(["flat 5", "flat 7", "flat 12"], drop.Orders.Select(o => o.Flat));
        Assert.Contains("Your captain code", (await Look(building.Captain.UserId, CaptainViews.Home))!.Text);

        // She starts again: a new captain row; the drop of the first role stays on her page and on Home.
        await Start(building.Captain);
        answer = await Look(building.Captain.UserId, CaptainViews.Answer);
        Assert.True(answer.Page!.Active);
        Assert.Equal(drop.Id, Assert.Single(answer.Page.Drops).Id);
        Assert.Contains("Your captain code", (await Look(building.Captain.UserId, CaptainViews.Home))!.Text);

        // Nobody at home once: the drop stays (NobodyHome); then the second try with the captain code and the hand-ons by the neighbours' codes.
        await GoTo(At(26, 18));
        await OnOrder(sale.Seller.Actor, sale.Wishes[0], OrderFlow.NobodyHome);
        await Run(building.Captain.Actor, async work => await CaptainFlow.Stop(work, await work.Household(building.Captain.Id)));
        Assert.StartsWith("Nobody was at home.", Assert.Single((await Look(building.Captain.UserId, CaptainViews.Answer)).Page!.Drops).Text);
        await GoTo(At(27, 18));
        Assert.Equal(HandoverResult.Done, await Handover(sale.Seller, sale.Wishes[0]));
        Assert.Contains("to hand on", (await Look(building.Captain.UserId, CaptainViews.Home))!.Text);
        foreach (var wish in sale.Wishes)
            await HandOn(building.Captain, wish);

        // Nothing left with her and the role ended: an answer that says so, not a 404 (TECHNICAL 14.6).
        answer = await Look(building.Captain.UserId, CaptainViews.Answer);
        Assert.Null(answer.Page);
        Assert.StartsWith("You are not your building's captain now.", answer.Text);
        Assert.Null(await Look(building.Captain.UserId, CaptainViews.Home));
    }

    [Fact]
    public async Task After_I_did_not_get_it_on_a_captain_order_the_status_is_not_received()
    {
        var building = await BuildingWith(1);
        var sale = await Sold(building);
        await GoTo(At(26, 18));
        await Handover(sale.Seller, sale.Wishes[0]);
        await GoTo((await OrderOf(sale.Wishes[0])).HandOnUntil!.Value); // handed on without code
        var order = await OrderOf(sale.Wishes[0]);
        Assert.Equal("Received.", (await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id))).Status.Text);
        Assert.StartsWith("Handed on without code. Not received? Tell us by ", (await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id))).Captain!.Text);
        await Report(building.Neighbours[0], sale.Wishes[0], ProblemKind.DidNotGet, 10);
        Assert.Equal("Handed on without code.", (await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id))).Captain!.Text); // told already (tester)
        var status = (await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id))).Status;
        Assert.Equal((Tone.Warn, "You said you did not get it from your captain. It counts on your captain's record; Ertad cannot refund it."), (status.Tone, status.Text));
        Assert.Equal(status.Text, (await Look(building.Neighbours[0].UserId, OrderViews.Lists)).Months.SelectMany(m => m.Orders).Single(o => o.Id == order.Id).Status.Text);

        // Version 5.2: the claim is decided; it cannot be sent again (it made a second captain claim before), and no kind is offered any more.
        var page = await Look(building.Neighbours[0].UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal((false, 0), (page.CanReport, page.ReportKinds.Count));
        await Assert.ThrowsAsync<DomainException>(() => Report(building.Neighbours[0], sale.Wishes[0], ProblemKind.DidNotGet, 10));
        await Assert.ThrowsAsync<DomainException>(() => Report(building.Neighbours[0], sale.Wishes[0], ProblemKind.Missing, 1));
        await using var db = Db();
        Assert.Equal(1, await db.Problems.CountAsync(p => p.OrderId == order.Id));
    }

    [Fact]
    public async Task Two_neighbours_on_one_flat_or_with_one_card_do_not_count_toward_free_Plus()
    {
        var building = await BuildingWith(2);
        var seller = await Supplier("One flat seller");
        var products = new List<Product>();
        foreach (var name in new[] { "Flat door one", "Flat door two", "Flat through Eka" })
        {
            var product = await Product(name);
            await ShopPrice(product, 1.80m);
            products.Add(product);
        }
        var wishes = new List<(Wish One, Wish Two, Wish Captain)>();
        foreach (var home in building.Neighbours)
            wishes.Add((await Wish(home, products[0], 1, 2.00m), await Wish(home, products[1], 1, 2.00m), await Wish(home, products[2], 10, 2.00m)));
        await GoTo(At(18, 21));
        foreach (var product in products)
            await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(20, 21));
        foreach (var (home, (one, two, captain)) in building.Neighbours.Zip(wishes))
            Assert.All(await Pay(home, (one, 1, Way.Door), (two, 1, Way.Door), (captain, 10, Way.Captain)), Assert.Null);
        await GoTo(At(21, 21));
        foreach (var product in products)
            await Accept(seller, await GroupOf(product));
        await GoTo(At(26, 18));
        foreach (var (one, two, _) in wishes)
        {
            Assert.Equal(HandoverResult.Done, await Handover(seller, one));
            Assert.Equal(HandoverResult.Done, await Handover(seller, two));
        }
        var firstGroup = (await GroupOf(products[0])).Id;
        await using (var db = Db())
        {
            await db.Orders.Where(o => o.GroupId == firstGroup).ExecuteUpdateAsync(o => o.SetProperty(x => x.TakenAt, x => x.TakenAt!.Value.AddDays(-7)));
            await db.Captains.Where(c => c.HouseholdId == building.Captain.Id).ExecuteUpdateAsync(c => c.SetProperty(x => x.PeriodFrom, At(26, 18, 30)));
        }
        await GoTo(At(26, 18, 40));
        Assert.Equal(HandoverResult.Done, await Handover(seller, wishes[0].Captain));
        await GoTo(At(26, 19));
        foreach (var (_, _, captain) in wishes)
            await HandOn(building.Captain, captain);
        var row = await CaptainOf(building.Captain);
        Assert.Equal((2, 30.00m), await Run(Actor.Time, work => CaptainFlow.Progress(work.Db, row, row.PeriodFrom)));

        // A second household on flat 5, even one without a saved card: neither of flat 5 counts.
        Assert.Null((await Look(building.Captain.UserId, CaptainViews.Page))!.Progress.NotCounted);
        var second = await Household(card: false);
        await Address(second, "5");
        Assert.Equal((1, 15.00m), await Run(Actor.Time, work => CaptainFlow.Progress(work.Db, row, row.PeriodFrom)));
        // The captain reads which flats cannot count (version 5.2), without a name or a card.
        Assert.Equal("Flat 5 does not count toward free Plus: two households on one flat, or one card used by two households, count for neither.",
            (await Look(building.Captain.UserId, CaptainViews.Page))!.Progress.NotCounted);
        await Address(second, "11");
        Assert.Equal((2, 30.00m), await Run(Actor.Time, work => CaptainFlow.Progress(work.Db, row, row.PeriodFrom)));

        // One card for two flats: neither counts.
        await Run(building.Neighbours[1].Actor, async work =>
        {
            var home = await work.Household(building.Neighbours[1].Id);
            home.CardFingerprint = (await work.Household(building.Neighbours[0].Id)).CardFingerprint;
            await work.Save();
        });
        Assert.Equal((0, 0m), await Run(Actor.Time, work => CaptainFlow.Progress(work.Db, row, row.PeriodFrom)));
        Assert.StartsWith("Flats 5 and 7 do not count toward free Plus", (await Look(building.Captain.UserId, CaptainViews.Page))!.Progress.NotCounted);
    }

    // ---- Version 5.2: a drop with two orders per flat, the supplier disputes "I was at home", two drops on one day ----

    /// <summary>Each neighbour buys two products of one supplier through the captain: one captain drop with two orders per flat. Nobody at home twice.</summary>
    /// <summary>One captain drop per name (each its own supplier), the neighbours buying 10 of each automatically; accepted on 21 Dec, delivery on 26 Dec.</summary>
    private async Task<(List<Seller> Sellers, List<List<Wish>> Wishes)> Drops(Building building, params string[] names)
    {
        var sellers = new List<Seller>();
        var products = new List<Product>();
        var wishes = new List<List<Wish>>();
        foreach (var name in names)
        {
            var product = await Product(name);
            await ShopPrice(product, 1.80m);
            products.Add(product);
            var list = new List<Wish>();
            foreach (var home in building.Neighbours)
                list.Add(await Wish(home, product, 10, 2.00m, auto: true));
            wishes.Add(list);
            sellers.Add(await Supplier($"{name} seller"));
        }
        await GoTo(At(18, 21));
        for (var i = 0; i < names.Length; i++)
            await Bid(sellers[i], await GroupOf(products[i]), 1.50m);
        await GoTo(At(21, 21));
        for (var i = 0; i < names.Length; i++)
            await Accept(sellers[i], await GroupOf(products[i]));
        return (sellers, wishes);
    }

    private async Task StopAndStartAgain(Home captain)
    {
        await Run(captain.Actor, async work => await CaptainFlow.Stop(work, await work.Household(captain.Id)));
        await Start(captain);
    }

    [Fact]
    public async Task After_starting_again_hand_ons_of_an_earlier_roles_drop_count_for_free_Plus_of_the_new_role_once()
    {
        // Version 5.2 (tester): what happens while she is captain counts on the role she has then, also for a drop ordered under her earlier role.
        var building = await BuildingWith(1);
        var (sellers, wishes) = await Drops(building, "Earlier one", "Earlier two", "Counted");
        await StopAndStartAgain(building.Captain);
        await GoTo(At(26, 18));
        foreach (var (seller, list) in sellers.Zip(wishes))
            Assert.Equal(HandoverResult.Done, await Handover(seller, list[0]));
        // Two earlier orders by code in two ISO weeks make the neighbour count (M-13.4); the third is handed on in the period.
        await GoTo(At(26, 18, 10));
        await HandOn(building.Captain, wishes[0][0]);
        await HandOn(building.Captain, wishes[1][0]);
        var first = (await OrderOf(wishes[0][0])).Id;
        await using (var db = Db())
            await db.Orders.Where(o => o.Id == first).ExecuteUpdateAsync(o => o.SetProperty(x => x.TakenAt, x => x.TakenAt!.Value.AddDays(-7)));
        await GoTo(At(26, 19));
        await HandOn(building.Captain, wishes[2][0]);
        var kept = (await OrderOf(wishes[2][0])).Kept;
        await using var db2 = Db();
        var rows = await db2.Captains.AsNoTracking().Where(c => c.HouseholdId == building.Captain.Id).OrderBy(c => c.Id).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal((1, kept), await Run(Actor.Time, work => CaptainFlow.Progress(work.Db, rows[1], At(26, 18, 30))));
        Assert.Equal((0, 0m), await Run(Actor.Time, work => CaptainFlow.Progress(work.Db, rows[0], At(26, 18, 30)))); // never counted twice
    }

    [Fact]
    public async Task After_starting_again_drops_of_the_earlier_role_without_codes_end_the_new_role()
    {
        // Version 5.2 (tester): stopping and starting again does not wipe what the drops still on their way do (M-13.5).
        var building = await BuildingWith(1);
        var (sellers, wishes) = await Drops(building, "Lapse one", "Lapse two");
        await StopAndStartAgain(building.Captain);
        await GoTo(At(26, 18));
        foreach (var (seller, list) in sellers.Zip(wishes))
            Assert.Equal(HandoverResult.Done, await Handover(seller, list[0]));
        await GoTo((await OrderOf(wishes[1][0])).HandOnUntil!.Value);
        var now = await CaptainOf(building.Captain);
        Assert.Equal(CaptainEnd.NoCodes, now.EndReason);
        await using var db = Db();
        Assert.Contains((await db.Notifications.Where(n => n.UserId == building.Captain.UserId && n.Kind == NotificationKind.CaptainRecord).Select(n => n.Lines).ToListAsync()).SelectMany(l => l),
            l => l.EndsWith("2 of 2 drops without codes, so your captain role ends."));
    }

    private async Task<(Building Building, Seller Seller, List<Wish> Wishes)> TwoProductsMissedTwice()
    {
        var building = await BuildingWith(2);
        var seller = await Supplier($"Two products {Guid.NewGuid():N}"[..20]);
        var products = new List<Product>();
        foreach (var name in new[] { "Drop milk", "Drop yoghurt" })
        {
            var product = await Product($"{name} {Guid.NewGuid():N}"[..20]);
            await ShopPrice(product, 1.80m);
            products.Add(product);
        }
        var wishes = new List<Wish>();
        foreach (var home in building.Neighbours)
            foreach (var product in products)
                wishes.Add(await Wish(home, product, 10, 2.00m, auto: true));
        await GoTo(At(18, 21));
        foreach (var product in products)
            await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(21, 21));
        foreach (var product in products)
            await Accept(seller, await GroupOf(product));
        Assert.Single((await OrdersOf(wishes)).Select(o => o.DropId).Distinct());
        await GoTo(At(26, 18));
        await OnOrder(seller.Actor, wishes[0], OrderFlow.NobodyHome);
        await GoTo(At(27, 18));
        await OnOrder(seller.Actor, wishes[0], OrderFlow.NobodyHome);
        var order = await OrderOf(wishes[0]);
        await GoTo(At(27, 20, 30));
        await Run(building.Captain.Actor, async work => await CaptainFlow.WasHome(work, await work.Household(building.Captain.Id), order.DropId!.Value, "I was at home all evening."));
        return (building, seller, wishes);
    }

    private async Task<List<Order>> OrdersOf(List<Wish> wishes)
    {
        var orders = new List<Order>();
        foreach (var wish in wishes)
            orders.Add(await OrderOf(wish));
        return orders;
    }

    private Task Dispute(Seller seller, int problemId) => Run(seller.Actor, async work =>
    {
        foreach (var report in await CaptainFlow.DropReports(work, await ProblemFlow.Load(work, problemId)))
            await ProblemFlow.Dispute(work, report, "I rang twice and called.");
        return 0;
    });

    [Fact]
    public async Task A_disputed_I_was_at_home_counts_flats_once_is_one_admin_case_and_the_admin_decides_the_whole_drop()
    {
        var (building, seller, _) = await TwoProductsMissedTwice();
        var row = Assert.Single((await Look(seller.UserId, SupplierViews.Problems)).Rows);
        Assert.Equal(("The building's captain (2 flats)", 60.00m), (row.Household, row.RefundIfAccepted));
        Assert.Equal(["5", "5", "7", "7"], row.CaptainDrop!.Flats.Select(f => f.Flat));
        Assert.Contains("refunded the neighbours of 2 flats already", row.CaptainDrop.AcceptText);

        await Dispute(seller, row.Id);
        Assert.Contains("disputes it", (await Look(building.Captain.UserId, CaptainViews.Page))!.Drops[0].Text);
        var @case = Assert.Single(await Look(Admin.UserId, AdminViews.Cases), c => c.Kind == CaseKind.DisputedProblem);
        Assert.Equal(row.Id, @case.Id);
        Assert.StartsWith("Disputed captain drop: ", @case.Title);
        Assert.Contains("flats 5 and 7", @case.Text);
        Assert.Equal(("The building's captain (2 flats)", 60.00m), (@case.Problem!.Household, @case.Problem.RefundIfAll));
        Assert.True(@case.Problem.CaptainDrop); // the web offers "for the captain" or "for the supplier", no quantity
        Assert.Matches("decides the drop: [0-9.]+ ₾ to Ertad$", @case.Problem.ByRule); // the whole drop, not its first flat
        Assert.DoesNotContain("refunds", @case.Problem.ByRule);

        await Run(Admin, async work => { await ProblemFlow.DecideCase(work, @case.Id, 1, "The captain's doorbell log shows no ring."); return 0; });
        await using (var db = Db())
        {
            var reports = await db.Problems.Where(p => p.HouseholdId == building.Captain.Id && p.DecidedBy != DecidedBy.Captain).ToListAsync();
            Assert.Equal(4, reports.Count);
            Assert.All(reports, p => Assert.Equal((ProblemState.Decided, DecidedBy.Admin, 15.00m), (p.State, p.DecidedBy!.Value, p.Refund!.Value)));
            Assert.False((await db.Problems.SingleAsync(p => p.DecidedBy == DecidedBy.Captain)).CaptainClaim); // no longer on the captain's record
            Assert.Equal(1, await ProblemFlow.ClaimRecord(db, building.Captain.Id, Clock.Now, Ertad.Data.Rules.Default)); // the drop counts once, not once per flat
        }
        Assert.DoesNotContain(await Look(Admin.UserId, AdminViews.Cases), c => c.Kind == CaseKind.DisputedProblem);
        Assert.Contains("it was accepted", (await Look(building.Captain.UserId, CaptainViews.Page))!.Drops[0].Text);
        var done = await Look(seller.UserId, v => SupplierViews.ProblemRow(v, row.Id));
        Assert.Equal(ProblemState.Decided, done.State);
        Assert.StartsWith("60.00 ₾ of your payout goes to Ertad", done.Decision);
    }

    [Fact]
    public async Task A_disputed_I_was_at_home_that_nobody_decides_is_decided_by_rule_the_same_for_every_flat()
    {
        var (building, seller, _) = await TwoProductsMissedTwice();
        var row = Assert.Single((await Look(seller.UserId, SupplierViews.Problems)).Rows);
        await Dispute(seller, row.Id);
        DateTimeOffset until;
        await using (var db = Db())
            until = (await db.Problems.FirstAsync(p => p.Id == row.Id)).DecideUntil!.Value;
        await GoTo(until.AddMinutes(1));
        await using (var db = Db())
        {
            var reports = await db.Problems.Where(p => p.HouseholdId == building.Captain.Id && p.DecidedBy != DecidedBy.Captain).ToListAsync();
            Assert.All(reports, p => Assert.Equal(ProblemState.Decided, p.State));
            Assert.Single(reports.Select(p => (p.DecidedBy, p.Refund)).Distinct()); // one record decided the drop, not one flat after another
        }
    }

    [Fact]
    public async Task Two_captain_drops_on_one_day_are_both_on_Home_with_their_own_codes()
    {
        var building = await BuildingWith(1);
        var sellers = new List<Seller>();
        var products = new List<Product>();
        foreach (var i in new[] { 1, 2 })
        {
            var product = await Product($"Home drop {i} {Guid.NewGuid():N}"[..20]);
            await ShopPrice(product, 1.80m);
            products.Add(product);
            await Wish(building.Neighbours[0], product, 10, 2.00m, auto: true);
            sellers.Add(await Supplier($"Home seller {i} {Guid.NewGuid():N}"[..20]));
        }
        await GoTo(At(18, 21));
        foreach (var (seller, product) in sellers.Zip(products))
            await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(21, 21));
        foreach (var (seller, product) in sellers.Zip(products))
            await Accept(seller, await GroupOf(product));
        var text = (await Look(building.Captain.UserId, CaptainViews.Home))!.Text;
        Assert.StartsWith("Sat 26 Dec: 2 captain drops. ", text);
        List<string> codes;
        await using (var db = Db())
            codes = await db.Drops.Where(d => d.CaptainId != null).Select(d => d.Code).ToListAsync();
        Assert.Equal(2, codes.Count);
        Assert.All(codes, c => Assert.Contains($"captain code {Texts.Code(c)}", text));
        Assert.All(sellers, s => Assert.Contains(s.Name, text));
    }
}
