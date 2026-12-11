using Ertad.Data;

namespace Ertad.Payments;

/// <summary>The payment provider (TECHNICAL.md 6.1). One implementation in this version, <see cref="TestProvider"/>; the brief fixes a second one later.
/// Households' money goes from the card into the winning supplier's held account (Take), never into Ertad's account; only the commission reaches Ertad, in the daily payout.</summary>
public interface IPaymentProvider
{
    string Name { get; }
    string HostedPath(Checkout checkout);
    Task<ProviderResult> Hold(string key, string methodRef, decimal amount);
    Task<ProviderResult> Release(string key, string holdRef, decimal amount);
    /// <summary>P-9: into the supplier's held account.</summary>
    Task<ProviderResult> Take(string key, string holdRef, decimal amount, string heldAccountRef);
    /// <summary>P-14: the order's money still held, to the new supplier's held account.</summary>
    Task<ProviderResult> Move(string key, string takeRef, decimal amount, string toHeldAccountRef);
    /// <summary>To the card, out of the held account that holds that take now. fromErtad: out of Ertad's own balance, never a held account (captain miss, M-13.6).</summary>
    Task<ProviderResult> Refund(string key, string takeRef, decimal amount, bool fromErtad = false);
    /// <summary>P-13: one release of the held account, split into the supplier's share, Ertad's commission and the Plus returns to the cards.</summary>
    Task<ProviderResult> Payout(string key, string heldAccountRef, PayoutSplit split);
    Task<ProviderResult> Charge(string key, string methodRef, decimal amount);
    /// <summary>R-9: the delivery record as the supplier's answer to a card dispute.</summary>
    Task<ProviderResult> Answer(string key, string disputeRef, string record);
    /// <summary>The result of the operation with this key; null: the provider has none (R-8).</summary>
    Task<ProviderResult?> Find(string key);
    /// <summary>Y-8: the provider's operations since then.</summary>
    Task<IReadOnlyList<ProviderOp>> Operations(DateTimeOffset since);
}

/// <param name="Error">A sentence.</param>
public sealed record ProviderResult(bool Ok, string? Ref, string? Error);
public sealed record ProviderOp(string Key, PaymentKind Kind, decimal Amount, bool Ok, string Ref, string? ParentRef, DateTimeOffset At);
/// <summary>A card as the provider knows it (6.1, version 5): fingerprint "tpf_" + 20, foreign, 3-D Secure.</summary>
public sealed record CardInfo(string Fingerprint, bool Foreign, bool ThreeDs);
