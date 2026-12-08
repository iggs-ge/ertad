using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Tests.Domain;

/// <summary>TECHNICAL.md 19 "Money (v5)": chapter 5 of version 5.</summary>
public class MoneyV5Tests
{
    private const LimitFrom Shop = LimitFrom.ShopPrice, Typed = LimitFrom.Typed;

    [Fact]
    public void Commission_has_a_minimum_and_is_never_above_kept()
    {
        Assert.Equal(0.52m, Money.Commission(10.48m, 5, 0.50m));
        Assert.Equal(0.50m, Money.Commission(4.00m, 5, 0.50m));
        Assert.Equal(0.30m, Money.Commission(0.30m, 5, 0.50m));
        Assert.Equal(0m, Money.Commission(10.48m, 0, 0.50m));
        Assert.Equal(0m, Money.Commission(0, 5, 0.15m));
        Assert.Equal(0.15m, Money.Commission(2.24m, 5, 0.15m));
        Assert.Equal(0.11m, Money.Commission(2.24m, 5, 0)); // groups opened before version 5
    }

    /// <summary>Y-9 j: with a 2 % take fee, Food basics at 4 % breaks Plus, 4.5 % fits (4.5 − 1 − 1.5 = 2.0).</summary>
    [Fact]
    public void PlusFits_needs_the_take_fee_left_after_Pro_and_the_return()
    {
        var on = Rules.Default with { PlusOn = true, CommissionOn = true, PlusReturnPercent = 1.5m, ProReduction = 1, FeeTakePercent = 2 };
        Assert.False(Money.PlusFits(on, [4m]));
        Assert.True(Money.PlusFits(on, [4.5m, 8m]));
        Assert.True(Money.PlusFits(on with { FeeTakePercent = 1.5m }, [4m]));
    }

    /// <summary>P-3, decision 14, Y-9 c: Corner Cafe's 100 kg at the shop price counts as the median 10 kg (PRODUCT 6 "A business in the group").</summary>
    [Fact]
    public void A_business_counts_in_the_ceiling_with_at_most_the_median_amount()
    {
        (decimal, decimal, LimitFrom)[] nine = [(1.80m, 10, Shop), (1.80m, 10, Shop), (1.80m, 10, Shop), (1.70m, 5, Typed),
            (1.60m, 10, Typed), (1.60m, 10, Typed), (1.60m, 10, Typed), (1.60m, 10, Typed), (1.60m, 5, Typed)];
        var a = Money.ShopLimit(1.80m, 5);
        Assert.Equal(1.60m, Money.Ceiling(a, nine, 5));
        Assert.Equal(1.70m, Money.Ceiling(a, [.. nine, (1.80m, 100, Shop)], 5));
        Assert.Equal(1.71m, Money.Ceiling(a, [.. nine, (1.80m, 10, Shop), (1.80m, 10, Shop), (1.80m, 10, Shop), (1.80m, 10, Shop),
            (1.80m, 10, Shop), (1.80m, 10, Shop), (1.80m, 10, Shop), (1.80m, 10, Shop), (1.80m, 10, Shop), (1.80m, 10, Shop)], 5)); // 100 kg by 10 households
    }

    [Fact]
    public void Median_of_odd_and_even_lists()
    {
        Assert.Equal(10m, Money.Median([5, 100, 10]));
        Assert.Equal(7.5m, Money.Median([5, 10, 100, 2]));
        Assert.Equal(1.305m, Money.Median([1.30m, 1.31m]));
    }

    /// <summary>P-22: payout 12.44 at the code: 9.95 now, fee 0.19, 2.30 at the report time; a full refund after it leaves −0.14 or less.</summary>
    [Fact]
    public void Early_payout_amounts_of_P22()
    {
        Assert.Equal(9.95m, Money.EarlyAmount(12.44m, 80));
        Assert.Equal(0.19m, Money.EarlyFee(12.44m, 1.5m));
        Assert.Equal(2.30m, Money.EarlyRest(12.44m, 0.19m, 9.95m));
        Assert.Equal(0.15m, Money.EarlyFee(9.96m, 1.5m));
        Assert.Equal(0.13m, Money.EarlyFee(12.58m, 1.0m));
        Assert.Equal(-0.14m, Money.EarlyRest(9.96m, 0.15m, 9.95m));
    }

    [Fact]
    public void Unit_price_and_the_receipts_median()
    {
        Assert.Equal(1.80m, Money.UnitPrice(5.40m, 3));
        var r = Rules.Default;
        Assert.Null(Money.ReceiptsMedian([1.80m, 1.70m], r));
        Assert.Equal(1.83m, Money.ReceiptsMedian([1.80m, 1.70m, 1.90m, 1.85m], r)); // (1.80 + 1.85) / 2 = 1.825 → 1.83
        Assert.Null(Money.ReceiptsMedian([1.80m, 1.80m, 9.00m, 0.10m], r)); // two outliers out: 2 left
        Assert.Equal(1.80m, Money.ReceiptsMedian([1.80m, 1.80m, 1.80m, 9.00m], r));
    }

    [Fact]
    public void InBand_at_25_percent_and_one_tetri_over()
    {
        Assert.True(Money.InBand(2.25m, 1.80m, 25));
        Assert.False(Money.InBand(2.26m, 1.80m, 25));
        Assert.True(Money.InBand(1.35m, 1.80m, 25));
        Assert.False(Money.InBand(1.34m, 1.80m, 25));
    }

    [Fact]
    public void Provider_fee_of_Ninos_order()
    {
        Assert.Equal(0.46m, Money.ProviderFee(13.10m, false, 4, Rules.Default));
        Assert.Equal(0.59m, Money.ProviderFee(13.10m, true, 4, Rules.Default)); // 13.10 × 3 % = 0.393 → 0.39 + 0.20
    }

    [Fact]
    public void PercentLess_is_whole_and_null_below_one()
    {
        Assert.Equal(27, Money.PercentLess(1.80m, 1.31m));
        Assert.Null(Money.PercentLess(1.80m, 1.79m));
        Assert.Null(Money.PercentLess(0, 1));
    }
}
