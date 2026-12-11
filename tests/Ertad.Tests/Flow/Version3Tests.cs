using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>The rows of TECHNICAL.md 19 that version 3 adds (chapter 0, rows 1 to 11).</summary>
public class Version3Tests(TestDatabase database) : FlowTest(database)
{
    private async Task<List<Notification>> Told(NotificationKind kind, int? household = null, int? userId = null)
    {
        await using var db = Db();
        return await db.Notifications.AsNoTracking().Where(n => n.Kind == kind && (household == null || n.HouseholdId == household) && (userId == null || n.UserId == userId)).ToListAsync();
    }

    // ---- 4 automatic accept ----

    [Fact]
    public async Task Automatic_accept_takes_the_order_in_the_run_of_the_take_and_tells_ordered_with_the_code_not_paid()
    {
        var seller = await Supplier("Kartli Fields", autoAccept: true);
        var sale = await Sold(Way.Door, seller, accept: false);
        var so = await SupplierOrderOf(sale.Group);
        Assert.Equal(SupplierOrderState.Accepted, so.State);
        Assert.Equal(At(21, 20), so.AcceptedAt);
        var home = sale.Buyers[0].Home;
        Assert.Empty(await Told(NotificationKind.Paid, home.Id));
        Assert.Contains("Your code:", Assert.Single(await Told(NotificationKind.Ordered, home.Id)).Lines.Single());
        Assert.Single(await Told(NotificationKind.AcceptedAutomatically, userId: seller.UserId));
        Assert.NotEmpty(await CodeOf(sale.Buyers[0].Wish));
    }

    [Fact]
    public async Task Without_automatic_accept_the_supplier_has_12_hours_and_members_read_paid()
    {
        var sale = await Sold(Way.Door, accept: false);
        var so = await SupplierOrderOf(sale.Group);
        Assert.Equal((SupplierOrderState.WaitingToAccept, At(22, 8)), (so.State, so.AcceptUntil));
        Assert.Single(await Told(NotificationKind.Paid, sale.Buyers[0].Home.Id));
    }

    // ---- 6 "I cannot deliver", takeover and "Keep it" ----

    private sealed record Branch(Product Product, Group Group, Seller Kartli, Seller Mountain, Home Door, Wish DoorWish, Home Pickup, Wish PickupWish);

