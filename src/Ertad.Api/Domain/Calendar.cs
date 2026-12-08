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

    /// <summary>
    /// Until when a household may keep a new way or cancel after a takeover (P-14): N h, but a deadline before noon moves to noon, so a night
    /// never decides for a household that sleeps; never past the start of the delivery day.
    /// </summary>
    public static DateTimeOffset AnswerAfterTakeover(DateTimeOffset now, int hours, DateOnly deliveryDay)
    {
        var until = In(now, hours);
        if (TimeOf(until) < Noon)
            until = At(Day(until), Noon);
        return until < StartOf(deliveryDay) ? until : StartOf(deliveryDay);
    }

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

    /// <summary>C: D − closeDaysBefore, or D − closeDaysBeforeLongLead for a category with a long lead, at 20:00.</summary>
    public static DateTimeOffset ClosesAt(DateOnly d, bool longLead, Rules r) =>
        At(d.AddDays(-(longLead ? r.CloseDaysBeforeLongLead : r.CloseDaysBefore)), Evening);
    public static DateTimeOffset OpensAt(DateTimeOffset c, Rules r) => c.AddHours(-r.AuctionHours);
    public static DateTimeOffset MakeWishesAt(DateOnly d, bool longLead, Rules r) => ClosesAt(d, longLead, r).AddDays(-7);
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

    public static DateTimeOffset Max(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;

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
    /// <summary>The end of the last day to collect at a point open on these days (null: every day).</summary>
    public static DateTimeOffset CollectUntil(DateOnly d, Rules r, OpenDays? open) => EndOf(LastCollectDay(d, r, open));
    /// <summary>The last day to collect, also the day of the 10:00 reminder (M-2.1): D + collectDays, moved on to the next day the point is open (S-1.1 ticks).</summary>
    public static DateOnly LastCollectDay(DateOnly d, Rules r, OpenDays? open)
    {
        var day = d.AddDays(r.CollectDays);
        for (var i = 0; i < 6 && open is { } o && !IsOpen(o, day.DayOfWeek); i++)
            day = day.AddDays(1);
        return day;
    }

    public static bool IsOpen(OpenDays open, DayOfWeek day) => open.HasFlag(Flag(day));
    /// <summary>Monday first, as the ticks are shown.</summary>
    public static OpenDays Flag(DayOfWeek day) => (OpenDays)(1 << (((int)day + 6) % 7));
    public static OpenDays Flag(Weekday day) => (OpenDays)(1 << (int)day);
    public static OpenDays Days(IEnumerable<Weekday> days) => days.Aggregate((OpenDays)0, (all, d) => all | Flag(d));
    public static List<Weekday> Weekdays(OpenDays days) => [.. Enum.GetValues<Weekday>().Where(d => days.HasFlag(Flag(d)))];
    public const OpenDays EveryDay = (OpenDays)127;

    /// <summary>"Mon–Sat 9:00–19:00", "Mon, Wed, Fri 10:00–18:00", "Every day 8:00–20:00": runs of 3 or more days with "–".</summary>
    public static string HoursText(OpenDays days, TimeOnly opens, TimeOnly closes)
    {
        var time = $"{opens:H:mm}–{closes:H:mm}";
        if (days == EveryDay)
            return $"Every day {time}";
        var names = Enum.GetValues<Weekday>().Select(d => (Day: d, Open: days.HasFlag(Flag(d)))).ToList();
        var parts = new List<string>();
        for (var i = 0; i < 7; i++)
        {
            if (!names[i].Open)
                continue;
            var j = i;
            while (j + 1 < 7 && names[j + 1].Open)
                j++;
            if (j - i >= 2)
                parts.Add($"{Name(names[i].Day)}–{Name(names[j].Day)}");
            else
                parts.AddRange(names[i..(j + 1)].Select(n => Name(n.Day)));
            i = j;
        }
        return $"{string.Join(", ", parts)} {time}";
    }

    private static string Name(Weekday d) => d.ToString();

    private static readonly System.Text.RegularExpressions.RegexOptions Ignore = System.Text.RegularExpressions.RegexOptions.IgnoreCase;
    private const string DayPattern = @"\b(mon|tue|wed|thu|fri|sat|sun)[a-z]*\.?";
    private static readonly System.Text.RegularExpressions.Regex ClosedBefore = new(DayPattern + @"\s*(?:is\s*)?closed", Ignore);
    private static readonly System.Text.RegularExpressions.Regex ClosedAfter = new(@"closed\s*(?:on\s*)?" + DayPattern, Ignore);
    private static readonly System.Text.RegularExpressions.Regex Range = new(DayPattern + @"\s*(?:to|till|until|-|–|—)\s*" + DayPattern, Ignore);
    private static readonly System.Text.RegularExpressions.Regex Single = new(DayPattern, Ignore);
    private static readonly System.Text.RegularExpressions.Regex Times = new(@"(\d{1,2})(?::(\d{2}))?\s*(?:-|–|—|to)\s*(\d{1,2})(?::(\d{2}))?", Ignore);

    /// <summary>Once, at start (8.7): old free-text hours to ticks and times. A day named just before (or just after) "closed" is closed; "weekdays" = Mon–Fri;
    /// "Mon to Sat"/"Mon–Sat" = that run; no day named = every day; the first "H:MM–H:MM" (or "H–H") = the times, else 09:00–19:00.</summary>
    public static (OpenDays Days, TimeOnly Opens, TimeOnly Closes) ReadOldHours(string hours)
    {
        var text = hours ?? "";
        static Weekday Of(string name) => (Weekday)Array.IndexOf(new[] { "mon", "tue", "wed", "thu", "fri", "sat", "sun" }, name[..3].ToLowerInvariant());
        OpenDays closed = 0, open = 0;
        foreach (System.Text.RegularExpressions.Match m in ClosedBefore.Matches(text))
            closed |= Flag(Of(m.Groups[1].Value));
        foreach (System.Text.RegularExpressions.Match m in ClosedAfter.Matches(text))
            closed |= Flag(Of(m.Groups[1].Value));
        var rest = ClosedAfter.Replace(ClosedBefore.Replace(text, " "), " ");
        foreach (System.Text.RegularExpressions.Match m in Range.Matches(rest))
            for (int d = (int)Of(m.Groups[1].Value), end = (int)Of(m.Groups[2].Value), n = 0; n < 7; d = (d + 1) % 7, n++)
            {
                open |= Flag((Weekday)d);
                if (d == end)
                    break;
            }
        foreach (System.Text.RegularExpressions.Match m in Single.Matches(Range.Replace(rest, " ")))
            open |= Flag(Of(m.Groups[1].Value));
        var lower = rest.ToLowerInvariant();
        if (lower.Contains("weekday"))
            open |= OpenDays.Mon | OpenDays.Tue | OpenDays.Wed | OpenDays.Thu | OpenDays.Fri;
        if (lower.Contains("weekend"))
            open |= OpenDays.Sat | OpenDays.Sun;
        if (open == 0 || lower.Contains("every day") || lower.Contains("daily"))
            open = EveryDay;
        var days = open & ~closed;
        if (days == 0)
            days = EveryDay;
        var (opens, closes) = (new TimeOnly(9, 0), new TimeOnly(19, 0));
        if (Times.Match(text) is { Success: true } t && int.Parse(t.Groups[1].Value) is var h1 and < 24 && int.Parse(t.Groups[3].Value) is var h2 and <= 24)
        {
            var from = new TimeOnly(h1, t.Groups[2].Success ? int.Parse(t.Groups[2].Value) % 60 : 0);
            var to = h2 == 24 ? new TimeOnly(23, 59) : new TimeOnly(h2, t.Groups[4].Success ? int.Parse(t.Groups[4].Value) % 60 : 0);
            if (from < to)
                (opens, closes) = (from, to);
        }
        return (days, opens, closes);
    }

    /// <summary>10: the supplier sees a door household's address and phone from 10:00 the day before.</summary>
    public static DateTimeOffset AddressFrom(DateOnly d) => At(d.AddDays(-1), new TimeOnly(10, 0));
    /// <summary>P-13: the first 20:00 at or after t (fixed in code).</summary>
    public static DateTimeOffset PayoutAt(DateTimeOffset t)
    {
        var today = At(Day(t), PayoutTime);
        return today >= t ? today : At(Day(t).AddDays(1), PayoutTime);
    }
    /// <summary>The newest 20:00 at or before t.</summary>
    public static DateTimeOffset LastPayoutAt(DateTimeOffset t)
    {
        var today = At(Day(t), PayoutTime);
        return today <= t ? today : At(Day(t).AddDays(-1), PayoutTime);
    }
    public static readonly TimeOnly PayoutTime = new(20, 0);
    /// <summary>Y-8: the next 03:00 strictly after (fixed in code).</summary>
    public static DateTimeOffset NextReconcile(DateTimeOffset after)
    {
        var today = At(Day(after), new TimeOnly(3, 0));
        return today > after ? today : At(Day(after).AddDays(1), new TimeOnly(3, 0));
    }

    /// <summary>Until when other suppliers are asked while an order is passed on: the running offer, then takeoverHours for each offer still possible (7.1).</summary>
    public static DateTimeOffset GaveUpUntil(DateTimeOffset offerUntil, int offersLeft, Rules r) => offerUntil.AddHours(r.TakeoverHours * offersLeft);

    // ---- version 5 ----

    /// <summary>Orthodox Easter as a Gregorian date: Meeus' Julian algorithm + 13 days (valid 1900–2099). 2026 → 12 Apr, 2027 → 2 May.</summary>
    public static DateOnly Easter(int year)
    {
        int a = year % 4, b = year % 7, c = year % 19, d = (19 * c + 15) % 30, e = (2 * a + 4 * b - d + 34) % 7;
        var julian = new DateOnly(year, (d + e + 114) / 31, (d + e + 114) % 31 + 1);
        return julian.AddDays(13);
    }

    /// <summary>One occurrence of a seasonal event: fixed dates (a To before the From runs into the next year) or days from Orthodox Easter.</summary>
    public static (DateOnly From, DateOnly To) SeasonDates(Season s, int year)
    {
        if (s.Rule == SeasonRule.Easter)
            return (Easter(year).AddDays(s.FromOffset!.Value), Easter(year).AddDays(s.ToOffset!.Value));
        // 29 Feb in a year without it is the 28th (an admin season must never make a page fail)
        static DateOnly Day(int y, int month, int day) => new(y, month, Math.Min(day, DateTime.DaysInMonth(y, month)));
        var from = Day(year, s.FromMonth!.Value, s.FromDay!.Value);
        var to = Day(year, s.ToMonth!.Value, s.ToDay!.Value);
        return (from, to < from ? to.AddYears(1) : to);
    }

    public static bool InSeason(Season s, DateOnly d) =>
        new[] { d.Year - 1, d.Year }.Select(y => SeasonDates(s, y)).Any(x => x.From <= d && d <= x.To);

    /// <summary>The end of the first occurrence whose last day is on or after d: the event a wish made on d waits for.</summary>
    public static DateOnly SeasonEndFor(Season s, DateOnly d) =>
        new[] { d.Year - 1, d.Year, d.Year + 1 }.Select(y => SeasonDates(s, y).To).First(to => to >= d);

    /// <summary>d itself while in season, else the nearest start after d ("Opens on 1 Sep").</summary>
    public static DateOnly NextSeasonStart(Season s, DateOnly d) =>
        InSeason(s, d) ? d : new[] { d.Year, d.Year + 1 }.Select(y => SeasonDates(s, y).From).First(from => from > d);

    /// <summary>The captain's time to hand on (M-13): handOnHours from the captain code.</summary>
    public static DateTimeOffset HandOnUntil(DateTimeOffset captainCodeAt, Rules r) => In(captainCodeAt, r.HandOnHours);

    public static DateTimeOffset WindowStart(BidWindow w) => At(w.Day, w.From);
    public static DateTimeOffset WindowEnd(BidWindow w) => At(w.Day, w.To);
    /// <summary>A service window (S-9.1): at most 4 h (fixed in code), 1 to 500 visits.</summary>
    public static bool WindowOk(BidWindow w) => w.From < w.To && w.To - w.From <= TimeSpan.FromHours(4) && w.Visits is >= 1 and <= 500;

    /// <summary>ISO week number, Monday to Sunday.</summary>
    public static int IsoWeek(DateOnly d) => System.Globalization.ISOWeek.GetWeekOfYear(d.ToDateTime(TimeOnly.MinValue));
    /// <summary>The Monday of d's week.</summary>
    public static DateOnly WeekStart(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
}
