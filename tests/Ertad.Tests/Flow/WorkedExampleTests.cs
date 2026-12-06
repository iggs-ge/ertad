using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Product chapter 6, step by step, through the flows and the worker.</summary>
public class WorkedExampleTests(TestDatabase database) : FlowTest(database)
{
    private Product _potatoes = null!;
    private Home _nino = null!, _keti = null!, _no = null!, _silent = null!;
    private readonly List<Home> _askers = [];
    private Seller _kartli = null!, _mountain = null!, _valley = null!;
    private readonly Dictionary<Home, Wish> _wishes = [];
    private Group _group = null!;

    /// <summary>Up to the end of the auction: Sunday 20, 20:02.</summary>
    private async Task AuctionAsync()
    {
        _potatoes = await Product();
        await ShopPrice(_potatoes, 1.80m);
        _kartli = await Supplier("Kartli Fields");
        _mountain = await Supplier("Mountain Root", pro: true);
        _valley = await Supplier("Valley Harvest");

        _nino = await Household("Nino Lomidze");
        await Run(_nino.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(_nino.Id)));
        await Run(_nino.Actor, async work => await SubscriptionFlow.Create(work, await work.Household(_nino.Id), "Weekly", null, Rhythm.Weekly, true,
            [new Ertad.Contract.ItemInput(_potatoes.Id, 10, 1.60m, true)]));

        // 9 households buy automatically (78 kg): the middle highest price is 1.60, the largest 1.70.
        foreach (var (amount, max) in new[] { (10m, 1.70m), (10m, 1.65m), (9m, 1.60m), (8m, 1.50m), (8m, 1.45m), (8m, 1.40m), (8m, 1.35m), (7m, 1.31m) })
        {
            var home = await Household();
            _wishes[home] = await Wish(home, _potatoes, amount, max, auto: true);
        }
        // 4 households ask (32 kg); Keti joins later with 10 kg.
        foreach (var amount in new[] { 8m, 10m, 7m, 7m })
        {
            var home = await Household();
            _askers.Add(home);
            _wishes[home] = await Wish(home, _potatoes, amount);
        }
        (_no, _silent) = (_askers[0], _askers[1]);

        await GoTo(At(13, 20));
        _group = await GroupOf(_potatoes);
        _wishes[_nino] = await Run(_nino.Actor, async work => await work.Db.Wishes.SingleAsync(w => w.HouseholdId == _nino.Id && w.ProductId == _potatoes.Id && w.GroupId == _group.Id));
        Assert.Equal(GroupState.Open, (await Now(_group)).State);

        await GoTo(At(18, 20));
        _group = await Now(_group);
        Assert.Equal(GroupState.Auction, _group.State);
        Assert.Equal(1.60m, _group.Ceiling);
        Assert.Equal(5m, _group.CommissionPercent);

        await GoTo(At(18, 20, 30));
        await Bid(_mountain, _group, 1.45m, new PriceStep(160, 1.35m));
        await GoTo(At(19, 10));
        var tooHigh = await Assert.ThrowsAsync<DomainException>(() => Bid(_kartli, _group, 1.44m));
        Assert.Equal(ErrorCode.BidTooHigh, tooHigh.Code);
        await Bid(_kartli, _group, 1.40m);
        await GoTo(At(19, 12));
        _keti = await Household("Keti Abuladze");
        _askers.Add(_keti);
        _wishes[_keti] = await Join(_keti, _group, 10);
        await GoTo(At(19, 18));
        await Bid(_valley, _group, 1.36m);
        await GoTo(At(20, 19));
        var lowered = await Bid(_mountain, _group, 1.33m, new PriceStep(160, 1.35m));
        Assert.Empty(lowered.Steps); // 1.35 is not below 1.33
        await GoTo(At(20, 19, 57));
        await Bid(_kartli, _group, 1.31m);
        Assert.Equal(At(20, 20, 2), (await Now(_group)).EndsAt);

