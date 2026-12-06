using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>The orders of the own household (M-8).</summary>
public static class OrderViews
{
    private static readonly OrderState[] ComingStates = [OrderState.Ordered, OrderState.ReadyForPickup, OrderState.NobodyHome, OrderState.HandedOver];
    private static readonly OrderState[] PastStates = [OrderState.Confirmed, OrderState.NotCollected, OrderState.PaidOut, OrderState.Refunded];

    private static IQueryable<Order> Own(View v) => v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).Include(o => o.Group.Area).Include(o => o.PickupPoint)
        .Include(o => o.SupplierOrder!.Supplier).Include(o => o.Wish).Where(o => o.HouseholdId == v.Home!.Id);

    public static async Task<C.OrderLists> Lists(View v)
    {
        var orders = await Own(v).Where(o => ComingStates.Contains(o.State) || PastStates.Contains(o.State)).ToListAsync();
        return new C.OrderLists(
            [.. orders.Where(o => ComingStates.Contains(o.State)).OrderBy(o => o.DeliveryDay).ThenBy(o => o.Id).Select(o => Card(v, o))],
            [.. orders.Where(o => PastStates.Contains(o.State)).OrderByDescending(o => o.DeliveryDay).ThenByDescending(o => o.Id).Select(o => Card(v, o))]);
    }

    private static bool Accepted(Order o) => o.SupplierOrder is { State: SupplierOrderState.Accepted or SupplierOrderState.Delivering or SupplierOrderState.Done };

    public static C.Delivery? Delivery(Order o, Rules rules)
    {
        if (o.DeliveryDay is not { } day)
            return null;
        var point = Map.Point(o.PickupPoint);
        var collect = o.Way == Way.Pickup ? Calendar.CollectUntil(day, rules) : (DateTimeOffset?)null;
        return new C.Delivery(o.Way, day, Map.Window(o.DoorFrom, o.DoorTo), point, collect,
            Texts.WayText(o.Way, day, o.DoorFrom, o.DoorTo, point is null ? null : $"{point.Name}, {point.Address}"));
    }

    public static C.Status Status(View v, Order o)
    {
        var supplier = o.SupplierOrder?.Supplier.Name ?? "the supplier";
        var rules = o.Group.Rules ?? v.Rules;
        return o.State switch
        {
            OrderState.Held => new(Tone.Neutral, $"{Texts.Price(o.Total)} held on your test card, not taken."),
            OrderState.Released => new(Tone.Neutral, "Nothing is held."),
            OrderState.Ordered when !Accepted(o) => new(Tone.Neutral,
                $"Paid {Texts.Price(o.Total)}. Waiting for {supplier} to confirm{(o.SupplierOrder?.AcceptUntil is { } until ? $" by {Texts.Time(until)}" : "")}."),
            OrderState.Ordered => new(Tone.Good, $"Ordered. {Texts.Price(o.Total)} paid. {supplier} brings it: {Delivery(o, rules)!.Text}."),
            OrderState.ReadyForPickup => new(Tone.Warn, $"Ready for pickup. Collect by {Texts.CollectBy(Calendar.CollectUntil(o.DeliveryDay!.Value, rules))}, in the opening hours of the point."),
            OrderState.NobodyHome => new(Tone.Warn, $"Nobody was at home. {supplier} tries again on {Texts.Day(o.SecondTryDay!.Value)}."),
            OrderState.HandedOver => new(Tone.Warn,
                $"{supplier} says it handed this over. Did you get it? Without an answer it counts as received on {Texts.Time(o.HandedOverAt!.Value.AddHours(rules.ConfirmWithoutCodeHours))}."),
            OrderState.Confirmed or OrderState.PaidOut => new(Tone.Good, o.Refunded > 0 ? $"Received. {Texts.Price(o.Refunded)} refunded." : "Received."),
            OrderState.NotCollected => new(Tone.Warn, "Not collected. The money is not refunded."),
            _ => new(Tone.Neutral, $"Refunded in full: {Texts.Price(o.Refunded)}."),
        };
    }

    public static C.OrderCard Card(View v, Order o) => new(o.Id, Map.Product(o.Group.Product), o.Group.Price is null ? null : o.SupplierOrder?.Supplier.Name ?? o.Group.WinningBid?.Supplier.Name,
        o.State, Status(v, o), Delivery(o, o.Group.Rules ?? v.Rules), o.Total, o.Refunded);

    public static async Task<C.OrderPage> Page(View v, int id)
    {
        var o = await Own(v).Include(x => x.Group.WinningBid!.Supplier).SingleOrDefaultAsync(x => x.Id == id) ?? throw DomainException.NotFound();
        var rules = o.Group.Rules ?? v.Rules;
        var card = Card(v, o);
        var shop = Map.ShopPrice(o.Group.ShopPrice, o.Group.ShopSource, o.Group.ShopSeenOn);
        var refunds = await v.Db.Payments.Where(p => p.OrderId == o.Id && p.Kind == PaymentKind.Refund && p.RetryOf == null).OrderBy(p => p.Id).ToListAsync();
        var problems = await v.Db.Problems.AsNoTracking().Where(p => p.OrderId == o.Id).OrderBy(p => p.Id).ToListAsync();
        var most = ProblemFlow.Most(o, refunds.Where(r => r.Reason == RefundReason.ShortHandover).Sum(r => r.Quantity ?? 0), problems);
        var canReport = ProblemFlow.CanReport(o, v.Now) && most > 0;
        var canCancel = o.State == OrderState.Ordered && o.CancelUntil > v.Now;
        var rateUntil = o.ConfirmedAt?.AddDays(rules.RateDays);
        var accepted = Accepted(o) && o.SupplierOrder!.SupplierId == o.SupplierOrder.Supplier.Id;
        return new C.OrderPage(card.Id, card.Product, card.SupplierName, card.State, card.Status, card.Delivery, card.Total, card.Refunded, o.Group.Code, o.Amount, o.Price,
            Map.Compare(shop, o.Price, o.Amount - o.RefundedQuantity),
            accepted && OrderFlow.WithCode.Contains(o.State) ? o.Code : null,
            accepted && o.Way == Way.Door && !o.IsEnded ? o.SupplierOrder!.Supplier.Phone : null, o.SupplierOrder?.SupplierId,
            [.. refunds.Select(r => new C.RefundRow(r.CreatedAt, r.Amount, r.Quantity ?? 0, r.Reason ?? RefundReason.Problem,
                $"{Texts.Money(r.Amount)} refunded: {Texts.RefundName(r.Reason ?? RefundReason.Problem)}{(r.State == PaymentState.Failed ? " (waiting, the test provider refused it; Ertad tries again)" : "")}."))],
            [.. problems.Select(p => new C.ProblemRow(p.Id, p.Kind, p.Quantity, p.Text, p.State, Steps(p, o.Group.Product.Unit), p.Refund))],
            o.State == OrderState.HandedOver, canReport, canReport ? ProblemFlow.Kinds(o) : [], most, o.State == OrderState.HandedOver ? null : o.ReportUntil,
            canCancel, canCancel ? o.CancelUntil : null, canCancel ? o.Total - o.Refunded : null,
            o.State is OrderState.Confirmed or OrderState.PaidOut && o.Stars is null && rateUntil > v.Now, rateUntil, o.Stars, o.RatingText);
    }

    private static List<string> Steps(Problem p, Unit unit)
    {
        var steps = new List<string> { $"You reported {Texts.Amount(p.Quantity, unit)}. The supplier answers by {Texts.Time(p.AnswerUntil)}." };
        if (p.State == ProblemState.Accepted)
            steps.Add($"Accepted. {Texts.Money(p.Refund ?? 0)} refunded.");
        if (p.SupplierReason is { } reason)
            steps.Add($"The supplier disputes it: \"{reason}\"{(".!?".Contains(reason.TrimEnd().LastOrDefault()) ? "" : ".")} Ertad decides by {Texts.Time(p.DecideUntil!.Value)}.");
        if (p.State == ProblemState.Decided)
            steps.Add(p.DecidedQuantity is null ? $"Ertad refused it: {p.AdminReason}" : $"Ertad decided: {Texts.Money(p.Refund ?? 0)} refunded. {p.AdminReason}");
        return steps;
    }
}
