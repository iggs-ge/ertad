using Ertad.Data;

namespace Ertad.Payments;

/// <summary>The payment provider (TECHNICAL.md 6.1). One implementation in this version, <see cref="TestProvider"/>; the brief fixes a second one later.</summary>
public interface IPaymentProvider
{
    string Name { get; }
    string HostedPath(Checkout checkout);
    Task<ProviderResult> Hold(string key, string methodRef, decimal amount);
    Task<ProviderResult> Release(string key, string holdRef, decimal amount);
    Task<ProviderResult> Take(string key, string holdRef, decimal amount);
    Task<ProviderResult> Refund(string key, string takeRef, decimal amount);
    Task<ProviderResult> Payout(string key, string accountRef, decimal amount);
    Task<ProviderResult> Charge(string key, string methodRef, decimal amount);
}

/// <param name="Error">A sentence.</param>
public sealed record ProviderResult(bool Ok, string? Ref, string? Error);
