using Ertad.Data;

namespace Ertad.Domain;

/// <summary>The sentences that came with version 3 (TECHNICAL.md 11, 6.3, 14.3).</summary>
public static partial class Texts
{
    /// <summary>The bid form's rate (P-12), with the minimum per household order when there is one.</summary>
    public static string RateText(decimal rate, decimal minimum) =>
        $"Your commission here is {rate.ToString("0.##", En)} %{(minimum > 0 ? $", at least {Money(minimum)} per household order" : "")}. It is fixed at your first bid and stays when you lower it.";

    public static string ShortDay(DateOnly day) => day.ToString("d MMM", En);
    public static string RhythmAdjective(HowOften often) => often switch { HowOften.Weekly => "weekly", HowOften.Every2Weeks => "2-weekly", _ => "4-weekly" };
    public static string Every(HowOften often) => often switch { HowOften.Weekly => "every week", HowOften.Every2Weeks => "every 2 weeks", _ => "every 4 weeks" };

    public static string Cap(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>Passed on, for the households of the order (product 7.1).</summary>
    public static string PassedOn(string supplier, DateTimeOffset until) =>
        $"{supplier} cannot deliver. We are asking other suppliers at the same price until {Time(until)}. If none takes it, your money comes back to your card.";

    /// <summary>Passed on, for a visitor, another area or a supplier.</summary>
    public static string PassedOnAnonymous(DateTimeOffset until) => $"The supplier cannot deliver. Other suppliers are asked at the same price until {Time(until)}.";

    public static string OnlyWay(string supplier, Way way) => way == Way.Door ? $"{supplier} only delivers to the door." : $"{supplier} only has pickup.";

    /// <summary>"Keep it: door, Sat 26 Dec, 17–20" / "Keep it: collect at Kartli Fields shop, 5 Market Street (hours: Mon–Sat 9:00–19:00) from Thu 24 Dec, once we tell you it is ready":
    /// the day and hours a household needs before it taps.</summary>
    public static string Keep(Way way, Bid bid, PickupPoint? point) => way == Way.Door
        ? $"Keep it: door, {Day(bid.DeliveryDay)}{(bid.DoorFrom is { } f && bid.DoorTo is { } t ? ", " + Window(f, t) : "")}"
        : $"Keep it: {CollectFrom(bid.DeliveryDay, point)}";

    /// <summary>A pickup order before it is ready (product 12): "collect at Kartli Fields shop, 5 Market Street (hours: Mon–Sat 9:00–19:00) from Fri 18 Dec, once we tell you it is ready".</summary>
    public static string CollectFrom(DateOnly day, PickupPoint? point) =>
        $"collect at {(point is null ? "the pickup point" : $"{point.Name}, {point.Address} (hours: {point.Hours})")} from {Day(day)}, once we tell you it is ready";

    /// <summary>The way of an ordered order: "Kartli Fields brings it: Fri 18 Dec, 17–20 at your door", or for pickup <see cref="CollectFrom"/>, capitalised.</summary>
    public static string Brings(string supplier, Order order, PickupPoint? point) => order.Way switch
    {
        Way.Door or Way.Captain => $"{supplier} brings it: {WayText(order.Way, order.DeliveryDay!.Value, order.DoorFrom, order.DoorTo, null)}",
        Way.Visit => $"{supplier} comes {WayText(order.Way, order.DeliveryDay!.Value, order.DoorFrom, order.DoorTo, null)}. "
            + (order.WorkerName is { } worker ? $"Your worker is {worker}" : "The worker's first name follows the day before"),
        _ => Cap(CollectFrom(order.DeliveryDay!.Value, point)),
    };

    public static string WayNotKept(string supplier) => $"{supplier} took over with another delivery way, and you did not keep it.";

    public static string NotCollected(Way way, DateTimeOffset reportUntil) => way switch
    {
        Way.Visit => $"Nobody was at home for both visits, so the work was not done. The money is not refunded. If you were at home, tell us by {Time(reportUntil)}.",
        Way.Door => $"Not collected. The money is not refunded. If you were at home, tell us by {Time(reportUntil)}.",
        _ => $"Not collected. The money is not refunded. If you came and the goods were not there, tell us by {Time(reportUntil)}.",
    };

    public static string NotCollectedPaidOut(Way way) => way == Way.Visit ? "Nobody was at home for both visits. The money was not refunded." : "Not collected. The money was not refunded.";

    /// <summary>A visit's wish ended Not collected (S-9.3): not the goods word.</summary>
    public const string NobodyHomeTwice = "Nobody was at home for both visits.";

    /// <summary>Without a code on screens: the code is its own field there, shown as a chip (M-2.1); the notification keeps it.</summary>
    public static string LastDay(string product, PickupPoint point, string? code = null) =>
        $"{product}: last day to collect, today at {point.Name} (hours: {point.Hours})." + (code is null ? "" : $" Code {Code(code)}.");

    public static string PayoutFailed(DateTimeOffset? next) =>
        $"Payout failed: connect your payout account again.{(next is { } at ? $" We try again by ourselves on {Time(at)}." : "")}";

    public static string RefundDone(decimal amount) => $"{Money(amount)} refunded to your card";
    public static string RefundOnItsWay(decimal amount) => $"{Money(amount)} is on its way back to your card, usually within a day";
    public static string RefundDelayed(decimal amount, Settings settings) =>
        $"Your refund of {Money(amount)} is delayed. We are on it; you do not need to do anything. Help: {Help(settings)}.";

    public static string Help(Settings settings) => List(new[] { settings.Phone, settings.Email }.Where(s => s.Length > 0), "or") is { Length: > 0 } help ? help : "the Help page";
}
