namespace Ertad.Domain;

public sealed record PriceStep(decimal From, decimal Price);

/// <summary>Product chapter 5 and TECHNICAL.md 5. The only place that rounds money.</summary>
public static class Money
{
    public static decimal Half(decimal x) => Math.Round(x, 2, MidpointRounding.AwayFromZero);
    public static decimal Down(decimal x) => decimal.Floor(x * 100) / 100;
    public static decimal Up(decimal x) => decimal.Ceiling(x * 100) / 100;

    /// <summary>P-2: the price of the step with the largest "from" at or below q, else the base price.</summary>
    public static decimal PriceAt(decimal basePrice, IReadOnlyList<PriceStep> steps, decimal q) =>
        steps.Where(s => s.From <= q).MaxBy(s => s.From)?.Price ?? basePrice;

    /// <summary>P-3: the lower of the shop price and the middle highest price. Null: neither exists.</summary>
    public static decimal? Ceiling(decimal? shop, IReadOnlyList<(decimal Max, decimal Amount)> limits)
    {
        decimal? middle = null;
        var total = limits.Sum(l => l.Amount);
        var sum = 0m;
        foreach (var (max, amount) in limits.OrderByDescending(l => l.Max))
        {
            sum += amount;
            if (sum * 2 >= total)
            {
                middle = max;
                break;
            }
        }
        return shop is { } s && middle is { } m ? Math.Min(s, m) : shop ?? middle;
    }

    /// <summary>P-5: a percent of the lowest price, rounded up to a tetri, at least 0.01.</summary>
    public static decimal MinStep(decimal lowest, decimal percent) => Math.Max(0.01m, Up(lowest * percent / 100));
    public static decimal MaxAllowed(decimal? lowest, decimal step, decimal ceiling) => lowest is { } l ? Math.Min(ceiling, l - step) : ceiling;

    public static decimal Line(decimal price, decimal amount) => Half(price * amount);
    public static decimal Rate(decimal categoryPercent, decimal reduction) => Math.Max(0, categoryPercent - reduction);
    public static decimal Commission(decimal kept, decimal percent) => Half(kept * percent / 100);
    public static decimal Payout(decimal kept, decimal commission) => kept - commission;
    public static decimal PlusReturn(decimal commission, decimal percent) => Down(commission * percent / 100);
    public static decimal Saving(decimal shop, decimal price, decimal kept) => Half((shop - price) * kept);

    /// <summary>Whole percent, rounded down. Null below 1.</summary>
    public static int? PercentBelow(decimal shop, decimal price) => (int)decimal.Floor((shop - price) * 100 / shop) is var percent and >= 1 ? percent : null;

    public static decimal RoundUpTo(decimal amount, decimal smallest) => decimal.Ceiling(amount / smallest) * smallest;
}
