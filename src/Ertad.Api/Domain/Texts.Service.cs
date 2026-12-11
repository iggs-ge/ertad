using Ertad.Data;
using Group = Ertad.Data.Group;
using Wish = Ertad.Data.Wish;

namespace Ertad.Domain;

/// <summary>The sentences of services with visit windows (S-9, TECHNICAL.md 8.11).</summary>
public static partial class Texts
{
    /// <summary>"Sat 19 Dec, 10:00–14:00": a visit window as people read it.</summary>
    public static string Visit(DateOnly day, TimeOnly from, TimeOnly to) => $"{Day(day)}, {from:HH\\:mm}–{to:HH\\:mm}";

    /// <summary>The automatic yes of a service (7.1): the price, the hold and the booked window.</summary>
    public static string VisitBooked(Group group, Wish wish, decimal total, BidWindow window) =>
        $"{group.Product.Name}: yes, because {Price(group.Price!.Value)} is at or below your {Price(wish.MaxPrice!.Value)}. {Price(total)} is held on your test card, not taken. "
        + $"We booked {Visit(window.Day, window.From, window.To)} for you. Change it or say no by {Time(group.AnswerUntil!.Value)}.";

    /// <summary>7.2: a service group waits for households of its building or street.</summary>
    public static string ServiceWaiting(int least, int households, bool building) =>
        $"{least} households of the {(building ? "building" : "street")} are needed; {Math.Max(1, least - households)} more. Share it?";

    /// <summary>The same for suppliers, in place of the opening time.</summary>
    public static string SupplierServiceWaiting(int least, int households, bool building) =>
        $"Waiting for more households. Bidding opens once {least} households of the {(building ? "building" : "street")} joined; {Math.Max(1, least - households)} more.";

    /// <summary>The visit card before the window (S-9.3).</summary>
    public const string CodeBeforeWork = "Have your code ready: the worker asks for it before starting.";
    /// <summary>The supplier's visit list (S-9.3).</summary>
    public const string AskCodeFirst = "Ask for the code before you start.";
    /// <summary>The chip's label of a visit (DropCard.codeFor).</summary>
    public const string CodeForWorker = "Give the worker this code before the work starts";

    /// <summary>"Nobody was at home" of a visit (S-9.3): the second visit the next day in the same hours.</summary>
    public static string NobodyHomeVisit(string supplier, Order order, string phone) =>
        $"{supplier} came and nobody was at home. The second visit is {Visit(order.SecondTryDay!.Value, order.DoorFrom!.Value, order.DoorTo!.Value)}. Call {phone} if you need another time. "
        + "If nobody is at home again, the money is not refunded.";
}
