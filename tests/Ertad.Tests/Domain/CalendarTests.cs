using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Tests.Domain;

/// <summary>Product chapter 4 and TECHNICAL.md 4. D is Saturday 26 December 2026.</summary>
public class CalendarTests
{
    private static readonly DateOnly D = new(2026, 12, 26);
    private static readonly Rules R = Rules.Default;
    private static DateTimeOffset At(int day, int hour, int minute = 0) => Calendar.At(new DateOnly(2026, 12, day), new TimeOnly(hour, minute));

    [Fact]
    public void The_normal_week_to_the_minute()
    {
        var c = Calendar.ClosesAt(D, Category.FreshProduce, R);
        Assert.Equal(At(20, 20), c);
        Assert.Equal(At(18, 20), Calendar.OpensAt(c, R));
        Assert.Equal(At(13, 20), Calendar.MakeWishesAt(D, Category.FreshProduce, R));
        var answerUntil = Calendar.In(c, R.AnswerHours);
        Assert.Equal(At(21, 20), answerUntil);
        Assert.Equal(At(22, 8), Calendar.In(answerUntil, R.AcceptHours));
        Assert.Equal([new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 25), D], Calendar.BidDays(D, c, R));
    }

    [Fact]
    public void Home_electronics_close_13_days_before() =>
        Assert.Equal(At(13, 20), Calendar.ClosesAt(D, Category.HomeElectronics, R));

    [Fact]
    public void In_counts_from_the_full_minute() => Assert.Equal(At(21, 20, 2), Calendar.In(At(20, 20, 2).AddSeconds(37), 24));

    [Fact]
    public void A_bid_in_the_last_five_minutes_moves_the_end()
    {
        var c = At(20, 20);
        Assert.Equal(At(20, 20, 2), Calendar.Extended(c, At(20, 19, 57).AddSeconds(20), c, R));
        Assert.Equal(c, Calendar.Extended(c, At(20, 19, 54, 59), c, R));
        Assert.Equal(c, Calendar.Extended(c, At(20, 19, 0), c, R));
    }

    private static DateTimeOffset At(int day, int hour, int minute, int second) => At(day, hour, minute).AddSeconds(second);

    [Fact]
    public void The_end_is_never_moved_past_C_plus_60_minutes_and_never_back()
    {
        var c = At(20, 20);
        Assert.Equal(At(20, 21), Calendar.Extended(At(20, 20, 58), At(20, 20, 57), c, R));
        Assert.Equal(At(20, 21), Calendar.Extended(At(20, 21), At(20, 20, 59), c, R));
    }

    [Fact]
    public void BidDays_leaves_out_D_minus_2_with_40_answer_hours()
    {
        var c = At(20, 20);
        Assert.Equal([new DateOnly(2026, 12, 25), D], Calendar.BidDays(D, c, R with { AnswerHours = 40 }));
    }

    [Fact]
    public void Late_and_collect_borders()
    {
        Assert.Equal(At(27, 12), Calendar.LateUntil(D));
        Assert.Equal(Calendar.StartOf(new DateOnly(2026, 12, 29)), Calendar.CollectUntil(D, R));
        Assert.Equal(Calendar.StartOf(new DateOnly(2026, 12, 27)), Calendar.EndOf(D));
    }

    [Fact]
    public void TooLate_when_the_supplier_would_learn_of_it_less_than_24_hours_before_the_day()
    {
        Assert.False(Calendar.TooLate(At(24, 0).AddDays(-1), D.AddDays(-2)));
        Assert.True(Calendar.TooLate(At(24, 0).AddDays(-1).AddMinutes(1), D.AddDays(-2)));
    }

    [Fact]
    public void Late_start_opens_with_12_hours_left_and_stops_with_less()
    {
        var c = At(20, 20);
        Assert.True(Calendar.CanStartLate(c, At(20, 8)));
        Assert.False(Calendar.CanStartLate(c, At(20, 8, 1)));
    }

    [Fact]
    public void Delivery_days_and_rhythms_as_in_version_1()
    {
        var first = new DateOnly(2026, 6, 6);
        Assert.Equal(new DateOnly(2026, 12, 26), Calendar.DeliveryDays(first, new DateOnly(2026, 12, 20)).First());
        Assert.True(Calendar.Fits(Rhythm.Every4Weeks, 28));
        Assert.False(Calendar.Fits(Rhythm.Every2Weeks, 27));
    }
}
