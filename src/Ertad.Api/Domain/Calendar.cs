using Ertad.Data;

namespace Ertad.Domain;

/// <summary>Days and deadlines of product chapter 4 and TECHNICAL.md 4. Times are UTC, days are days in Tbilisi (UTC+4, no summer time).</summary>
public static class Calendar
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(4);
    private static readonly TimeOnly Evening = new(20, 0), Noon = new(12, 0);
    /// <summary>A late start needs this much time before the closing (product 4).</summary>
    public static readonly TimeSpan LateStartLeast = TimeSpan.FromHours(12);

    public static DateTimeOffset At(DateOnly day, TimeOnly time) => new DateTimeOffset(day.ToDateTime(time), Offset).ToUniversalTime();
    public static DateTimeOffset StartOf(DateOnly day) => At(day, TimeOnly.MinValue);
    public static DateTimeOffset EndOf(DateOnly day) => StartOf(day.AddDays(1));
    public static DateOnly Day(DateTimeOffset time) => DateOnly.FromDateTime(time.ToOffset(Offset).DateTime);
    public static DateOnly DayOf(DateTimeOffset time) => Day(time);
    public static TimeOnly TimeOf(DateTimeOffset time) => TimeOnly.FromDateTime(time.ToOffset(Offset).DateTime);

    /// <summary>Rounded down to the minute.</summary>
    public static DateTimeOffset Minute(DateTimeOffset now) => new(now.UtcTicks / TimeSpan.TicksPerMinute * TimeSpan.TicksPerMinute, TimeSpan.Zero);
    /// <summary>Every "N h" deadline, from the full minute.</summary>
    public static DateTimeOffset In(DateTimeOffset now, int hours) => Minute(now).AddHours(hours);

    public static bool IsDeliveryDay(DateOnly first, DateOnly day) => day >= first && (day.DayNumber - first.DayNumber) % 7 == 0;
    public static int DayNumber(DateOnly first, DateOnly day) => (day.DayNumber - first.DayNumber) / 7;
    public static bool Fits(Rhythm rhythm, int dayNumber) => dayNumber % Weeks(rhythm) == 0;
    public static int Weeks(Rhythm rhythm) => rhythm switch { Rhythm.Weekly => 1, Rhythm.Every2Weeks => 2, _ => 4 };

    /// <summary>The delivery days of an area, from <paramref name="from"/> on.</summary>
    public static IEnumerable<DateOnly> DeliveryDays(DateOnly first, DateOnly from)
    {
        var day = from <= first ? first : first.AddDays((from.DayNumber - first.DayNumber + 6) / 7 * 7);
        for (; ; day = day.AddDays(7))
            yield return day;
    }

    // ---- The auction ----

    public static DateTimeOffset ClosesAt(DateOnly d, Category c, Rules r) =>
        At(d.AddDays(-(c == Category.HomeElectronics ? r.CloseDaysBeforeHomeElectronics : r.CloseDaysBefore)), Evening);
    public static DateTimeOffset OpensAt(DateTimeOffset c, Rules r) => c.AddHours(-r.AuctionHours);
    public static DateTimeOffset MakeWishesAt(DateOnly d, Category c, Rules r) => ClosesAt(d, c, r).AddDays(-7);
    /// <summary>The latest end of an auction: C + anti-sniping maximum.</summary>
    public static DateTimeOffset LatestEnd(DateTimeOffset c, Rules r) => c.AddMinutes(r.AntiSnipingMaxMinutes);

    /// <summary>A bid in the last minutes moves the end to 5 minutes after it, never beyond C + 60 min and never earlier than now.</summary>
    public static DateTimeOffset Extended(DateTimeOffset endsAt, DateTimeOffset bidAt, DateTimeOffset c, Rules r)
    {
        if (bidAt < endsAt.AddMinutes(-r.AntiSnipingMinutes))
            return endsAt;
        var moved = Minute(bidAt).AddMinutes(r.AntiSnipingMinutes);
        var latest = LatestEnd(c, r);
        return Max(endsAt, moved < latest ? moved : latest);
    }

    private static DateTimeOffset Max(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;

    /// <summary>D - 2 to D, only days that the supplier would still learn of 24 h before, with the latest end of the auction.</summary>
    public static DateOnly[] BidDays(DateOnly d, DateTimeOffset c, Rules r)
    {
        var decided = LatestEnd(c, r).AddHours(r.AnswerHours + r.AcceptHours);
        return [.. new[] { d.AddDays(-2), d.AddDays(-1), d }.Where(day => !TooLate(decided, day))];
    }

    /// <summary>The supplier would learn of the order less than 24 h before its day.</summary>
    public static bool TooLate(DateTimeOffset decidedBy, DateOnly d) => decidedBy.AddHours(24) > StartOf(d);

    /// <summary>An auction whose opening passed still opens when at least 12 h are left.</summary>
    public static bool CanStartLate(DateTimeOffset c, DateTimeOffset now) => c - now >= LateStartLeast;

    // ---- Delivery ----

    /// <summary>Delivered late or not delivered: the next day at 12:00.</summary>
    public static DateTimeOffset LateUntil(DateOnly d) => At(d.AddDays(1), Noon);
    public static DateTimeOffset CollectUntil(DateOnly d, Rules r) => EndOf(d.AddDays(r.CollectDays));
}
