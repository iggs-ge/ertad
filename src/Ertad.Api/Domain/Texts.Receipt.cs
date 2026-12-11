using Ertad.Data;

namespace Ertad.Domain;

/// <summary>Check a receipt (TECHNICAL.md 8.14, PRODUCT M-17).</summary>
public static partial class Texts
{
    public const string ReceiptNote = "Your photo stays on this computer. Only the prices you typed are saved, without your name.";
    public const string NotInGroupYet = "Not in a group yet";

    /// <summary>"Here on Sat 12 Dec: 1.31 ₾ per kg. On 3 kg you would have saved 1.47 ₾." The group's delivery day, never "last week" (it may be 90 days old).</summary>
    public static string ReceiptLine(DateOnly day, decimal price, Unit unit, decimal amount, decimal saving) =>
        $"Here on {Day(day)}: {PricePer(price, unit)}. On {Amount(amount, unit)} " + (saving > 0 ? $"you would have saved {Money(saving)}."
            : saving < 0 ? $"it would have cost {Money(-saving)} more." : "it would have cost the same.");
}
