using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Tests.Domain;

/// <summary>Product chapter 4 and TECHNICAL.md 4. D is Saturday 26 December 2026.</summary>
public class CalendarTests
{
    private static readonly DateOnly D = new(2026, 12, 26);
    private static readonly Rules R = Rules.Default;
    private static readonly OpenDays MonSat = Calendar.EveryDay & ~OpenDays.Sun;
    private static DateTimeOffset At(int day, int hour, int minute = 0) => Calendar.At(new DateOnly(2026, 12, day), new TimeOnly(hour, minute));

    [Fact]
    public void The_normal_week_to_the_minute()
    {
        var c = Calendar.ClosesAt(D, false, R);
        Assert.Equal(At(20, 20), c);
        Assert.Equal(At(18, 20), Calendar.OpensAt(c, R));
        Assert.Equal(At(13, 20), Calendar.MakeWishesAt(D, false, R));
        var answerUntil = Calendar.In(c, R.AnswerHours);
        Assert.Equal(At(21, 20), answerUntil);
        Assert.Equal(At(22, 8), Calendar.In(answerUntil, R.AcceptHours));
        Assert.Equal([new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 25), D], Calendar.BidDays(D, c, R));
    }

    [Fact]
    public void A_deadline_on_the_day_itself_reads_today_in_Tbilisi_time()
    {
        Assert.Equal("today, Mon 21 Dec, 20:00", Texts.Time(At(21, 20), At(21, 10, 1)));
        Assert.Equal("Mon 21 Dec, 20:00", Texts.Time(At(21, 20), At(20, 23, 59)));
        Assert.Equal("Tue 22 Dec, 01:00", Texts.Time(At(22, 1), At(21, 23))); // midnight in Tbilisi, not UTC
    }

    [Fact]
    public void A_long_lead_category_closes_13_days_before() =>
        Assert.Equal(At(13, 20), Calendar.ClosesAt(D, true, R));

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
        Assert.Equal(Calendar.StartOf(new DateOnly(2026, 12, 29)), Calendar.CollectUntil(D, R, Calendar.EveryDay));
        Assert.Equal(Calendar.StartOf(new DateOnly(2026, 12, 27)), Calendar.EndOf(D));
    }

    /// <summary>8.7: the one conversion of old free-text hours at start.</summary>
    [Theory]
    [InlineData("Every day 9:00 to 20:00", "", "09:00", "20:00")]
    [InlineData("9:00 to 20:00", "", "09:00", "20:00")]
    [InlineData("Mon to Sat 9:00 to 19:00", "Sunday", "09:00", "19:00")]
    [InlineData("Mon-Fri 9-18", "Saturday,Sunday", "09:00", "18:00")]
    [InlineData("Fri to Mon 10:00 to 16:00", "Tuesday,Wednesday,Thursday", "10:00", "16:00")]
    [InlineData("Mon, Wed and Fri 10-18", "Sunday,Tuesday,Thursday,Saturday", "10:00", "18:00")]
    [InlineData("Every day 9-20, closed on Sundays", "Sunday", "09:00", "20:00")]
    [InlineData("Monday to Saturday 9:00 to 19:00; closed Sunday", "Sunday", "09:00", "19:00")]
    [InlineData("By appointment", "", "09:00", "19:00")]
    public void Old_hours_are_read_once_into_open_days_and_times(string hours, string closed, string opens, string closes)
    {
        var (days, from, to) = Calendar.ReadOldHours(hours);
        var shut = closed.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<DayOfWeek>).ToList();
        Assert.All(Enum.GetValues<DayOfWeek>(), d => Assert.Equal(!shut.Contains(d), Calendar.IsOpen(days, d)));
        Assert.Equal((TimeOnly.Parse(opens), TimeOnly.Parse(closes)), (from, to));
    }

    [Fact]
    public void Hours_text_is_made_from_the_ticks()
    {
        var monSat = Calendar.Days([Weekday.Mon, Weekday.Tue, Weekday.Wed, Weekday.Thu, Weekday.Fri, Weekday.Sat]);
        Assert.Equal("Mon–Sat 9:00–19:00", Calendar.HoursText(monSat, new TimeOnly(9, 0), new TimeOnly(19, 0)));
        Assert.StartsWith("Every day", Calendar.HoursText(Calendar.EveryDay, new TimeOnly(9, 0), new TimeOnly(20, 0)));
    }

    [Fact]
    public void Address_window_and_payout_times()
    {
        Assert.Equal(At(25, 10), Calendar.AddressFrom(D));
        Assert.Equal(At(28, 20), Calendar.PayoutAt(At(28, 18, 10)));
        Assert.Equal(At(29, 20), Calendar.PayoutAt(At(28, 20, 30)));
        Assert.Equal(At(28, 20), Calendar.PayoutAt(At(28, 20)));
        Assert.Equal(At(28, 20), Calendar.LastPayoutAt(At(29, 19, 59)));
        Assert.Equal(At(29, 3), Calendar.NextReconcile(At(28, 3)));
    }

    [Fact]
    public void The_last_day_to_collect_moves_to_the_next_open_day()
    {
        var friday = new DateOnly(2026, 12, 18);
        Assert.Equal(new DateOnly(2026, 12, 21), Calendar.LastCollectDay(friday, R, MonSat)); // D + 2 is a Sunday
        Assert.Equal(Calendar.StartOf(new DateOnly(2026, 12, 22)), Calendar.CollectUntil(friday, R, MonSat));
        Assert.Equal(new DateOnly(2026, 12, 20), Calendar.LastCollectDay(friday, R, Calendar.EveryDay));
        Assert.Equal(new DateOnly(2026, 12, 20), Calendar.LastCollectDay(friday, R, null));
        Assert.Equal(new DateOnly(2026, 12, 21), Calendar.LastCollectDay(new DateOnly(2026, 12, 19), R, MonSat)); // Monday, open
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

    [Fact]
    public void Gave_up_until_is_the_offer_end_plus_6_hours_for_each_offer_left()
    {
        var offerUntil = new DateTimeOffset(2026, 12, 22, 15, 0, 0, TimeSpan.FromHours(4));
        Assert.Equal(offerUntil.AddHours(6), Calendar.GaveUpUntil(offerUntil, 1, Rules.Default));
        Assert.Equal(offerUntil, Calendar.GaveUpUntil(offerUntil, 0, Rules.Default));
    }

    [Fact]
    public void An_answer_after_a_takeover_that_would_end_in_the_night_ends_at_noon_but_never_after_the_delivery_day_starts()
    {
        Assert.Equal(At(21, 23, 2), Calendar.AnswerAfterTakeover(At(21, 11, 2), 12, D)); // evening: as it is
        Assert.Equal(At(22, 12), Calendar.AnswerAfterTakeover(At(21, 21, 2), 12, D)); // would be Tue 09:02: noon
        Assert.Equal(At(22, 12), Calendar.AnswerAfterTakeover(At(21, 12), 12, D)); // midnight: noon
        Assert.Equal(At(22, 0), Calendar.AnswerAfterTakeover(At(21, 21, 2), 12, new DateOnly(2026, 12, 22))); // the delivery day starts first
    }
}