        await GoTo(At(20, 20, 2));
        _group = await Now(_group);
        Assert.Equal(GroupState.Answering, _group.State);
        Assert.Equal(120m, _group.QuantityAtEnd);
        Assert.Equal(1.31m, _group.Price);
        Assert.Equal(_kartli.Id, _group.WinningBid!.SupplierId);
        Assert.Equal(5m, _group.WinningBid.CommissionPercent); // Free: no reduction
    }

    [Fact]
    public async Task Product_chapter_6_from_the_first_wish_to_the_payout()
    {
        await AuctionAsync();
        await using (var db = Db())
        {
            var wishes = await db.Wishes.Where(w => w.GroupId == _group.Id).ToListAsync();
            Assert.Equal(9, wishes.Count(w => w.State == WishState.Yes));
            Assert.Equal(78m, wishes.Where(w => w.State == WishState.Yes).Sum(w => w.Amount));
            Assert.Equal(5, wishes.Count(w => w.State == WishState.Asked));
            Assert.Equal(42m, wishes.Where(w => w.State == WishState.Asked).Sum(w => w.Amount));
        }
        var nino = await OrderOf(_wishes[_nino]);
        Assert.Equal((OrderState.Held, 13.10m), (nino.State, nino.Total));

        await GoTo(At(21, 10));
        foreach (var home in _askers.Where(h => h != _no && h != _silent))
            Assert.All(await Pay(home, (_wishes[home], (await Now(_wishes[home])).Amount!.Value, Way.Pickup)), Assert.Null);
        await SayNo(_no, _wishes[_no]);

        await GoTo(At(21, 20, 2));
        await using (var db = Db())
        {
            var orders = await db.Orders.Where(o => o.GroupId == _group.Id && o.State == OrderState.Ordered).ToListAsync();
            Assert.Equal(12, orders.Count);
            Assert.Equal(102m, orders.Sum(o => o.Amount));
            Assert.Equal(133.62m, await db.Payments.Where(p => p.Kind == PaymentKind.Take && p.State == PaymentState.Succeeded).SumAsync(p => p.Amount));
            Assert.Equal(At(22, 8, 2), (await db.SupplierOrders.SingleAsync(s => s.GroupId == _group.Id)).AcceptUntil);
        }

        await GoTo(At(21, 21));
        await Accept(_kartli, _group);
        Assert.Equal(SupplierOrderState.Accepted, (await SupplierOrderOf(_group)).State);

        await GoTo(At(26, 18, 10));
        Assert.Equal(HandoverResult.Done, await Handover(_kartli, _wishes[_nino]));
        Assert.Equal(OrderState.Confirmed, (await OrderOf(_wishes[_nino])).State);

        await GoTo(At(27, 10));
        var problem = await Report(_nino, _wishes[_nino], ProblemKind.Damaged, 2);
        await OnProblem(_kartli.Actor, problem, (work, p) => ProblemFlow.Accept(work, p));
        Assert.Equal(2.62m, (await OrderOf(_wishes[_nino])).Refunded);

        await GoTo(At(28, 18, 10));
        nino = await OrderOf(_wishes[_nino]);
        Assert.Equal(OrderState.PaidOut, nino.State);
        Assert.Equal((0.52m, 9.96m, 0.26m), (nino.Commission, nino.Payout, nino.PlusReturn));
        await using (var db = Db())
        {
            var payments = await db.Payments.Where(p => p.OrderId == nino.Id).ToListAsync();
            Assert.Equal(9.96m, payments.Single(p => p.Kind == PaymentKind.Payout).Amount);
            Assert.Equal(0.26m, payments.Single(p => p.Kind == PaymentKind.PlusReturn).Amount);
            var view = await View.LoadAsync(db, Clock.Now, false, _nino.UserId);
            var rows = await Savings.Rows(view, _nino.Id);
            Assert.Equal(3.92m, rows.Single(r => r.Kind == Ertad.Contract.SavingsKind.Order).Saved);
            Assert.Equal(0.26m, rows.Single(r => r.Kind == Ertad.Contract.SavingsKind.PlusReturn).Saved);
            Assert.Equal(-4.00m, rows.Single(r => r.Kind == Ertad.Contract.SavingsKind.PlusFee).Saved);
        }
    }

    [Fact]
    public async Task The_winner_does_not_accept_the_next_bids_are_offered_then_all_is_refunded()
    {
        await AuctionAsync();
        await GoTo(At(21, 10));
        foreach (var home in _askers.Where(h => h != _no && h != _silent))
            await Pay(home, (_wishes[home], (await Now(_wishes[home])).Amount!.Value, Way.Pickup));
        await GoTo(At(22, 8, 2));
        var bids = await BidsOf(_group);
        var mountain = bids.Single(b => b.SupplierId == _mountain.Id);
        Assert.Equal((BidState.Offered, At(22, 14, 2)), (mountain.State, mountain.OfferUntil));

        await GoTo(At(22, 14, 2));
        bids = await BidsOf(_group);
        Assert.Equal(BidState.Declined, bids.Single(b => b.SupplierId == _mountain.Id).State);
        Assert.Equal((BidState.Offered, At(22, 20, 2)), (bids.Single(b => b.SupplierId == _valley.Id).State, bids.Single(b => b.SupplierId == _valley.Id).OfferUntil));

        await GoTo(At(22, 20, 2));
        Assert.Equal(SupplierOrderState.Cancelled, (await SupplierOrderOf(_group)).State);
        Assert.Equal(GroupState.Stopped, (await Now(_group)).State);
        await using var db = Db();
        Assert.All(await db.Orders.Where(o => o.GroupId == _group.Id && o.TakenAt != null).ToListAsync(), o => Assert.Equal((OrderState.Refunded, o.Total), (o.State, o.Refunded)));
        Assert.Equal(RecordKind.Missed, (await db.RecordEvents.SingleAsync(r => r.SupplierId == _kartli.Id)).Kind);
    }

    [Fact]
    public async Task A_takeover_tells_the_members_and_the_new_supplier_delivers()
    {
        await AuctionAsync();
        await GoTo(At(21, 10));
        foreach (var home in _askers.Where(h => h != _no && h != _silent))
            await Pay(home, (_wishes[home], (await Now(_wishes[home])).Amount!.Value, Way.Pickup));
        await GoTo(At(22, 8));
        await Decline(_kartli, _group);
        await Accept(_mountain, _group);
        var so = await SupplierOrderOf(_group);
        Assert.Equal((SupplierOrderState.Accepted, _mountain.Id, 1.31m), (so.State, so.SupplierId, so.Price));
        await using var db = Db();
        Assert.True(await db.Notifications.AnyAsync(n => n.HouseholdId == _nino.Id && n.Kind == NotificationKind.SupplierChanged));
        Assert.Equal(RecordKind.Missed, (await db.RecordEvents.SingleAsync(r => r.SupplierId == _kartli.Id)).Kind);
        // The old winner cannot accept any more.
        await Assert.ThrowsAsync<DomainException>(() => Accept(_kartli, _group));
    }
}
