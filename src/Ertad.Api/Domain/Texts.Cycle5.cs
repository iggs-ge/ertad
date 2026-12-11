using Ertad.Data;

namespace Ertad.Domain;

/// <summary>New sentences of version 3, cycle 5 (TECHNICAL.md 11).</summary>
public static partial class Texts
{
    /// <summary>DESIGN.md 9 "Check the totals": a bid's money at what pays automatically now and at all that households want, with the commission per
    /// household order as the payout counts it (P-12, its minimum per order); <paramref name="automatic"/> and <paramref name="all"/> are the amounts of the orders:
    /// "61 kg pay automatically now: 85.40, commission 4.27, you get 81.13. At 110 kg, if every interested household pays: 154.00, commission 7.70, you get 146.30."</summary>
    /// <param name="visits">A service bid (8.11): the visits its windows hold; the amounts beyond them, in join order, are not counted (version 5.2).</param>
    public static string BidTotals(decimal price, IReadOnlyList<PriceStep> steps, decimal percent, decimal minimum, IReadOnlyList<decimal> automatic, IReadOnlyList<decimal> all, Unit unit,
        int? visits = null)
    {
        var wanted = all.Sum();
        (automatic, all) = (Capped(automatic, visits), Capped(all, visits));
        string At(IReadOnlyList<decimal> amounts)
        {
            var (total, commission) = Domain.Money.OrdersAt(Domain.Money.PriceAt(price, steps, amounts.Sum()), amounts, percent, minimum);
            return $"{Money(total)}, commission {Money(commission)}, you get {Money(Domain.Money.Payout(total, commission))}";
        }
        var (auto, every) = (automatic.Sum(), all.Sum());
        var held = every < wanted ? $" (your windows' room; {Amount(wanted, unit)} wanted)" : "";
        if (auto >= every && every > 0)
            return $"All {Amount(every, unit)}{held} pay automatically now: {At(all)}.";
        var whole = $"At {Amount(every, unit)}{held}, if every interested household pays: {At(all)}.";
        return auto > 0 ? $"{Amount(auto, unit)} pay automatically now: {At(automatic)}. {whole}" : $"Nothing pays automatically yet. {whole}";
    }

    /// <summary>The amounts in their order while they fit in <paramref name="visits"/> (a service bid's windows, 8.11); all of them without a limit.</summary>
    public static List<decimal> Capped(IReadOnlyList<decimal> amounts, int? visits)
    {
        var sum = 0m;
        return [.. amounts.TakeWhile(a => visits is not { } most || (sum += a) <= most)];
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
    public const string PayoutText = "Paid at the first 20:00 after the 48-hour report time ends. That is 2 days after the household's code (on a captain drop, after the neighbour's hand-on), 4 days after a handover without code, "
        + "3 days after the last collect day when the goods were not collected; a day later when the report time ends after 20:00. "
        + "An order with an open problem is paid at the first 20:00 after the problem ends. "
        + "Until then the money of an order waits in its held account at the payment provider, not with Ertad. All orders due that day come in one payout, each with its own line.";

    /// <summary>S-1.3: the term every supplier accepts (M-13).</summary>
    public const string NoDirectDeals = "No direct deals with households met through Ertad.";

    /// <summary>S-1.3, P-22: early payout in the sign-up terms.</summary>
    public static string EarlyTerms(Rules r) =>
        $"You can switch it on in Money once you have {r.EarlyMinDone} done orders, no missed order and no lost dispute in {r.RecordDays} days, no open debt, and the new-supplier limit has ended. "
        + $"Then {Number(r.EarlyPayoutPercent)} % of an order's payout is paid at 20:00 on the day of the household's or the captain's code, the rest at the normal payout. "
        + $"Fee: {Number(r.EarlyFeePercent)} % of the order's payout ({Number(r.EarlyFeeProPercent)} % on Pro), taken from the rest. Goods only, not services, and not an order paid by a new payer from abroad. "
        + "If a refund is larger than what the order still holds, the household is refunded in full at once and you owe the difference off your next payouts.";

    /// <summary>P-4a: when the order limit ends, "until 3 deliveries of 50.00 or more, or 3 or more deliveries worth 150.00 together".</summary>
    public static string ShortRecordUntil(Rules r) =>
        $"until {r.NewSupplierDeliveries} deliveries of {Money(r.FreeWinFrom)} or more, or {r.NewSupplierDeliveries} or more deliveries worth {Money(r.NewSupplierDeliveries * r.FreeWinFrom)} together";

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

    /// <summary>8.2, M-5.6: a weak group, for members and visitors.</summary>
    public const string WeakGroup = "Groups this small rarely get a bid. 3 more households usually bring one.";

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

    /// <summary>R-4: "… the supplier offers a refund for 1 kg: 1.31 ₾. Without an answer by Sun 20 Dec, 20:00 you accept it; decline it to keep your claim."</summary>
    public static string PartOffer(Product product, decimal quantity, decimal refund, DateTimeOffset until) =>
        $"{product.Name}: the supplier offers a refund for {Amount(quantity, product.Unit)}: {Money(refund)}. Without an answer by {Time(until)} you accept it; decline it to keep your claim.";

    /// <summary>R-9: a card dispute of this order.</summary>
    /// <param name="payer">Version 5.2: the order was on this payer's card (M-12), so the dispute was the payer's bank's, not the household's.</param>
    /// <param name="shifted">A fraud dispute decided for the supplier at once (3-D Secure and a delivery confirmed by code).</param>
    public static string DisputeText(DisputeState state, decimal amount, string? payer = null, bool shifted = false) => payer is not null ? state switch
    {
        DisputeState.Open => $"{payer}'s bank disputes this payment and took back {Money(amount)}. The payment provider decides.",
        DisputeState.ForHousehold => $"{payer}'s card dispute was decided for {payer}: {Money(amount)} went back to {payer}'s card.",
        _ when shifted => $"{payer}'s bank disputed this payment as fraud. It was decided for the supplier, because {payer} paid with 3-D Secure and the delivery was confirmed by your code: {Money(amount)} stays paid.",
        _ => $"{payer}'s card dispute was decided for the supplier: {Money(amount)} stays paid.",
    } : state switch
    {
        DisputeState.Open => $"Your bank disputes this payment and took back {Money(amount)}. The payment provider decides.",
        DisputeState.ForHousehold => $"The card dispute was decided for you: {Money(amount)} went back to your card.",
        _ => $"The card dispute was decided for the supplier: {Money(amount)} stays paid.",
    };

    /// <summary>8.3 extra-win line.</summary>
    public static string ExtraWin(Rules r, int wins, int leading) =>
        $"If you win this and it ends as your {Nth(r.FreeWins + 1)} or later counted win this month ({Money(r.FreeWinFrom)} or more), {Money(r.FreeExtraWinFee)} comes off its payout. "
        + $"Counted wins so far: {wins}; live auctions you lead: {leading}.";

    /// <summary>"1 order", "4 orders".</summary>
    public static string Count(int n, string noun) => $"{n} {noun}{(n == 1 ? "" : "s")}";
}
