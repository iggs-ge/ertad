using Ertad.Data;

namespace Ertad.Domain;

/// <summary>New sentences of version 3, cycle 5 (TECHNICAL.md 11).</summary>
public static partial class Texts
{
    /// <summary>DESIGN.md 9 "Check the totals": a bid's money at what pays automatically now and at all that households want, with the commission per
    /// household order as the payout counts it (P-12, its minimum per order); <paramref name="automatic"/> and <paramref name="all"/> are the amounts of the orders:
    /// "61 kg pay automatically now: 85.40, commission 4.27, you get 81.13. At 110 kg, if every interested household pays: 154.00, commission 7.70, you get 146.30."</summary>
    public static string BidTotals(decimal price, IReadOnlyList<PriceStep> steps, decimal percent, decimal minimum, IReadOnlyList<decimal> automatic, IReadOnlyList<decimal> all, Unit unit)
    {
        string At(IReadOnlyList<decimal> amounts)
        {
            var (total, commission) = Domain.Money.OrdersAt(Domain.Money.PriceAt(price, steps, amounts.Sum()), amounts, percent, minimum);
            return $"{Plain(total)}, commission {Plain(commission)}, you get {Plain(Domain.Money.Payout(total, commission))}";
        }
        var (auto, every) = (automatic.Sum(), all.Sum());
        if (auto >= every && every > 0)
            return $"All {Amount(every, unit)} pay automatically now: {At(all)}.";
        var whole = $"At {Amount(every, unit)}, if every interested household pays: {At(all)}.";
        return auto > 0 ? $"{Amount(auto, unit)} pay automatically now: {At(automatic)}. {whole}" : $"Nothing pays automatically yet. {whole}";
    }

    /// <summary>R-6 for the supplier: how a dispute is decided, without any household's count.</summary>
    public static string ClaimRuleSupplier(Rules r) =>
        $"A disputed problem is decided by the household's claim record after {r.DecideDays} days: with at most {r.ClaimHalfFrom - 1} refunded dispute in {r.RecordDays} days "
        + $"the claimed quantity is refunded, with {r.ClaimHalfFrom} half of it, with {r.ClaimRefuseFrom} or more nothing. A part you offered and the household declined is always refunded.";

    /// <summary>R-6 for the household, with its own count n (M-8.5).</summary>
    public static string ClaimRuleHousehold(Rules r, int n) =>
        $"If the supplier disputes a problem, it is decided by your claim record after {r.DecideDays} days: you had {n} refunded dispute{(n == 1 ? "" : "s")} in {r.RecordDays} days, so "
        + (n <= r.ClaimHalfFrom - 1 ? "what you claim is refunded." : n < r.ClaimRefuseFrom ? "half of what you claim is refunded." : "nothing is refunded by the rule.");

    /// <summary>R-6 for /how, without a count: "If the supplier disputes it, your claim record decides after 3 days: you get it back in full if you had at most 1 refunded dispute in the last 90 days, half with 2, and nothing with 3 or more."</summary>
    public static string ClaimRuleHow(Rules r)
    {
        var full = r.ClaimHalfFrom - 1;
        var half = r.ClaimRefuseFrom - 1 <= r.ClaimHalfFrom - 1 ? "" : r.ClaimRefuseFrom - 1 == r.ClaimHalfFrom ? $", half with {r.ClaimHalfFrom}" : $", half with {r.ClaimHalfFrom} to {r.ClaimRefuseFrom - 1}";
        return $"If the supplier disputes it, your claim record decides after {r.DecideDays} day{(r.DecideDays == 1 ? "" : "s")}: you get it back in full if you had "
            + (full == 0 ? "no refunded dispute" : $"at most {full} refunded dispute{(full == 1 ? "" : "s")}") + $" in the last {r.RecordDays} days{half}, and nothing with {r.ClaimRefuseFrom} or more.";
    }

    /// <summary>A recovery code in groups of 4: "k7Qm-2xTp-9bWe".</summary>
    public static string RecoveryCode(string code) => string.Join("-", Enumerable.Range(0, (code.Length + 3) / 4).Select(i => code.Substring(i * 4, Math.Min(4, code.Length - i * 4))));

