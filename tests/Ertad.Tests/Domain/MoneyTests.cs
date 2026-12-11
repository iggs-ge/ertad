using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Tests.Domain;

/// <summary>TECHNICAL.md 5 and the numbers of product chapter 6.</summary>
public class MoneyTests
{
    private static readonly PriceStep[] From160 = [new(160, 1.35m)];

    /// <summary>DESIGN.md 9 "Check the totals": a binding bid says its money at what pays automatically now and at all that households want.</summary>
    [Fact]
    public void Bid_totals_name_the_money_at_the_automatic_and_the_whole_quantity()
    {
        Assert.Equal("61 kg pay automatically now: 85.40 ₾, commission 4.27 ₾, you get 81.13 ₾. At 110 kg, if every interested household pays: 154.00 ₾, commission 7.70 ₾, you get 146.30 ₾.",
            Texts.BidTotals(1.40m, [], 5, 0.15m, [61], [110], Unit.Kg));
        Assert.Equal("Nothing pays automatically yet. At 170 kg, if every interested household pays: 229.50 ₾, commission 11.48 ₾, you get 218.02 ₾.",
            Texts.BidTotals(1.45m, From160, 5, 0.15m, [], [170], Unit.Kg));
        Assert.StartsWith("All 20 kg pay automatically now: 29.00 ₾,", Texts.BidTotals(1.45m, [], 5, 0.15m, [20], [20], Unit.Kg));
    }

    /// <summary>P-12: the minimum commission counts per household order, as the payout does, not once on the whole group.</summary>
    [Fact]
    public void Bid_totals_count_the_minimum_commission_per_order()
    {
        var twenty = Enumerable.Repeat(1m, 20).ToList(); // 20 orders of 2.00 at 5 %: 0.10 each, raised to 0.15
        Assert.Equal((40.00m, 3.00m), Money.OrdersAt(2m, twenty, 5, 0.15m));
        Assert.Equal("All 20 kg pay automatically now: 40.00 ₾, commission 3.00 ₾, you get 37.00 ₾.", Texts.BidTotals(2m, [], 5, 0.15m, twenty, twenty, Unit.Kg));
    }

    /// <summary>/how states the present rules (M-10.4): an admin change of the claim numbers changes the sentence.</summary>
    [Fact]
    public void How_claim_rule_follows_the_rules()
    {
        Assert.Equal("If the supplier disputes it, your claim record decides after 3 days: you get it back in full if you had at most 1 refunded dispute in the last 90 days, half with 2, and nothing with 3 or more.",
            Texts.ClaimRuleHow(new Rules()));
        Assert.Equal("If the supplier disputes it, your claim record decides after 5 days: you get it back in full if you had at most 2 refunded disputes in the last 90 days, half with 3 to 4, and nothing with 5 or more.",
            Texts.ClaimRuleHow(new Rules { DecideDays = 5, ClaimHalfFrom = 3, ClaimRefuseFrom = 5 }));
        Assert.Equal("If the supplier disputes it, your claim record decides after 1 day: you get it back in full if you had no refunded dispute in the last 90 days, and nothing with 1 or more.",
            Texts.ClaimRuleHow(new Rules { DecideDays = 1, ClaimHalfFrom = 1, ClaimRefuseFrom = 1 }));
    }

    [Theory]
    [InlineData(120, 1.45)]
    [InlineData(159.999, 1.45)]
    [InlineData(160, 1.35)]
    [InlineData(400, 1.35)]
    public void PriceAt_takes_the_step_with_the_largest_from_at_or_below_the_quantity(decimal q, decimal price) =>
        Assert.Equal(price, Money.PriceAt(1.45m, From160, q));

    [Fact]
    public void PriceAt_between_two_steps() =>
        Assert.Equal(1.30m, Money.PriceAt(1.45m, [new(100, 1.40m), new(200, 1.30m), new(300, 1.20m)], 250));

    [Fact]
    public void ShopLimit_is_the_shop_price_less_the_margin_rounded_down() => Assert.Equal(1.71m, Money.ShopLimit(1.80m, 5));

