using Ertad.Data;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Payments;

/// <summary>The only caller of the provider (6.3). Every operation has its own key, so a repeated step never moves money twice. Writes `payments`.
/// A failed refund, Plus return or payout tries again by itself (R-8): 15 min, 2 h and 24 h after a failure, asking the provider first for the last key.</summary>
/// <param name="failed">Told when a refund, Plus return or payout fails (the root of its chain, after its tries and next try were written).</param>
public sealed class Payments(AppDb db, IPaymentProvider provider, Func<Payment, Task>? failed = null)
{
    /// <summary>PlusReturn: only version-2 history rows, never retried (they are part of the daily payout now).</summary>
    public static readonly PaymentKind[] Retried = [PaymentKind.Release, PaymentKind.Move, PaymentKind.Refund, PaymentKind.Payout, PaymentKind.Answer];

    public IPaymentProvider Provider => provider;
    /// <summary>The test provider, for the hosted page and the saved methods (also when a test wraps the provider).</summary>
    public TestProvider Test => provider as TestProvider ?? new TestProvider(db);

    /// <summary>The delay after a failed try number n (1 to 3); none after the fourth.</summary>
    public static TimeSpan? Delay(int tries) => tries switch
    {
        1 => TimeSpan.FromMinutes(15),
        2 => TimeSpan.FromHours(2),
        3 => TimeSpan.FromHours(24),
        _ => null,
    };

    /// <summary>The row of this key, or a new operation. A failed row with a succeeded retry counts as that retry.</summary>
    public async Task<Payment> Run(PaymentKind kind, string key, decimal amount, Func<IPaymentProvider, Task<ProviderResult>> call, Action<Payment>? link = null)
    {
        if (await Find(key) is { } done)
            return await Effective(done);
        var result = await call(provider);
        // Decision 2: a hold or take whose answer failed is checked with the provider's own state of the key before it counts as failed
        // (they are never retried, so a lost answer would leave a card blocked or money taken on a Released order).
        if (!result.Ok && kind is PaymentKind.Hold or PaymentKind.Take && await provider.Find(key) is { Ok: true } found)
            result = found;
        var row = new Payment
        {
            Key = key, Kind = kind, Amount = amount, State = result.Ok ? PaymentState.Succeeded : PaymentState.Failed, ProviderRef = result.Ref, Error = result.Ok ? null : result.Error,
            CalledAt = db.Now,
        };
        if (!result.Ok && Retried.Contains(kind))
            row.NextTryAt = db.Now + Delay(1);
        link?.Invoke(row);
        db.Add(row);
        await db.SaveChangesAsync();
        if (!result.Ok && Retried.Contains(kind) && failed is not null)
            await failed(row);
        return row;
    }

    private async Task<Payment?> Find(string key) =>
        db.Payments.Local.FirstOrDefault(p => p.Key == key) ?? await db.Payments.SingleOrDefaultAsync(p => p.Key == key);

    /// <summary>The row itself, or when it failed the newest succeeded row of its retry chain.</summary>
    public async Task<Payment> Effective(Payment row)
    {
        if (row.State == PaymentState.Succeeded)
            return row;
        var retries = await Retries(row);
        return retries.LastOrDefault(r => r.State == PaymentState.Succeeded) ?? row;
    }

    /// <summary>The rows that try a row again, oldest first.</summary>
    public async Task<List<Payment>> Retries(Payment row)
    {
        var all = new List<Payment>();
        for (var from = row.Id; ;)
        {
            var next = await db.Payments.Where(p => p.RetryOf == from).OrderBy(p => p.Id).FirstOrDefaultAsync();
            if (next is null)
                return all;
            all.Add(next);
            from = next.Id;
        }
    }

    /// <summary>One more try of a failed chain (worker at next_try_at, the admin's "Retry", a new payout account). A succeeded row in the chain: nothing.
    /// Else the provider is asked for the last key first: when it did it, that row becomes Succeeded (the answer was lost) and nothing is called again.
    /// Otherwise a new call with key "{root.key}#{tries + 1}".</summary>
    /// <returns>The row that counts now.</returns>
    public async Task<Payment> Retry(Payment root, Func<IPaymentProvider, string, Task<ProviderResult>>? call)
    {
        if (!Retried.Contains(root.Kind) || root.RetryOf is not null || root.Kind == PaymentKind.Payout && root.PayoutId is null)
            throw DomainException.NotNow("Only releases, moves, refunds, payouts and answers can be tried again.");
        var chain = (List<Payment>)[root, .. await Retries(root)];
        if (chain.LastOrDefault(r => r.State == PaymentState.Succeeded) is { } done)
        {
            root.NextTryAt = null;
            return done;
        }
        var last = chain[^1];
        if (await provider.Find(last.Key) is { Ok: true } found)
        {
            (last.State, last.ProviderRef, last.Error, root.NextTryAt) = (PaymentState.Succeeded, found.Ref, null, null);
            await db.SaveChangesAsync();
            return last;
        }
        if (call is null)
            throw DomainException.NotNow("There is no account or payment to use for this.");
        var key = $"{root.Key}#{root.Tries + 1}";
        var result = await call(provider, key);
        var row = new Payment
        {
            Key = key, Kind = root.Kind, Amount = root.Amount, State = result.Ok ? PaymentState.Succeeded : PaymentState.Failed, ProviderRef = result.Ref, CalledAt = db.Now,
            Error = result.Ok ? null : result.Error, OrderId = root.OrderId, SupplierId = root.SupplierId, HouseholdId = root.HouseholdId, ProblemId = root.ProblemId,
            Reason = root.Reason, Quantity = root.Quantity, RetryOf = last.Id, PayoutId = root.PayoutId, CardDisputeId = root.CardDisputeId, ChargeId = root.ChargeId,
        };
        root.Tries++;
        root.NextTryAt = result.Ok ? null : db.Now + Delay(root.Tries);
        db.Add(row);
        await db.SaveChangesAsync();
        if (!result.Ok && failed is not null)
            await failed(root);
        return row;
    }

    /// <summary>Roots of failed chains without a succeeded row: scheduled or after their last try.</summary>
    /// <summary>Version-2 history rows (PlusReturn, a Payout without payout_id) are never retried and never a case.</summary>
    public static IQueryable<Payment> Unpaid(AppDb db) =>
        db.Payments.Where(p => p.State == PaymentState.Failed && p.RetryOf == null && p.Kind != PaymentKind.PlusReturn && !(p.Kind == PaymentKind.Payout && p.PayoutId == null)
            && (p.Kind == PaymentKind.Release || p.Kind == PaymentKind.Move || p.Kind == PaymentKind.Refund || p.Kind == PaymentKind.Payout || p.Kind == PaymentKind.Answer)
            && !db.Payments.Any(r => r.Key.StartsWith(p.Key + "#") && r.State == PaymentState.Succeeded));

    /// <summary>A failed chain after its last automatic try: a case (A-2).</summary>
    public static IQueryable<Payment> Open(AppDb db) => Unpaid(db).Where(p => p.NextTryAt == null);
}