    /// <summary>The branch of product 6: Kartli wins at 1.50 with door and pickup; Mountain Root (door only) lost at 1.55.</summary>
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
        return new Branch(product, group, kartli, mountain, door, doorWish, pickup, pickupWish);
    }

    private Task CannotDeliver(Seller s, Group group) =>
        OnSupplierOrder(s, group, (work, so, _) => SupplierOrderFlow.CannotDeliver(work, so, "Our truck broke down."));

    [Fact]
    public async Task I_cannot_deliver_passes_on_counts_missed_and_the_orders_leave_their_drop_while_asking()
    {
        var b = await Accepted();
        var code = await CodeOf(b.DoorWish);
        await GoTo(At(22, 9));
        await CannotDeliver(b.Kartli, b.Group);
        var so = await SupplierOrderOf(b.Group);
        Assert.Equal(SupplierOrderState.WaitingToAccept, so.State);
        await using (var db = Db())
        {
            Assert.Equal(RecordKind.Missed, (await db.RecordEvents.SingleAsync(r => r.SupplierId == b.Kartli.Id)).Kind);
            var passOn = await db.PassOns.SingleAsync();
            Assert.Equal((PassOnReason.CannotDeliver, "Our truck broke down."), (passOn.Reason, passOn.Text));
        }
        Assert.Null((await OrderOf(b.DoorWish)).DropId); // 8.5 LeaveDrop: the old supplier can no longer find it; the new supplier's drop gets a code
        await using (var db = Db())
            Assert.NotNull((await db.Drops.SingleAsync(d => d.Code == code)).ClosedAt); // left without orders
        var told = Assert.Single(await Told(NotificationKind.SupplierGaveUp, b.Door.Id));
        Assert.Contains("Kartli Fields cannot deliver. We are asking other suppliers at the same price until Tue 22 Dec, 21:00.", told.Lines.Single());
        var doorOrder = (await OrderOf(b.DoorWish)).Id;
        var page = await Look(b.Door.UserId, v => OrderViews.Page(v, doorOrder));
        Assert.Null(page.Code);
        Assert.Null(page.SupplierPhone);
        Assert.Null(page.Delivery);
        Assert.StartsWith("Kartli Fields cannot deliver.", page.Status.Text);
        var gone = await Look(b.Kartli.UserId, v => SupplierViews.OrderPage(v, so.Id));
        Assert.Equal("Given up on Tue 22 Dec, 09:00. We are asking other suppliers until Tue 22 Dec, 21:00.", gone.PassedOn!.Text);
        Assert.Empty(gone.Deliveries);
    }

    [Fact]
    public async Task A_takeover_by_a_door_only_supplier_keeps_door_orders_and_a_pickup_order_waits_for_keep_it()
    {
        var b = await Accepted();
        await GoTo(At(22, 9));
        await CannotDeliver(b.Kartli, b.Group);
        await GoTo(At(22, 11));
        await Accept(b.Mountain, b.Group);
        var door = await OrderOf(b.DoorWish);
        Assert.Equal((Way.Door, (Way?)null), (door.Way, door.NewWay));
        var pickup = await OrderOf(b.PickupWish);
        Assert.Equal((Way.Door, At(22, 23)), (pickup.NewWay!.Value, pickup.CancelUntil!.Value));
        var page = await Look(b.Pickup.UserId, v => OrderViews.Page(v, pickup.Id));
        Assert.Equal("Keep it: door, Sat 26 Dec, 17–20", page.Keep!.Text);
        Assert.Null(page.Code);
        var row = (await Look(b.Mountain.UserId, v => SupplierViews.OrderPage(v, pickup.SupplierOrderId!.Value))).Deliveries.Single(d => d.OrderId == pickup.Id);
        Assert.Equal("Waiting until Tue 22 Dec, 23:00 for the household to keep door delivery.", row.Status.Text);
        Assert.False(row.Can.Handover || row.Can.WithoutCode || row.Can.NobodyHome || row.Can.Ready);

        // Kept with the stored address: door, with the code.
        await OnOrder(b.Pickup.Actor, b.PickupWish, (work, o) => OrderFlow.Keep(work, o, null, null));
        pickup = await OrderOf(b.PickupWish);
        Assert.Equal((Way.Door, (Way?)null), (pickup.Way, pickup.NewWay));
        Assert.NotNull((await Look(b.Pickup.UserId, v => OrderViews.Page(v, pickup.Id))).Code);
    }

    [Fact]
    public async Task A_new_way_not_kept_is_refunded_at_the_border_minute_and_counts_against_nobody()
    {
        var b = await Accepted();
        await GoTo(At(22, 9));
        await CannotDeliver(b.Kartli, b.Group);
        await GoTo(At(22, 11));
        await Accept(b.Mountain, b.Group);
        await GoTo(At(22, 22, 59));
        Assert.Equal(OrderState.Ordered, (await OrderOf(b.PickupWish)).State);
        await GoTo(At(22, 23));
        var pickup = await OrderOf(b.PickupWish);
        Assert.Equal((OrderState.Refunded, 15.00m), (pickup.State, pickup.Refunded));
        Assert.Equal(RefundReason.WayNotKept, (await PaymentsOf(b.PickupWish)).Single(p => p.Kind == PaymentKind.Refund).Reason);
        await Assert.ThrowsAsync<DomainException>(() => OnOrder(b.Pickup.Actor, b.PickupWish, (work, o) => OrderFlow.Keep(work, o, null, null)));
        await using var db = Db();
        Assert.False(await db.RecordEvents.AnyAsync(r => r.SupplierId == b.Mountain.Id));
        Assert.Contains("Mountain Root took over with another delivery way, and you did not keep it.",
            (await Told(NotificationKind.Refunded, b.Pickup.Id)).Single().Lines.Single());
    }

    [Fact]
    public async Task After_a_takeover_the_supplier_that_gave_up_sees_no_money_and_the_new_one_the_quantity_left()
    {
        var b = await Accepted();
        await GoTo(At(22, 9));
        await CannotDeliver(b.Kartli, b.Group);
        await GoTo(At(22, 11));
        await Accept(b.Mountain, b.Group);
        await GoTo(At(22, 23)); // the pickup household did not keep the door: refunded
        var so = await SupplierOrderOf(b.Group);
        var gone = await Look(b.Kartli.UserId, v => SupplierViews.OrderPage(v, so.Id));
        Assert.Equal(((decimal?)null, (decimal?)null, (decimal?)null, false), (gone.Total, gone.Commission, gone.Payout, gone.Takeover));
        Assert.EndsWith("You get nothing for this order.", gone.Status.Text);
        var taker = await Look(b.Mountain.UserId, v => SupplierViews.OrderPage(v, so.Id));
        Assert.Equal((10m, 1, (decimal?)15.00m), (taker.Quantity, taker.Households, taker.Total));
    }

    [Fact]
    public async Task Keep_it_for_the_door_needs_address_and_phone_and_saves_them()
    {
        var b = await Accepted();
        await Run(Admin, async work =>
        {
            var home = await work.Household(b.Pickup.Id);
            (home.Address, home.Phone) = (null, null);
            await work.Save();
        });
        await GoTo(At(22, 9));
        await CannotDeliver(b.Kartli, b.Group);
        await GoTo(At(22, 11));
        await Accept(b.Mountain, b.Group);
        var orderId = (await OrderOf(b.PickupWish)).Id;
        var page = await Look(b.Pickup.UserId, v => OrderViews.Page(v, orderId));
        Assert.Equal([KeepNeed.Address, KeepNeed.Phone], page.Keep!.Needs);
        var refused = await Assert.ThrowsAsync<DomainException>(() => OnOrder(b.Pickup.Actor, b.PickupWish, (work, o) => OrderFlow.Keep(work, o, new AddressInput("Hill Street", "7", null), null)));
        Assert.Equal(ErrorCode.Invalid, refused.Code);
        await OnOrder(b.Pickup.Actor, b.PickupWish, (work, o) => OrderFlow.Keep(work, o, new AddressInput("Hill Street", "7", null), "555 111 222"));
        var order = await OrderOf(b.PickupWish);
        Assert.Equal(("7 Hill Street", "555 111 222"), (order.Address, order.Phone));
    }

    [Fact]
    public async Task At_most_two_offers_in_the_life_of_a_supplier_order()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var sellers = new List<Seller>();
        for (var i = 0; i < 4; i++)
            sellers.Add(await Supplier($"Seller {i}"));
        var home = await Household();
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        for (var i = 0; i < 4; i++)
            await Bid(sellers[i], group, 1.60m - 0.05m * i);
        await GoTo(At(21, 21));
        await Accept(sellers[3], group);
        await GoTo(At(22, 9));
        await CannotDeliver(sellers[3], group);
        await Accept(sellers[2], group); // first offer, taken
        await CannotDeliver(sellers[2], group); // second offer to seller 1
        await Accept(sellers[1], group);
        await CannotDeliver(sellers[1], group); // no offer left: cancelled
        Assert.Equal(SupplierOrderState.Cancelled, (await SupplierOrderOf(group)).State);
        Assert.Equal(OrderState.Refunded, (await OrderOf(wish)).State);
        await using var db = Db();
        Assert.Equal(2, await db.Bids.CountAsync(b => b.GroupId == group.Id && b.OfferedAt != null));
        Assert.Equal(RefundReason.NoSupplier, (await db.SupplierOrders.SingleAsync(s => s.GroupId == group.Id)).CancelReason);
    }

    // ---- 7 below the minimum ----

    [Fact]
    public async Task Below_the_minimum_from_the_holds_nothing_is_taken_and_the_holds_are_released()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Kartli Fields");
        var home = await Household();
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        var asked = await Household();
        var other = await Wish(asked, product, 30, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, Terms(seller, 1.50m, minimum: 40));
        await GoTo(At(20, 21));
        await SayNo(asked, other);
        await GoTo(At(21, 21));
        Assert.Equal((GroupState.Stopped, StopReason.BelowMinimum), ((await Now(group)).State, (await Now(group)).StopReason));
        await using var db = Db();
        Assert.False(await db.Payments.AnyAsync(p => p.Kind == PaymentKind.Take));
        Assert.Equal(OrderState.Released, (await OrderOf(wish)).State);
    }

    // ---- 8 record ----

    [Fact]
    public async Task Without_code_before_the_delivery_day_is_refused()
    {
        var sale = await Sold(Way.Door);
        await GoTo(At(25, 18));
        var refused = await Assert.ThrowsAsync<DomainException>(() => OnOrder(sale.Seller.Actor, sale.Buyers[0].Wish, OrderFlow.WithoutCode));
        Assert.Equal("This is possible from the delivery day, Sat 26 Dec.", refused.Message);
        await GoTo(At(26, 0));
        await OnOrder(sale.Seller.Actor, sale.Buyers[0].Wish, OrderFlow.WithoutCode);
        Assert.Equal(OrderState.HandedOver, (await OrderOf(sale.Buyers[0].Wish)).State);
    }

    [Fact]
    public async Task An_accepted_did_not_get_it_is_a_missed_order()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        await OnOrder(sale.Seller.Actor, wish, OrderFlow.WithoutCode);
        var problem = await Report(home, wish, ProblemKind.DidNotGet, 10);
        await GoTo(At(29, 18)); // past 48 h: stays handed over while the claim is open
        Assert.Equal(OrderState.Refunded, (await OrderOf(wish)).State); // accepted by time at answer_until
        await using var db = Db();
        Assert.Equal(RecordKind.Missed, (await db.RecordEvents.SingleAsync(r => r.SupplierId == sale.Seller.Id)).Kind);
        Assert.NotNull((await OrderOf(wish)).RateFrom);
        _ = problem;
    }

    // ---- 9 not collected ----

    [Fact]
    public async Task Not_collected_paid_out_stays_not_collected_without_a_saving_and_the_last_day_is_told_once()
    {
        var sale = await Sold(Way.Pickup);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 9));
        await OnOrder(sale.Seller.Actor, wish, OrderFlow.Ready);
        await GoTo(At(28, 9, 59));
        Assert.Empty(await Told(NotificationKind.LastDayToCollect, home.Id));
        await GoTo(At(28, 10));
        await GoTo(At(28, 12));
        var told = Assert.Single(await Told(NotificationKind.LastDayToCollect, home.Id));
        Assert.StartsWith($"{sale.Product.Name}: last day to collect, today at", told.Lines.Single());
        Assert.Single((await Look(home.UserId, HouseholdViews.Home)).Collect);
        await GoTo(At(29, 0));
        Assert.Equal(OrderState.NotCollected, (await OrderOf(wish)).State);
        await GoTo(At(31, 20, 1));
        var order = await OrderOf(wish);
        Assert.Equal(OrderState.NotCollected, order.State);
        Assert.NotNull(order.PaidOutAt);
        Assert.Equal("Not collected. The money was not refunded.", (await Look(home.UserId, v => OrderViews.Page(v, order.Id))).Status.Text);
        var savings = await Look(home.UserId, Savings.Page);
        Assert.Equal((1, 0m), (savings.NotCollected, savings.Total));
        Assert.True(Assert.Single(await Look(home.UserId, v => Savings.Lines(v, null, null)), l => l.Kind == SavingsKind.Order).NotCollected);
    }

    // ---- 10 payments that fail ----

    [Fact]
    public async Task A_failed_refund_counts_at_once_tries_again_then_is_delayed_and_told_once()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        Fail.Refunds = 4;
        await Handover(sale.Seller, wish, 8);
        var order = await OrderOf(wish);
        Assert.Equal(3.00m, order.Refunded);
        var page = await Look(home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal(RefundState.OnItsWay, page.Refunds.Single().State);
        await using (var db = Db())
            Assert.Equal(At(26, 18, 15), (await db.Payments.SingleAsync(p => p.Kind == PaymentKind.Refund && p.RetryOf == null)).NextTryAt);
        await GoTo(At(26, 18, 15)); // 2nd try fails: next in 2 h
        await GoTo(At(26, 20, 15)); // 3rd: next in 24 h
        await GoTo(At(27, 20, 15)); // 4th: delayed
        await using (var db = Db())
        {
            var root = await db.Payments.SingleAsync(p => p.Kind == PaymentKind.Refund && p.RetryOf == null);
            Assert.Equal((4, (DateTimeOffset?)null), (root.Tries, root.NextTryAt));
            Assert.Equal(root.Id, (await Ertad.Payments.Payments.Open(db).SingleAsync()).Id);
        }
        Assert.Equal(RefundState.Delayed, (await Look(home.UserId, v => OrderViews.Page(v, order.Id))).Refunds.Single().State);
        Assert.Single(await Told(NotificationKind.RefundDelayed, home.Id));
        int rootId;
        await using (var db = Db())
            rootId = (await db.Payments.SingleAsync(p => p.Kind == PaymentKind.Refund && p.RetryOf == null)).Id;
        await Run(Admin, work => OrderFlow.RetryPayment(work, rootId)); // after the fourth: tries 5, paid
        await using (var db = Db())
            Assert.Equal(5, (await db.Payments.SingleAsync(p => p.Id == rootId)).Tries);
        Assert.Equal(RefundState.Done, (await Look(home.UserId, v => OrderViews.Page(v, order.Id))).Refunds.Single().State);
    }

    [Fact]
    public async Task An_accepted_problem_whose_refund_failed_never_says_refunded_to_your_card()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        var problem = await Report(home, wish, ProblemKind.Missing, 2);
        Fail.Refunds = 1;
        await OnProblem(sale.Seller.Actor, problem, (work, p) => ProblemFlow.Accept(work, p));
        var answered = Assert.Single(await Told(NotificationKind.ProblemAnswered, home.Id)).Lines.Single();
        Assert.Contains(Texts.RefundOnItsWay(3.00m), answered);
        Assert.DoesNotContain("refunded to your card", answered);
        var order = await OrderOf(wish);
        var page = await Look(home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal($"Accepted. {Texts.Cap(Texts.RefundOnItsWay(3.00m))}.", page.Problems.Single().Steps[1]);
        await GoTo(At(26, 18, 15)); // the retry succeeds
        page = await Look(home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal($"Accepted. {Texts.Cap(Texts.RefundDone(3.00m))}.", page.Problems.Single().Steps[1]);
    }

    [Fact]
    public async Task A_try_whose_last_key_the_provider_did_is_recorded_without_a_new_call()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 18));
        Fail.LoseNextAnswer = true;
        await Handover(sale.Seller, wish, 8);
        await GoTo(At(26, 18, 15));
        await using var db = Db();
        var rows = await db.Payments.Where(p => p.Kind == PaymentKind.Refund).ToListAsync();
        var root = Assert.Single(rows);
        Assert.Equal((PaymentState.Succeeded, 1, (DateTimeOffset?)null), (root.State, root.Tries, root.NextTryAt));
        Assert.Equal(1, await db.TestProviderOps.CountAsync(o => o.Kind == TestOpKind.Refund));
    }

    [Fact]
    public async Task A_failed_payout_tells_the_supplier_once_and_a_new_account_pays_it_at_once()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        Fail.Payouts = 2;
        await GoTo(At(28, 20, 20)); // the daily payout at 20:00 fails, the second try at 20:15 fails too
        Assert.Single(await Told(NotificationKind.PayoutFailed, userId: sale.Seller.UserId));
        var money = await Look(sale.Seller.UserId, v => SupplierViews.Money(v, null, null));
        Assert.Equal("Payout failed: connect your payout account again. We try again by ourselves on Mon 28 Dec, 22:15.", money.PayoutFailed);
        await Run(sale.Seller.Actor, async work =>
        {
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.PayoutAccount, "/supplier", supplierId: sale.Seller.Id);
            await CheckoutFlow.Approved(work, checkout, false);
        });
        Assert.Equal(OrderState.PaidOut, (await OrderOf(wish)).State);
        await using var db = Db();
        Assert.Equal(1, await db.Payments.CountAsync(p => p.Kind == PaymentKind.Payout && p.State == PaymentState.Succeeded));
    }

    // ---- 1 Plus ----

    [Fact]
    public async Task Plus_returns_1_5_percent_of_the_kept_amount_and_its_page_has_the_numbers()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Kartli Fields");
        var home = await Household();
        await Run(home.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(home.Id)));
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.31m);
        await GoTo(At(21, 21));
        await Accept(seller, group);
        var plus = await Look(home.UserId, HouseholdViews.Plus);
        Assert.Equal(134m, plus.PaysOffFrom);
        Assert.Equal("Pays off from about 134 ₾ of orders per 30 days. Your last 30 days: 13.10 ₾", plus.PaysOffText);
        Assert.Equal("0.00 ₾ returned, 0.19 ₾ coming after delivery", plus.Period!.Text);
        await GoTo(At(26, 18));
        await Handover(seller, wish);
        await GoTo(At(28, 20, 1));
        Assert.Equal(0.19m, (await OrderOf(wish)).PlusReturn);
        var line = Assert.Single(await Told(NotificationKind.PaidOut, home.Id)).Lines.Single();
        Assert.Equal($"{product.Name}: 0.19 ₾ back to your card with Plus", line);
        Assert.DoesNotContain("commission", line, StringComparison.OrdinalIgnoreCase);
        plus = await Look(home.UserId, HouseholdViews.Plus); // the return of the daily payout counts as got back (no PlusReturn payment in v3)
        Assert.Equal(0.19m, plus.GotBack);
        Assert.Equal($"Paid {plus.Paid:0.00} ₾, got back 0.19 ₾: {plus.Paid - 0.19m:0.00} ₾ more paid than returned", plus.NetText);
    }

    [Fact]
    public async Task Review_plus_waits_for_every_order_and_tells_once_when_the_returns_were_below_the_fee()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await Run(home.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(home.Id)));
        await GoTo(Clock.Now.AddDays(30).AddMinutes(1)); // the period ended and renewed; no order taken in it: reviewed, below the fee
        var review = Assert.Single(await Told(NotificationKind.PlusReview, home.Id));
        Assert.EndsWith("returned 0.00 ₾ for a fee of 2.00 ₾. Stop Plus?", review.Lines.Single());
        Assert.NotNull((await Look(home.UserId, HouseholdViews.Plus)).Review);
        await GoTo(Clock.Now.AddDays(1));
        Assert.Single(await Told(NotificationKind.PlusReview, home.Id));
        _ = wish;
    }

    [Fact]
    public async Task Settings_and_category_rates_that_break_the_plus_rule_are_refused()
    {
        var rules = Rules.Default with { PlusOn = true, PlusReturnPercent = 1.5m, ProReduction = 1 };
        var input = new SettingsInput(rules with { PlusReturnPercent = 0 }, "555 000 000", "help@example.com");
        var zero = await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.SaveSettings(work, input));
        Assert.Equal("Plus needs a return above 0 %.", zero.Message);
        var off = await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.SaveSettings(work, input with { Rules = rules with { CommissionOn = false } }));
        Assert.Equal("Plus needs commission on.", off.Message);
        // v5 (decision 17): the take fee of 2 % counts too
        var low = await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.SaveCategory(work, Categories.Baby, 4));
        Assert.Equal("Plus returns 1.5 % and the take fee is 2 %, so with the Pro reduction of 1 point every category needs at least 4.5 %: Baby (4 %).", low.Message);
        Assert.Equal("commissionPercent", low.Errors!.Keys.Single());
        await Run(Admin, work => CatalogueFlow.SaveCategory(work, Categories.Baby, 4.5m));
    }

    // ---- 2 ceiling margin, 11 shop-price offer ----

    [Fact]
    public async Task A_ceiling_from_the_shop_price_says_so_and_from_shop_limits_count_less_the_margin()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        await Supplier("Kartli Fields");
        var home = await Household();
        await Run(home.Actor, async work => await WishFlow.Add(work, await work.Household(home.Id), await work.Db.Products.SingleAsync(p => p.Id == product.Id), 10, 1.80m, true, null, LimitFrom.ShopPrice));
        await GoTo(At(18, 21));
        var group = await Now(await GroupOf(product));
        Assert.Equal((1.71m, true), (group.Ceiling, group.CeilingFromShop));
        var page = await Look(home.UserId, v => GroupViews.Page(v, group.Code));
        Assert.Equal("Never above 1.71 ₾, 5 % below the shop price", Assert.IsType<LivePrice>(page.Price).CeilingText);
    }

    [Fact]
    public async Task From_shop_price_needs_the_newest_shop_price_and_buying_automatically_and_is_kept_by_an_amount_change()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var home = await Household();
        Task<Wish> Add(decimal max, bool auto) => Run(home.Actor, async work =>
            await WishFlow.Add(work, await work.Household(home.Id), await work.Db.Products.SingleAsync(p => p.Id == product.Id), 10, max, auto, null, LimitFrom.ShopPrice));
        Assert.Equal(ErrorCode.Invalid, (await Assert.ThrowsAsync<DomainException>(() => Add(1.80m, false))).Code);
        Assert.Equal("The shop price is now 1.80 ₾. Tick the offer again.", (await Assert.ThrowsAsync<DomainException>(() => Add(1.70m, true))).Message);
        var wish = await Add(1.80m, true);
        await ShopPrice(product, 2.00m);
        var changed = await Run(home.Actor, async work =>
        {
            var w = await work.Db.Wishes.Include(x => x.Product).Include(x => x.Household).Include(x => x.Group).SingleAsync(x => x.Id == wish.Id);
            await WishFlow.Change(work, w, new WishChange(12, 1.80m, true, LimitFrom.ShopPrice, null));
            return w;
        });
        Assert.Equal(LimitFrom.ShopPrice, changed.LimitFrom);
        var typed = await Run(home.Actor, async work =>
        {
            var w = await work.Db.Wishes.Include(x => x.Product).Include(x => x.Household).Include(x => x.Group).SingleAsync(x => x.Id == wish.Id);
            await WishFlow.Change(work, w, new WishChange(12, 1.75m, true, LimitFrom.Typed, null));
            return w;
        });
        Assert.Equal(LimitFrom.Typed, typed.LimitFrom);
        var row = Assert.Single(await Look(home.UserId, v => WishViews.Rows(v, $"{product.Name} 2 kg")));
        Assert.Equal(2.00m, row.Auto!.ShopPrice);
    }

    [Fact]
    public async Task Household_delivery_saves_the_way_and_a_door_without_address_is_refused()
    {
        var home = await Household();
        await Run(Admin, async work =>
        {
            var h = await work.Household(home.Id);
            (h.Address, h.Phone) = (null, null);
            await work.Save();
        });
        Assert.True((await Look(home.UserId, HouseholdViews.Page)).AskDelivery);
        await Refused(ErrorCode.Invalid, home.Actor, async work => await HouseholdFlow.SetDelivery(work, await work.Household(home.Id), new DeliveryChoice(Way.Door, new AddressInput("Hill Street", "1", null), null)));
        await Run(home.Actor, async work => await HouseholdFlow.SetDelivery(work, await work.Household(home.Id), new DeliveryChoice(Way.Pickup, null, null)));
        var page = await Look(home.UserId, HouseholdViews.Page);
        Assert.Equal((Way.Pickup, false), (page.Prefers, page.AskDelivery));
    }

    // ---- 3, 5 bids ----

    [Fact]
    public async Task May_bid_is_checked_at_the_bid_from_the_present_profile()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var home = await Household();
        await Wish(home, product, 10, 2.00m, auto: true);
        await Supplier("First Farm");
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        var late = await Supplier("Late Farm"); // signed up while the auction is live
        Assert.Single(await Told(NotificationKind.AuctionsForYou, userId: late.UserId));
        await Bid(late, group, 1.60m);
        await Run(late.Actor, async work =>
        {
            var s = await work.SupplierRow(late.Id);
            await SupplierFlow.ChangeProfile(work, s, new SupplierProfileChange(s.Name, s.Contact, s.Phone, [Categories.FoodBasics], s.AreaIds, null,
                [.. s.PickupPoints.Select(p => new PointInput(p.Id, p.Name, p.Address, Calendar.Weekdays(p.OpenDays!.Value), p.Opens!.Value, p.Closes!.Value))], false, s.User.Email!));
        });
        var refused = await Refused(ErrorCode.NotEligible, late.Actor, async work => await BidFlow.Place(work, await work.Group(group.Id), await work.SupplierRow(late.Id), Terms(late, 1.55m)));
        Assert.Equal("You cannot bid here: you do not deliver fresh fruit and vegetables in Green Hill. Add them in your profile.", refused.Message);
        Assert.Single(await BidsOf(group), b => b.SupplierId == late.Id && b.State == BidState.Active);
    }

    [Fact]
    public async Task On_free_wins_never_refuse_a_bid_five_counted_wins_are_free_and_the_sixth_shows_the_extra_win_line()
    {
        var seller = await Supplier("Kartli Fields");
        await using (var db = Db())
        {
            var other = await Product("Old wins");
            for (var i = 0; i < 6; i++) // the sixth is a win of 2.00: it does not count
            {
                var g = new Group
                {
                    Code = $"w{i}", ProductId = other.Id, AreaId = GreenHill.Id, Day = D.AddDays(-14 - i), State = GroupState.Done, OpensAt = At(1, 20), ClosesAt = At(3, 20), EndsAt = At(3, 20),
                    Price = 1, QuantityAtEnd = i < 5 ? 50 : 2, Rules = Rules.Default,
                };
                db.Add(g);
                await db.SaveChangesAsync();
                var bid = new Bid { GroupId = g.Id, SupplierId = seller.Id, State = BidState.Won, Price = 1, DeliveryDay = g.Day, PickupPointId = seller.PointId, FirstAt = At(2, 10), PlacedAt = At(2, 10), WonAt = At(3, 20) };
                db.Add(bid);
                await db.SaveChangesAsync();
                db.Add(new SupplierOrder { GroupId = g.Id, SupplierId = seller.Id, BidId = bid.Id, State = SupplierOrderState.Done, Quantity = g.QuantityAtEnd.Value, Price = 1, PlacedAt = At(3, 20) });
                await db.SaveChangesAsync();
            }
        }
        var product = await Product();
        await ShopPrice(product, 1.80m);
        await Wish(await Household(), product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.60m); // no lockout (P-15)
        var usage = (await Look(seller.UserId, SupplierViews.AuctionsPage)).Usage!;
        Assert.Equal((5, 5, 0m), (usage.Counted, usage.Free, usage.Fees));
        var page = await Look(seller.UserId, v => SupplierViews.AuctionPage(v, group.Id));
        Assert.Equal("If you win this and it ends as your 6th or later counted win this month (50.00 ₾ or more), 3.00 ₾ comes off its payout. Counted wins so far: 5; live auctions you lead: 1.",
            page.Form!.ExtraWinText);
    }

    // ---- worker and G-12 ----

    [Fact]
    public async Task A_retry_and_the_end_of_a_new_way_are_events_of_the_worker()
    {
        var b = await Accepted();
        await GoTo(At(22, 9));
        await CannotDeliver(b.Kartli, b.Group);
        await GoTo(At(22, 11));
        await Accept(b.Mountain, b.Group);
        Assert.Equal(At(22, 23), (await Ticker.NextEventAsync(At(22, 22)))!.At);
        Fail.Refunds = 1;
        Clock.Now = At(22, 23);
        await Tick(); // the WayNotKept refund fails once: tried again in 15 minutes
        Assert.Equal(At(22, 23, 15), (await Ticker.NextEventAsync(Clock.Now))!.At);
    }

    [Fact]
    public async Task No_member_answer_or_notification_names_the_commission_or_a_category_rate()
    {
        await using (var db = Db())
            await db.Categories.ExecuteUpdateAsync(u => u.SetProperty(r => r.CommissionPercent, 7.77m));
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Kartli Fields");
        var home = await Household();
        await Run(home.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(home.Id)));
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.50m);
        await GoTo(At(21, 21));
        await Accept(seller, group);
        await GoTo(At(26, 18));
        await Handover(seller, wish);
        await GoTo(At(28, 20, 1));
        var order = await OrderOf(wish);
        Assert.True(order.PlusReturn > 0); // a line of the daily payout (6.5)
        var answers = new List<object>
        {
            await Look(home.UserId, HouseholdViews.Notifications), await Look(home.UserId, HouseholdViews.Plus), await Look(home.UserId, HouseholdViews.Home),
            await Look(home.UserId, v => OrderViews.Page(v, order.Id)), await Look(home.UserId, v => GroupViews.Page(v, group.Code)), await Look(home.UserId, Savings.Page),
            await Look(null, SupplierViews.Terms), await Look(null, v => GroupViews.Page(v, group.Code)),
        };
        foreach (var answer in answers)
        {
            var text = System.Text.RegularExpressions.Regex.Replace(System.Text.Json.JsonSerializer.Serialize(answer), "\"[A-Za-z]+\":", ""); // the values, not the field names (SupplierTerms.commissionOn)
            foreach (var word in new[] { "commission", "Ertad's share", "Ertad's share", "7.77" })
                Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task The_sign_up_terms_have_every_section_of_S_1_3()
    {
        var terms = await Look(null, SupplierViews.Terms);
        Assert.Contains("on a captain drop, after the neighbour's hand-on", terms.PayoutText);
        Assert.Contains("80 % of an order's payout", terms.EarlyText);
        Assert.Contains("1.5 %", terms.EarlyText);
        Assert.Equal("No direct deals with households met through Ertad.", terms.NoDirectDeals);
        Assert.All(new[] { terms.PayoutText, terms.NewSupplierText, terms.EarlyText, terms.NoDirectDeals }, t => Assert.False(string.IsNullOrWhiteSpace(t)));
    }
}
