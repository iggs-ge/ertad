using System.Text;

namespace Ertad.Domain;

/// <summary>M-10.1 and TECHNICAL.md 7: street, number and flat, the building and street keys and the shown text.</summary>
public static class Addresses
{
    public const int MaxStreet = 100, MaxNumber = 20, MaxFlat = 20;

    private static readonly HashSet<string> StreetWords = ["st", "str", "street", "ქ", "ქუჩა"];

    /// <summary>Lower case, punctuation removed, spaces collapsed, "st", "st.", "str", "str.", "street", "ქ." and "ქუჩა" read as "street".</summary>
    public static string StreetKey(string street)
    {
        var plain = new StringBuilder();
        foreach (var c in street.ToLowerInvariant())
            plain.Append(char.IsPunctuation(c) || char.IsSymbol(c) ? ' ' : c);
        return string.Join(' ', plain.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(w => StreetWords.Contains(w) ? "street" : w));
    }

    public static string NumberKey(string number) => string.Concat(number.ToLowerInvariant().Where(c => !char.IsWhiteSpace(c)));

    /// <summary>"14 Vine St" and "Vine street 14" typed as street "Vine St", number "14" in area 3 → "3|vine street|14".</summary>
    public static string BuildingKey(int areaId, string street, string number) => $"{areaId}|{StreetKey(street)}|{NumberKey(number)}";

    public static string StreetKeyOf(int areaId, string street) => $"{areaId}|{StreetKey(street)}";

    /// <summary>"14 Vine Street"</summary>
    public static string BuildingName(string street, string number) => $"{number} {street}";

    /// <summary>The shown text: "14 Vine Street, flat 3", or "14 Vine Street" for a house.</summary>
    public static string Text(string street, string number, string? flat) => flat is null ? BuildingName(street, number) : $"{BuildingName(street, number)}, flat {flat}";

    /// <summary>Flats in number order: 5, 7, 9, 12, 12a, then flats without a leading number by their text (the captain and the supplier read one list).</summary>
    public static (long Number, string Text) FlatOrder(string? flat)
    {
        var text = flat?.Trim() ?? "";
        var digits = string.Concat(text.TakeWhile(char.IsAsciiDigit));
        return (digits.Length is > 0 and < 18 ? long.Parse(digits) : long.MaxValue, text.ToLowerInvariant());
    }

    /// <summary>One home: the building key and the flat, or an old free-text address, lower case.</summary>
    public static string? AddressKey(string? buildingKey, string? flat, string? address) =>
        buildingKey is not null ? $"{buildingKey}|{flat?.ToLowerInvariant() ?? ""}" : address?.Trim().ToLowerInvariant();
}
