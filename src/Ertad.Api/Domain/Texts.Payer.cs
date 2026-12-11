using System.Text.RegularExpressions;
using Ertad.Data;

namespace Ertad.Domain;

/// <summary>Sentences of the payer abroad (version 5.1, TECHNICAL.md 8.9, M-12).</summary>
public static partial class Texts
{
    /// <summary>The payer's line of a member notice: the household's name first, built from the title only, so never a code, an address or a phone.</summary>
    public static string ForPayer(NotificationKind kind, string household, string title, string? payer = null) => $"{household}: {Lower(PayerTitle(kind, title, payer))}.";

    /// <summary>The member title as the payer reads it: never "your" for the household's things, and its own card is "your card", not its name.</summary>
    public static string PayerTitle(NotificationKind kind, string title, string? payer = null)
    {
        if (kind == NotificationKind.CodeUsed)
            return "A delivery was confirmed by code";
        var text = title.Replace("Your ", "Their ").Replace("your ", "their ");
        return payer is null ? text : text.Replace($"{payer}'s card", "your card");
    }

    private static string Lower(string text) => text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];

    /// <summary>A household's sentence about money on the payer's card instead of its own (8.9: payer wording on the household's screens).</summary>
    public static string OnPayerCard(string text, string? payer) =>
        payer is null ? text : text.Replace("your saved test card", $"{payer}'s saved card").Replace("your test card", $"{payer}'s card").Replace("your card", $"{payer}'s card")
            .Replace("You said yes", $"{payer} said yes");

    /// <summary>The words for a payer that is not the reader (14.5: a payer never sees another payer).</summary>
    public const string EarlierPayer = "an earlier payer";

    /// <summary>
    /// A sentence written for the household, as its payer reads it (14.5, version 5.1): the household in the third person, the payer's own card and steps as "your" and
    /// "you", any other payer as "an earlier payer". Lines that only the household can act on ("Add yours?", "Change your date?") are left out.
    /// </summary>
    /// <param name="household">The household's name.</param>
    /// <param name="me">The reading payer's name (the views write it where the household reads it).</param>
    /// <param name="others">Names of the household's other payers, ever.</param>
    public static string ToPayer(string text, string household, string me, IEnumerable<string> others)
    {
        var h = household;
        text = LimitReason().Replace(text, m => m.Groups[1].Value == me ? $"Over your limit for {h}: pay it here, or {h} pays it" : $"Over the limit of {EarlierPayer}");
        foreach (var (from, to) in new (string, string)[]
        {
            ("your saved test card", $"{h}'s saved card"), ("your test card", $"{h}'s card"), ("your card", $"{h}'s card"), ("Your bank took back", "The bank took back"),
            ("We said yes for you", $"We said yes for {h}"), ("You said yes", $"{h} said yes"), ("You said no", $"{h} said no"),
            ("You are not bound", $"{h} is not bound"), ("You then have", $"{h} then has"), ("Otherwise we ask you", $"Otherwise we ask {h}"), ("nothing for you", $"nothing for {h}"),
            ("You can change to no", $"{h} can change to no"), ("You can join", $"{h} can join"), ("(your highest", $"({h}'s highest"), ("below your ", $"below {h}'s "),
            ("above your highest price", $"above {h}'s highest price"), ("after your date", $"after {h}'s date"), (" Change your date?", ""), (" Add yours?", ""), (" Share it?", ""),
            ("at your door", $"at {h}'s door"), ("With your captain. Collect it with your code by", $"With the building's captain. {h} collects it by"),
            ("Your captain's role ended.", "The building's captain's role ended."), ("your building's captain", "the building's captain"), ("your captain", "the building's captain"),
            ("Your wish", "The wish"), ("Did you get it?", $"Did {h} get it?"), ("Add your address and phone", $"{h} needs to add an address and phone"),
            ("If you came", $"If {h} came"), ("no longer pays for you", $"no longer pays for {h}"), (" You pay nothing.", ""),
            ("we ask you to pay", $"we ask {h} to pay"), ($"{me} has not saved a card yet", "You have not saved a card yet"),
            ($"{me}'s automatic yeses are stopped", "Your automatic yeses are stopped"), ($"{me} or you can pay it on Pay", $"you or {h} can pay it on Pay"),
            ($"{me} pays by hand for now", "You pay by hand for now"), ($"{me} pays: ", "You pay: "), ($"{me} said yes", "You said yes"), ($"{me}'s saved card", "your saved card"),
            ($"{me}'s card", "your card"), ($"Paid by {me}", "Paid by you"), ($"Added by {me}", "Added by you"), ($"{me} pays", "You pay"),
        })
            text = text.Replace(from, to);
        foreach (var other in others.Where(o => o != me && o.Length > 0))
            text = text.Replace(other, EarlierPayer);
        return SentenceStart().Replace(text, m => m.Groups[1].Value + "An earlier payer");
    }

    [GeneratedRegex(@"Over (.+?)'s monthly limit: pay yourself or ask \1")]
    private static partial Regex LimitReason();

    [GeneratedRegex(@"(^|[.!?:] )an earlier payer")]
    private static partial Regex SentenceStart();

    /// <param name="cap">The limit that applies now: below <paramref name="limit"/> while the payer is new (M-12.2).</param>
    public static string PayerPays(string payer, decimal limit, decimal? cap = null) => cap < limit
        ? $"{payer} pays for your orders, up to {Money(cap.Value)} in any 30 days while {payer} is new on Ertad, then up to {Money(limit)}."
        : $"{payer} pays for your orders, up to {Money(limit)} in any 30 days.";

    /// <summary>Where the household's automatic yeses are held while its payer pays (8.9, M-12.3): the Household page and the notice of a new link.</summary>
    public static string PayerHolds(string payer, bool card, bool stopped, decimal cap) =>
        !card ? $"{payer} has not saved a card yet, so every price is asked: {payer} or you can pay it on Pay."
        : stopped ? $"{payer}'s automatic yeses are stopped for now, so every price is asked: {payer} or you can pay it on Pay."
        : $"Automatic yeses are held on {payer}'s card while they fit {payer}'s limit of {Money(cap)} in any 30 days; above it you are asked and can pay with your own card.";

    /// <summary>An automatic row of My list while the Active payer has no saved card or its automatic yeses are stopped: WishFlow.AtEnd asks every price then (8.9).</summary>
    public static string PayerByHandStatus(Data.Group group, string payer, bool card, bool stopped) =>
        $"You are not bound. When the auction ends on {Time(group.JoinUntil)} or a little later, we ask you to pay. {PayerHolds(payer, card, stopped, 0)}";

    /// <summary>The cards a sentence of the household's /pay names (PRODUCT 7.1): its own, its payer's, or both.</summary>
    public static string Cards(IReadOnlyList<string> payers, bool own) => List([.. own ? ["your card"] : Array.Empty<string>(), .. payers.Select(p => $"{p}'s card")]);

    public static string PayerRoom(decimal room, decimal limit) => $"{Money(room)} left of {Money(limit)} in the last 30 days";

    public static string NoLongerPays(string payer) => $"{payer} no longer pays for you";

    public static string OverLimit(string household, decimal room, decimal limit) => $"This is above your limit for {household}: {PayerRoom(room, limit)}.";

    /// <summary>The household's notice when its payer adds to its list (M-12.4).</summary>
    public static string PayerAdded(string payer, IReadOnlyCollection<string> things) =>
        $"{payer} added {List(things)} to your list. You can remove {(things.Count == 1 ? "it" : "them")} on My list until the money is taken.";

    /// <summary>The household's Household page after its payer link ended (M-12.1), with no new link yet.</summary>
    public static string PayerEndedLine(string payer, DateTimeOffset at) =>
        $"{payer} no longer pays for you since {Time(at)}. Orders already placed go on with that card, and their refunds go back to it.";

    public static string NewPayer(Rules rules) =>
        $"Limit while you are new: {Money(rules.NewPayerLimit)} per 30 days, until {rules.NewPayerConfirmed} deliveries were confirmed by code with no dispute. Deliveries through a building captain do not count.";

    public static string PayerMonth(string month, decimal sent, decimal saved) => $"{month}: you sent {Money(sent)} and saved {Money(saved)}.";
}
