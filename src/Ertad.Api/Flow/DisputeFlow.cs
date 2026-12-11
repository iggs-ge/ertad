using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>Card disputes (TECHNICAL.md 6.6, R-9): before payout the provider takes d out of the order's held account; after payout out of Ertad's own
/// balance, which the supplier's share then repays through the cover of the daily payout (6.5).</summary>
public static class DisputeFlow
{
    /// <summary>A through the test endpoint: the provider takes d = min(asked, kept) and the dispute is opened.</summary>
    public static async Task<CardDispute> Open(Work work, int orderId, decimal asked, DisputeKind kind = DisputeKind.NotReceived)
    {
        var order = await work.Db.Orders.Include(o => o.Group.Product).Include(o => o.Wish).Include(o => o.SupplierOrder!.Bid).SingleAsync(o => o.Id == orderId);
        if (order.TakeRef is null || order.SupplierOrder is null || asked <= 0 || await work.Db.CardDisputes.AnyAsync(d => d.OrderId == orderId && d.State == DisputeState.Open))
            throw DomainException.NotNow("A card dispute needs a taken order without an open dispute.");
        // Paid early (P-22): E already left the held account, so d is never taken from held money; the supplier owes its share as after payout.
        var afterPayout = order.PaidOutAt is not null || order.PayoutId is not null || order.EarlyAmount is not null;
        // after payout Disputed stays as paid out, so the disputes still taken back from Ertad's balance count here
        var backAfterPayout = await work.Db.CardDisputes.Where(x => x.OrderId == orderId && x.AfterPayout && x.State != DisputeState.ForSupplier).SumAsync(x => x.Amount);
        var d = Math.Min(asked, order.Kept - backAfterPayout);
        if (d <= 0)
            throw DomainException.NotNow("Nothing of this order is kept.");
        if (order.ConfirmedBy == ConfirmedBy.Captain)
        {
            // R-10, version 5.2: one card dispute per captain order. It is decided for the supplier at once and stays flippable to the household (paid by
            // Ertad), so a second one would let Ertad pay the same order twice.
            if (await work.Db.CardDisputes.AnyAsync(x => x.OrderId == orderId))
                throw DomainException.NotNow("This captain order has had its card dispute.");
            return await OpenCaptain(work, order, asked, d, afterPayout);
        }
        if (kind == DisputeKind.Fraud && order.ThreeDs && order.ConfirmedBy == ConfirmedBy.Code)
            return await OpenShifted(work, order, asked, d, afterPayout);
        var providerRef = await work.Payments.Test.Dispute(order.TakeRef, d, !afterPayout);
        // commission on d (6.6): what Ertad's commission of the order as it stands before this dispute shrinks by when d is taken back, so the shares
        // of all disputes add up to the payout. The stored commission (of the full Kept at payout) counts only while nothing was taken back after payout.
        var (rate, min, keptBefore) = (order.SupplierOrder.Bid.CommissionPercent, order.Group.MinCommission(), order.Kept - backAfterPayout);
        var commissionBefore = backAfterPayout == 0 && order.Commission is { } stored ? stored : Money.Commission(keptBefore, rate, min);
        var commission = Math.Max(0, commissionBefore - Money.Commission(keptBefore - d, rate, min));
        var dispute = new CardDispute
        {
            OrderId = order.Id, SupplierId = order.SupplierOrder.SupplierId, HouseholdId = order.HouseholdId, ProviderRef = providerRef,
            Asked = asked, Amount = d, Commission = commission, Share = d - commission, AfterPayout = afterPayout, State = DisputeState.Open, Kind = kind, PayerId = order.PayerId,
        };
        work.Db.Add(dispute);
        await work.Save();
        var name = order.Group.Product.Name;
        work.History($"card dispute of {Texts.Money(d)}", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        if (afterPayout)
        {
            work.Db.Add(new SupplierCharge { SupplierId = dispute.SupplierId, Kind = ChargeKind.CardDispute, CardDisputeId = dispute.Id, SupplierOrderId = order.SupplierOrderId, Amount = dispute.Share });
            // An order paid early and not settled yet settles at its report time on its kept as if there were no dispute; its problems end without a further refund.
            if (order.EarlyAmount is not null && order.EarlySettledAt is null)
                foreach (var p in await work.Db.Problems.Where(p => p.OrderId == order.Id && (p.State == ProblemState.Open || p.State == ProblemState.PartOffered || p.State == ProblemState.Disputed)).ToListAsync())
                    (p.State, p.Refund, p.DecidedBy, p.DecidedAt) = (ProblemState.Decided, 0, DecidedBy.CardDispute, work.Now);
        }
        else
        {
            order.Disputed += d; // an earlier dispute decided for the household stays taken back
            foreach (var p in await work.Db.Problems.Where(p => p.OrderId == order.Id && (p.State == ProblemState.Open || p.State == ProblemState.PartOffered || p.State == ProblemState.Disputed)).ToListAsync())
                (p.State, p.Refund, p.DecidedBy, p.DecidedAt) = (ProblemState.Decided, 0, DecidedBy.CardDispute, work.Now);
            if (order.Kept <= 0)
            {
                (order.State, order.EndedAt) = (OrderState.Refunded, work.Now);
                if (order.Wish.State == WishState.Ordered)
                    await WishFlow.End(work, order.Wish, WishEnd.Refunded); // also one-time: never Waiting again
            }
        }
        await work.Save();
        var record = Record(order, await work.Db.Problems.AsNoTracking().Where(p => p.OrderId == order.Id).OrderBy(p => p.Id).ToListAsync());
        var key = $"answer:{dispute.Id}";
        await work.Payments.Run(PaymentKind.Answer, key, 0, p => p.Answer(key, providerRef, record), row => (row.OrderId, row.SupplierId, row.CardDisputeId) = (order.Id, dispute.SupplierId, dispute.Id));
        await work.Supplier(dispute.SupplierId, NotificationKind.CardDispute, null, $"Card dispute: {name}", n => $"{n} card disputes",
            $"{name}: the household's bank took back {Texts.Money(d)}. We sent the provider the record of the order"
            + (afterPayout ? $"; {Texts.Money(dispute.Share)} comes out of your next payout unless the bank decides for you." : "."), "/supplier/money");
        return dispute;
    }

    /// <summary>R-10, 6.2: a dispute about an order confirmed by a captain code is decided for the supplier at once (the record shows the captain code and
    /// the hand-on); nothing is taken from the held account and nothing is charged to the supplier.</summary>
    private static async Task<CardDispute> OpenCaptain(Work work, Order order, decimal asked, decimal d, bool afterPayout)
    {
        var providerRef = await work.Payments.Test.Dispute(order.TakeRef!, d, !afterPayout);
        await work.Payments.Test.DisputeReturned(providerRef);
        var dispute = new CardDispute
        {
            OrderId = order.Id, SupplierId = order.SupplierOrder!.SupplierId, HouseholdId = order.HouseholdId, ProviderRef = providerRef, Asked = asked, Amount = d,
            AfterPayout = afterPayout, State = DisputeState.ForSupplier, DecidedAt = work.Now,
        };
        work.Db.Add(dispute);
        work.History($"card dispute of {Texts.Money(d)} about a captain drop, decided for the supplier", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Save();
        var record = Record(order, await work.Db.Problems.AsNoTracking().Where(p => p.OrderId == order.Id).OrderBy(p => p.Id).ToListAsync())
            + $"\nConfirmed by the building captain's code at {Texts.Time(order.ConfirmedAt!.Value)}"
            + (order.HandedOnAt is { } on ? $"\nHanded on {(order.HandOn == HandOn.Code ? "with the household's own code" : "without code")} at {Texts.Time(on)}" : "");
        var key = $"answer:{dispute.Id}";
        await work.Payments.Run(PaymentKind.Answer, key, 0, p => p.Answer(key, providerRef, record), row => (row.OrderId, row.SupplierId, row.CardDisputeId) = (order.Id, dispute.SupplierId, dispute.Id));
        await work.Member(order.HouseholdId, NotificationKind.DisputeDecided, null, $"{order.Group.Product.Name}: card dispute decided", n => $"{n} card disputes decided",
            $"{order.Group.Product.Name}: {CaptainFlow.ClaimText(order)}", $"/orders/{order.Id}");
        await work.Save();
        return dispute;
    }

    /// <summary>6.2, R-9: a fraud dispute about a 3-D Secure payment confirmed by the household's code at delivery: the liability shift decides it for the
    /// supplier at once; the provider gives d back at once, so nothing moves and nothing is charged to the supplier.</summary>
    private static async Task<CardDispute> OpenShifted(Work work, Order order, decimal asked, decimal d, bool afterPayout)
    {
        var providerRef = await work.Payments.Test.Dispute(order.TakeRef!, d, !afterPayout);
        await work.Payments.Test.DisputeReturned(providerRef);
        var dispute = new CardDispute
        {
            OrderId = order.Id, SupplierId = order.SupplierOrder!.SupplierId, HouseholdId = order.HouseholdId, ProviderRef = providerRef, Asked = asked, Amount = d,
            AfterPayout = afterPayout, State = DisputeState.ForSupplier, DecidedAt = work.Now, Kind = DisputeKind.Fraud, Shifted = true, PayerId = order.PayerId,
        };
        work.Db.Add(dispute);
        work.History($"fraud card dispute of {Texts.Money(d)} on a 3-D Secure payment confirmed by code, decided for the supplier", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Save();
        var record = Record(order, await work.Db.Problems.AsNoTracking().Where(p => p.OrderId == order.Id).OrderBy(p => p.Id).ToListAsync())
            + $"\nPaid with 3-D Secure (test)\nConfirmed by the household's code at {Texts.Time(order.ConfirmedAt!.Value)}";
        var key = $"answer:{dispute.Id}";
        await work.Payments.Run(PaymentKind.Answer, key, 0, p => p.Answer(key, providerRef, record), row => (row.OrderId, row.SupplierId, row.CardDisputeId) = (order.Id, dispute.SupplierId, dispute.Id));
        await work.Member(order.HouseholdId, NotificationKind.DisputeDecided, null, $"{order.Group.Product.Name}: card dispute decided", n => $"{n} card disputes decided",
            $"{order.Group.Product.Name}: the bank decided for the supplier, because the payment was made with 3-D Secure and the delivery was confirmed by your code. {Texts.Money(d)} stays paid.",
            $"/orders/{order.Id}");
        await work.Save();
        return dispute;
    }

    /// <summary>The bank decides a captain-drop dispute for the household after all (test button): d comes from Ertad's own balance, never a held account,
    /// and it is a captain claim (R-10), never charged to the supplier.</summary>
    public const string CaptainDisputeText = "Card dispute decided for the household.";

    /// <summary>What the household reads of a captain-drop dispute decided for it (R-9, R-10).</summary>
    public static string ErtadPaid(decimal amount) =>
        $"Your bank decided the card dispute for you: {Texts.Money(amount)} went back to your card. Ertad paid it from its own money, not the supplier. It counts on your captain's record.";

    private static async Task DecideCaptainForHousehold(Work work, CardDispute dispute, Order order)
    {
        await work.Payments.Test.Dispute(order.TakeRef!, dispute.Amount, beforePayout: false); // account null: Ertad's own balance
        (dispute.State, dispute.DecidedAt, dispute.FromErtad, dispute.CountsHousehold) = (DisputeState.ForHousehold, work.Now, true, false);
        order.ErtadRefunded += dispute.Amount; // shown to the household as refunded (by Ertad), never the supplier's held money
        work.History("card dispute about a captain drop decided for the household, from Ertad's balance", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Save();
        work.Db.Add(new Problem
        {
            OrderId = order.Id, HouseholdId = order.HouseholdId, Kind = ProblemKind.DidNotGet, Quantity = order.Amount, Text = CaptainDisputeText,
            State = ProblemState.Decided, AnswerUntil = work.Now, DecidedAt = work.Now, DecidedBy = DecidedBy.Captain, Refund = 0, CaptainClaim = true, CaptainId = order.CaptainId,
            AdminReason = ErtadPaid(dispute.Amount),
        });
        await work.Save();
        await work.Member(order.HouseholdId, NotificationKind.DisputeDecided, null, $"{order.Group.Product.Name}: card dispute decided", n => $"{n} card disputes decided",
            $"{order.Group.Product.Name}: {ErtadPaid(dispute.Amount)}", $"/orders/{order.Id}");
        await work.Save();
        await CaptainFlow.TellClaim(work, order, "your neighbour's bank decided a card dispute for it");
        await CaptainFlow.CheckRole(work, order.CaptainId!.Value);
    }

    /// <summary>A (test) or later the provider: Open → ForHousehold or ForSupplier.</summary>
    public static async Task Decide(Work work, int disputeId, bool forSupplier)
    {
        var dispute = await work.Db.CardDisputes.SingleOrDefaultAsync(d => d.Id == disputeId) ?? throw DomainException.NotFound();
        if (!forSupplier && dispute is { State: DisputeState.ForSupplier, FromErtad: false }
            && await work.Db.Orders.Include(o => o.Group.Product).SingleAsync(o => o.Id == dispute.OrderId) is { ConfirmedBy: ConfirmedBy.Captain, CaptainId: not null } captainOrder)
        {
            await DecideCaptainForHousehold(work, dispute, captainOrder);
            return;
        }
        if (dispute.State != DisputeState.Open)
            throw DomainException.NotNow("This card dispute is decided already.");
        var order = await work.Db.Orders.Include(o => o.Group.Product).Include(o => o.SupplierOrder).SingleAsync(o => o.Id == dispute.OrderId);
        (dispute.State, dispute.DecidedAt) = (forSupplier ? DisputeState.ForSupplier : DisputeState.ForHousehold, work.Now);
        work.History($"card dispute decided for the {(forSupplier ? "supplier" : "household")}", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        if (!forSupplier)
        {
            var counts = !await work.Db.Payments.AnyAsync(p => p.OrderId == order.Id && p.Kind == PaymentKind.Refund && p.State == PaymentState.Failed && p.CreatedAt < dispute.CreatedAt);
            // 8.9: a dispute about an order on a payer's card counts on the payer's own record, never on the household's.
            (dispute.CountsHousehold, dispute.CountsPayer) = order.PayerId is null ? (counts, false) : (false, counts);
            dispute.CountsMissed = order.ConfirmedBy == ConfirmedBy.Time
                || order.NotCollectedAt is not null && await work.Db.Problems.AnyAsync(p => p.OrderId == order.Id && (p.Kind == ProblemKind.WasAtHome || p.Kind == ProblemKind.GoodsNotThere) && p.CreatedAt < order.ReportUntil);
            await work.Save();
            if (dispute.CountsMissed && order.SupplierOrder is { } so)
                await SupplierFlow.Record(work, so, RecordKind.Missed);
            return;
        }
        await work.Payments.Test.DisputeReturned(dispute.ProviderRef);
        if (!dispute.AfterPayout)
        {
            order.Disputed -= dispute.Amount; // only this dispute's money came back
            if (order.State == OrderState.Refunded && order.Kept > 0)
                await Restore(work, order, dispute);
            await work.Member(order.HouseholdId, NotificationKind.DisputeDecided, null, $"{order.Group.Product.Name}: card dispute decided", n => $"{n} card disputes decided",
                $"Your bank decided for {(await work.SupplierRow(dispute.SupplierId)).Name}: {Texts.Money(dispute.Amount)} stays paid.", $"/orders/{order.Id}");
        }
        else if (await work.Db.SupplierCharges.SingleOrDefaultAsync(c => c.CardDisputeId == dispute.Id && c.Kind == ChargeKind.CardDispute) is { } charge)
        {
            charge.EndedAt = work.Now;
            if (charge.Covered > 0)
                work.Db.Add(new SupplierCharge { SupplierId = dispute.SupplierId, Kind = ChargeKind.DisputeReturned, CardDisputeId = dispute.Id, Amount = -charge.Covered });
        }
        await work.Save();
    }

    /// <summary>A dispute decided for the supplier gave money back to an order it had ended. The order goes back to the state its own marks show
    /// (Confirmed gets a report time, so it is paid out). When the rules already gave back the whole quantity, or the goods can no longer come
    /// (the supplier's order ended), the money that came back is refunded instead.</summary>
    private static async Task Restore(Work work, Order order, CardDispute dispute)
    {
        order = await OrderFlow.Load(work, order.Id);
        order.EndedAt = null;
        order.State = order.NotCollectedAt is not null ? OrderState.NotCollected
            : order.ConfirmedAt is not null ? OrderState.Confirmed
            : order.HandedOverAt is not null ? OrderState.HandedOver
            : order.NobodyHomeAt is not null ? OrderState.NobodyHome
            : order.ReadyAt is not null ? OrderState.ReadyForPickup
            : OrderState.Ordered;
        if (order.State is OrderState.Confirmed or OrderState.NotCollected)
            order.ReportUntil ??= work.Now;
        await work.Save();
        var comes = order.State is OrderState.Ordered or OrderState.NobodyHome or OrderState.ReadyForPickup;
        if (order.RefundedQuantity >= order.Amount || comes && order.SupplierOrder?.State is not (SupplierOrderState.Accepted or SupplierOrderState.Delivering))
        {
            var reason = await work.Db.Payments.Where(p => p.OrderId == order.Id && p.Kind == PaymentKind.Refund && p.RetryOf == null).OrderByDescending(p => p.Id)
                .Select(p => p.Reason).FirstOrDefaultAsync() ?? RefundReason.NotDelivered;
            await OrderFlow.Refund(work, order, reason, order.Amount - order.RefundedQuantity, keyTail: $":dispute{dispute.Id}");
            return;
        }
        if (comes)
            await OrderFlow.JoinDrop(work, order, order.SupplierOrder!.SupplierId);
        if (order.Wish.State == WishState.Ended && order.Wish.EndReason == WishEnd.Refunded)
            (order.Wish.State, order.Wish.EndReason, order.Wish.EndedAt) = (WishState.Ordered, null, null); // Open ended it; the order goes on
        await work.Save();
    }

    /// <summary>What the provider gets as evidence: the order's own steps, no other household.</summary>
    public static string Record(Order o, List<Problem> problems)
    {
        var lines = new List<string> { $"Order {o.Id}: {o.Group.Product.Name}, {Texts.Money(o.Total)}" };
        void Add(DateTimeOffset? at, string what) { if (at is { } t) lines.Add($"{what} at {Texts.Time(t)}"); }
        if (o.ConfirmedBy == ConfirmedBy.Code) Add(o.ConfirmedAt, "Confirmed by the household's code");
        Add(o.HandedOverAt, "Handed over without code");
        Add(o.ReadyAt, "Ready for pickup");
        Add(o.NobodyHomeAt, "Nobody at home");
        Add(o.NotCollectedAt, "Not collected");
        if (o.ConfirmedBy == ConfirmedBy.GotIt) Add(o.ConfirmedAt, "\"Yes, I got it\"");
        lines.AddRange(problems.Select(p => $"Problem {p.Kind}: {p.State}{(p.Refund is { } r ? $", refund {Texts.Money(r)}" : "")}"));
        if (o.Refunded > 0) lines.Add($"Refunds made: {Texts.Money(o.Refunded)}");
        return string.Join("\n", lines);
    }
}
