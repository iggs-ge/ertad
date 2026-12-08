using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md 8.5 and 8.6, the money back of product 5.5 (R-1 to R-7).</summary>
public class OrderTests(TestDatabase database) : FlowTest(database)
{
    [Fact]
    public async Task R3_a_short_handover_refunds_the_missing_amount()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        Assert.Equal(HandoverResult.Done, await Handover(sale.Seller, wish, 8));
        var order = await OrderOf(wish);
        Assert.Equal((OrderState.Confirmed, 3.00m, 2m), (order.State, order.Refunded, order.RefundedQuantity));
        Assert.Equal(RefundReason.ShortHandover, (await PaymentsOf(wish)).Single(p => p.Kind == PaymentKind.Refund).Reason);
    }

    [Fact]
    public async Task R2_not_delivered_by_noon_of_the_next_day_is_refunded_in_full_and_missed()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(27, 11, 59));
        Assert.Equal(OrderState.Ordered, (await OrderOf(wish)).State);
        await GoTo(At(27, 12));
        var order = await OrderOf(wish);
        Assert.Equal((OrderState.Refunded, 15.00m), (order.State, order.Refunded));
        await using var db = Db();
        Assert.Equal(RecordKind.Missed, (await db.RecordEvents.SingleAsync(r => r.SupplierId == sale.Seller.Id)).Kind);
    }

    [Fact]
    public async Task A_handover_on_the_next_morning_is_late_and_after_noon_refused()
    {
        var sales = await Sales(2, Way.Door);
        await GoTo(At(27, 11));
        Assert.Equal(HandoverResult.Done, await Handover(sales[0].Seller, sales[0].Buyers[0].Wish));
        Assert.True((await OrderOf(sales[0].Buyers[0].Wish)).Late);
        await GoTo(At(27, 12));
        await Assert.ThrowsAsync<DomainException>(() => Handover(sales[1].Seller, sales[1].Buyers[0].Wish));
        await GoTo(At(29, 20, 1)); // the late one counts when its supplier order is done, at the payout
        await using var db = Db();
        var records = await db.RecordEvents.Where(r => r.SupplierId == sales[0].Seller.Id).Select(r => r.Kind).ToListAsync();
        Assert.Equal([RecordKind.Missed, RecordKind.Late], records.Order());
    }

    [Fact]
    public async Task The_sixth_wrong_code_is_refused_also_when_the_code_is_right()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 18));
        for (var i = 0; i < 5; i++)
            Assert.Equal(HandoverResult.WrongCode, await OnOrder(sale.Seller.Actor, wish, (work, o) => OrderFlow.Handover(work, o, "000000" == o.Drop!.Code ? "111111" : "000000", o.Amount)));
        Assert.Equal(HandoverResult.TooManyTries, await Handover(sale.Seller, wish));
        Assert.Equal(OrderState.Ordered, (await OrderOf(wish)).State);
    }

    [Fact]
    public async Task R4_and_the_cap_over_two_problems()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish, 8); // 2 kg short
        var first = await Report(home, wish, ProblemKind.Damaged, 2);
        await OnProblem(sale.Seller.Actor, first, (work, p) => ProblemFlow.Accept(work, p));
        await using (var db = Db())
            Assert.Equal(6m, await ProblemFlow.Most(db, await OrderOf(wish)));
        var tooMuch = await Assert.ThrowsAsync<DomainException>(() => Report(home, wish, ProblemKind.Damaged, 7));
        Assert.Equal(ErrorCode.Invalid, tooMuch.Code);
        Assert.Equal(6.00m, (await OrderOf(wish)).Refunded);
    }

    [Fact]
    public async Task R6_a_disputed_problem_decided_for_less_leaves_the_rest_reportable()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        var problem = await Report(home, wish, ProblemKind.Missing, 3);
        await OnProblem(sale.Seller.Actor, problem, (work, p) => ProblemFlow.Dispute(work, p, "All was there."));
        await GoTo(At(28, 18, 10));
        Assert.Equal(OrderState.Confirmed, (await OrderOf(wish)).State); // no payout while a problem is disputed
        await OnProblem(Admin, problem, (work, p) => ProblemFlow.Decide(work, p, 1, "One kilo was missing."));
        await using var db = Db();
        Assert.Equal(1.50m, (await db.Problems.SingleAsync(p => p.Id == problem.Id)).Refund);
        await GoTo(At(28, 20, 1));
        var order = await OrderOf(wish);
        Assert.Equal((OrderState.PaidOut, 13.50m), (order.State, order.Kept));
    }

    [Fact]
    public async Task R5_and_R6_by_time()
    {
        var sale = await Sold(Way.Door, amounts: [10, 10]);
        await GoTo(At(26, 18));
        foreach (var (_, wish) in sale.Buyers)
            await Handover(sale.Seller, wish);
        var silent = await Report(sale.Buyers[0].Home, sale.Buyers[0].Wish, ProblemKind.Damaged, 1);
        var disputed = await Report(sale.Buyers[1].Home, sale.Buyers[1].Wish, ProblemKind.Damaged, 2);
        await OnProblem(sale.Seller.Actor, disputed, (work, p) => ProblemFlow.Dispute(work, p, "It was fine."));
        await GoTo(At(27, 18));
        await using (var db = Db())
            Assert.Equal(ProblemState.Accepted, (await db.Problems.SingleAsync(p => p.Id == silent.Id)).State);
        // R-5 reads as no answer, never as the supplier accepting it
        var row = Assert.Single((await Look(sale.Buyers[0].Home.UserId, v => Ertad.Views.OrderViews.Page(v, silent.OrderId))).Problems);
        Assert.True(row.ByTime);
        Assert.StartsWith("No answer from the supplier by then: ", row.Steps[1]);
        await using (var db = Db())
            Assert.Contains("no answer from the supplier in time", (await db.Notifications.SingleAsync(n => n.Kind == NotificationKind.ProblemAnswered && n.HouseholdId == sale.Buyers[0].Home.Id)).Lines.Single());
        var rows = (await Look(sale.Seller.UserId, Ertad.Views.SupplierViews.Problems)).Rows;
        Assert.Equal((true, false), (rows.Single(p => p.Id == silent.Id).ByTime, rows.Single(p => p.Id == disputed.Id).ByTime));
        await GoTo(At(26, 18).AddDays(7).AddMinutes(1));
        await using (var db = Db())
        {
            var decided = await db.Problems.SingleAsync(p => p.Id == disputed.Id);
            Assert.Equal((ProblemState.Decided, 2m, 3.00m), (decided.State, decided.DecidedQuantity, decided.Refund));
        }
    }

    [Fact]
    public async Task No_refund_after_the_payout()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        await GoTo(At(28, 20, 1));
        Assert.Equal(OrderState.PaidOut, (await OrderOf(wish)).State);
        await Assert.ThrowsAsync<DomainException>(() => Report(home, wish, ProblemKind.Damaged, 1));
        await Assert.ThrowsAsync<DomainException>(() => OnOrder(Actor.Time, wish, (work, o) => OrderFlow.Refund(work, o, RefundReason.Problem, 1)));
    }

    [Fact]
    public async Task R7_pickup_not_collected_is_paid_out_after_the_report_time_and_stays_not_collected()
    {
        var sale = await Sold(Way.Pickup);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 9));
        await OnOrder(sale.Seller.Actor, wish, OrderFlow.Ready);
        await GoTo(Calendar.CollectUntil(D, Rules.Default, Calendar.EveryDay));
        var order = await OrderOf(wish);
        Assert.Equal(OrderState.NotCollected, order.State);
        Assert.Equal(WishState.Ended, (await Now(wish)).State);
        await GoTo(Calendar.PayoutAt(order.ReportUntil!.Value));
        order = await OrderOf(wish);
        Assert.Equal((OrderState.NotCollected, 0m), (order.State, order.Refunded));
        Assert.NotNull(order.PaidOutAt);
        Assert.Equal(WishState.Ended, (await Now(wish)).State);
    }

    [Fact]
    public async Task R7_nobody_at_home_twice_then_was_at_home_refunds_everything_once()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        await OnOrder(sale.Seller.Actor, wish, OrderFlow.NobodyHome);
        Assert.Equal((OrderState.NobodyHome, Dec(27)), ((await OrderOf(wish)).State, (await OrderOf(wish)).SecondTryDay));
        await GoTo(At(27, 13)); // a second try on its day may be after 12:00
        await OnOrder(sale.Seller.Actor, wish, OrderFlow.NobodyHome);
        Assert.Equal(OrderState.NotCollected, (await OrderOf(wish)).State);
        var problem = await Report(home, wish, ProblemKind.WasAtHome, 1);
        Assert.Equal(10m, problem.Quantity);
        await OnProblem(sale.Seller.Actor, problem, (work, p) => ProblemFlow.Accept(work, p));
        var order = await OrderOf(wish);
        Assert.Equal((OrderState.Refunded, 15.00m), (order.State, order.Refunded));
        var now = await Now(wish);
        Assert.Equal(WishState.Ended, now.State);
    }

    [Fact]
    public async Task Without_code_and_no_answer_is_confirmed_by_time_then_paid_out()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 18));
        await OnOrder(sale.Seller.Actor, wish, OrderFlow.WithoutCode);
        Assert.Equal(OrderState.HandedOver, (await OrderOf(wish)).State);
        await GoTo(At(28, 18));
        var order = await OrderOf(wish);
        Assert.Equal((OrderState.Confirmed, At(30, 18)), (order.State, order.ReportUntil));
        await GoTo(At(30, 20));
        Assert.Equal(OrderState.PaidOut, (await OrderOf(wish)).State);
    }

    [Fact]
    public async Task R1_saying_no_releases_the_hold()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Kartli Fields");
        var home = await Household();
        var wish = await Wish(home, product, 4, 2.00m, auto: true);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(20, 20));
        Assert.Equal((OrderState.Held, 6.00m), ((await OrderOf(wish)).State, (await OrderOf(wish)).Total));
        await Lower(home, wish, 3);
        Assert.Equal(4.50m, (await OrderOf(wish)).Total);
        await SayNo(home, wish);
        Assert.Equal(OrderState.Released, (await OrderOf(wish)).State);
        await GoTo(At(21, 20));
        Assert.Equal(GroupState.Stopped, (await GroupOf(product)).State);
        Assert.Equal(StopReason.NobodyPaid, (await GroupOf(product)).StopReason);
    }

    [Fact]
    public async Task Cancel_after_a_takeover_only_when_the_terms_changed()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var first = await Supplier("First Farm");
        var same = await Supplier("Same Day Farm");
        var homes = new[] { await Household(), await Household() };
        var wishes = new List<Wish>();
        foreach (var home in homes)
            wishes.Add(await Wish(home, product, 5, 2.00m, auto: true));
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(same, group, Terms(same, 1.60m, day: Dec(25)));
        await Bid(first, group, 1.50m);
        await GoTo(At(21, 21));
        await Decline(first, group);
        await Accept(same, group);
        var order = await OrderOf(wishes[0]);
        Assert.Equal((Dec(25), 1.50m), (order.DeliveryDay, order.Price));
        Assert.NotNull(order.CancelUntil);
        await OnOrder(homes[0].Actor, wishes[0], OrderFlow.CancelAfterTakeover);
        Assert.Equal(OrderState.Refunded, (await OrderOf(wishes[0])).State);
    }
}
