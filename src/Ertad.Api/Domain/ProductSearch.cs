using System.Text.RegularExpressions;
using Ertad.Data;

namespace Ertad.Domain;

/// <summary>Search over the names and the search words (English and Georgian), without regard to capitals.</summary>
public static partial class ProductSearch
{
    private const double Near = 0.25;

    private enum Rank { StartsWith, WordStartsWith, Contains, None }

    /// <summary>Best first.</summary>
    public static IEnumerable<Product> Find(IEnumerable<Product> products, string text) => Ranked(products, text).Select(r => r.Product);

    /// <summary>The product a person means with a written line, or null when that is not clear enough.</summary>
    public static Product? Match(IEnumerable<Product> products, string text) =>
        Ranked(products, text).FirstOrDefault(r => r.Rank != Rank.Contains).Product;

    /// <summary>Up to three products with a similar name.</summary>
    public static List<Product> Similar(IEnumerable<Product> products, string text)
    {
        var wanted = Trigrams(text);
        return [.. products.Select(p => (Product: p, Score: Names(p).Max(n => Similarity(wanted, Trigrams(n)))))
            .Where(x => x.Score >= Near).OrderByDescending(x => x.Score).ThenBy(x => x.Product.Name).Take(3).Select(x => x.Product)];
    }

    private static IEnumerable<(Product Product, Rank Rank)> Ranked(IEnumerable<Product> products, string text)
    {
        var wanted = Clean(text);
        return wanted.Length == 0 ? [] : products.Select(p => (Product: p, Rank: Names(p).Min(n => RankOf(n, wanted))))
            .Where(x => x.Rank != Rank.None).OrderBy(x => x.Rank).ThenBy(x => x.Product.Name.Length).ThenBy(x => x.Product.Name);
    }

    private static Rank RankOf(string name, string wanted) =>
        name.StartsWith(wanted, StringComparison.Ordinal) ? Rank.StartsWith
        : name.Contains(' ' + wanted, StringComparison.Ordinal) ? Rank.WordStartsWith
        : name.Contains(wanted, StringComparison.Ordinal) ? Rank.Contains
        : Rank.None;

    /// <summary>The name and each of the search words, which are written with commas.</summary>
    private static IEnumerable<string> Names(Product product) =>
        product.SearchWords.Split(',').Prepend(product.Name).Select(Clean).Where(n => n.Length > 0);

    private static string Clean(string text) => Spaces().Replace(text.ToLowerInvariant(), " ").Trim();

    private static HashSet<string> Trigrams(string text)
    {
        var result = new HashSet<string>();
        foreach (Match word in Words().Matches(text.ToLowerInvariant()))
        {
            var padded = $"  {word.Value} ";
            for (var i = 0; i + 3 <= padded.Length; i++)
                result.Add(padded.Substring(i, 3));
        }
        return result;
    }

    private static double Similarity(HashSet<string> a, HashSet<string> b)
    {
        var both = a.Count(b.Contains);
        return both == 0 ? 0 : (double)both / (a.Count + b.Count - both);
    }

    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"\w+")] private static partial Regex Words();
}
