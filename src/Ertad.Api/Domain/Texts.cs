using System.Globalization;
using Ertad.Data;

namespace Ertad.Domain;

/// <summary>All sentences with numbers or deadlines that people read (TECHNICAL.md 11). This file: the formats. The other parts: members, suppliers.</summary>
public static partial class Texts
{
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    /// <summary>"Sat 26 Dec"</summary>
    public static string Day(DateOnly day) => day.ToString("ddd d MMM", En);
    /// <summary>"Sun 20 Dec, 20:00"</summary>
    public static string Time(DateTimeOffset time) => time.ToOffset(Calendar.Offset).ToString("ddd d MMM, HH:mm", En);
    /// <summary>"today, Mon 7 Dec, 20:00" on the day itself (R-7: a deadline of hours must not read as days), else as <see cref="Time(DateTimeOffset)"/>.
    /// Only for texts made when they are read, never for stored notifications.</summary>
    public static string Time(DateTimeOffset time, DateTimeOffset now) => (Calendar.Day(time) == Calendar.Day(now) ? "today, " : "") + Time(time);
    /// <summary>"Mon 28 Dec": the last day of the pickup time, which ends at midnight.</summary>
    public static string CollectBy(DateTimeOffset until) => Day(DateOnly.FromDateTime(until.ToOffset(Calendar.Offset).AddMinutes(-1).DateTime));
    /// <summary>"20:00"</summary>
    public static string Clock(DateTimeOffset time) => time.ToOffset(Calendar.Offset).ToString("HH:mm", En);
    /// <summary>"17–20" or "17:30–20"</summary>
    public static string Window(TimeOnly from, TimeOnly to) => $"{Hour(from)}–{Hour(to)}";
    private static string Hour(TimeOnly time) => time.ToString(time.Minute == 0 ? "%H" : "HH:mm", En);
    /// <summary>"1.31 ₾": an amount of money in a sentence (DESIGN.md 8), as the pages write it.</summary>
    public static string Price(decimal price) => Money(price);
    /// <summary>"1.31 ₾ per kg": a price with its unit (DESIGN.md 8).</summary>
    public static string PricePer(decimal price, Unit unit) => $"{Money(price)} {Per(unit)}";
    /// <summary>"1,044.75 ₾", as the pages write it.</summary>
    public static string Money(decimal money) => $"{(money < 0 ? "−" : "")}{Math.Abs(money).ToString("#,##0.00", En)} ₾";
    public static string Number(decimal number) => number.ToString("0.###", En);
    public static string UnitName(Unit unit) => unit switch { Unit.Kg => "kg", Unit.L => "l", Unit.Pack => "pack", Unit.Visit => "visit", Unit.M3 => "m³", _ => "piece" };
    public static string Per(Unit unit) => $"per {UnitName(unit)}";
    /// <summary>"10 kg", "0.5 kg", "2 packs"</summary>
    public static string Amount(decimal amount, Unit unit) =>
        $"{Number(amount)} {UnitName(unit)}{(unit is Unit.Pack or Unit.Piece or Unit.Visit && amount != 1 ? "s" : "")}";
    /// <summary>
    /// The handover's answer to the supplier: "You confirmed potatoes 10 kg, onions 2 kg."; on a captain drop each flat with what it got
    /// in flat number order ("You confirmed flat 5: potatoes 8 kg; flat 12: potatoes 9 kg."), so the supplier can tell which flat got what.
    /// </summary>
    public static string Confirmed(IEnumerable<(string? Flat, string Product, decimal Amount, Unit Unit)> done)
    {
        static string Line((string? Flat, string Product, decimal Amount, Unit Unit) x) => $"{x.Product.ToLowerInvariant()} {Amount(x.Amount, x.Unit)}";
        var list = done.ToList();
        var parts = list.Any(x => x.Flat is not null)
            ? list.GroupBy(x => x.Flat).OrderBy(g => Addresses.FlatOrder(g.Key)).Select(g => $"flat {g.Key}: {string.Join(", ", g.Select(Line))}")
            : list.Select(Line);
        return $"You confirmed {string.Join(list.Any(x => x.Flat is not null) ? "; " : ", ", parts)}.";
    }
    /// <summary>"3 of 6 pieces": the unit once.</summary>
    public static string AmountOf(decimal part, decimal whole, Unit unit) => $"{Number(part)} of {Amount(whole, unit)}";
    public static string Households(int count) => count == 1 ? "1 household" : $"{count} households";
    public static string Products(int count) => count == 1 ? "1 product" : $"{count} products";
    /// <summary>"482 913"</summary>
    public static string RhythmName(Rhythm rhythm) => rhythm switch { Rhythm.Weekly => "every week", Rhythm.Every2Weeks => "every 2 weeks", _ => "every 4 weeks" };
    public static string OwnListName(Rhythm rhythm) => rhythm switch { Rhythm.Weekly => "My weekly list", Rhythm.Every2Weeks => "My 2-week list", _ => "My 4-week list" };
    public static string Code(string code) => code.Length == 6 ? $"{code[..3]} {code[3..]}" : code;

    public static string List(IEnumerable<string> parts, string last = "and")
    {
        var all = parts.ToList();
        return all.Count <= 1 ? string.Concat(all) : $"{string.Join(", ", all.Take(all.Count - 1))} {last} {all[^1]}";
    }
}
