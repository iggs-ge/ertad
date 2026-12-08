using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>One payout per supplier per day at 20:00 (TECHNICAL.md 6.5, P-13). The provider splits the release of the supplier's held account into
/// the supplier's share, Ertad's commission minus Plus returns, and each Plus return to its card: households' money never passes through Ertad's account.</summary>
public static class PayoutFlow
{
    private static readonly ProblemState[] Waiting = [ProblemState.Open, ProblemState.PartOffered, ProblemState.Disputed];

    /// <summary>Orders due at the 20:00 moment t (6.5). A problem, card dispute or refund that ended after t holds the order until the next 20:00,
    /// so a payout made late (the worker catching up) never pays at the moment a problem ends under the label of the 20:00 before it.</summary>
    public static IQueryable<Order> Due(AppDb db, DateTimeOffset t) => db.Orders.Where(o => (o.State == OrderState.Confirmed || o.State == OrderState.NotCollected)
        && o.PayoutId == null && o.PaidOutAt == null && o.ReportUntil <= t
        && !db.Problems.Any(p => p.OrderId == o.Id && (Waiting.Contains(p.State) || p.AnsweredAt > t || p.DecidedAt > t))
        && !db.CardDisputes.Any(d => d.OrderId == o.Id && (d.State == DisputeState.Open || d.DecidedAt > t))
        && !db.Payments.Any(r => r.OrderId == o.Id && r.Kind == PaymentKind.Refund && r.CreatedAt > t)
        && !db.Payments.Any(r => r.OrderId == o.Id && (r.Kind == PaymentKind.Refund || r.Kind == PaymentKind.Move) && r.RetryOf == null
            && !db.Payments.Any(x => (x.Key == r.Key || x.Key.StartsWith(r.Key + "#")) && x.State == PaymentState.Succeeded))
        && o.HeldBy == o.SupplierOrder!.SupplierId);

    /// <summary>The newest 20:00 at or before now: the suppliers with due orders and no payout that day.</summary>
    public static async Task<List<int>> SuppliersDue(AppDb db, DateTimeOffset now)
    {
        var t = Calendar.LastPayoutAt(now);
        var day = Calendar.Day(t);
        return await Due(db, t).Select(o => o.SupplierOrder!.SupplierId).Distinct()
            .Where(s => !db.Payouts.Any(p => p.SupplierId == s && p.Day == day)).OrderBy(s => s).ToListAsync();
    }