    /// <summary>A winning price is at most its ceiling; plus the margin, the next round's ceiling can rise again.</summary>
    [Fact]
    public void LastWinLimit_is_the_winning_price_plus_the_margin_rounded_down() => Assert.Equal(1.57m, Money.LastWinLimit(1.50m, 5));

    /// <summary>Product 6, one entry per household: 30 kg taken from the shop price count at 1.71, 5 kg at 1.70, 45 kg at 1.60; half of 80 kg is reached at 1.60.
    /// The median amount is 10 kg, so the cap of decision 14 changes nothing here.</summary>
    private static readonly (decimal, decimal, LimitFrom)[] Example = [(1.80m, 10, LimitFrom.ShopPrice), (1.80m, 10, LimitFrom.ShopPrice), (1.80m, 10, LimitFrom.ShopPrice),
        (1.70m, 5, LimitFrom.Typed), (1.60m, 10, LimitFrom.Typed), (1.60m, 10, LimitFrom.Typed), (1.60m, 10, LimitFrom.Typed), (1.60m, 10, LimitFrom.Typed), (1.60m, 5, LimitFrom.Typed)];
    private const LimitFrom Shop = LimitFrom.ShopPrice, Typed = LimitFrom.Typed, Last = LimitFrom.LastPrice;

    [Fact]
    public void Ceiling_of_product_6_is_the_lower_of_the_shop_limit_and_the_middle_highest_price()
    {
        Assert.Equal(1.60m, Money.Ceiling(Money.ShopLimit(1.80m, 5), Example, 5));
        Assert.Equal(1.60m, Money.Ceiling(null, Example, 5)); // an old shop price: no (a)
        Assert.Equal(1.60m, Money.Ceiling(Money.ShopLimit(2.20m, 5), Example, 5)); // a newer 2.20: (a) 2.09, the fixed 1.80 still counts at 1.71
    }

    [Fact]
    public void Ceiling_with_only_the_shop_price_only_from_shop_limits_only_typed_limits_or_nothing()
    {
        Assert.Equal(1.71m, Money.Ceiling(Money.ShopLimit(1.80m, 5), [], 5));
        Assert.Equal(1.71m, Money.Ceiling(null, [(1.80m, 10, Shop), (1.80m, 4, Shop)], 5));
        Assert.Equal(1.60m, Money.Ceiling(null, [(1.50m, 40, Typed), (1.70m, 10, Typed), (1.60m, 30, Typed), (1.65m, 20, Typed)], 5));
        Assert.Null(Money.Ceiling(null, [], 5));
    }

    [Fact]
    public void A_from_shop_limit_never_lifts_the_ceiling_above_the_shop_limit() =>
        Assert.Equal(1.71m, Money.Ceiling(Money.ShopLimit(1.80m, 5), [(1.80m, 100, Shop), (1.75m, 1, Typed)], 5));

    /// <summary>P-3, decision 8: "this price" limits count at LastWinLimit, never above (a) when it is set.</summary>
    [Fact]
    public void A_last_price_limit_counts_plus_the_margin_and_never_above_a()
    {
        Assert.Equal(2.98m, Money.Ceiling(null, [(2.84m, 10, Last)], 5));
        Assert.Equal(2.90m, Money.Ceiling(2.90m, [(2.84m, 10, Last)], 5));
    }

    [Fact]
    public void Bid_floor_and_far_below_of_P4()
    {
        Assert.Equal(0.80m, Money.BidFloor(1.60m, 50));
        Assert.Equal(0.81m, Money.BidFloor(1.61m, 50));
        Assert.Equal(28, Money.FarBelow(1.04m, 1.45m, 20));
        Assert.Null(Money.FarBelow(1.40m, 1.45m, 20));
        Assert.Equal(20, Money.FarBelow(1.16m, 1.45m, 20));
    }

    [Fact]
    public void Extra_win_fee_is_at_most_the_payouts_and_never_below_0()
    {
        Assert.Equal(3.00m, Money.ExtraWinFee(3.00m, 120.40m));
        Assert.Equal(1.20m, Money.ExtraWinFee(3.00m, 1.20m));
        Assert.Equal(0m, Money.ExtraWinFee(3.00m, 0m));
    }

