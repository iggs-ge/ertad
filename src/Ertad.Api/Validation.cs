using System.Text.RegularExpressions;
using Ertad.Data;
using Ertad.Domain;

namespace Ertad;

/// <summary>Collects problems per field (G-6). The limits are those of TECHNICAL.md 11.2.</summary>
public sealed partial class Validation
{
    public const int MaxName = 80, MaxEmail = 254, MaxPhone = 30, MaxNote = 300, MaxFreeText = 200, MaxList = 4000, MaxRows = 50, MaxMessage = 2000, MaxText = 1000;
    public const decimal MaxNumber = 100_000;

    private readonly Dictionary<string, List<string>> _errors = [];

    public bool Check(bool ok, string field, string message)
    {
        if (ok)
            return true;
        if (!_errors.TryGetValue(field, out var messages))
            _errors[field] = messages = [];
        messages.Add(message);
        return false;
    }

    /// <summary>Category keys only from the categories table, each once at most (products, supplier profiles, save-on).</summary>
    public bool Categories(IReadOnlyCollection<string>? keys, IReadOnlySet<string> known, string field) =>
        Check(keys is not null && keys.Count <= known.Count && keys.All(known.Contains), field, "Choose categories from the list.");

    /// <summary>A long-lead category (categories.long_lead, ordered long ahead) does not repeat: not in a subscription, a basket or a repeating wish.</summary>
    public bool Repeats(Product product, IReadOnlyDictionary<string, Category> categories, string field) =>
        categories.GetValueOrDefault(product.Category) is not { LongLead: true } category || Check(false, field, $"{category.Name} cannot repeat.");

    public void ThrowIfFailed()
    {
        if (_errors.Count > 0)
            throw new DomainException(ErrorCode.Invalid, "Please check the marked fields.") { Errors = _errors.ToDictionary(e => e.Key, e => e.Value.ToArray()) };
    }

    /// <summary>Checks one thing and throws at once.</summary>
    public static void Run(Action<Validation> checks)
    {
        var validation = new Validation();
        checks(validation);
        validation.ThrowIfFailed();
    }

    public void Text(string? text, string field, int max = MaxName)
    {
        if (Check(!string.IsNullOrWhiteSpace(text) && text.Length <= max && !text.Contains('\0'), field, $"Enter a text of up to {max} characters."))
            OneLine(text!, field, max);
    }

    public void OptionalText(string? text, string field, int max = MaxNote)
    {
        if (Check(text is null || (text.Length <= max && !text.Contains('\0')), field, $"Use up to {max} characters."))
            OneLine(text ?? "", field, max);
    }

    /// <summary>Names are one line. They are also in the subject of an email, where a second line is not possible.</summary>
    private void OneLine(string text, string field, int max) =>
        Check(max > MaxName || !text.Trim().Any(char.IsControl), field, "Write this in one line.");

    public void Email(string? email, string field = "email") =>
        Check(email is not null && email.Length <= MaxEmail && EmailForm().IsMatch(email.Trim()), field, "Enter an email address like name@example.com.");

    public void Phone(string? phone, string field = "phone") =>
        Check(phone is null || (phone.Length <= MaxPhone && PhoneForm().IsMatch(phone)), field, "Use digits, spaces, + and -, up to 30 characters.");

    public void Password(string? password) =>
        Check(password is { Length: >= 10 and <= 200 }, "password", "Use at least 10 characters.");

    public void Range(decimal value, decimal min, decimal max, string field) =>
        Check(value >= min && value <= max, field, $"Enter a number from {Texts.Number(min)} to {Texts.Number(max)}.");

    public bool Price(decimal? price, string field, bool mayBeZero = false) =>
        Check(price is null || ((mayBeZero ? price >= 0 : price > 0) && price <= MaxNumber && decimal.Round(price.Value, 2) == price), field,
            mayBeZero ? "Enter a price with at most 2 decimals, or 0." : "Enter a price above 0 with at most 2 decimals.");

    public bool Amount(decimal amount, string field) =>
        Check(amount > 0 && amount <= MaxNumber && decimal.Round(amount, 3) == amount, field, "Enter an amount above 0 with at most 3 decimals.");

    /// <summary>An amount a household can want.</summary>
    public void AmountOf(Product product, decimal amount, string field, decimal most)
    {
        if (!Amount(amount, field))
            return;
        if (Check(amount % product.Smallest == 0, field, $"It is sold in steps of {Texts.Amount(product.Smallest, product.Unit)}."))
            Check(amount <= most, field, $"At most {Texts.Amount(most, product.Unit)} for one household.");
    }

    public void HighestPrice(decimal? maxPrice, bool autoBuy, string path = "")
    {
        Price(maxPrice, path + "maxPrice");
        Check(!autoBuy || maxPrice is not null, path + "maxPrice", "To buy automatically we need your highest price.");
    }

    public static string? Trim(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    [GeneratedRegex(@"^[^\s@<>,;""]+@[^\s@<>,;""]+\.[^\s@<>,;""]+$")] private static partial Regex EmailForm();
    [GeneratedRegex(@"^[0-9 +\-]+$")] private static partial Regex PhoneForm();
}
