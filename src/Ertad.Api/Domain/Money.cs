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

    /// <summary>A price less the ceiling margin, rounded down (P-3: 1.80 at 5 % → 1.71).</summary>
    public static decimal ShopLimit(decimal price, decimal marginPercent) => Down(price * (100 - marginPercent) / 100);

    /// <summary>P-3: a last winning price that stands in for the shop price, plus the margin, rounded down (1.50 at 5 % → 1.57).</summary>
    public static decimal LastWinLimit(decimal price, decimal marginPercent) => Down(price * (100 + marginPercent) / 100);

    /// <summary>P-3: the lower of (a) and (b) the middle highest price. (a) is ShopLimit of a recent shop price or LastWinLimit of the last win, passed in.
    /// A limit from the shop price counts less the margin, one from the last price plus the margin but never above (a). Null: neither exists.</summary>
    public static decimal? Ceiling(decimal? a, IReadOnlyList<(decimal Max, decimal Amount, Data.LimitFrom From)> limits, decimal marginPercent)
    {
        var middle = Middle(a, limits, marginPercent);
        return a is { } x && middle is { } m ? Math.Min(x, m) : a ?? middle;
    }

    /// <summary>(b) of P-3: the highest price at which the counted amounts, sorted from high to low, reach half of their total.
    /// One entry per household; each counts with at most the median amount of the list (decision 14: size cannot buy the ceiling).</summary>
    public static decimal? Middle(decimal? a, IReadOnlyList<(decimal Max, decimal Amount, Data.LimitFrom From)> limits, decimal marginPercent)
    {
        var cap = limits.Count == 0 ? 0 : Median([.. limits.Select(l => l.Amount)]);
        var counted = limits.Select(l => (Max: Counted(a, l.Max, l.From, marginPercent), Amount: Math.Min(l.Amount, cap))).ToList();
        var total = counted.Sum(l => l.Amount);
        var sum = 0m;
        foreach (var (max, amount) in counted.OrderByDescending(l => l.Max))
        {
            sum += amount;
            if (sum * 2 >= total)
                return max;
        }
        return null;
    }

    private static decimal Counted(decimal? a, decimal max, Data.LimitFrom from, decimal margin) => from switch
    {
        Data.LimitFrom.ShopPrice => ShopLimit(max, margin),
        Data.LimitFrom.LastPrice => a is { } x ? Math.Min(x, LastWinLimit(max, margin)) : LastWinLimit(max, margin),
        _ => max,
    };

    /// <summary>P-4: the bid floor, rounded up (1.60 at 50 % → 0.80).</summary>
    public static decimal BidFloor(decimal ceiling, decimal floorPercent) => Up(ceiling * floorPercent / 100);

    /// <summary>P-4 confirmation: the whole percent below the reference, rounded down, when it reaches confirmPercent; else null ((1.45 − 1.04) / 1.45 → 28).</summary>
    public static int? FarBelow(decimal price, decimal reference, decimal confirmPercent) =>
        reference > 0 && (int)decimal.Floor((reference - price) * 100 / reference) is var p && p >= confirmPercent ? p : null;

    /// <summary>P-4a: quantity × price of a bid or supplier order.</summary>
    public static decimal Worth(decimal quantity, decimal price) => Line(price, quantity);

    /// <summary>P-15: the extra-win fee, at most what the order pays out, never below 0.</summary>
    public static decimal ExtraWinFee(decimal fee, decimal orderPayouts) => Math.Max(0, Math.Min(fee, orderPayouts));

    /// <summary>R-6: the refund of a disputed claim by the household's claim record n; with a declined part never below that part.</summary>
    public static decimal ClaimRefund(decimal p, decimal quantity, int refundedDisputes, Data.Rules r, decimal? part)
    {
        var byRecord = refundedDisputes <= r.ClaimHalfFrom - 1 ? Line(p, quantity) : refundedDisputes < r.ClaimRefuseFrom ? Half(p * quantity * 50 / 100) : 0;
        return part is { } q ? Math.Max(byRecord, Line(p, q)) : byRecord;
    }

    /// <summary>P-5: a percent of the lowest price, rounded up to a tetri, at least 0.01.</summary>
    public static decimal MinStep(decimal lowest, decimal percent) => Math.Max(0.01m, Up(lowest * percent / 100));
    public static decimal MaxAllowed(decimal? lowest, decimal step, decimal ceiling) => lowest is { } l ? Math.Min(ceiling, l - step) : ceiling;

    public static decimal Line(decimal price, decimal amount) => Half(price * amount);
    public static decimal Rate(decimal categoryPercent, decimal reduction) => Math.Max(0, categoryPercent - reduction);
    /// <summary>P-12, P-13: the percent of the kept amount, at least the minimum (group rules.minCommission), never more than kept.</summary>
    public static decimal Commission(decimal kept, decimal percent, decimal minimum) =>
        kept <= 0 || percent == 0 ? 0 : Math.Min(kept, Math.Max(Half(kept * percent / 100), minimum));
    public static decimal Payout(decimal kept, decimal commission) => kept - commission;
    /// <summary>The total and the commission of household orders of these amounts at one price, the commission per order as PayoutFlow counts it (P-12).</summary>
    public static (decimal Total, decimal Commission) OrdersAt(decimal price, IEnumerable<decimal> amounts, decimal percent, decimal minimum)
    {
        var lines = amounts.Select(a => Line(price, a)).ToList();
        return (lines.Sum(), lines.Sum(l => Commission(l, percent, minimum)));
    }
    /// <summary>P-18: a % of the kept amount, rounded down (10.48 × 1.5 % = 0.1572 → 0.15).</summary>
    public static decimal PlusReturn(decimal kept, decimal percent) => Down(kept * percent / 100);
    /// <summary>P-20: the fee over the return share, up to a whole GEL (2.00 / 1.5 % → 134). Percent above 0 by <see cref="PlusFits"/>.</summary>
    public static decimal PaysOffFrom(decimal fee, decimal percent) => decimal.Ceiling(fee * 100 / percent);

    /// <summary>P-18, P-21: Plus only while commission is on, its return is above 0 and every category rate less the Pro reduction and the return
    /// still covers the provider's take fee (4.5 − 1 − 1.5 = 2.0 ≥ 2.0).</summary>
    public static bool PlusFits(Data.Rules r, IEnumerable<decimal> categoryPercents) =>
        !r.PlusOn || (r.CommissionOn && r.PlusReturnPercent > 0 && categoryPercents.All(p => p - r.ProReduction - r.PlusReturnPercent >= r.FeeTakePercent));
    public static decimal Saving(decimal shop, decimal price, decimal kept) => Half((shop - price) * kept);

    /// <summary>Whole percent, rounded down. Null below 1.</summary>
    public static int? PercentBelow(decimal shop, decimal price) => (int)decimal.Floor((shop - price) * 100 / shop) is var percent and >= 1 ? percent : null;

    public static decimal RoundUpTo(decimal amount, decimal smallest) => decimal.Ceiling(amount / smallest) * smallest;
    /// <summary>The forecast's low and high (15.2): down to the product's step.</summary>
    public static decimal RoundDownTo(decimal amount, decimal smallest) => decimal.Floor(amount / smallest) * smallest;

    /// <summary>Sorted; odd: the middle value; even: the mean of the two middle values, not rounded.</summary>
    public static decimal Median(IReadOnlyList<decimal> xs)
    {
        var sorted = xs.Order().ToList();
        var n = sorted.Count;
        return n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / 2;
    }

    // ---- version 5 ----

    /// <summary>P-22: the early line, rounded down (12.44 × 80 % = 9.952 → 9.95).</summary>
    public static decimal EarlyAmount(decimal payoutAtCode, decimal percent) => Down(payoutAtCode * percent / 100);
    /// <summary>P-22: the early-payout fee of the payout (12.44 × 1.5 % = 0.19).</summary>
    public static decimal EarlyFee(decimal payout, decimal percent) => Half(payout * percent / 100);
    /// <summary>P-22: what is left for the report time; below 0 it becomes an EarlySettle charge.</summary>
    public static decimal EarlyRest(decimal payout, decimal fee, decimal early) => payout - fee - early;
    /// <summary>M-17: the price per unit of a receipt line (5.40 for 3 kg → 1.80).</summary>
    public static decimal UnitPrice(decimal paid, decimal amount) => Half(paid / amount);

    /// <summary>P-16: the median of the unit prices without outliers (more than receiptOutlierPercent from the first median); null with too few.</summary>
    public static decimal? ReceiptsMedian(IReadOnlyList<decimal> unitPrices, Data.Rules r) =>
        ReceiptsKept(unitPrices, p => p, r) is { Count: > 0 } kept ? Half(Median(kept)) : null;

    /// <summary>P-16: the reports the receipts median is made of, outliers left out; empty with too few. Only these give the median's households and date.</summary>
    public static List<T> ReceiptsKept<T>(IReadOnlyList<T> reports, Func<T, decimal> unitPrice, Data.Rules r)
    {
        if (reports.Count == 0 || reports.Count < r.ReceiptMinHouseholds)
            return [];
        var m1 = Median([.. reports.Select(unitPrice)]);
        var kept = reports.Where(x => Math.Abs(unitPrice(x) - m1) * 100 <= r.ReceiptOutlierPercent * m1).ToList();
        return kept.Count < r.ReceiptMinHouseholds ? [] : kept;
    }

    /// <summary>P-16: the receipts median counts only within this percent of the admin's price.</summary>
    public static bool InBand(decimal median, decimal adminPrice, decimal bandPercent) => Math.Abs(median - adminPrice) * 100 <= bandPercent * adminPrice;

    /// <summary>P-21: the test provider's guessed fees of one order (13.10 × 2 % = 0.26 + 4 × 0.05 = 0.46).</summary>
    public static decimal ProviderFee(decimal takeAmount, bool foreign, int operations, Data.Rules r) =>
        Half(takeAmount * (r.FeeTakePercent + (foreign ? r.FeeForeignPercent : 0)) / 100) + operations * r.FeeOperation;

    /// <summary>Weekly prices and the start line: whole percent less than the shop, rounded down; null below 1.</summary>
    public static int? PercentLess(decimal shop, decimal paid) => shop > 0 ? PercentBelow(shop, paid) : null;
}