    /// <summary>R-6: 1.31 × 2 kg: n 0 or 1 → 2.62, n 2 → 1.31, n 3 → 0; with a declined part of 1 kg never below 1.31.</summary>
    [Theory]
    [InlineData(0, null, 2.62)]
    [InlineData(1, null, 2.62)]
    [InlineData(2, null, 1.31)]
    [InlineData(3, null, 0)]
    [InlineData(3, 1.0, 1.31)]
    [InlineData(2, 1.0, 1.31)]
    public void Claim_refund_by_the_claim_record(int n, double? part, decimal refund) =>
        Assert.Equal(refund, Money.ClaimRefund(1.31m, 2, n, Rules.Default, part is null ? null : (decimal)part));

    [Fact]
    public void Plus_numbers_of_the_worked_example()
    {
        Assert.Equal(0.15m, Money.PlusReturn(10.48m, 1.5m));
        Assert.Equal(134m, Money.PaysOffFrom(2.00m, 1.5m));
    }

    [Fact]
    public void PlusFits_only_with_commission_a_return_and_every_rate_above_it()
    {
        var on = Rules.Default with { PlusOn = true, CommissionOn = true, PlusReturnPercent = 1.5m, ProReduction = 1, FeeTakePercent = 2 };
        Assert.True(Money.PlusFits(on with { PlusOn = false }, [0.5m]));
        Assert.False(Money.PlusFits(on with { CommissionOn = false }, [5]));
        Assert.False(Money.PlusFits(on with { PlusReturnPercent = 0 }, [5]));
        Assert.False(Money.PlusFits(on, [5, 4.4m]));
        Assert.True(Money.PlusFits(on, [5, 4.5m]));
    }

    [Theory]
    [InlineData(1.45, 0.02)]
    [InlineData(0.50, 0.01)]
    [InlineData(1.31, 0.02)]
    [InlineData(200, 2)]
    public void MinStep_is_one_percent_rounded_up_and_at_least_a_tetri(decimal lowest, decimal step) => Assert.Equal(step, Money.MinStep(lowest, 1));

    [Fact]
    public void MaxAllowed_is_the_ceiling_first_and_then_the_lowest_minus_the_step()
    {
        Assert.Equal(1.60m, Money.MaxAllowed(null, 0, 1.60m));
        Assert.Equal(1.43m, Money.MaxAllowed(1.45m, 0.02m, 1.60m));
    }

    [Fact]
    public void The_numbers_of_the_worked_example()
    {
        Assert.Equal(13.10m, Money.Line(1.31m, 10));
        Assert.Equal(133.62m, Money.Line(1.31m, 102));
        Assert.Equal(2.62m, Money.Line(1.31m, 2));
        var commission = Money.Commission(10.48m, 5, 0.15m);
        Assert.Equal(0.52m, commission);
        Assert.Equal(9.96m, Money.Payout(10.48m, commission));
        Assert.Equal(0.15m, Money.PlusReturn(10.48m, 1.5m));
        Assert.Equal(3.92m, Money.Saving(1.80m, 1.31m, 8));
    }

    [Fact]
    public void Saving_can_be_negative() => Assert.Equal(-1.10m, Money.Saving(1.20m, 1.31m, 10));

    [Fact]
    public void Rate_is_the_category_rate_minus_the_reduction_and_never_below_zero()
    {
        Assert.Equal(4m, Money.Rate(5, 1));
        Assert.Equal(0m, Money.Rate(0.5m, 1));
    }

    [Fact]
    public void PlusReturn_is_rounded_down() => Assert.Equal(0.15m, Money.PlusReturn(10.48m, 1.5m));

    [Fact]
    public void PercentBelow_is_whole_and_null_below_one()
    {
        Assert.Equal(27, Money.PercentBelow(1.80m, 1.31m));
        Assert.Null(Money.PercentBelow(1.80m, 1.79m));
        Assert.Null(Money.PercentBelow(1.80m, 1.90m));
    }

    [Fact]
    public void RoundUpTo_the_smallest_amount() => Assert.Equal(1.5m, Money.RoundUpTo(1.2m, 0.5m));
}
