using Ertad.Data;
using Ertad.Flow;

namespace Ertad.Tests.Flow;

/// <summary>Business findings of the review of 2026-12-07.</summary>
public class ReviewTests(TestDatabase database) : FlowTest(database)
{
    [Theory]
    [InlineData("had no bid", true)]
    [InlineData("had no bid,had no bid,had no bid", true)]
    [InlineData("ordered,had no bid,had no bid", false)]
    [InlineData("had no bid,too few households", false)]
    public void A_record_of_rounds_that_all_had_no_bid_puts_the_group_last_on_Home(string rounds, bool last) =>
        Assert.Equal(last, global::Ertad.Domain.Texts.NoBidRecord(global::Ertad.Domain.Texts.RecordLine([.. rounds.Split(',')])));

    [Fact]
    public async Task A_free_text_wish_nobody_matched_in_7_days_is_answered_by_itself_and_is_no_case_any_more()
    {
        var home = await Household();
        var wish = await Run(home.Actor, async work => await WishFlow.AddFreeText(work, await work.Household(home.Id), "gluten free flour", null, null, null));
        await GoTo(Clock.Now.AddDays(6));
        Assert.Contains(await Look(Admin.UserId, Views.AdminViews.Cases), c => c.Kind == CaseKind.FreeText);
        await GoTo(Clock.Now.AddDays(1).AddMinutes(1));
        var now = await Now(wish);
        Assert.Equal((WishState.Ended, WishEnd.CannotGet), (now.State, now.EndReason));
        Assert.DoesNotContain(await Look(Admin.UserId, Views.AdminViews.Cases), c => c.Kind == CaseKind.FreeText);
    }

    [Fact]
    public async Task Many_small_deliveries_end_the_order_limit_of_a_short_record()
    {
        var sales = await Sales(4, Way.Door, amounts: 30m); // 45.00 each: none of them is 50.00 or more
        var seller = sales[0].Seller;
        await GoTo(At(26, 18));
        foreach (var sale in sales.Take(3))
            await Handover(seller, sale.Buyers[0].Wish);
        await GoTo(At(27, 10));
        await Handover(seller, sales[3].Buyers[0].Wish); // late, still delivered: paid out a day later
        await GoTo(At(28, 20, 1));
        await using (var db = Db())
            Assert.True(await BidFlow.RecordShort(db, seller.Id, Rules.Default)); // 3 deliveries, 135.00 together
        await GoTo(At(29, 20, 1));
        await using (var db = Db())
            Assert.False(await BidFlow.RecordShort(db, seller.Id, Rules.Default)); // 4 deliveries, 180.00 together
    }
}