    /// <summary>S-1.3: the payout timing, "not with Ertad" (true of the test provider; a real one must split at the take: Needs the owner 1).</summary>
    public const string PayoutText = "Paid at the first 20:00 after the 48-hour report time ends. That is 2 days after the household's code, 4 days after a handover without code, "
        + "3 days after the last collect day when the goods were not collected; a day later when the report time ends after 20:00. "
        + "An order with an open problem is paid at the first 20:00 after the problem ends. "
        + "Until then the money of an order waits in its held account at the payment provider, not with Ertad. All orders due that day come in one payout, each with its own line.";

    /// <summary>P-4a: when the order limit ends, "until 3 deliveries of 50.00 or more, or 3 or more deliveries worth 150.00 together".</summary>
    public static string ShortRecordUntil(Rules r) =>
        $"until {r.NewSupplierDeliveries} deliveries of {Plain(r.FreeWinFrom)} or more, or {r.NewSupplierDeliveries} or more deliveries worth {Plain(r.NewSupplierDeliveries * r.FreeWinFrom)} together";

    /// <summary>P-4a for /sell.</summary>
    public static string NewSupplierText(Rules r) =>
        $"Limit while your record is short: {ShortRecordUntil(r)}, your auctions and open orders in a category can be worth up to its limit together "
        + "(300.00; Home and electronics 3,000.00).";

    public static string Nth(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    /// <summary>8.2: the result of one ended round.</summary>
    public static string RoundResult(GroupState state, StopReason? reason) => state is GroupState.Done or GroupState.Ordered ? "ordered" : reason switch
    {
        StopReason.NoValidBid or StopReason.NoSupplier => "had no bid",
        StopReason.TooSmall => "too few households",
        StopReason.NobodyPaid or StopReason.BelowMinimum => "nobody paid",
        _ => "stopped",
    };

    /// <summary>A record line whose rounds all had no bid: such a group is offered to other households last (Home).</summary>
    public static bool NoBidRecord(string? record) => record is { } r && r.Contains("had no bid") && !r.Contains(',') && !r.Contains("ordered");

    /// <summary>"Last 3 rounds: 1 ordered, 2 had no bid"; "Last round: …"; null without a round.</summary>
    public static string? RecordLine(List<string> results)
    {
        if (results.Count == 0)
            return null;
        var order = new[] { "ordered", "had no bid", "too few households", "nobody paid", "stopped" };
        var parts = results.GroupBy(r => r).OrderBy(g => Array.IndexOf(order, g.Key)).Select(g => $"{g.Count()} {g.Key}");
        return results.Count == 1 ? $"Last round: {results[0]}" : $"Last {results.Count} rounds: {string.Join(", ", parts)}";
    }

    /// <summary>R-4: "The supplier offers a refund for 1 kg: 1.31 ₾. Accept by Sun 20 Dec, 20:00, or the dispute goes on."</summary>
    public static string PartOffer(Product product, decimal quantity, decimal refund, DateTimeOffset until) =>
        $"{product.Name}: the supplier offers a refund for {Amount(quantity, product.Unit)}: {Money(refund)}. Accept by {Time(until)}, or the dispute goes on.";

    /// <summary>R-9: a card dispute of this order.</summary>
    public static string DisputeText(DisputeState state, decimal amount) => state switch
    {
        DisputeState.Open => $"Your bank disputes this payment and took back {Money(amount)}. The payment provider decides.",
        DisputeState.ForHousehold => $"The card dispute was decided for you: {Money(amount)} went back to your card.",
        _ => $"The card dispute was decided for the supplier: {Money(amount)} stays paid.",
    };

    /// <summary>8.3 extra-win line.</summary>
    public static string ExtraWin(Rules r, int wins, int leading) =>
        $"If you win this and it ends as your {Nth(r.FreeWins + 1)} or later counted win this month ({Plain(r.FreeWinFrom)} or more), {Plain(r.FreeExtraWinFee)} comes off its payout. "
        + $"Counted wins so far: {wins}; live auctions you lead: {leading}.";

    /// <summary>"1 order", "4 orders".</summary>
    public static string Count(int n, string noun) => $"{n} {noun}{(n == 1 ? "" : "s")}";
}
