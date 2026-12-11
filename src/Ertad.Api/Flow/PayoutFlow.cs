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

    /// <summary>8.15 settle due: a Refunded order paid early whose refund took the early-paid money from the supplier's other held money (P-22), its refunds done by t.</summary>
    public static IQueryable<Order> SettleDue(AppDb db, DateTimeOffset t) => db.Orders.Where(o => o.State == OrderState.Refunded && o.EarlyAmount != null && o.EarlySettledAt == null
        && !db.Payments.Any(r => r.OrderId == o.Id && r.Kind == PaymentKind.Refund && r.CreatedAt > t)
        && !db.Payments.Any(r => r.OrderId == o.Id && r.Kind == PaymentKind.Refund && r.RetryOf == null
            && !db.Payments.Any(x => (x.Key == r.Key || x.Key.StartsWith(r.Key + "#")) && x.State == PaymentState.Succeeded)));

    /// <summary>Orders confirmed by a code on the day of t, before t, that early payout may pay at t (8.15), without the supplier's own conditions or the cover rule.</summary>
    private static IQueryable<Order> EarlyCandidates(AppDb db, DateTimeOffset t)
    {
        var from = Calendar.StartOf(Calendar.Day(t));
        return db.Orders.Where(o => o.State == OrderState.Confirmed && (o.ConfirmedBy == ConfirmedBy.Code || o.ConfirmedBy == ConfirmedBy.Captain)
            && o.ConfirmedAt >= from && o.ConfirmedAt < t && o.EarlyAmount == null && o.PayoutId == null && o.PaidOutAt == null
            && o.HeldBy == o.SupplierOrder!.SupplierId && db.Suppliers.Any(s => s.Id == o.HeldBy && s.EarlyPayout)
            && !db.Categories.Any(c => c.Key == o.Group.Product.Category && c.Kind == CategoryKind.Service)
            && !db.Problems.Any(p => p.OrderId == o.Id && Waiting.Contains(p.State))
            && !db.CardDisputes.Any(d => d.OrderId == o.Id && d.State == DisputeState.Open));
    }

    /// <summary>When a supplier's held money is settled: the first 20:00 at or after the report time; a captain order not handed on yet: after its hand-on time and report time.</summary>
    private static DateTimeOffset? SettleBound(DateTimeOffset? reportUntil, DateTimeOffset? handOnUntil, Rules rules) =>
        reportUntil ?? (handOnUntil is { } on ? Calendar.In(on, rules.ReportHours) : null);

    /// <summary>The early lines a payout at t gives the supplier (8.15, P-22): each order of EarlyCandidates that is not a new payer's, with E = 80 % of its payout
    /// as it stands, in order of id, as long as the cover rule holds. <paramref name="noCover"/> gets the orders that fail only the cover rule.</summary>
    public static async Task<List<(Order Order, decimal Amount)>> Early(AppDb db, Supplier supplier, DateTimeOffset t, Rules rules, List<int>? noCover = null)
    {
        var lines = new List<(Order Order, decimal Amount)>();
        if (!supplier.EarlyPayout || await SupplierFlow.EarlyWhy(db, supplier, rules, t) is not null)
            return lines;
        var candidates = await EarlyCandidates(db, t).Where(o => o.HeldBy == supplier.Id).Include(o => o.Group).Include(o => o.SupplierOrder!.Bid).OrderBy(o => o.Id).ToListAsync();
        if (candidates.Count == 0)
            return lines;
        var due = await Due(db, t).Where(o => o.HeldBy == supplier.Id).Select(o => o.Id).ToListAsync();
        // Held money of the supplier: its taken orders not paid out (early or not), with what they still keep and when they settle.
        var held = (await db.Orders.Where(o => o.HeldBy == supplier.Id && o.TakenAt != null && o.PayoutId == null && o.PaidOutAt == null
                && o.State != OrderState.Refunded && o.State != OrderState.Released && o.State != OrderState.PaidOut)
            .Select(o => new { o.Id, Kept = o.Total - o.Refunded - o.Disputed, o.ReportUntil, o.HandOnUntil, o.EarlyAmount }).ToListAsync())
            .Select(o => (o.Id, o.Kept, Bound: SettleBound(o.ReportUntil, o.HandOnUntil, rules), o.EarlyAmount)).ToList();
        // Early-paid money still in its report time: of those orders, and of Refunded ones not settled yet (they settle at the next 20:00).
        // Early orders due at t settle in this same payout (step 1), so their E is no longer outstanding.
        var early = held.Where(o => o.EarlyAmount is not null && !due.Contains(o.Id)).ToDictionary(o => o.Id, o => (Amount: o.EarlyAmount!.Value, o.Bound));
        foreach (var o in await db.Orders.Where(o => o.HeldBy == supplier.Id && o.State == OrderState.Refunded && o.EarlyAmount != null && o.EarlySettledAt == null)
                     .Select(o => new { o.Id, o.EarlyAmount }).ToListAsync())
            early[o.Id] = (o.EarlyAmount!.Value, t);
        foreach (var o in candidates)
        {
            if (o.PayerId is { } payer && await db.Orders.CountAsync(x => x.PayerId == payer && x.ConfirmedBy == ConfirmedBy.Code && x.ConfirmedAt < o.ConfirmedAt
                    && !db.CardDisputes.Any(d => d.OrderId == x.Id)) < rules.NewPayerConfirmed)
                continue; // a new payer's order (M-12, Y-9 e)
            var kept = o.Kept;
            var amount = Money.EarlyAmount(Money.Payout(kept, Money.Commission(kept, o.SupplierOrder!.Bid.CommissionPercent, o.Group.MinCommission())), rules.EarlyPayoutPercent);
            if (amount <= 0)
                continue;
            // The cover rule: the money of its other orders that stays held until the last early order settles is at least all early-paid money still in its report time.
            // Only orders with a settle bound count: one not delivered yet (no report time) can still be refunded in full, or move, before then.
            var bounds = early.Values.Select(e => e.Bound).Append(SettleBound(o.ReportUntil, o.HandOnUntil, rules)).OfType<DateTimeOffset>().ToList();
            var last = bounds.Count == 0 ? t : bounds.Max();
            var cover = held.Where(h => h.Id != o.Id && !early.ContainsKey(h.Id) && !due.Contains(h.Id)
                && h.Bound is { } bound && Calendar.PayoutAt(bound) >= Calendar.PayoutAt(last)).Sum(h => h.Kept);
            if (cover < early.Values.Sum(e => e.Amount) + amount)
            {
                noCover?.Add(o.Id);
                continue;
            }
            early[o.Id] = (amount, SettleBound(o.ReportUntil, o.HandOnUntil, rules));
            lines.Add((o, amount));
        }
        return lines;
    }

    /// <summary>The newest 20:00 at or before now: the suppliers with due, early due or settle due orders and no payout that day.</summary>
    public static async Task<List<int>> SuppliersDue(AppDb db, DateTimeOffset now)
    {
        var t = Calendar.LastPayoutAt(now);
        var day = Calendar.Day(t);
        return await Due(db, t).Select(o => o.SupplierOrder!.SupplierId)
            .Union(EarlyCandidates(db, t).Select(o => o.SupplierOrder!.SupplierId))
            .Union(SettleDue(db, t).Select(o => o.HeldBy!.Value)).Distinct()
            .Where(s => !db.Payouts.Any(p => p.SupplierId == s && p.Day == day)).OrderBy(s => s).ToListAsync();
    }

    public static async Task Make(Work work, int supplierId)
    {
        var t = Calendar.LastPayoutAt(work.Now);
        var day = Calendar.Day(t);
        if (await work.Db.Payouts.AnyAsync(p => p.SupplierId == supplierId && p.Day == day))
            return;
        var orders = await Due(work.Db, t).Where(o => o.SupplierOrder!.SupplierId == supplierId).Include(o => o.Group).Include(o => o.SupplierOrder!.Bid).OrderBy(o => o.Id).ToListAsync();
        var supplier = await work.SupplierRow(supplierId);
        var earlyLines = await Early(work.Db, supplier, t, work.Rules);
        var settle = await SettleDue(work.Db, t).Where(o => o.HeldBy == supplierId).OrderBy(o => o.Id).ToListAsync();
        if (orders.Count == 0 && earlyLines.Count == 0 && settle.Count == 0)
            return;
        var payout = new Payout { SupplierId = supplierId, Day = day, At = t, Orders = orders.Count + earlyLines.Count + settle.Count };
        work.Db.Add(payout);
        await work.Save();
        // 0. early lines (8.15): E of each order confirmed by code today; the order stays Confirmed until its report time
        foreach (var (o, amount) in earlyLines)
            (o.EarlyAmount, o.EarlyPayoutId) = (amount, payout.Id);
        var early = earlyLines.Sum(e => e.Amount);
        // 1. the numbers of each order; an order paid early settles: the fee comes off the rest, a rest below 0 is owed (EarlySettle)
        var feePercent = await BidFlow.PlanOf(work.Db, supplierId, t) == Plan.Pro ? work.Rules.EarlyFeeProPercent : work.Rules.EarlyFeePercent;
        var back = 0m;
        var fees = 0m;
        var fronted = 0m; // refunds of early orders that Ertad's balance paid (OrderFlow.FrontedByErtad): they go back to Ertad's line as they settle

        var settled = new List<SupplierCharge>();
        var available = 0m; // B of 6.5 step 3: what this payout gives the supplier for its due orders
        foreach (var o in orders)
        {
            // A captain miss whose captain's "I was at home" ended with a refund r (8.10): r moves from the supplier's payout to Ertad's line.
            var r = o.CaptainMiss ? await work.Db.Problems.Where(p => p.OrderId == o.Id && p.CaptainId != null && p.Kind == ProblemKind.WasAtHome && p.DecidedBy != DecidedBy.Captain
                && (p.State == ProblemState.Accepted || p.State == ProblemState.Decided)).SumAsync(p => p.Refund ?? 0) : 0;
            r = Math.Min(r, o.Kept);
            back += r;
            o.Commission = Money.Commission(o.Kept - r, o.SupplierOrder!.Bid.CommissionPercent, o.Group.MinCommission());
            o.Payout = Money.Payout(o.Kept - r, o.Commission.Value);
            o.PlusReturn = o.Plus && !o.CaptainMiss ? await PeriodFlow.PlusReturnOf(work.Db, o, work.RulesOf(o.Group)) : 0;
            o.PayoutId = payout.Id;
            if (o.EarlyAmount is { } paid)
            {
                fronted += OrderFlow.FrontedByErtad(o, o.Kept);
                o.EarlyFee = o.Kept - r == 0 ? 0 : Money.EarlyFee(o.Payout.Value, feePercent);
                fees += o.EarlyFee.Value;
                var rest = Money.EarlyRest(o.Payout.Value, o.EarlyFee.Value, paid);
                available += Math.Max(rest, 0);
                if (rest < 0)
                    settled.Add(Settle(work, supplierId, o, -rest));
                o.EarlySettledAt = work.Now;
            }
            else
                available += o.Payout.Value;
            await work.Save();
        }
        // ... and a Refunded order paid early: its refund took E from the supplier's other held money, so E is owed
        foreach (var o in settle)
        {
            fronted += OrderFlow.FrontedByErtad(o, o.Kept);
            (o.Commission, o.Payout, o.PlusReturn, o.EarlyFee, o.PayoutId, o.EarlySettledAt) = (0, 0, 0, 0, payout.Id, work.Now);
            settled.Add(Settle(work, supplierId, o, o.EarlyAmount!.Value));
        }
        await work.Save();
        // 2. extra-win fees of supplier orders with nothing left to pay out after this payout (P-15)
        foreach (var so in orders.Select(o => o.SupplierOrder!).DistinctBy(so => so.Id))
            await FeeIfDue(work, so, payout.Id);
        // 3. cover what the supplier owes out of B: card disputes first, then early-payout settlements, then fees, each oldest first; early lines never cover
        var open = await work.Db.SupplierCharges.Where(c => c.SupplierId == supplierId && c.EndedAt == null && c.Amount > 0 && c.Covered < c.Amount
                && (c.Kind == ChargeKind.CardDispute || c.Kind == ChargeKind.EarlySettle || c.Kind == ChargeKind.ExtraWinFee))
            .OrderBy(c => c.Kind == ChargeKind.CardDispute ? 0 : c.Kind == ChargeKind.EarlySettle ? 1 : 2).ThenBy(c => c.CreatedAt).ThenBy(c => c.Id).ToListAsync();
        var covered = new List<ChargeAmount>();
        var left = available;
        foreach (var c in open)
        {
            var part = Math.Min(c.Amount - c.Covered, left);
            if (part <= 0)
                break;
            c.Covered += part;
            left -= part;
            covered.Add(new ChargeAmount(c.Id, part));
        }
        // 4. give back card-dispute shares decided for the supplier, while Ertad's line stays at 0 or more
        var commission = orders.Sum(o => o.Commission!.Value);
        var returns = orders.Sum(o => o.PlusReturn!.Value);
        var ertad = commission + back + fees + fronted - returns - settled.Sum(c => c.Amount) + covered.Sum(c => c.Amount);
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
        // 5. the split; Ertad's line is below 0 when an early payout settles after a large refund (the provider takes it from Ertad's balance, 6.1)
        payout.Covered = covered;
        payout.GivenBack = givenBack;
        payout.SupplierAmount = early + available - covered.Sum(c => c.Amount) + givenBack.Sum(c => c.Amount);
        payout.ErtadAmount = ertad;
        payout.ReturnsAmount = returns;
        await work.Save();
        work.History($"payout of {Texts.Money(payout.SupplierAmount)} for {Texts.Count(payout.Orders, "order")} planned"
            + (early > 0 ? $", {Texts.Money(early)} of it paid early" : ""), supplier: supplierId);
        var split = await Split(work.Db, payout.Id);
        var total = split.Supplier + split.Ertad + split.Returns.Sum(r => r.Amount);
        if (split.Supplier == 0 && split.Ertad == 0 && split.Returns.Count == 0)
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

    /// <summary>P-22: what the supplier owes after a refund of an order paid early, covered by its next payouts (6.5 step 3).</summary>
    private static SupplierCharge Settle(Work work, int supplierId, Order o, decimal amount)
    {
        var charge = new SupplierCharge { SupplierId = supplierId, Kind = ChargeKind.EarlySettle, OrderId = o.Id, SupplierOrderId = o.SupplierOrderId, Amount = amount };
        work.Db.Add(charge);
        work.History($"early payout settled: {Texts.Money(amount)} owed", group: o.GroupId, household: o.HouseholdId, order: o.Id, supplier: supplierId);
        return charge;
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
            if (o.State == OrderState.Refunded)
                continue; // an early payout settled after a full refund (8.15): nothing of it is paid out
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
        // Early lines (8.15): their orders stay Confirmed; the rest comes at the 20:00 after the report time.
        var early = await work.Db.Orders.Where(o => o.EarlyPayoutId == payout.Id).OrderBy(o => o.Id)
            .Select(o => new { o.EarlyAmount, o.Group.Product.Name, o.ReportUntil }).ToListAsync();
        await work.Supplier(payout.SupplierId, NotificationKind.SupplierPaid, Calendar.Day(payout.At), "Payout made", n => "Payouts made",
            $"{Texts.Time(payout.At)}: {Texts.Money(payout.SupplierAmount)} for {Texts.Count(payout.Orders, "order")}"
            + (payout.Covered.Count > 0 ? $", after {Texts.Money(payout.Covered.Sum(c => c.Amount))} you owed" : "")
            + string.Concat(early.Select(e => $"; {Texts.Money(e.EarlyAmount!.Value)} paid early for {e.Name}"
                + (e.ReportUntil is { } until ? $", the rest on {Texts.Time(Calendar.PayoutAt(until))}" : ", the rest after the report time"))) + ".", "/supplier/money");
        await work.Save();
        foreach (var so in orders.Select(o => o.SupplierOrder!).DistinctBy(s => s.Id))
            await SupplierOrderFlow.FinishIfDone(work, so);
    }
}
