using System.Security.Cryptography;
using Ertad.Data;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Payments;

/// <summary>The built-in test provider (6.2): no real money, no numbers, only references. Its book is in the same database and transaction as the flow,
/// so a step that fails takes its provider operations back too. There is no HTTP client here.</summary>
public sealed class TestProvider(AppDb db) : IPaymentProvider
{
    public const string Label = "Test provider";
    private const string Letters = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public string Name => Label;
    public string HostedPath(Checkout checkout) => $"/test-pay/{checkout.Id}";

    /// <summary>A saved test card or payout account, made by "Approve (test)".</summary>
    public async Task<string> AddMethod(MethodKind kind, string owner)
    {
        var method = new TestProviderMethod { Ref = "tpm_" + RandomNumberGenerator.GetString(Letters, 20), Kind = kind, Owner = owner };
        db.Add(method);
        await db.SaveChangesAsync();
        return method.Ref;
    }

    public async Task RemoveMethod(string methodRef, DateTimeOffset now)
    {
        if (await db.TestProviderMethods.SingleOrDefaultAsync(m => m.Ref == methodRef) is { RemovedAt: null } method)
            method.RemovedAt = now;
        await db.SaveChangesAsync();
    }

    public Task<ProviderResult> Hold(string key, string methodRef, decimal amount) => Op(PaymentKind.Hold, key, methodRef, null, amount);
    public Task<ProviderResult> Release(string key, string holdRef, decimal amount) => Op(PaymentKind.Release, key, null, holdRef, amount);
    public Task<ProviderResult> Take(string key, string holdRef, decimal amount) => Op(PaymentKind.Take, key, null, holdRef, amount);
    public Task<ProviderResult> Refund(string key, string takeRef, decimal amount) => Op(PaymentKind.Refund, key, null, takeRef, amount);
    public Task<ProviderResult> Payout(string key, string accountRef, decimal amount) => Op(PaymentKind.Payout, key, accountRef, null, amount);
    public Task<ProviderResult> Charge(string key, string methodRef, decimal amount) => Op(PaymentKind.Charge, key, methodRef, null, amount);

    private async Task<ProviderResult> Op(PaymentKind kind, string key, string? methodRef, string? parentRef, decimal amount)
    {
        if (await db.TestProviderOps.SingleOrDefaultAsync(o => o.Key == key) is { } done)
            return new ProviderResult(done.Ok, done.Ok ? done.Ref : null, done.Error); // the same key again: the stored result
        var error = await Why(kind, methodRef, parentRef, amount);
        var op = new TestProviderOp
        {
            Key = key, Kind = kind, MethodRef = methodRef, ParentRef = parentRef, Amount = amount, Ref = "tpo_" + RandomNumberGenerator.GetString(Letters, 20), Ok = error is null, Error = error,
        };
        db.Add(op);
        await db.SaveChangesAsync();
        return new ProviderResult(op.Ok, op.Ok ? op.Ref : null, error);
    }

    private async Task<string?> Why(PaymentKind kind, string? methodRef, string? parentRef, decimal amount)
    {
        if (amount <= 0)
            return "The amount must be above 0.";
        if (methodRef is not null)
        {
            var method = await db.TestProviderMethods.AsNoTracking().SingleOrDefaultAsync(m => m.Ref == methodRef);
            if (method is null || method.RemovedAt is not null)
                return kind == PaymentKind.Payout ? "The test payout account was removed." : "The test card was removed.";
            return null;
        }
        var parent = await db.TestProviderOps.AsNoTracking().SingleOrDefaultAsync(o => o.Ref == parentRef && o.Ok);
        if (parent is null)
            return "The referenced payment does not exist.";
        var used = await db.TestProviderOps.Where(o => o.ParentRef == parentRef && o.Ok).SumAsync(o => o.Amount);
        return used + amount > parent.Amount ? "More than is held." : null;
    }
}
