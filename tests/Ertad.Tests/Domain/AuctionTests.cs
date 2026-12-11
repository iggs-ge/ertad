using Ertad;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Tests.Domain;

/// <summary>P-1 to P-8 and the sentences of S-3.3.</summary>
public class AuctionTests
{
    private static readonly DateOnly Sat26 = new(2026, 12, 26);

    private static BidInput Bid(decimal price, decimal? minimum = null, params PriceStep[] steps) => new(price, [.. steps], minimum, Sat26, new Window(new(17, 0), new(20, 0)), null);
    private static Auction.Terms Terms(int id, decimal price, long seq, params PriceStep[] steps) => new(id, price, steps, null, seq);

    private static Auction.Refusal? Why(BidInput bid, Auction.Terms? own, Auction.Terms? leader, decimal q = 120, decimal ceiling = 1.60m, decimal auto = 120) =>
        Auction.WhyRefused(bid, own, leader, q, ceiling, 1, 50, auto, Unit.Kg);

    [Fact]
    public void The_first_bid_needs_only_the_ceiling()
    {
        Assert.Null(Why(Bid(1.45m, null, new PriceStep(160, 1.35m)), null, null));
        var refusal = Why(Bid(1.61m), null, null);
        Assert.Equal((ErrorCode.AboveCeiling, "Above the ceiling 1.60 ₾"), (refusal!.Code, refusal.Text));
    }

    [Fact]
    public void A_step_above_the_ceiling_is_refused_too() =>
        Assert.Equal(ErrorCode.AboveCeiling, Why(Bid(1.70m, null, new PriceStep(200, 1.50m)), null, null, q: 250)!.Code);

    [Fact]
    public void A_new_bid_must_be_the_lowest_minus_the_step()
    {
        var leader = Terms(1, 1.45m, 1);
        var refusal = Why(Bid(1.44m), null, leader);
        Assert.Equal((ErrorCode.BidTooHigh, "Your price must be 1.43 ₾ or lower"), (refusal!.Code, refusal.Text));
        Assert.Null(Why(Bid(1.43m), null, leader));
    }

    [Fact]
    public void The_same_price_as_the_leader_gets_the_tie_sentence()
    {
        var refusal = Why(Bid(1.31m), Terms(2, 1.40m, 2), Terms(1, 1.31m, 1));
        Assert.Equal((ErrorCode.BidTooHigh, "Someone bid 1.31 ₾ first. Your bid must be 1.29 ₾ or lower."), (refusal!.Code, refusal.Text));
    }

    [Fact]
    public void The_leader_lowering_itself_must_also_go_down_by_the_step() =>
        Assert.Equal("Your price must be 1.31 ₾ or lower", Why(Bid(1.32m), Terms(1, 1.33m, 1), Terms(1, 1.33m, 1))!.Text);

    [Fact]
    public void The_minimum_is_checked_against_the_automatic_quantity()
    {
        var refusal = Why(Bid(1.40m, 130), null, null, auto: 120);
        Assert.Equal((ErrorCode.MinimumTooHigh, "Your minimum can be at most 120 kg"), (refusal!.Code, refusal.Text));
        Assert.Null(Why(Bid(1.40m, 120), null, null, auto: 120));
    }

    [Theory]
    [InlineData(160, 1.35)] // not below the base
    [InlineData(0, 1.20)]   // from 0
    [InlineData(160, 0)]    // no price
    public void Steps_must_be_below_the_base_and_from_more_than_zero(decimal from, decimal price) =>
        Assert.Equal(ErrorCode.Invalid, Why(Bid(1.30m, null, new PriceStep(from, price)), null, null)!.Code);

    [Fact]
    public void Larger_steps_need_lower_prices_and_at_most_three()
    {
        Assert.Equal(ErrorCode.Invalid, Why(Bid(1.50m, null, new PriceStep(100, 1.40m), new PriceStep(200, 1.45m)), null, null)!.Code);
        Assert.Equal(ErrorCode.Invalid, Why(Bid(1.50m, null, new PriceStep(100, 1.40m), new PriceStep(200, 1.35m), new PriceStep(300, 1.30m), new PriceStep(400, 1.25m)), null, null)!.Code);
        Assert.Null(Why(Bid(1.50m, null, new PriceStep(100, 1.40m), new PriceStep(200, 1.35m), new PriceStep(300, 1.30m)), null, null));
    }

    [Fact]
    public void Ties_go_to_the_lower_seq() =>
        Assert.Equal(3, Auction.Leader([Terms(5, 1.31m, 9), Terms(3, 1.31m, 4), Terms(4, 1.40m, 1)], 120)!.BidId);

    [Fact]
    public void The_lowest_is_calculated_again_when_the_quantity_crosses_a_step()
    {
        Auction.Terms[] bids = [Terms(1, 1.45m, 1, new PriceStep(160, 1.35m)), Terms(2, 1.40m, 2)];
        Assert.Equal(2, Auction.Leader(bids, 120)!.BidId);
        Assert.Equal(1, Auction.Leader(bids, 160)!.BidId);
        Assert.Null(Auction.Leader([], 120));
    }

    [Fact]
    public void KeptSteps_of_product_6_removes_the_step_that_is_not_below_the_new_base() =>
        Assert.Empty(Auction.KeptSteps(1.33m, [new PriceStep(160, 1.35m)]));

    [Fact]
    public void KeptSteps_keeps_lower_steps() =>
        Assert.Equal([new PriceStep(200, 1.30m)], Auction.KeptSteps(1.33m, [new PriceStep(160, 1.35m), new PriceStep(200, 1.30m)]));

    [Fact]
    public void AutoQuantity_counts_automatic_wishes_at_or_above_the_price() =>
        Assert.Equal(30m, Auction.AutoQuantity([(10, 1.60m, true), (20, 1.31m, true), (5, 1.30m, true), (40, 1.70m, false), (7, null, false)], 1.31m));

    [Fact]
    public void A_price_or_step_below_the_floor_is_refused()
    {
        Assert.Equal(ErrorCode.BelowFloor, Why(Bid(0.79m), null, null)!.Code);
        Assert.Equal("Every price, also of a step, must be at least 0.80 ₾ in this auction (half the ceiling).", Why(Bid(1.00m, null, new PriceStep(100, 0.70m)), null, null)!.Text);
        Assert.Null(Why(Bid(0.80m), null, null));
    }
}
