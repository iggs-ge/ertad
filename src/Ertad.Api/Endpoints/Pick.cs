namespace Ertad.Endpoints;

/// <summary>A choice in an address, written as in the JSON ("notSent"). Without this the framework only knows "NotSent".</summary>
public readonly record struct Pick<T>(T Value) where T : struct, Enum
{
    public static bool TryParse(string? text, out Pick<T> pick)
    {
        var known = Enum.TryParse<T>(text, ignoreCase: true, out var value) && char.IsAsciiLetter(text![0]) && Enum.IsDefined(value);
        pick = new Pick<T>(value);
        return known;
    }
}
