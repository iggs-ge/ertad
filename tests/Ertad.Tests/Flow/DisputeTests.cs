using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Payments;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md 6.6 card disputes (R-9): before payout out of the held account, after payout out of Ertad's balance, repaid by the supplier's share.</summary>
public class DisputeTests(TestDatabase database) : FlowTest(database)
{
    [Fact]
    public async Task A_dispute_before_payout_comes_out_of_the_held_account_and_a_decision_for_the_supplier_pays_it_out()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        await GoTo(At(27, 10));
        var order = await OrderOf(wish);
        var dispute = await Run(Admin, work => DisputeFlow.Open(work, order.Id, 100m));
        Assert.Equal((order.Kept, false), (dispute.Amount, dispute.AfterPayout));
        order = await OrderOf(wish);
        Assert.Equal((OrderState.Refunded, 0m), (order.State, order.Kept));
        var page = await Look(sale.Buyers[0].Home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal(($"Your bank took back {Texts.Price(order.Total)}.", order.Total), (page.Status.Text, page.TakenBack)); // not "Refunded in full: 0.00 ₾."
        await using (var db = Db())
        {
            var account = await db.Suppliers.Where(s => s.Id == sale.Seller.Id).Select(s => s.PayoutRef!).SingleAsync();
            var book = new TestProvider(db);
            Assert.Equal(0m, await book.Balance(account)); // d left the held account; Ertad's balance is not touched
            Assert.Equal(1, await db.TestProviderOps.CountAsync(o => o.Kind == TestOpKind.Answer && o.Ok));
        }
        await using (var db = Db())
            Assert.Single(await db.Notifications.Where(n => n.Kind == NotificationKind.CardDispute && n.UserId == sale.Seller.UserId).ToListAsync());
        await Run(Admin, async work => { await DisputeFlow.Decide(work, dispute.Id, forSupplier: true); return 0; });
        order = await OrderOf(wish);
        Assert.Equal((OrderState.Confirmed, order.Total), (order.State, order.Kept));
        await GoTo(At(28, 20, 1));
        Assert.Equal(OrderState.PaidOut, (await OrderOf(wish)).State);
    }

    [Fact]
    public async Task Two_disputes_in_a_row_before_payout_count_together_and_the_payout_splits_only_what_is_held()
    {
        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        await GoTo(At(27, 10));
        var order = await OrderOf(wish);
        Assert.Equal(15.00m, order.Total);
        var first = await Run(Admin, work => DisputeFlow.Open(work, order.Id, 5m));
        await Run(Admin, async work => { await DisputeFlow.Decide(work, first.Id, forSupplier: false); return 0; });
        var second = await Run(Admin, work => DisputeFlow.Open(work, order.Id, 3m));
        order = await OrderOf(wish);
        Assert.Equal((8m, 7m), (order.Disputed, order.Kept));
        var page = await Look(home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal(("Received. Your bank took back 8.00 ₾.", 8m), (page.Status.Text, page.TakenBack));
        await Run(Admin, async work => { await DisputeFlow.Decide(work, second.Id, forSupplier: true); return 0; });
        order = await OrderOf(wish);
        Assert.Equal((OrderState.Confirmed, 5m, 10m), (order.State, order.Disputed, order.Kept)); // the first dispute stays taken back
        Assert.Equal(5m, (await Look(home.UserId, v => OrderViews.Page(v, order.Id))).TakenBack);
        await GoTo(At(28, 20, 1));
        order = await OrderOf(wish);
        Assert.Equal((OrderState.PaidOut, 10m), (order.State, order.Commission!.Value + order.Payout!.Value));
        var row = Assert.Single((await Look(sale.Seller.UserId, v => SupplierViews.Money(v, null, null))).Orders, r => r.OrderId == order.Id);
        Assert.Equal((5m, row.Payout), (row.Disputes, row.Taken - row.Refunds - row.Disputes - row.Commission)); // the row adds up
        await using var db = Db();
        var account = await db.Suppliers.Where(s => s.Id == sale.Seller.Id).Select(s => s.PayoutRef!).SingleAsync();
        Assert.Equal(0m, await new TestProvider(db).Balance(account)); // the payout took exactly what was held: no "More than is held"
        Assert.Empty(await Payments.Payments.Unpaid(db).ToListAsync());
    }

    [Fact]
    public async Task A_dispute_after_payout_comes_out_of_Ertads_balance_and_the_supplier_owes_its_share()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        await GoTo(At(28, 20, 1));
        var order = await OrderOf(wish);
        Assert.Equal(OrderState.PaidOut, order.State);
        decimal before;
        await using (var db = Db())
            before = await new TestProvider(db).ErtadBalance();
        var dispute = await Run(Admin, work => DisputeFlow.Open(work, order.Id, 5m));
        Assert.Equal((5m, true, 5m - dispute.Commission), (dispute.Amount, dispute.AfterPayout, dispute.Share));
        await using (var db = Db())
        {
            Assert.Equal(before - 5m, await new TestProvider(db).ErtadBalance()); // 6.6: the after-payout exception, Ertad's own balance
            var charge = await db.SupplierCharges.SingleAsync(c => c.CardDisputeId == dispute.Id);
            Assert.Equal((ChargeKind.CardDispute, dispute.Share, 0m), (charge.Kind, charge.Amount, charge.Covered));
        }
        await Assert.ThrowsAsync<DomainException>(() => Run(Admin, work => DisputeFlow.Open(work, order.Id, 1m))); // one open dispute per order
        await Run(Admin, async work => { await DisputeFlow.Decide(work, dispute.Id, forSupplier: true); return 0; });
        await using (var db = Db())
        {
            Assert.Equal(before, await new TestProvider(db).ErtadBalance());
            Assert.NotNull((await db.SupplierCharges.SingleAsync(c => c.CardDisputeId == dispute.Id)).EndedAt);
        }
    }

    [Fact]
    public async Task After_payout_a_second_dispute_takes_back_only_what_the_earlier_ones_left()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        await GoTo(At(28, 20, 1));
        var order = await OrderOf(wish);
        Assert.Equal(OrderState.PaidOut, order.State);
        var first = await Run(Admin, work => DisputeFlow.Open(work, order.Id, 5m));
        await Run(Admin, async work => { await DisputeFlow.Decide(work, first.Id, forSupplier: false); return 0; });
        var second = await Run(Admin, work => DisputeFlow.Open(work, order.Id, 6m));
        await Run(Admin, async work => { await DisputeFlow.Decide(work, second.Id, forSupplier: true); return 0; }); // its 6.00 came back
        var third = await Run(Admin, work => DisputeFlow.Open(work, order.Id, 100m));
        Assert.Equal((5m, 6m, order.Total - 5m), (first.Amount, second.Amount, third.Amount));
        await Run(Admin, async work => { await DisputeFlow.Decide(work, third.Id, forSupplier: false); return 0; });
        await Assert.ThrowsAsync<DomainException>(() => Run(Admin, work => DisputeFlow.Open(work, order.Id, 1m))); // all of it was taken back
        await using var db = Db();
        Assert.Equal(3, await db.SupplierCharges.CountAsync(c => c.Kind == ChargeKind.CardDispute && c.SupplierOrderId == order.SupplierOrderId));
        // taken back in full: the commission given back is the commission earned, and the shares add up to the payout
        Assert.Equal(order.Commission, first.Commission + third.Commission);
        Assert.Equal(order.Kept - order.Commission, first.Share + third.Share);
    }
}