    public static async Task Make(Work work, int supplierId)
    {
        var t = Calendar.LastPayoutAt(work.Now);
        var day = Calendar.Day(t);
        if (await work.Db.Payouts.AnyAsync(p => p.SupplierId == supplierId && p.Day == day))
            return;
        var orders = await Due(work.Db, t).Where(o => o.SupplierOrder!.SupplierId == supplierId).Include(o => o.Group).Include(o => o.SupplierOrder!.Bid).OrderBy(o => o.Id).ToListAsync();
        if (orders.Count == 0)
            return;
        var supplier = await work.SupplierRow(supplierId);
        var payout = new Payout { SupplierId = supplierId, Day = day, At = t, Orders = orders.Count };
        work.Db.Add(payout);
        await work.Save();
        // 1. the numbers of each order
        foreach (var o in orders)
        {
            o.Commission = Money.Commission(o.Kept, o.SupplierOrder!.Bid.CommissionPercent, o.Group.MinCommission());
            o.Payout = Money.Payout(o.Kept, o.Commission.Value);
            o.PlusReturn = o.Plus ? await PeriodFlow.PlusReturnOf(work.Db, o, work.RulesOf(o.Group)) : 0;
            o.PayoutId = payout.Id;
            await work.Save();
        }
        // 2. extra-win fees of supplier orders with nothing left to pay out after this payout (P-15)
        foreach (var so in orders.Select(o => o.SupplierOrder!).DistinctBy(so => so.Id))
            await FeeIfDue(work, so, payout.Id);
        // 3. cover what the supplier owes: card disputes first, then fees, each oldest first
        var available = orders.Sum(o => o.Payout!.Value);
        var open = await work.Db.SupplierCharges.Where(c => c.SupplierId == supplierId && c.EndedAt == null && c.Amount > 0 && c.Covered < c.Amount
                && (c.Kind == ChargeKind.CardDispute || c.Kind == ChargeKind.ExtraWinFee))
            .OrderBy(c => c.Kind == ChargeKind.CardDispute ? 0 : 1).ThenBy(c => c.CreatedAt).ThenBy(c => c.Id).ToListAsync();
        var covered = new List<ChargeAmount>();
        foreach (var c in open)
        {
            var part = Math.Min(c.Amount - c.Covered, available);
            if (part <= 0)
                break;
            c.Covered += part;
            available -= part;
            covered.Add(new ChargeAmount(c.Id, part));
        }
        // 4. give back card-dispute shares decided for the supplier, while Ertad's line stays at 0 or more
        var commission = orders.Sum(o => o.Commission!.Value);
        var returns = orders.Sum(o => o.PlusReturn!.Value);
        var ertad = commission - returns + covered.Sum(c => c.Amount);
        var givenBack = new List<ChargeAmount>();
        foreach (var c in await work.Db.SupplierCharges.Where(c => c.SupplierId == supplierId && c.Kind == ChargeKind.DisputeReturned && c.EndedAt == null && c.Covered > c.Amount)
                     .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).ToListAsync())
        {
            var part = Math.Min(c.Covered - c.Amount, ertad);
            if (part <= 0)
                break;
            c.Covered -= part;
            ertad -= part;
            givenBack.Add(new ChargeAmount(c.Id, part));
        }
        // 5. the split
        payout.Covered = covered;
        payout.GivenBack = givenBack;
        payout.SupplierAmount = orders.Sum(o => o.Payout!.Value) - covered.Sum(c => c.Amount) + givenBack.Sum(c => c.Amount);
        payout.ErtadAmount = ertad;
        payout.ReturnsAmount = returns;
        await work.Save();
        work.History($"payout of {Texts.Money(payout.SupplierAmount)} for {Texts.Count(orders.Count, "order")} planned", supplier: supplierId);
        var split = await Split(work.Db, payout.Id);
        var total = split.Supplier + split.Ertad + split.Returns.Sum(r => r.Amount);
        if (total == 0)
        {
            await Done(work, payout);
            return;
        }
        var key = $"payout:{supplierId}:{day:yyyy-MM-dd}";
        var account = supplier.PayoutRef ?? "";
        var row = await work.Payments.Run(PaymentKind.Payout, key, total, p => p.Payout(key, account, split), r => (r.SupplierId, r.PayoutId) = (supplierId, payout.Id));
        if (row.State == PaymentState.Succeeded)
            await Done(work, payout);
    }

    /// <summary>The split of a payout, from its row and its orders.</summary>
    public static async Task<PayoutSplit> Split(AppDb db, int payoutId)
    {
        var payout = await db.Payouts.AsNoTracking().SingleAsync(p => p.Id == payoutId);
        var returns = await db.Orders.Where(o => o.PayoutId == payoutId && o.PlusReturn > 0).OrderBy(o => o.Id).Select(o => new CardReturn(o.TakeRef!, o.PlusReturn!.Value)).ToListAsync();
        return new PayoutSplit(payout.SupplierAmount, payout.ErtadAmount, returns);
    }

    /// <summary>A fee win with nothing left to pay out gets its extra-win fee once, at most its payouts (P-15).</summary>
    public static async Task FeeIfDue(Work work, SupplierOrder so, int? inPayout = null)
    {
        if (await work.Db.SupplierCharges.AnyAsync(c => c.SupplierOrderId == so.Id && c.Kind == ChargeKind.ExtraWinFee))
            return;
        var orders = await work.Db.Orders.Where(o => o.SupplierOrderId == so.Id).ToListAsync();
        if (orders.Any(o => !(o.State is OrderState.PaidOut or OrderState.Refunded or OrderState.Released || o.PaidOutAt is not null || inPayout is not null && o.PayoutId == inPayout)))
            return;
        var group = await work.Db.Groups.SingleAsync(g => g.Id == so.GroupId);
        if (!await BidFlow.IsFeeWin(work.Db, so.SupplierId, group))
            return;
        var fee = Money.ExtraWinFee((group.Rules ?? work.Rules).FreeExtraWinFee, orders.Sum(o => o.Payout ?? 0));
        if (fee <= 0)
            return;
        work.Db.Add(new SupplierCharge { SupplierId = so.SupplierId, Kind = ChargeKind.ExtraWinFee, SupplierOrderId = so.Id, Amount = fee });
        work.History($"extra-win fee of {Texts.Money(fee)}", group: so.GroupId, supplier: so.SupplierId);
        await work.Save();
    }

    /// <summary>The payout succeeded (continuation of 6.3): its orders are paid out.</summary>
    public static async Task Done(Work work, Payout payout)
    {
        if (payout.DoneAt is not null)
            return;
        payout.DoneAt = work.Now;
        var orders = await work.Db.Orders.Include(o => o.Group.Product).Include(o => o.Wish).Include(o => o.SupplierOrder!.Group)
            .Where(o => o.PayoutId == payout.Id).OrderBy(o => o.Id).ToListAsync();
        foreach (var o in orders)
        {
            if (o.State == OrderState.Confirmed)
                o.State = OrderState.PaidOut;
            (o.PaidOutAt, o.EndedAt) = (work.Now, work.Now);
            WishFlow.SetReceived(work, o.Wish);
            work.History($"paid out {Texts.Money(o.Payout!.Value)}", group: o.GroupId, household: o.HouseholdId, order: o.Id, supplier: payout.SupplierId);
            var name = o.Group.Product.Name;
            if (o.PlusReturn > 0)
                await work.Member(o.HouseholdId, NotificationKind.PaidOut, null, $"{name}: {Texts.Money(o.PlusReturn.Value)} back with Plus", n => $"{n} Plus returns",
                    $"{name}: {Texts.Money(o.PlusReturn.Value)} back to your card with Plus", $"/orders/{o.Id}");
        }
        foreach (var given in payout.GivenBack)
            if (await work.Db.SupplierCharges.SingleAsync(c => c.Id == given.ChargeId) is { } charge && charge.Covered <= charge.Amount)
                charge.EndedAt = work.Now;
        await work.Supplier(payout.SupplierId, NotificationKind.SupplierPaid, Calendar.Day(payout.At), "Payout made", n => "Payouts made",
            $"{Texts.Time(payout.At)}: {Texts.Plain(payout.SupplierAmount)} for {Texts.Count(payout.Orders, "order")}"
            + (payout.Covered.Count > 0 ? $", after {Texts.Plain(payout.Covered.Sum(c => c.Amount))} you owed" : "") + ".", "/supplier/money");
        await work.Save();
        foreach (var so in orders.Select(o => o.SupplierOrder!).DistinctBy(s => s.Id))
            await SupplierOrderFlow.FinishIfDone(work, so);
    }
}
