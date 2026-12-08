using Ertad.Data;
using Ertad.Domain;
using Ertad.Payments;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>Nightly reconciliation (TECHNICAL.md 6.7, Y-8): the provider's operations of the last 7 days against the payment rows.
/// What the rules can settle is settled; only a real mismatch becomes a case. Built while provider calls are still synchronous, so there are no Pending rows.</summary>
public static class Reconcile
{
    public const int Days = 7;
    private const string Orphan = "release:orphan:";

    /// <summary>Worker step 14: once per night from 03:00.</summary>
    public static async Task IfDue(Work work)
    {
        var settings = work.Settings;
        if (work.Now < Calendar.NextReconcile(settings.ReconciledAt ?? Calendar.StartOf(work.Today)))
            return;
        await Run(work, await work.Payments.Provider.Operations(work.Now.AddDays(-Days)));
        settings.ReconciledAt = work.Now;
        await work.Save();
    }

    public static async Task Run(Work work, IReadOnlyList<ProviderOp> ops)
    {
        var db = work.Db;
        var keys = ops.Select(o => o.Key).ToList();
        var rows = await db.Payments.Where(p => keys.Contains(p.Key)).ToDictionaryAsync(p => p.Key);
        foreach (var op in ops)
        {
            if (!rows.TryGetValue(op.Key, out var row))
            {
                if (!op.Key.StartsWith(Orphan))
                    await Mismatch(work, op.Key, op.Ref, $"The provider has a {op.Kind} of {Texts.Money(op.Amount)} with a key Ertad never wrote.");
                continue;
            }
            if (row.Amount != op.Amount)
            {
                await Mismatch(work, op.Key, op.Ref, $"{op.Kind}: the provider has {Texts.Money(op.Amount)}, Ertad {Texts.Money(row.Amount)}.");
                continue;
            }
            if (op.Ok && row.State == PaymentState.Failed)
                await Found(work, row, op);
        }
        // A succeeded row the provider does not have (older than 10 min, made by a call).
        var since = work.Now.AddDays(-Days);
        var before = work.Now.AddMinutes(-10);
        var lost = await db.Payments.Where(p => p.State == PaymentState.Succeeded && p.ProviderRef != null && p.CreatedAt >= since && p.CreatedAt <= before && !keys.Contains(p.Key))
            .OrderBy(p => p.Id).ToListAsync();
        foreach (var p in lost)
            await Mismatch(work, p.Key, p.ProviderRef, $"Ertad has a succeeded {p.Kind} of {Texts.Money(p.Amount)} that the provider does not have.");
        await ReleaseOrphans(work, ops);
    }

    /// <summary>The provider did it, the row says failed (the answer was lost). A release, move, refund, payout or answer counts as done, with its continuation;
    /// a hold or take is never retried and its order may have moved on, so it is a case.</summary>
    private static async Task Found(Work work, Payment row, ProviderOp op)
    {
        var root = row.RetryOf is null ? row : await Root(work, row);
        var chain = (List<Payment>)[root, .. await work.Payments.Retries(root)];
        if (chain.Any(r => r.State == PaymentState.Succeeded))
            return;
        if (!Payments.Payments.Retried.Contains(row.Kind))
        {
            await Mismatch(work, op.Key, op.Ref, $"The provider did the {op.Kind} of {Texts.Money(op.Amount)}, but Ertad counted it as failed.");
            return;
        }
        (row.State, row.ProviderRef, row.Error, root.NextTryAt) = (PaymentState.Succeeded, op.Ref, null, null);
        work.History($"{row.Kind} of {Texts.Money(row.Amount)} found done at the provider", order: row.OrderId, household: row.HouseholdId, supplier: row.SupplierId);
        await work.Save();
        if (root.Kind == PaymentKind.Move && root.OrderId is { } orderId)
            (await work.Db.Orders.SingleAsync(o => o.Id == orderId)).HeldBy = root.SupplierId;
        if (root.Kind == PaymentKind.Payout && root.PayoutId is { } payoutId)
            await PayoutFlow.Done(work, await work.Db.Payouts.SingleAsync(x => x.Id == payoutId));
        await work.Save();
    }

    private static async Task<Payment> Root(Work work, Payment row)
    {
        var root = row;
        while (root.RetryOf is { } id)
            root = await work.Db.Payments.SingleAsync(p => p.Id == id);
        return root;
    }

    /// <summary>A hold no take used, not let go in full, with no release under way and no order that owns it (an order in any state but Released with this hold_ref).</summary>
    private static async Task ReleaseOrphans(Work work, IReadOnlyList<ProviderOp> ops)
    {
        foreach (var hold in ops.Where(o => o.Kind == PaymentKind.Hold && o.Ok))
        {
            if (ops.Any(o => o.Kind == PaymentKind.Take && o.Ok && o.ParentRef == hold.Ref))
                continue;
            var left = hold.Amount - ops.Where(o => o.Kind == PaymentKind.Release && o.Ok && o.ParentRef == hold.Ref).Sum(o => o.Amount);
            if (left <= 0 || await work.Db.Orders.AnyAsync(o => o.HoldRef == hold.Ref && o.State != OrderState.Released))
                continue;
            // A release chain of this hold: while it still tries by itself, wait; after its last try, try it once more here, so its case closes
            // with it (an orphan release under its own key would leave the chain failed, a case the admin could never clear).
            Payment? chain = null;
            foreach (var r in await Payments.Payments.Unpaid(work.Db).Where(p => p.Kind == PaymentKind.Release).OrderBy(p => p.Id).ToListAsync())
                if (await OrderFlow.HoldOf(work, r) == hold.Ref)
                    chain ??= r;
            if (chain is not null)
            {
                if (chain.NextTryAt is null)
                    await OrderFlow.RetryPayment(work, chain.Id);
                continue;
            }
            var key = Orphan + hold.Ref;
            var row = await work.Payments.Run(PaymentKind.Release, key, left, p => p.Release(key, hold.Ref, left));
            work.History($"hold of {Texts.Money(left)} no order owns let go", order: row.OrderId);
        }
        await work.Save();
    }

    private static async Task Mismatch(Work work, string key, string? providerRef, string text)
    {
        if (await work.Db.ReconcileMismatches.AnyAsync(m => m.Key == key) || work.Db.ReconcileMismatches.Local.Any(m => m.Key == key))
            return;
        work.Db.Add(new ReconcileMismatch { Key = key, ProviderRef = providerRef, Text = text });
        await work.Save();
    }

    /// <summary>A: the admin looked at a mismatch.</summary>
    public static async Task Done(Work work, int id)
    {
        var mismatch = await work.Db.ReconcileMismatches.SingleOrDefaultAsync(m => m.Id == id && m.DoneAt == null) ?? throw DomainException.NotFound();
        mismatch.DoneAt = work.Now;
        await work.Save();
    }
}
