namespace Ertad.Domain;

/// <summary>Seasonal events (TECHNICAL.md 8.12, PRODUCT 7.9).</summary>
public static partial class Texts
{
    public const string SeasonOverText = "The season is over. Keep your wish for next year?";

    /// <summary>An ended seasonOver wish once the question cannot be answered any more (kept, wanted again or too late).</summary>
    public const string SeasonOverDone = "The season is over.";

    /// <summary>`PossibleDay.text` inside the event when no delivery day of it is left in reach: the wish waits and ends with the event (DECISIONS seasons backend #1).</summary>
    public static string NoDayLeft(string season) => $"No delivery day is left in {season}. Your wish waits and ends with the season; you are not bound.";

    /// <summary>"Opens on 1 Sep", with the year when it is not this year's: "Opens on 1 Sep 2027".</summary>
    public static string OpensOn(DateOnly start, DateOnly today) =>
        $"Opens on {ShortDay(start)}{(start.Year == today.Year ? "" : $" {start.Year}")}";

    /// <summary>The status of a waiting wish of a seasonal product before its event opens.</summary>
    public static string SeasonWaiting(DateOnly start, DateOnly today) => $"{OpensOn(start, today)}. You are not bound.";
}
