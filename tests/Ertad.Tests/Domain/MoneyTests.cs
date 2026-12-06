using Ertad.Domain;

namespace Ertad.Tests.Domain;

/// <summary>TECHNICAL.md 5 and the numbers of product chapter 6.</summary>
public class MoneyTests
{
    private static readonly PriceStep[] From160 = [new(160, 1.35m)];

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
    public void Ceiling_of_product_6_is_the_middle_highest_price_and_not_the_largest()
    {
        (decimal, decimal)[] limits = [(1.50m, 40), (1.70m, 10), (1.60m, 30), (1.65m, 20)];
        Assert.Equal(1.60m, Money.Ceiling(1.80m, limits));
        Assert.Equal(1.60m, Money.Ceiling(null, limits));
        Assert.Equal(1.55m, Money.Ceiling(1.55m, limits));
    }

    [Fact]
    public void Ceiling_with_only_the_shop_price_or_nothing()
    {
        Assert.Equal(1.80m, Money.Ceiling(1.80m, []));
        Assert.Null(Money.Ceiling(null, []));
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
        var commission = Money.Commission(10.48m, 5);
        Assert.Equal(0.52m, commission);
        Assert.Equal(9.96m, Money.Payout(10.48m, commission));
        Assert.Equal(0.26m, Money.PlusReturn(commission, 50));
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
    public void PlusReturn_is_rounded_down() => Assert.Equal(0.25m, Money.PlusReturn(0.51m, 50));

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
