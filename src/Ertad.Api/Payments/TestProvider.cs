using System.Security.Cryptography;
using Ertad.Data;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Payments;

/// <summary>The built-in test provider (6.2): no real money, no numbers, only references. There is no HTTP client here.
/// Its book keeps, per take, which held account holds its money (account_ref of the newest Take or Move), so the balance of each supplier's held account
/// and Ertad's own balance can be read (A-6).</summary>
public sealed class TestProvider(AppDb db) : IPaymentProvider
{
    public const string Label = "Test provider";
    private const string Letters = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const string Removed = "The test payout account was removed.";
    private const string MoreThanHeld = "More than is held.";

    public string Name => Label;
    public string HostedPath(Checkout checkout) => $"/test-pay/{checkout.Id}";

    /// <summary>A saved test card or payout account, made by "Approve (test)".</summary>
    /// <param name="cardName">A typed test-card name: the same name gives the same fingerprint (6.2), so two households can share one card on purpose. Null: the owner's own
    /// test card, the same fingerprint each time it is approved again (a real card approved twice keeps its fingerprint).</param>
    /// <param name="foreign">A payer's foreign test card, approved with the "3-D Secure (test)" tick (6.2, M-12.2).</param>
    public async Task<string> AddMethod(MethodKind kind, string owner, string? cardName = null, bool foreign = false)
    {
        var fingerprint = cardName is null ? "tpf_" + Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("owner:" + owner)))[..20]
            : "tpf_" + Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(cardName.Trim().ToLowerInvariant())))[..20];
        var method = new TestProviderMethod { Ref = NewRef("tpm_"), Kind = kind, Owner = owner, Fingerprint = fingerprint, Foreign = foreign, ThreeDs = foreign };
        db.Add(method);
        await db.SaveChangesAsync();
        return method.Ref;
    }

    /// <summary>The fingerprint of a saved or one-time card; null: unknown.</summary>
    public async Task<string?> FingerprintOf(string? methodRef) =>
        methodRef is null ? null : await db.TestProviderMethods.AsNoTracking().Where(m => m.Ref == methodRef).Select(m => m.Fingerprint).SingleOrDefaultAsync();

    /// <summary>Fingerprint, foreign and 3-D Secure of a saved or one-time card (6.1 Card); null: unknown.</summary>
    public async Task<CardInfo?> CardOf(string methodRef) =>
        await db.TestProviderMethods.AsNoTracking().Where(m => m.Ref == methodRef).Select(m => new CardInfo(m.Fingerprint, m.Foreign, m.ThreeDs)).SingleOrDefaultAsync();

    public async Task RemoveMethod(string methodRef, DateTimeOffset now)
    {
        if (await db.TestProviderMethods.SingleOrDefaultAsync(m => m.Ref == methodRef) is { RemovedAt: null } method)
            method.RemovedAt = now;
        await db.SaveChangesAsync();
    }

    /// <summary>S-6 reconnecting: the old account's balance moves to the new one, and the old account is removed.</summary>
    public async Task MoveAccount(string oldRef, string newRef, DateTimeOffset now)
    {
        var balance = await Balance(oldRef);
        if (balance != 0)
            await Write(TestOpKind.AccountMoved, $"accountMoved:{oldRef}", null, oldRef, newRef, balance, null);
        await RemoveMethod(oldRef, now);
    }

    public Task<ProviderResult> Hold(string key, string methodRef, decimal amount) => Op(TestOpKind.Hold, key, methodRef, null, null, amount);
    public Task<ProviderResult> Release(string key, string holdRef, decimal amount) => Op(TestOpKind.Release, key, null, holdRef, null, amount);
    public Task<ProviderResult> Take(string key, string holdRef, decimal amount, string heldAccountRef) => Op(TestOpKind.Take, key, null, holdRef, heldAccountRef, amount);
    public Task<ProviderResult> Move(string key, string takeRef, decimal amount, string toHeldAccountRef) => Op(TestOpKind.Move, key, null, takeRef, toHeldAccountRef, amount);
    /// <summary>Out of the held account that holds the take now (6.2: at most what is left of the take and what that account still holds; after an early payout the
    /// supplier's other money there, P-22), or with fromErtad out of Ertad's own balance, never a held account (M-13.6).</summary>
    public Task<ProviderResult> Refund(string key, string takeRef, decimal amount, bool fromErtad = false) =>
        Op(TestOpKind.Refund, key, null, takeRef, null, amount, fromErtad: fromErtad);
    public Task<ProviderResult> Charge(string key, string methodRef, decimal amount) => Op(TestOpKind.Charge, key, methodRef, null, null, amount);
    public Task<ProviderResult> Payout(string key, string heldAccountRef, PayoutSplit split) =>
        Op(TestOpKind.Payout, key, null, null, heldAccountRef, split.Supplier + split.Ertad + split.Returns.Sum(r => r.Amount), split);

    public async Task<ProviderResult> Answer(string key, string disputeRef, string record)
    {
        if (await Stored(key) is { } done)
            return done;
        var ok = await db.TestProviderOps.AnyAsync(o => o.Ref == disputeRef && o.Kind == TestOpKind.Dispute);
        return await Write(TestOpKind.Answer, key, null, disputeRef, null, 0, null, ok ? null : "The referenced payment does not exist.", record);
    }

    /// <summary>A card dispute (test buttons of the admin, 6.2): d before payout out of the account that holds the take, after payout out of Ertad's own balance.</summary>
    public async Task<string> Dispute(string takeRef, decimal d, bool beforePayout)
    {
        var account = beforePayout ? await AccountOf(takeRef) : null;
        var result = await Write(TestOpKind.Dispute, $"dispute:{takeRef}:{NewRef("")}", null, takeRef, account, d, null);
        return result.Ref!;
    }

    /// <summary>The dispute decided for the supplier: d back to where it was taken from.</summary>
    public async Task DisputeReturned(string disputeRef)
    {
        var dispute = await db.TestProviderOps.AsNoTracking().SingleAsync(o => o.Ref == disputeRef && o.Kind == TestOpKind.Dispute);
        await Write(TestOpKind.DisputeReturned, $"disputeReturned:{disputeRef}", null, disputeRef, dispute.AccountRef, dispute.Amount, null);
    }

    public async Task<ProviderResult?> Find(string key) => await Stored(key);

    public async Task<IReadOnlyList<ProviderOp>> Operations(DateTimeOffset since) =>
        (await db.TestProviderOps.AsNoTracking().Where(o => o.CreatedAt >= since && o.Kind != TestOpKind.Dispute && o.Kind != TestOpKind.DisputeReturned && o.Kind != TestOpKind.AccountMoved)
            .OrderBy(o => o.CreatedAt).ToListAsync())
        .Select(o => new ProviderOp(o.Key, Enum.Parse<PaymentKind>(o.Kind.ToString()), o.Amount, o.Ok, o.Ref, o.ParentRef, o.CreatedAt)).ToList();

    /// <summary>A-6: takes and moves into the account − moves out − refunds and disputes taken from it + disputes returned − payouts ± accounts moved.</summary>
    public async Task<decimal> Balance(string accountRef)
    {
        var ops = await db.TestProviderOps.AsNoTracking().Where(o => o.Ok).ToListAsync();
        var balance = 0m;
        foreach (var o in ops)
            balance += o.Kind switch
            {
                TestOpKind.Take when o.AccountRef == accountRef => o.Amount,
                TestOpKind.Move => (o.AccountRef == accountRef ? o.Amount : 0) - (AccountBefore(ops, o) == accountRef ? o.Amount : 0),
                TestOpKind.Refund when !o.FromErtad && AccountAt(ops, o.ParentRef!, o) == accountRef => -o.Amount,
                TestOpKind.Dispute when o.AccountRef == accountRef => -o.Amount,
                TestOpKind.DisputeReturned when o.AccountRef == accountRef => o.Amount,
                TestOpKind.Payout when o.AccountRef == accountRef => -o.Amount,
                TestOpKind.AccountMoved => (o.AccountRef == accountRef ? o.Amount : 0) - (o.ParentRef == accountRef ? o.Amount : 0),
                _ => 0,
            };
        return balance;
    }

    /// <summary>Ertad's own balance at the provider: the Ertad lines of payouts, charges (plans, Plus, debts), minus disputes taken after payout, plus those returned.</summary>
    public async Task<decimal> ErtadBalance()
    {
        var ops = await db.TestProviderOps.AsNoTracking().Where(o => o.Ok).ToListAsync();
        return ops.Sum(o => o.Kind switch
        {
            TestOpKind.Payout => o.Split!.Ertad,
            TestOpKind.Charge => o.Amount,
            TestOpKind.Dispute when o.AccountRef is null => -o.Amount,
            TestOpKind.DisputeReturned when o.AccountRef is null => o.Amount,
            TestOpKind.Refund when o.FromErtad => -o.Amount,
            _ => 0,
        });
    }

    private async Task<string?> AccountOf(string takeRef)
    {
        var ops = await db.TestProviderOps.AsNoTracking().Where(o => o.Ok && (o.Ref == takeRef || o.ParentRef == takeRef) && (o.Kind == TestOpKind.Take || o.Kind == TestOpKind.Move)).ToListAsync();
        return Follow(await db.TestProviderOps.AsNoTracking().Where(o => o.Ok && o.Kind == TestOpKind.AccountMoved).ToListAsync(),
            ops.OrderBy(o => o.CreatedAt).ThenBy(Rank).LastOrDefault()?.AccountRef);
    }

    /// <summary>The account of a take just before this op: its newest Take or Move before it, followed through accountMoved before it.</summary>
    private static string? AccountAt(List<TestProviderOp> ops, string takeRef, TestProviderOp at)
    {
        var last = ops.Where(o => (o.Kind == TestOpKind.Take && o.Ref == takeRef || o.Kind == TestOpKind.Move && o.ParentRef == takeRef) && Before(o, at))
            .OrderBy(o => o.CreatedAt).ThenBy(Rank).LastOrDefault();
        return Follow(ops.Where(o => o.Kind == TestOpKind.AccountMoved && Before(o, at)).ToList(), last?.AccountRef);
    }

    private static string? AccountBefore(List<TestProviderOp> ops, TestProviderOp move) => AccountAt(ops, move.ParentRef!, move);

    /// <summary>Ops of one writer run share their time: a take comes first, then accounts moved, then moves, then the rest.</summary>
    private static bool Before(TestProviderOp a, TestProviderOp b) => a.CreatedAt < b.CreatedAt || a.CreatedAt == b.CreatedAt && Rank(a) < Rank(b);
    private static int Rank(TestProviderOp o) => o.Kind switch { TestOpKind.Take => 0, TestOpKind.AccountMoved => 1, TestOpKind.Move => 2, _ => 3 };

    private static string? Follow(List<TestProviderOp> moved, string? account)
    {
        for (var i = 0; account is not null && i < 20 && moved.FirstOrDefault(m => m.ParentRef == account) is { } next; i++)
            account = next.AccountRef;
        return account;
    }

    private async Task<ProviderResult?> Stored(string key) =>
        await db.TestProviderOps.AsNoTracking().SingleOrDefaultAsync(o => o.Key == key) is { } op ? new ProviderResult(op.Ok, op.Ok ? op.Ref : null, op.Error) : null;

    private async Task<ProviderResult> Op(TestOpKind kind, string key, string? methodRef, string? parentRef, string? accountRef, decimal amount, PayoutSplit? split = null,
        bool fromErtad = false)
    {
        if (await Stored(key) is { } done)
            return done; // the same key again: the stored result
        return await Write(kind, key, methodRef, parentRef, accountRef, amount, split, await Why(kind, methodRef, parentRef, accountRef, amount, fromErtad), fromErtad: fromErtad);
    }

    private async Task<ProviderResult> Write(TestOpKind kind, string key, string? methodRef, string? parentRef, string? accountRef, decimal amount, PayoutSplit? split,
        string? error = null, string? record = null, bool fromErtad = false)
    {
        var op = new TestProviderOp
        {
            Key = key, Kind = kind, MethodRef = methodRef, ParentRef = parentRef, AccountRef = accountRef, Amount = amount, Split = split, Record = record, Ref = NewRef("tpo_"),
            Ok = error is null, Error = error, FromErtad = fromErtad,
        };
        db.Add(op);
        await db.SaveChangesAsync();
        return new ProviderResult(op.Ok, op.Ok ? op.Ref : null, error);
    }

    private static string NewRef(string prefix) => prefix + RandomNumberGenerator.GetString(Letters, 20);

    private async Task<bool> Usable(string? methodRef) =>
        methodRef is not null && await db.TestProviderMethods.AsNoTracking().AnyAsync(m => m.Ref == methodRef && m.RemovedAt == null);

    private async Task<string?> Why(TestOpKind kind, string? methodRef, string? parentRef, string? accountRef, decimal amount, bool fromErtad = false)
    {
        // A payout may be 0 or below 0 in total: Ertad's line below 0 when an early payout settles after a large refund (6.1) is taken from Ertad's balance.
        if (amount <= 0 && kind != TestOpKind.Payout)
            return "The amount must be above 0.";
        switch (kind)
        {
            case TestOpKind.Hold or TestOpKind.Charge:
                return await Usable(methodRef) ? null : "The test card was removed.";
            case TestOpKind.Payout:
                if (!await Usable(accountRef))
                    return Removed;
                return amount > await Balance(accountRef!) ? MoreThanHeld : null;
            case TestOpKind.Move:
                if (!await Usable(accountRef))
                    return Removed;
                var from = await AccountOf(parentRef!);
                return from is null ? "The referenced payment does not exist." : amount > await Balance(from) ? MoreThanHeld : null;
        }
        if (kind == TestOpKind.Take && !await Usable(accountRef))
            return Removed;
        var parent = await db.TestProviderOps.AsNoTracking().SingleOrDefaultAsync(o => o.Ref == parentRef && o.Ok);
        if (parent is null)
            return "The referenced payment does not exist.";
        // What is left on a hold (releases and takes), or of a take (refunds and disputes; a Move does not count against it).
        var used = await db.TestProviderOps.Where(o => o.ParentRef == parentRef && o.Ok && o.Kind != TestOpKind.Move && o.Kind != TestOpKind.Answer).SumAsync(o => o.Amount);
        // A dispute decided for the supplier gives its amount back to the take (its DisputeReturned has the dispute as parent).
        used -= await db.TestProviderOps.Where(o => o.Ok && o.Kind == TestOpKind.DisputeReturned
            && db.TestProviderOps.Any(d => d.Ref == o.ParentRef && d.Kind == TestOpKind.Dispute && d.ParentRef == parentRef)).SumAsync(o => o.Amount);
        if (used + amount > parent.Amount)
            return MoreThanHeld;
        // A refund also never takes more than the account that holds the take still has (6.2): after an early payout (P-22) the cover rule keeps it there.
        return kind == TestOpKind.Refund && !fromErtad && await AccountOf(parentRef!) is { } account && amount > await Balance(account) ? MoreThanHeld : null;
    }
}
