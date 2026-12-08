using Ertad.Data;
using Ertad.Flow;
using Ertad.Payments;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Money paths of the review of 2026-12-07: refunds after a card dispute, a debt paid on a second try, a retried release, a lost take answer,
/// the payout netting of a card-dispute share, and the nightly reconciliation (TECHNICAL.md 6.3 to 6.7).</summary>
public class MoneyPathTests(TestDatabase database) : FlowTest(database)
{
    private Task<CardDispute> Dispute(int orderId, decimal asked) => Run(Admin, work => DisputeFlow.Open(work, orderId, asked));
    private Task Decide(int disputeId, bool forSupplier) => Run(Admin, work => DisputeFlow.Decide(work, disputeId, forSupplier));

    [Fact]
    public async Task A_refund_after_a_card_dispute_gives_back_only_what_is_kept_and_succeeds()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        var order = await OrderOf(wish);
        Assert.Equal(15.00m, order.Total);
        var dispute = await Dispute(order.Id, 5m);
        await GoTo(At(27, 12, 1)); // not handed over: Not delivered, all refunded
        order = await OrderOf(wish);
        Assert.Equal((OrderState.Refunded, 10.00m, 5m, 0m), (order.State, order.Refunded, order.Disputed, order.Kept));
        var refund = Assert.Single(await PaymentsOf(wish), p => p.Kind == PaymentKind.Refund);
        Assert.Equal((10.00m, PaymentState.Succeeded), (refund.Amount, refund.State)); // the provider counts the dispute: 15.00 would be "More than is held"
        await Decide(dispute.Id, forSupplier: true); // the bank gives the 5.00 back to the take; the goods never came, so the household gets it
        order = await OrderOf(wish);
        Assert.Equal((OrderState.Refunded, 15.00m, 0m), (order.State, order.Refunded, order.Kept));
        Assert.All((await PaymentsOf(wish)).Where(p => p.Kind == PaymentKind.Refund), p => Assert.Equal(PaymentState.Succeeded, p.State));
        await using var db = Db();
        var account = await db.Suppliers.Where(s => s.Id == sale.Seller.Id).Select(s => s.PayoutRef!).SingleAsync();
        Assert.Equal(0m, await new TestProvider(db).Balance(account));
    }

    [Fact]
    public async Task A_problem_cannot_be_reported_while_a_card_dispute_is_open()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        var order = await OrderOf(wish);
        await Dispute(order.Id, 5m);
        Assert.False((await Look(home.UserId, v => OrderViews.Page(v, order.Id))).CanReport);
        await Assert.ThrowsAsync<DomainException>(() => Report(home, wish, ProblemKind.Damaged, 10));
    }

    [Fact]
    public async Task A_whole_dispute_before_delivery_decided_for_the_supplier_puts_the_order_back_to_be_delivered_and_paid_out()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        var order = await OrderOf(wish);
        var dispute = await Dispute(order.Id, order.Total);
        Assert.Equal(OrderState.Refunded, (await OrderOf(wish)).State);
        await Decide(dispute.Id, forSupplier: true);
        order = await OrderOf(wish);
        Assert.Equal((OrderState.Ordered, order.Total, null), (order.State, order.Kept, order.ConfirmedAt));
        Assert.Equal(WishState.Ordered, (await Now(wish)).State);
        await GoTo(At(26, 18));
        Assert.Equal(HandoverResult.Done, await Handover(sale.Seller, wish));
        await GoTo(At(28, 20, 1));
        Assert.Equal(OrderState.PaidOut, (await OrderOf(wish)).State);
    }

    [Fact]
    public async Task A_debt_can_be_paid_again_after_the_card_was_refused()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        await GoTo(At(28, 20, 1));
        var dispute = await Dispute((await OrderOf(wish)).Id, 5m);
        int chargeId;
        await using (var db = Db())
            chargeId = await db.SupplierCharges.Where(c => c.CardDisputeId == dispute.Id).Select(c => c.Id).SingleAsync();
        Task PayDebt() => Run(sale.Seller.Actor, async work =>
        {
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.Debt, "/supplier/money", supplierId: sale.Seller.Id, amount: dispute.Share);
            checkout.ChargeId = chargeId;
            await CheckoutFlow.Approved(work, checkout, false);
        });
        Fail.Charges = 1;
        await PayDebt();
        await using (var db = Db())
            Assert.Equal(0m, (await db.SupplierCharges.SingleAsync(c => c.Id == chargeId)).Covered);
        await PayDebt();
        await using (var db = Db())
        {
            Assert.Equal(dispute.Share, (await db.SupplierCharges.SingleAsync(c => c.Id == chargeId)).Covered);
            Assert.Equal(2, await db.Payments.CountAsync(p => p.ChargeId == chargeId && p.Kind == PaymentKind.Charge));
        }
    }

    [Fact]
    public async Task A_debt_checkout_approved_after_the_bank_decided_for_the_supplier_charges_nothing()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        await GoTo(At(28, 20, 1));
        var dispute = await Dispute((await OrderOf(wish)).Id, 5m);
        int chargeId;
        await using (var db = Db())
            chargeId = await db.SupplierCharges.Where(c => c.CardDisputeId == dispute.Id).Select(c => c.Id).SingleAsync();
        var checkout = await Run(sale.Seller.Actor, async work =>
        {
            var c = await CheckoutFlow.Start(work, CheckoutPurpose.Debt, "/supplier/money", supplierId: sale.Seller.Id, amount: dispute.Share);
            c.ChargeId = chargeId;
            await work.Save();
            return c.Id;
        });
        await Decide(dispute.Id, forSupplier: true); // while the checkout is open
        await Run(sale.Seller.Actor, async work => await CheckoutFlow.Approved(work, await work.Db.Checkouts.SingleAsync(c => c.Id == checkout), false));
        await using (var db = Db())
        {
            Assert.Equal(0m, (await db.SupplierCharges.SingleAsync(c => c.Id == chargeId)).Covered);
            Assert.False(await db.Payments.AnyAsync(p => p.ChargeId == chargeId && p.Kind == PaymentKind.Charge));
        }
    }

    [Fact]
    public async Task A_retried_release_lets_go_of_the_hold_it_was_made_for_not_the_new_one()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Seller R");
        var home = await Household();
        var wish = await Wish(home, product, 10);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(20, 21));
        Assert.Equal([null], await Pay(home, (wish, 10, Way.Door)));
        var first = (await OrderOf(wish)).HoldRef!;
        Fail.Releases = 1;
        await SayNo(home, wish);
        Assert.Equal([null], await Pay(home, (wish, 10, Way.Door)));
        var second = (await OrderOf(wish)).HoldRef!;
        Assert.NotEqual(first, second);
        await GoTo(At(20, 21, 30)); // the release is tried again after 15 min
        await using (var db = Db())
        {
            var release = await db.TestProviderOps.SingleAsync(o => o.Kind == TestOpKind.Release && o.Ok);
            Assert.Equal(first, release.ParentRef);
        }
        await GoTo(At(21, 21));
        var order = await OrderOf(wish);
        Assert.Equal((OrderState.Ordered, 15.00m), (order.State, order.Total));
    }

    [Fact]
    public async Task A_release_whose_tries_are_used_up_is_tried_again_by_the_night_and_its_case_closes()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Seller R");
        var home = await Household();
        var wish = await Wish(home, product, 10);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(20, 21));
        Assert.Equal([null], await Pay(home, (wish, 10, Way.Door)));
        var hold = (await OrderOf(wish)).HoldRef!;
        Fail.Releases = 4;
        await SayNo(home, wish);
        await GoTo(At(22, 2)); // the first call and the tries after 15 min, 2 h and 24 h all failed
        Assert.Contains(await Look(Admin.UserId, AdminViews.Cases), x => x.Kind == CaseKind.FailedPayment);
        await GoTo(At(22, 3, 1)); // reconciliation: the hold is let go through its own chain, not as an orphan
        await using (var db = Db())
        {
            var release = await db.TestProviderOps.SingleAsync(o => o.Kind == TestOpKind.Release && o.Ok);
            Assert.Equal(hold, release.ParentRef);
            Assert.DoesNotContain("orphan", release.Key);
        }
        Assert.DoesNotContain(await Look(Admin.UserId, AdminViews.Cases), x => x.Kind == CaseKind.FailedPayment);
    }

    [Fact]
    public async Task An_order_ready_for_pickup_is_in_the_coming_payouts()
    {
        var sale = await Sold(Way.Pickup);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 9));
        await OnOrder(sale.Seller.Actor, wish, OrderFlow.Ready);
        var order = await OrderOf(wish);
        Assert.Equal(OrderState.ReadyForPickup, order.State);
        var money = await Look(sale.Seller.UserId, v => SupplierViews.Money(v, null, null));
        var coming = Assert.Single(money.Coming, c => c.Orders.Any(r => r.OrderId == order.Id));
        Assert.Null(coming.At);
        Assert.Equal(money.Totals.Waiting, money.Coming.Sum(c => c.Amount));
        Assert.True(money.Totals.Waiting > 0);
    }

    [Fact]
    public async Task An_order_whose_problem_ends_after_20_00_is_paid_at_the_next_20_00_not_at_once()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        var problem = await Report(home, wish, ProblemKind.Missing, 3);
        await OnProblem(sale.Seller.Actor, problem, (work, p) => ProblemFlow.Dispute(work, p, "All was there."));
        await GoTo(At(29, 13));
        await OnProblem(Admin, problem, (work, p) => ProblemFlow.Decide(work, p, 1, "One kilo was missing."));
        await GoTo(At(29, 13, 10));
        Assert.Equal(OrderState.Confirmed, (await OrderOf(wish)).State); // not paid under the label of Mon 28 Dec, 20:00
        await GoTo(At(29, 20, 1));
        var order = await OrderOf(wish);
        Assert.Equal(OrderState.PaidOut, order.State);
        await using var db = Db();
        Assert.Equal(At(29, 20), (await db.Payouts.SingleAsync(p => p.Id == order.PayoutId)).At);
    }

    [Fact]
    public async Task A_take_whose_answer_was_lost_counts_as_taken()
    {
        Fail.LoseNextTake = true;
        var sale = await Sold(Way.Door);
        var order = await OrderOf(sale.Buyers[0].Wish);
        Assert.Equal(OrderState.Ordered, order.State);
        Assert.NotNull(order.TakeRef);
    }

    [Fact]
    public async Task A_dispute_share_after_payout_is_covered_by_the_next_payout_and_given_back_after_a_decision_for_the_supplier()
    {
        var sales = await Sales(3, Way.Door);
        var (a, b, c) = (sales[0].Buyers[0].Wish, sales[1].Buyers[0].Wish, sales[2].Buyers[0].Wish);
        var seller = sales[0].Seller;
        await GoTo(At(26, 18));
        await Handover(seller, a);
        await GoTo(At(27, 10));
        await Handover(seller, b); // late, but in time: report time to Tue 29, 10:00
        await OnOrder(seller.Actor, c, (work, o) => OrderFlow.WithoutCode(work, o)); // confirmed by time on Tue 29, 10:00: paid out on Thu 31
        await GoTo(At(28, 20, 1));
        Assert.Equal(OrderState.PaidOut, (await OrderOf(a)).State);
        string account;
        decimal ertadBefore;
        await using (var db = Db())
        {
            account = await db.Suppliers.Where(s => s.Id == seller.Id).Select(s => s.PayoutRef!).SingleAsync();
            ertadBefore = await new TestProvider(db).ErtadBalance();
        }
        var dispute = await Dispute((await OrderOf(a)).Id, 5m);
        Assert.True(dispute.AfterPayout);
        await GoTo(At(29, 20, 1));
        var orderB = await OrderOf(b);
        Assert.Equal(OrderState.PaidOut, orderB.State);
        await using (var db = Db())
        {
            var payout = await db.Payouts.SingleAsync(p => p.Id == orderB.PayoutId);
            Assert.Equal(dispute.Share, Assert.Single(payout.Covered).Amount);
            Assert.Equal(orderB.Payout!.Value - dispute.Share, payout.SupplierAmount);
            Assert.Equal(orderB.Commission!.Value + dispute.Share, payout.ErtadAmount);
            var book = new TestProvider(db);
            Assert.Equal(ertadBefore - 5m + payout.ErtadAmount, await book.ErtadBalance());
            Assert.Equal(15.00m, await book.Balance(account)); // only order c is still held
        }
        await Decide(dispute.Id, forSupplier: true);
        await GoTo(At(31, 20, 1));
        var orderC = await OrderOf(c);
        Assert.Equal(OrderState.PaidOut, orderC.State);
        await using (var db = Db())
        {
            var payout = await db.Payouts.SingleAsync(p => p.Id == orderC.PayoutId);
            var given = Math.Min(dispute.Share, orderC.Commission!.Value);
            Assert.Equal(given, Assert.Single(payout.GivenBack).Amount);
            Assert.Equal(orderC.Payout!.Value + given, payout.SupplierAmount);
            Assert.Equal(orderC.Commission!.Value - given, payout.ErtadAmount);
            Assert.True(payout.ErtadAmount >= 0);
            Assert.Equal(0m, await new TestProvider(db).Balance(account));
        }
    }

    [Fact]
    public async Task Reconciliation_lets_go_of_a_hold_no_order_owns_and_makes_one_case_of_an_unknown_key()
    {
        var home = await Household();
        string holdRef = "";
        await Run(Admin, async work =>
        {
            var card = (await work.Household(home.Id)).CardRef!;
            holdRef = (await work.Payments.Provider.Hold("stray:1", card, 5m)).Ref!;
        });
        await GoTo(At(14, 3, 1));
        await using (var db = Db())
        {
            var release = await db.TestProviderOps.SingleAsync(o => o.Kind == TestOpKind.Release);
            Assert.Equal((holdRef, 5m, true, $"release:orphan:{holdRef}"), (release.ParentRef, release.Amount, release.Ok, release.Key));
            Assert.Equal("stray:1", Assert.Single(await db.ReconcileMismatches.ToListAsync()).Key);
        }
        var cases = await Look(Admin.UserId, AdminViews.Cases);
        var mismatch = Assert.Single(cases, x => x.Kind == CaseKind.Mismatch);
        await Run(Admin, work => Reconcile.Done(work, mismatch.Id));
        await GoTo(At(15, 3, 1)); // a second night changes nothing
        await using (var db = Db())
        {
            Assert.Equal(1, await db.TestProviderOps.CountAsync(o => o.Kind == TestOpKind.Release));
            Assert.Single(await db.ReconcileMismatches.ToListAsync());
        }
        Assert.DoesNotContain(await Look(Admin.UserId, AdminViews.Cases), x => x.Kind == CaseKind.Mismatch);
    }
}
