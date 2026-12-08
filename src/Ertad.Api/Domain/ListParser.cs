using System.Globalization;
using System.Text.RegularExpressions;
using Ertad.Data;

namespace Ertad.Domain;

public sealed record ParsedRow(string Written, Product? Product, decimal? Amount, HowOften HowOften, string FreeText, string? FreeAmount,
    decimal? MaxPrice, List<string> Notes, List<NearProduct> Near);
public sealed record NearProduct(Product Product, decimal Amount, List<string> Notes);

/// <summary>Reads a written list (M-3.3 to M-3.5): "milk 4 l weekly, 2 kg rice, washing powder monthly max 25".</summary>
public static partial class ListParser
{
    /// <param name="most">What one household may want of a product (Product.MostFor); its own most when not given.</param>
    public static List<ParsedRow> Parse(string text, IReadOnlyList<Product> products, Func<Product, decimal>? most = null) =>
        [.. Separator().Split(text).Select(p => p.Trim()).Where(p => p.Length > 0).Select(p => ParseRow(p, products, most ?? (x => x.Most)))];

    private static ParsedRow ParseRow(string written, IReadOnlyList<Product> products, Func<Product, decimal> most)
    {
        var rest = written;
        var maxPrice = Take(ref rest, HighestPrice(), m => Number(m.Groups["number"].Value));
        var howOften = Take(ref rest, TwoWeeks(), _ => (HowOften?)HowOften.Every2Weeks) ?? Take(ref rest, FourWeeks(), _ => (HowOften?)HowOften.Every4Weeks)
            ?? Take(ref rest, OneWeek(), _ => (HowOften?)HowOften.Weekly) ?? HowOften.Once;
        string? freeAmount = null;
        (decimal Number, string Unit)? amount = Take(ref rest, AmountWithUnit(), m =>
        {
            freeAmount = m.Value.Trim();
            return ((decimal, string)?)(Number(m.Groups["number"].Value) ?? 0, m.Groups["unit"].Value.ToLowerInvariant());
        });
        rest = Edges().Replace(Spaces().Replace(rest, " "), "");
        if (rest.Length == 0)
            (rest, freeAmount, amount) = (written, null, null);

        var product = ProductSearch.Match(products, rest);
        var (value, notes) = product is null ? ((decimal?)null, new List<string>()) : AmountFor(product, amount, most(product));
        return new ParsedRow(written, product, value, howOften, rest, freeAmount, maxPrice, notes,
            product is not null ? [] : [.. ProductSearch.Similar(products, rest).Select(p => new NearProduct(p, AmountFor(p, amount, most(p)).Amount, AmountFor(p, amount, most(p)).Notes))]);
    }

    /// <summary>The written amount in the unit of the product, rounded up to its smallest amount.</summary>
    private static (decimal Amount, List<string> Notes) AmountFor(Product product, (decimal Number, string Unit)? written, decimal most)
    {
        if (written is not { Number: > 0 } w)
            return (product.Smallest, []);
        var notes = new List<string>();
        var (factor, unit) = w.Unit switch
        {
            "" => (1m, product.Unit),
            "g" or "გ" => (0.001m, Unit.Kg),
            "ml" or "მლ" => (0.001m, Unit.L),
            "kg" or "კგ" => (1m, Unit.Kg),
            "l" or "ლ" => (1m, Unit.L),
            "pack" or "packs" or "შეკვრა" => (1m, Unit.Pack),
            _ => (1m, Unit.Piece),
        };
        if (unit != product.Unit)
        {
            notes.Add($"We sell this by the {Texts.UnitName(product.Unit)}, so please check the amount.");
            return (product.Smallest, notes);
        }
        var exact = w.Number * factor;
        if (factor != 1)
            notes.Add($"{Texts.Number(w.Number)} {w.Unit} = {Texts.Amount(exact, product.Unit)}");
        var amount = Money.RoundUpTo(exact, product.Smallest);
        if (amount != exact)
            notes.Add($"Rounded up to {Texts.Amount(amount, product.Unit)}, because it is sold in steps of {Texts.Amount(product.Smallest, product.Unit)}.");
        if (amount > most)
            notes.Add($"At most {Texts.Amount(most, product.Unit)} for one household.");
        return (amount, notes);
    }

    private static T? Take<T>(ref string rest, Regex pattern, Func<Match, T?> read)
    {
        var match = pattern.Match(rest);
        if (!match.Success)
            return default;
        rest = rest.Remove(match.Index, match.Length).Insert(match.Index, " ");
        return read(match);
    }

    private static decimal? Number(string text) =>
        decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string Digits = @"(?<number>\d{1,6}(?:[.,]\d{1,3})?)";
    private const string Units = "kg|g|ml|l|packs?|pieces?|pcs|კგ|გ|მლ|ლ|შეკვრა|ცალი";

    [GeneratedRegex(@"[\r\n;]+|(?<!\d),|,(?!\d)")] private static partial Regex Separator();
    [GeneratedRegex(@"\b(?:max|at most|up to|under)\.?\s*" + Digits + @"(?![\d.,]*\s*(?:" + Units + @")\b)(?:\s*(?:gel|lari|ლარი|₾))?(?:\s*(?:per|a)\s+\w+)?", Options)]
    private static partial Regex HighestPrice();
    [GeneratedRegex(@"\b(?:every (?:2|two) weeks|fortnightly)\b", Options)] private static partial Regex TwoWeeks();
    [GeneratedRegex(@"\b(?:monthly|every month|every (?:4|four) weeks|ყოველთვე\w*)\b", Options)] private static partial Regex FourWeeks();
    [GeneratedRegex(@"\b(?:weekly|every week|ყოველკვირ\w*)\b", Options)] private static partial Regex OneWeek();
    [GeneratedRegex(Digits + @"\s*(?<unit>" + Units + @")\b|^\s*" + Digits + @"(?=\s)(?<unit>)", Options)] private static partial Regex AmountWithUnit();
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"^(?:[\s\-–.:•*]|of\s)+|[\s\-–.:]+$", Options)] private static partial Regex Edges();
}
