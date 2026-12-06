using Ertad.Data;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Payments;

/// <summary>The only caller of the provider (6.3). Every operation has its own key, so a repeated step never moves money twice. Writes `payments`.</summary>
public sealed class Payments(AppDb db, IPaymentProvider provider)
{
    public IPaymentProvider Provider => provider;
    /// <summary>The test provider, for the hosted page and the saved methods.</summary>
    public TestProvider Test => (TestProvider)provider;

    /// <summary>The row of this key, or a new operation. A failed row with a succeeded retry counts as that retry.</summary>
    public async Task<Payment> Run(PaymentKind kind, string key, decimal amount, Func<IPaymentProvider, Task<ProviderResult>> call, Action<Payment>? link = null)
    {
        if (await Find(key) is { } done)
            return await Effective(done);
        var result = await call(provider);
        var row = new Payment
        {
            Key = key, Kind = kind, Amount = amount, State = result.Ok ? PaymentState.Succeeded : PaymentState.Failed, ProviderRef = result.Ref, Error = result.Ok ? null : result.Error,
        };
        link?.Invoke(row);
        db.Add(row);
        await db.SaveChangesAsync();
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

    /// <summary>A failed refund, Plus return or payout again, with key "{key}#{attempt}" (A-6).</summary>
    public async Task<Payment> Retry(Payment failed, string? reference)
    {
        if (failed.Kind is not (PaymentKind.Refund or PaymentKind.PlusReturn or PaymentKind.Payout))
            throw DomainException.NotNow("Only refunds, Plus returns and payouts can be tried again.");
        var chain = await Retries(failed);
        if (chain.Any(r => r.State == PaymentState.Succeeded))
            throw DomainException.NotNow("This payment was made already.");
        if (reference is null)
            throw DomainException.NotNow("There is no account or payment to use for this.");
        var key = $"{failed.Key}#{chain.Count + 2}";
        var last = chain.LastOrDefault() ?? failed;
        return await Run(failed.Kind, key, failed.Amount, p => failed.Kind == PaymentKind.Payout ? p.Payout(key, reference, failed.Amount) : p.Refund(key, reference, failed.Amount), row =>
        {
            (row.OrderId, row.SupplierId, row.HouseholdId, row.ProblemId, row.Reason, row.Quantity) = (failed.OrderId, failed.SupplierId, failed.HouseholdId, failed.ProblemId, failed.Reason, failed.Quantity);
            row.RetryOf = last.Id;
        });
    }

    /// <summary>A failed row without a succeeded retry: a case (A-2).</summary>
    public static IQueryable<Payment> Open(AppDb db) =>
        db.Payments.Where(p => p.State == PaymentState.Failed && p.RetryOf == null && !db.Payments.Any(r => r.Key.StartsWith(p.Key + "#") && r.State == PaymentState.Succeeded));
}
