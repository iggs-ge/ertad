using System.Text.Json;
using Ertad.Config;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Tests.Api;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Early payout (P-22, TECHNICAL.md 8.15, 6.5): the numbers of product 6 "Early payout" with three potato orders of 10 kg at 1.31 (13.10 each, commission 0.66,
/// payout 12.44, early 9.95, fee 0.19, rest 2.30), the cover rule, refunds after an early payout, and when a supplier may switch it on.</summary>
public class EarlyPayoutTests(TestDatabase database) : FlowTest(database)
{
    private async Task SetRules(Func<Rules, Rules> change)
    {
        await using var db = Db();
        var settings = await db.Settings.SingleAsync();
        settings.Rules = change(settings.Rules);
        await db.SaveChangesAsync();
    }

    private Task SetEarly(Seller s, bool on) => Run(s.Actor, async work => await SupplierFlow.SetEarly(work, await work.SupplierRow(s.Id), on));

    private Task<string?> Why(Seller s) => Look(s.UserId, async v => await SupplierFlow.EarlyWhy(v.Db, await v.Db.Suppliers.SingleAsync(x => x.Id == s.Id), v.Rules, v.Now));

    /// <summary>Kartli Fields may be paid early (no done orders asked for in the test), early payout on, three door orders of 10 kg at 1.31 handed over by code on Sat 26, 18:10.</summary>
    private async Task<Sale> HandedOver()
    {
        await SetRules(r => r with { EarlyMinDone = 0, NewSupplierDeliveries = 0 });
        var kartli = await Supplier("Kartli Fields");
        await SetEarly(kartli, true);
        var sale = await Sold(Way.Door, kartli, 1.31m, true, 10, 10, 10);
        await GoTo(At(26, 18, 10));
        foreach (var (_, wish) in sale.Buyers)
            Assert.Equal(HandoverResult.Done, await Handover(kartli, wish));
        return sale;
    }

    private async Task<string> Account(Seller s)
    {
        await using var db = Db();
        return await db.Suppliers.Where(x => x.Id == s.Id).Select(x => x.PayoutRef!).SingleAsync();
    }

    private async Task<(decimal Held, decimal Ertad)> Book(Seller s)
    {
        await using var db = Db();
        var book = new Ertad.Payments.TestProvider(db);
        return (await book.Balance(await Account(s)), await book.ErtadBalance());
    }

    private async Task<Payout> PayoutOf(Seller s, int day)
    {
        await using var db = Db();
        return await db.Payouts.AsNoTracking().SingleAsync(p => p.SupplierId == s.Id && p.Day == Dec(day));
    }

    /// <summary>Supplier + Ertad + returns of a payout is what leaves the held account for it: the money its orders still had there (6.5).</summary>
    private async Task AssertBalances(Payout payout)
    {
        await using var db = Db();
        var op = await db.TestProviderOps.AsNoTracking().SingleAsync(o => o.Kind == TestOpKind.Payout && o.Key == $"payout:{payout.SupplierId}:{payout.Day:yyyy-MM-dd}");
        Assert.True(op.Ok, op.Error);
        Assert.Equal(payout.SupplierAmount + payout.ErtadAmount + payout.ReturnsAmount, op.Amount);
        var early = await db.Orders.Where(o => o.EarlyPayoutId == payout.Id && o.PayoutId != payout.Id).SumAsync(o => o.EarlyAmount ?? 0);
        // Each settled order still has max(K − E, 0) there: what refunds took beyond K − E came from Ertad's balance (P-22).
        var settled = (await db.Orders.Where(o => o.PayoutId == payout.Id).Select(o => new { Kept = o.State == OrderState.Refunded ? 0 : o.Total - o.Refunded - o.Disputed, o.EarlyAmount })
            .ToListAsync()).Sum(o => o.EarlyAmount is { } e ? Math.Max(o.Kept - e, 0) : o.Kept);
        Assert.Equal(early + settled, op.Amount);
    }

    /// <summary>Admin Payments, "Held accounts": Ertad's books agree with the test provider's book, also while an early line has left the held account.</summary>
    private async Task AssertHeldAgrees(Seller s)
    {
        var row = (await Look(Admin.UserId, v => AdminViews.PaymentsPage(v, new Ertad.Payments.TestProvider(v.Db), null, 1))).Held.Single(h => h.SupplierId == s.Id);
        Assert.Equal(row.Provider, row.Ours);
    }

    [Fact]
    public async Task Product_6_early_payout_without_a_problem_and_the_cover_rule()
    {
        var sale = await HandedOver();
        var kartli = sale.Seller;
        var (first, second, third) = (sale.Buyers[0].Wish, sale.Buyers[1].Wish, sale.Buyers[2].Wish);

        // Before 20:00: Money shows tonight's early line; the cover rule leaves two of the three out (each needs 9.95 of other orders held).
        await GoTo(At(26, 18, 30));
        var money = await Look(kartli.UserId, v => SupplierViews.Money(v, null, null));
        Assert.True(money.Early.On);
        var firstId = (await OrderOf(first)).Id;
        var row = money.Coming.SelectMany(c => c.Orders).First(o => o.OrderId == firstId);
        Assert.Equal((9.95m, (decimal?)null), (row.Early!.Amount, row.Early.Rest));
        var tonight = money.Coming.Single(c => c.At == At(26, 20));
        Assert.Equal(9.95m, tonight.Amount);
        var secondId = (await OrderOf(second)).Id;
        Assert.Equal("Paid at the normal time: not enough other orders held to cover early payouts.",
            money.Coming.SelectMany(c => c.Orders).First(o => o.OrderId == secondId).EarlyText);
        // Supplier Orders, "Waiting for payout", counts as Money does (5.1 findings, backend): the payout at the report time is the rest after the early line and its fee.
        async Task<string> Waiting() => Assert.Single((await Look(kartli.UserId, SupplierViews.OrderLists)).WaitingForPayout).Status.Text;
        Assert.Equal($"All delivered. A payout of {Texts.Money(2.30m + 2 * 12.44m)} comes at {Texts.Time(At(28, 20))}, if no problem is reported. "
            + $"It is the rest after {Texts.Money(9.95m)} paid early tonight at 20:00 and the early-payout fee of {Texts.Money(0.19m)}.", await Waiting());

        await GoTo(At(26, 20, 10));
        var early = await PayoutOf(kartli, 26);
        Assert.Equal((9.95m, 0m, 0m), (early.SupplierAmount, early.ErtadAmount, early.ReturnsAmount));
        await AssertBalances(early);
        var nino = await OrderOf(first);
        Assert.Equal((OrderState.Confirmed, 9.95m, early.Id, (int?)null), (nino.State, nino.EarlyAmount, nino.EarlyPayoutId, nino.PayoutId));
        Assert.Null((await OrderOf(second)).EarlyAmount);
        Assert.Null((await OrderOf(third)).EarlyAmount);
        Assert.Equal(39.30m - 9.95m, (await Book(kartli)).Held);
        await AssertHeldAgrees(kartli);
        await using (var db = Db())
            Assert.Contains("9.95 ₾ paid early for Product", (await db.Notifications.Where(n => n.UserId == kartli.UserId && n.Kind == NotificationKind.SupplierPaid).SingleAsync()).Lines.Single());
        money = await Look(kartli.UserId, v => SupplierViews.Money(v, null, null));
        row = money.Coming.SelectMany(c => c.Orders).First(o => o.OrderId == nino.Id);
        Assert.Equal((9.95m, 0.19m, (decimal?)2.30m), (row.Early!.Amount, row.Early.Fee, row.Early.Rest));
        Assert.Equal(2.30m + 2 * 12.44m, money.Coming.Single(c => c.At == At(28, 20)).Amount);
        Assert.Equal($"All delivered. A payout of {Texts.Money(2.30m + 2 * 12.44m)} comes at {Texts.Time(At(28, 20))}, if no problem is reported. "
            + $"It is the rest after {Texts.Money(9.95m)} paid early on {Texts.Time(early.At)} and the early-payout fee of {Texts.Money(0.19m)}.", await Waiting());
        // The early 9.95 reached the bank: "paid early", not "not paid out yet"; the sum still holds (5.1 findings, backend).
        Assert.Equal((money.Totals.Taken - money.Totals.Refunds - money.Totals.Disputes - 9.95m, 9.95m, 0m), (money.Totals.NotPaidOut, money.Totals.PaidEarly, money.Totals.Payout));
        Fixtures.Keep("supplier-money-early", JsonSerializer.Serialize(money, JsonDefaults.Api));

        // Mon 28, 20:00, the report time ended: the rest 2.30 after the fee 0.19, beside the two orders paid at the normal time.
        await GoTo(At(28, 20, 10));
        nino = await OrderOf(first);
        Assert.Equal((OrderState.PaidOut, 0.66m, 12.44m, (decimal?)0.19m), (nino.State, nino.Commission, nino.Payout, nino.EarlyFee));
        Assert.NotNull(nino.EarlySettledAt);
        var rest = await PayoutOf(kartli, 28);
        Assert.Equal((2.30m + 24.88m, 3 * 0.66m + 0.19m), (rest.SupplierAmount, rest.ErtadAmount));
        await AssertBalances(rest);
        Assert.Equal(0m, (await Book(kartli)).Held);
        var overview = await Look(null, v => AdminViews.Overview(v, Dec(20), Dec(31)));
        Assert.Equal(0.19m, overview.Revenue.EarlyFees);
        Assert.Equal(1, overview.Numbers.Single(n => n.Key == Ertad.Contract.NumberKey.EarlyPayouts).Value);
        // "Together" adds up (5.1 tester's findings, web 2): before the payout all is "not paid out yet", after it the payout; the fee stands apart.
        var together = (await Look(kartli.UserId, v => SupplierViews.Money(v, Dec(20), Dec(31)))).Totals;
        Assert.Equal((0m, 0m, 3 * 12.44m, 0.19m), (together.NotPaidOut, together.PaidEarly, together.Payout, together.Fees));
        Assert.Equal(together.Payout, together.Taken - together.Refunds - together.Disputes - together.NotPaidOut - together.Commission);
    }

    [Fact]
    public async Task A_refund_after_an_early_payout_comes_out_of_what_the_order_still_holds_and_the_rest_is_owed()
    {
        var sale = await HandedOver();
        var kartli = sale.Seller;
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(27, 10));
        var problem = await Report(home, wish, ProblemKind.Damaged, 2);
        await OnProblem(kartli.Actor, problem, (work, p) => ProblemFlow.Accept(work, p));
        Assert.Equal(2.62m, (await OrderOf(wish)).Refunded);
        Assert.All((await PaymentsOf(wish)).Where(p => p.Kind == PaymentKind.Refund), p => Assert.Equal(PaymentState.Succeeded, p.State));

        // Payout 9.96, fee 0.15: 9.81 due, 9.95 paid, so 0.14 is owed and covered by the two other orders of the same payout.
        await GoTo(At(28, 20, 10));
        var order = await OrderOf(wish);
        Assert.Equal((0.52m, 9.96m, (decimal?)0.15m), (order.Commission, order.Payout, order.EarlyFee));
        await using (var db = Db())
        {
            var charge = await db.SupplierCharges.AsNoTracking().SingleAsync(c => c.Kind == ChargeKind.EarlySettle);
            Assert.Equal((order.Id, 0.14m, 0.14m), (charge.OrderId!.Value, charge.Amount, charge.Covered));
        }
        var payout = await PayoutOf(kartli, 28);
        Assert.Equal((24.88m - 0.14m, 0.52m + 1.32m + 0.15m), (payout.SupplierAmount, payout.ErtadAmount));
        await AssertBalances(payout);
        Assert.Equal(0m, (await Book(kartli)).Held);
        var money = await Look(kartli.UserId, v => SupplierViews.Money(v, Dec(20), Dec(31)));
        Assert.Contains(money.Owed, o => o.Kind == ChargeKind.EarlySettle && o.Text.StartsWith("Early payout settled, Product") && o.Text.EndsWith(": −0.14 ₾"));
        Assert.Contains(money.PaidDays.Single(d => d.Day == Dec(28)).Orders, o => o.OrderId == order.Id && o.Early!.Rest == -0.14m);
    }

    [Fact]
    public async Task A_full_refund_after_an_early_payout_reaches_the_household_at_once_and_the_supplier_owes_the_early_amount()
    {
        var sale = await HandedOver();
        var kartli = sale.Seller;
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 20, 10));
        await GoTo(At(27, 10));
        var problem = await Report(home, wish, ProblemKind.Damaged, 10);
        await OnProblem(kartli.Actor, problem, (work, p) => ProblemFlow.Accept(work, p));
        var order = await OrderOf(wish);
        Assert.Equal((OrderState.Refunded, 13.10m), (order.State, order.Refunded));
        // 3.15 from what the order still holds and 9.95 from Ertad's own balance: never Kartli's other held money, so it never depends on them.
        var refunds = (await PaymentsOf(wish)).Where(p => p.Kind == PaymentKind.Refund).ToList();
        Assert.All(refunds, p => Assert.Equal(PaymentState.Succeeded, p.State));
        Assert.Equal([3.15m, 9.95m], refunds.OrderBy(p => p.Id).Select(p => p.Amount));
        var (held, ertad) = await Book(kartli);
        Assert.Equal((39.30m - 9.95m - 3.15m, -9.95m), (held, ertad));
        await AssertHeldAgrees(kartli);

        // Sun 27, 20:00: the early payout settles with nothing to send (Ertad already paid its 9.95); Kartli owes 9.95.
        await GoTo(At(27, 20, 10));
        var settle = await PayoutOf(kartli, 27);
        Assert.Equal((0m, 0m), (settle.SupplierAmount, settle.ErtadAmount));
        (held, ertad) = await Book(kartli);
        Assert.Equal((26.20m, -9.95m), (held, ertad));
        await AssertHeldAgrees(kartli);
        Assert.Equal(9.95m, (await Look(null, v => AdminViews.Overview(v, Dec(20), Dec(31)))).ErtadOwes);
        Assert.Contains("an open card dispute or early-payout debt", await Why(kartli));
        // Paid early again only once it is covered: the switch stays, the orders of today wait.
        order = await OrderOf(wish);
        Assert.NotNull(order.EarlySettledAt);

        // Mon 28: the two other orders cover the 9.95.
        await GoTo(At(28, 20, 10));
        var payout = await PayoutOf(kartli, 28);
        Assert.Equal((24.88m - 9.95m, 1.32m + 9.95m), (payout.SupplierAmount, payout.ErtadAmount));
        await AssertBalances(payout);
        (held, ertad) = await Book(kartli);
        Assert.Equal((0m, 1.32m), (held, ertad));
        Assert.Null(await Why(kartli));
    }

    [Fact]
    public async Task A_refund_after_an_early_payout_is_paid_at_once_even_when_the_cover_was_refunded_first()
    {
        var sale = await HandedOver();
        var kartli = sale.Seller;
        await GoTo(At(26, 20, 10));
        Assert.Equal(9.95m, (await OrderOf(sale.Buyers[0].Wish)).EarlyAmount);
        // The two orders that covered it are refunded in full in their own report time: the held account keeps only the early order's 3.15.
        await GoTo(At(27, 10));
        foreach (var (home, wish) in sale.Buyers.Skip(1))
            await OnProblem(kartli.Actor, await Report(home, wish, ProblemKind.Damaged, 10), (work, p) => ProblemFlow.Accept(work, p));
        Assert.Equal(3.15m, (await Book(kartli)).Held);
        // The early order's household gets all 13.10 back at once: 3.15 from the held account, 9.95 from Ertad's balance.
        var (first, firstWish) = sale.Buyers[0];
        await OnProblem(kartli.Actor, await Report(first, firstWish, ProblemKind.Damaged, 10), (work, p) => ProblemFlow.Accept(work, p));
        var order = await OrderOf(firstWish);
        Assert.Equal((OrderState.Refunded, 13.10m), (order.State, order.Refunded));
        Assert.All((await PaymentsOf(firstWish)).Where(p => p.Kind == PaymentKind.Refund), p => Assert.Equal(PaymentState.Succeeded, p.State));
        Assert.Equal((0m, -9.95m), await Book(kartli));
        await AssertHeldAgrees(kartli);
        // It settles at the next 20:00 and Kartli owes the 9.95.
        await GoTo(At(27, 20, 10));
        Assert.NotNull((await OrderOf(firstWish)).EarlySettledAt);
        await using var db = Db();
        Assert.Equal(9.95m, (await db.SupplierCharges.AsNoTracking().SingleAsync(c => c.Kind == ChargeKind.EarlySettle)).Amount);
        Assert.Equal((0m, -9.95m), await Book(kartli));
    }

    [Fact]
    public async Task An_early_order_that_settles_in_the_same_payout_does_not_count_against_new_early_lines()
    {
        var sale = await HandedOver();
        var kartli = sale.Seller;
        // Test set-up: the first order was paid early before and its report time ends before tonight's 20:00, so it settles in this payout.
        await using (var db = Db())
        {
            var first = await db.Orders.SingleAsync(o => o.WishId == sale.Buyers[0].Wish.Id);
            (first.EarlyAmount, first.ReportUntil) = (9.95m, At(26, 19));
            await db.SaveChangesAsync();
        }
        await GoTo(At(26, 20, 10));
        Assert.NotNull((await OrderOf(sale.Buyers[0].Wish)).EarlySettledAt);
        // The second is paid early, covered by the third; the first's 9.95 is cleared tonight and no longer counts.
        Assert.Equal(9.95m, (await OrderOf(sale.Buyers[1].Wish)).EarlyAmount);
        Assert.Null((await OrderOf(sale.Buyers[2].Wish)).EarlyAmount);
    }

    [Fact]
    public async Task An_order_not_delivered_yet_is_no_cover_for_an_early_payout()
    {
        await SetRules(r => r with { EarlyMinDone = 0, NewSupplierDeliveries = 0 });
        var kartli = await Supplier("Kartli Fields");
        await SetEarly(kartli, true);
        var sale = await Sold(Way.Door, kartli, 1.31m, true, 10, 10);
        await GoTo(At(26, 18, 10));
        Assert.Equal(HandoverResult.Done, await Handover(kartli, sale.Buyers[0].Wish));
        // The second order is taken but not delivered: it may still be refunded in full, so it covers nothing.
        Assert.Equal(OrderState.Ordered, (await OrderOf(sale.Buyers[1].Wish)).State);
        await GoTo(At(26, 20, 10));
        Assert.Null((await OrderOf(sale.Buyers[0].Wish)).EarlyAmount);
        var id = (await OrderOf(sale.Buyers[0].Wish)).Id;
        var money = await Look(kartli.UserId, v => SupplierViews.Money(v, Dec(20), Dec(31)));
        Assert.Equal("Paid at the normal time: not enough other orders held to cover early payouts.",
            money.Orders.Concat(money.Coming.SelectMany(c => c.Orders)).First(o => o.OrderId == id).EarlyText);
    }

    [Fact]
    public async Task An_open_problem_or_a_card_dispute_keeps_an_order_from_early_payout_and_a_dispute_after_it_is_owed()
    {
        var sale = await HandedOver();
        var kartli = sale.Seller;
        // The first household reports a problem before 20:00: it is not paid early, so the second order is (the first stays held as its cover).
        await GoTo(At(26, 19));
        await Report(sale.Buyers[0].Home, sale.Buyers[0].Wish, ProblemKind.Damaged, 1);
        await GoTo(At(26, 20, 10));
        Assert.Null((await OrderOf(sale.Buyers[0].Wish)).EarlyAmount);
        var paid = await OrderOf(sale.Buyers[1].Wish);
        Assert.Equal(9.95m, paid.EarlyAmount);

        // A card dispute on the order paid early never takes held money: the supplier owes its share as after payout.
        var dispute = await Run(Admin, work => DisputeFlow.Open(work, paid.Id, 13.10m));
        Assert.True(dispute.AfterPayout);
        Assert.Equal(0m, (await OrderOf(sale.Buyers[1].Wish)).Disputed);
        await using var db = Db();
        var charge = await db.SupplierCharges.AsNoTracking().SingleAsync(c => c.CardDisputeId == dispute.Id);
        Assert.Equal((ChargeKind.CardDispute, 13.10m - 0.66m), (charge.Kind, charge.Amount));
    }

    [Fact]
    public async Task Paid_days_are_what_each_payout_sent_and_the_admin_sees_each_payout_of_a_day()
    {
        var sale = await HandedOver();
        var kartli = sale.Seller;
        var firstId = (await OrderOf(sale.Buyers[0].Wish)).Id;
        await GoTo(At(26, 20, 10));
        await GoTo(At(28, 20, 10));

        // Sat 26 sent 9.95, all of it early for the first order; Mon 28 sent the rest 2.30 and the two other payouts (12.44 each).
        var money = await Look(kartli.UserId, v => SupplierViews.Money(v, Dec(20), Dec(31)));
        Assert.Equal([Dec(28), Dec(26)], money.PaidDays.Select(d => d.Day));
        var (mon, sat) = (money.PaidDays[0], money.PaidDays[1]);
        Assert.Equal((2.30m + 24.88m, 0m, 0m, 3), (mon.Total, mon.Early, mon.Covered, mon.Orders.Count));
        Assert.Equal((9.95m, 9.95m, 0m), (sat.Total, sat.Early, sat.Covered));
        Assert.Equal(firstId, Assert.Single(sat.Orders).OrderId);
        Assert.Equal(2.30m + 24.88m + 9.95m, money.PaidOutTotal);

        // A-6: the admin's Payments of one day: its payouts with the split and the early part, and only that day's operations.
        var page = await Look(null, v => AdminViews.PaymentsPage(v, new Ertad.Payments.TestProvider(v.Db), null, 200, Dec(26)));
        Assert.Equal(Dec(26), page.Day!.Day);
        Fixtures.Keep("payments-day", JsonSerializer.Serialize(page, JsonDefaults.Api));
        var line = Assert.Single(page.Day.Payouts);
        Assert.Equal(("Kartli Fields", 9.95m, 0m, 0m, 9.95m), (line.SupplierName, line.Supplier, line.Ertad, line.Returns, line.Early));
        Assert.All(page.Rows, r => Assert.True(Ertad.Domain.Calendar.Day(r.At) == Dec(26) || r.CanRetry));
        Assert.Contains(page.Rows, r => r.Kind == PaymentKind.Payout);
        var monday = (await Look(null, v => AdminViews.PaymentsPage(v, new Ertad.Payments.TestProvider(v.Db), null, 200, Dec(28)))).Day!;
        Assert.Equal((27.18m, 3 * 0.66m + 0.19m, 0m), (monday.Payouts.Single().Supplier, monday.Payouts.Single().Ertad, monday.Payouts.Single().Early));
        Assert.Null((await Look(null, v => AdminViews.PaymentsPage(v, new Ertad.Payments.TestProvider(v.Db), null, 200))).Day);
    }

    [Fact]
    public async Task An_order_handed_over_without_a_code_says_why_it_is_not_paid_early_once_its_20_00_passed()
    {
        await SetRules(r => r with { EarlyMinDone = 0, NewSupplierDeliveries = 0 });
        var kartli = await Supplier("Kartli Fields");
        await SetEarly(kartli, true);
        var sale = await Sold(Way.Door, kartli, 1.31m, true, 10, 10);
        await GoTo(At(26, 18, 10));
        Assert.Equal(HandoverResult.Done, await Handover(kartli, sale.Buyers[0].Wish));
        await OnOrder(kartli.Actor, sale.Buyers[1].Wish, (work, o) => OrderFlow.WithoutCode(work, o));
        var id = (await OrderOf(sale.Buyers[1].Wish)).Id;
        string? Text(Ertad.Contract.SupplierMoney m) => m.Orders.Concat(m.Coming.SelectMany(c => c.Orders)).First(o => o.OrderId == id).EarlyText;

        // The household may still give its code before 20:00; after it, the order is paid at the normal time.
        await GoTo(At(26, 19));
        Assert.Null(Text(await Look(kartli.UserId, v => SupplierViews.Money(v, Dec(20), Dec(31)))));
        await GoTo(At(26, 20, 10));
        Assert.Equal("Paid at the normal time: not confirmed by the household's code.", Text(await Look(kartli.UserId, v => SupplierViews.Money(v, Dec(20), Dec(31)))));
    }

    [Fact]
    public async Task The_test_provider_refunds_only_what_the_held_account_still_holds()
    {
        var sale = await HandedOver();
        var kartli = sale.Seller;
        var take = (await OrderOf(sale.Buyers[0].Wish)).TakeRef!;
        var account = await Account(kartli);
        await using var db = Db();
        db.Now = Clock.Now; // the book orders its ops by time, as the flows write them at the test clock
        var book = new Ertad.Payments.TestProvider(db);
        // Drain the held account down to 5.00 (a payout made outside the flows, for the test only): the take still has 13.10 left, the account 5.00.
        Assert.True((await book.Payout("test:drain", account, new PayoutSplit(39.30m - 5m, 0, []))).Ok);
        var refused = await book.Refund("test:refund:1", take, 6m);
        Assert.Equal((false, "More than is held."), (refused.Ok, refused.Error));
        Assert.True((await book.Refund("test:refund:2", take, 5m)).Ok);
        Assert.Equal(0m, await book.Balance(account));
        // A refund out of Ertad's own balance (M-13.6) never reads the held account.
        Assert.True((await book.Refund("test:refund:3", take, 1m, fromErtad: true)).Ok);
        Assert.Equal(0m, await book.Balance(account));
    }

    [Fact]
    public async Task Early_payout_is_switched_on_only_when_allowed_and_off_at_any_time()
    {
        var kartli = await Supplier("Kartli Fields");
        var why = await Why(kartli);
        Assert.Contains("5 more done orders", why);
        Assert.Contains("the new-supplier limit still counts for you", why);
        var refused = await Refused(ErrorCode.NotPossibleNow, kartli.Actor, async work => await SupplierFlow.SetEarly(work, await work.SupplierRow(kartli.Id), true));
        Assert.StartsWith("Early payout is not available yet: 5 more done orders", refused.Message);
        var money = await Look(kartli.UserId, v => SupplierViews.Money(v, null, null));
        Assert.Equal((false, false), (money.Early.On, money.Early.Allowed));
        Assert.StartsWith("80 % of an order's payout at 20:00 on the day of the household's code", money.Early.Text);

        await SetRules(r => r with { EarlyMinDone = 0, NewSupplierDeliveries = 0 });
        Assert.Null(await Why(kartli));
        await SetRules(r => r with { EarlyMinDone = 1 });
        Assert.StartsWith("1 more done order", await Why(kartli));
        await SetRules(r => r with { EarlyMinDone = 0 });

        // A missed order in 90 days, then an open card-dispute charge, each stop it; off is always possible.
        var sale = await Sold(Way.Door, kartli, 1.31m, true, 10);
        var so = await SupplierOrderOf(sale.Group);
        await Save(new RecordEvent { SupplierId = kartli.Id, SupplierOrderId = so.Id, Kind = RecordKind.Missed, At = Clock.Now });
        Assert.StartsWith("a missed order on", await Why(kartli));
        await using (var db = Db())
        {
            db.RecordEvents.RemoveRange(db.RecordEvents);
            await db.SaveChangesAsync();
        }
        Assert.Null(await Why(kartli));
        await SetEarly(kartli, true);
        Assert.True((await SupplierNow(kartli)).EarlyPayout);
        await Save(new SupplierCharge { SupplierId = kartli.Id, Kind = ChargeKind.CardDispute, Amount = 1.00m });
        Assert.Equal("an open card dispute or early-payout debt", await Why(kartli));
        await SetEarly(kartli, false);
        Assert.False((await SupplierNow(kartli)).EarlyPayout);
        await Refused(ErrorCode.NotPossibleNow, kartli.Actor, async work => await SupplierFlow.SetEarly(work, await work.SupplierRow(kartli.Id), true));
    }
}
