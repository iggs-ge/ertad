using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Tests.Domain;

/// <summary>TECHNICAL.md 19 "Calendar (v5)": Orthodox Easter, seasons, hand-on, service windows, ISO weeks.</summary>
public class CalendarV5Tests
{
    private static DateOnly Day(int y, int m, int d) => new(y, m, d);

    [Theory]
    [InlineData(2026, 4, 12)]
    [InlineData(2027, 5, 2)]
    [InlineData(2028, 4, 16)]
    [InlineData(2030, 4, 28)]
    public void Orthodox_Easter(int year, int month, int day) => Assert.Equal(Day(year, month, day), Calendar.Easter(year));

    private static readonly Season Firewood = new() { Name = "Firewood and gas", Rule = SeasonRule.Fixed, FromMonth = 9, FromDay = 1, ToMonth = 12, ToDay = 31 };
    private static readonly Season Winter = new() { Name = "Winter", Rule = SeasonRule.Fixed, FromMonth = 12, FromDay = 15, ToMonth = 1, ToDay = 15 };
    private static readonly Season EasterFeast = new() { Name = "Easter feast", Rule = SeasonRule.Easter, FromOffset = -21, ToOffset = -1 };

    [Fact]
    public void Season_dates_fixed_across_the_new_year_and_from_Easter()
    {
        Assert.Equal((Day(2026, 9, 1), Day(2026, 12, 31)), Calendar.SeasonDates(Firewood, 2026));
        Assert.Equal((Day(2026, 12, 15), Day(2027, 1, 15)), Calendar.SeasonDates(Winter, 2026));
        Assert.Equal((Day(2027, 4, 11), Day(2027, 5, 1)), Calendar.SeasonDates(EasterFeast, 2027));
    }

    [Fact]
    public void A_season_on_29_February_is_the_28th_in_a_year_without_it()
    {
        var leap = new Season { Name = "Leap", Rule = SeasonRule.Fixed, FromMonth = 2, FromDay = 1, ToMonth = 2, ToDay = 29 };
        Assert.Equal((Day(2027, 2, 1), Day(2027, 2, 28)), Calendar.SeasonDates(leap, 2027));
        Assert.Equal((Day(2028, 2, 1), Day(2028, 2, 29)), Calendar.SeasonDates(leap, 2028));
        Assert.True(Calendar.InSeason(leap, Day(2027, 2, 28)));
    }

    [Fact]
    public void In_season_end_and_next_start()
    {
        Assert.True(Calendar.InSeason(Firewood, Day(2026, 12, 8)));
        Assert.False(Calendar.InSeason(Firewood, Day(2027, 1, 2)));
        Assert.True(Calendar.InSeason(Winter, Day(2027, 1, 10))); // the occurrence of 2026 runs into 2027
        Assert.False(Calendar.InSeason(Winter, Day(2027, 1, 16)));
        Assert.Equal(Day(2026, 12, 31), Calendar.SeasonEndFor(Firewood, Day(2026, 12, 8)));
        Assert.Equal(Day(2027, 12, 31), Calendar.SeasonEndFor(Firewood, Day(2027, 1, 1))); // made after this year's event: waits for next year's
        Assert.Equal(Day(2027, 1, 15), Calendar.SeasonEndFor(Winter, Day(2027, 1, 3)));
        Assert.Equal(Day(2026, 12, 8), Calendar.NextSeasonStart(Firewood, Day(2026, 12, 8)));
        Assert.Equal(Day(2027, 9, 1), Calendar.NextSeasonStart(Firewood, Day(2027, 1, 1)));
        Assert.Equal(Day(2027, 4, 11), Calendar.NextSeasonStart(EasterFeast, Day(2026, 12, 8)));
    }

    [Fact]
    public void Hand_on_until_counts_hand_on_hours_from_the_full_minute()
    {
        var at = Calendar.At(Day(2026, 12, 20), new TimeOnly(18, 5)).AddSeconds(30);
        Assert.Equal(Calendar.At(Day(2026, 12, 22), new TimeOnly(18, 5)), Calendar.HandOnUntil(at, Rules.Default));
        Assert.Equal(Calendar.At(Day(2026, 12, 21), new TimeOnly(6, 5)), Calendar.HandOnUntil(at, Rules.Default with { HandOnHours = 12 }));
    }

    [Fact]
    public void Service_windows()
    {
        var w = new BidWindow(Day(2026, 12, 19), new TimeOnly(10, 0), new TimeOnly(14, 0), 8);
        Assert.Equal(Calendar.At(Day(2026, 12, 19), new TimeOnly(10, 0)), Calendar.WindowStart(w));
        Assert.Equal(Calendar.At(Day(2026, 12, 19), new TimeOnly(14, 0)), Calendar.WindowEnd(w));
        Assert.True(Calendar.WindowOk(w));
        Assert.False(Calendar.WindowOk(w with { To = new TimeOnly(15, 0) })); // 5 h
        Assert.False(Calendar.WindowOk(w with { To = new TimeOnly(10, 0) }));
        Assert.False(Calendar.WindowOk(w with { Visits = 0 }));
        Assert.False(Calendar.WindowOk(w with { Visits = 501 }));
        Assert.True(Calendar.WindowOk(w with { Visits = 500 }));
    }

    [Fact]
    public void Iso_week_at_the_turn_of_the_year()
    {
        Assert.Equal(53, Calendar.IsoWeek(Day(2026, 12, 31)));
        Assert.Equal(53, Calendar.IsoWeek(Day(2027, 1, 3)));
        Assert.Equal(1, Calendar.IsoWeek(Day(2027, 1, 4)));
        Assert.Equal(50, Calendar.IsoWeek(Day(2026, 12, 8)));
    }
}
