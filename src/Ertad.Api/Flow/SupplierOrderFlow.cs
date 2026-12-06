using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>The states of a supplier order: the order of one group to its supplier (TECHNICAL.md 8.4, product 7.4).</summary>
public static class SupplierOrderFlow
{
    public static async Task<SupplierOrder> Load(Work work, int id) =>
        await work.Db.SupplierOrders.Include(s => s.Group.Product).Include(s => s.Group.Area).Include(s => s.Group.WinningBid).Include(s => s.Bid).Include(s => s.Supplier)
            .SingleOrDefaultAsync(s => s.Id == id) ?? throw DomainException.NotFound();

    public static Task<List<Order>> Orders(Work work, SupplierOrder so) =>
        work.Db.Orders.Include(o => o.Wish).Include(o => o.Group.Product).Include(o => o.Group.Area).Include(o => o.Household)
            .Where(o => o.SupplierOrderId == so.Id).OrderBy(o => o.Id).ToListAsync();

    public static Task<bool> PassedOn(AppDb db, int soId) => db.PassOns.AnyAsync(p => p.SupplierOrderId == soId);

    /// <summary>The bid offered the order now, if any.</summary>
    public static Task<Bid?> Offered(AppDb db, SupplierOrder so) =>
        db.Bids.Include(b => b.Supplier).SingleOrDefaultAsync(b => b.GroupId == so.GroupId && b.State == BidState.Offered);

    /// <summary>→ WaitingToAccept at the answer deadline.</summary>
    public static async Task Place(Work work, Group group, Bid winner, decimal quantity, List<Order> orders)
    {
        var so = new SupplierOrder
        {
            Group = group, GroupId = group.Id, Bid = winner, BidId = winner.Id, SupplierId = winner.SupplierId, State = SupplierOrderState.WaitingToAccept, Quantity = quantity,
            Price = group.Price!.Value, PlacedAt = work.Now, AcceptUntil = Calendar.In(work.Now, work.RulesOf(group).AcceptHours),
        };
        work.Db.Add(so);
        await work.Save();
        foreach (var order in orders)
            order.SupplierOrderId = so.Id;
        so.Supplier = await work.SupplierRow(winner.SupplierId);
        work.History($"order placed with {so.Supplier.Name}", group: group.Id, supplier: so.SupplierId);
        if (so.Supplier.State == SupplierState.Suspended)
        {
            await work.Save();
            await PassOn(work, so, PassOnReason.Suspended, false);
            return;
        }
        await work.Supplier(so.SupplierId, NotificationKind.OrderToAccept, null, $"Accept: {group.Product.Name}", n => $"{n} orders to accept",
            $"{group.Product.Name}, {group.Area.Name}: {Texts.Amount(quantity, group.Product.Unit)} at {Texts.PricePer(so.Price, group.Product.Unit)} for {Texts.Households(orders.Count)}, delivery {Texts.Day(winner.DeliveryDay)}. Accept by {Texts.Time(so.AcceptUntil.Value)}.",
            $"/supplier/orders/{so.Id}");
        await work.Save();
    }

    /// <summary>S: the winner, or the supplier of the offered bid, accepts (product 7.4, P-14).</summary>
    public static async Task Accept(Work work, SupplierOrder so, Supplier supplier)
    {
        if (supplier.State == SupplierState.Suspended)
            throw new DomainException(ErrorCode.Suspended, $"Your account is suspended until {Texts.Time(supplier.SuspendedUntil!.Value)}. You cannot accept new orders.");
        if (so.State != SupplierOrderState.WaitingToAccept)
            throw DomainException.NotNow("This order cannot be accepted any more.");
        var takeover = false;
        if (so.SupplierId == supplier.Id && !await PassedOn(work.Db, so.Id))
        {
            if (work.Now >= so.AcceptUntil)
                throw DomainException.NotNow("The time to accept has passed.");
        }
        else if (await Offered(work.Db, so) is { } offered && offered.SupplierId == supplier.Id)
        {
            if (work.Now >= offered.OfferUntil)
                throw DomainException.NotNow("The time to take over has passed.");
            BidFlow.TakeOver(work, offered);
            (so.SupplierId, so.Supplier, so.BidId, so.Bid) = (supplier.Id, supplier, offered.Id, offered);
            takeover = true;
        }
        else
            throw DomainException.NotNow("This order is not yours to accept any more.");

        so.State = SupplierOrderState.Accepted;
        so.AcceptedAt = work.Now;
        so.AcceptUntil = null;
        await work.Save();
        var bid = so.Bid;
        var point = bid.PickupPointId is { } id ? await work.Db.PickupPoints.SingleAsync(p => p.Id == id) : null;
        var rules = work.RulesOf(so.Group);
        foreach (var order in await Orders(work, so))
        {
            if (order.State != OrderState.Ordered)
                continue;
            var before = (order.DeliveryDay, order.DoorFrom, order.DoorTo, order.PickupPointId);
            OrderFlow.SetWay(order, bid, order.Way);
            var changed = takeover && before != (order.DeliveryDay, order.DoorFrom, order.DoorTo, order.PickupPointId);
            order.Code = await OrderFlow.NewCode(work);
            await work.Save();
            var way = Texts.WayText(order.Way, order.DeliveryDay!.Value, order.DoorFrom, order.DoorTo, point is null ? null : $"{point.Name}, {point.Address}");
            if (takeover)
            {
                var cancel = "";
                if (changed)
                {
                    var until = Calendar.In(work.Now, rules.CancelAfterTakeoverHours);
                    order.CancelUntil = until < Calendar.StartOf(order.DeliveryDay.Value) ? until : Calendar.StartOf(order.DeliveryDay.Value);
                    cancel = $" You can cancel with a full refund until {Texts.Time(order.CancelUntil.Value)}.";
                }
                await work.Member(order.HouseholdId, NotificationKind.SupplierChanged, null, $"{so.Group.Product.Name}: your supplier changed", n => $"{n} products have a new supplier",
                    $"{supplier.Name} now brings {so.Group.Product.Name}: {way}. Your code: {Texts.Code(order.Code)}.{cancel}", $"/orders/{order.Id}");
            }
            else
                await work.Member(order.HouseholdId, NotificationKind.Ordered, null, $"{so.Group.Product.Name}: ordered", n => $"{n} products ordered",
                    $"{supplier.Name} brings {so.Group.Product.Name}: {way}. Your code: {Texts.Code(order.Code)}.", $"/orders/{order.Id}");
        }
        work.History($"{supplier.Name} accepted{(takeover ? " (takeover)" : "")}", group: so.GroupId, supplier: supplier.Id);
        await work.Save();
    }

    /// <summary>S declines, or T at the deadline (byTime). The winner passes it on (missed); an offered supplier only says no thanks.</summary>
    public static async Task Decline(Work work, SupplierOrder so, Supplier supplier, bool byTime = false)
    {
        if (so.State != SupplierOrderState.WaitingToAccept)
            throw DomainException.NotNow("This order cannot be declined any more.");
        if (so.SupplierId == supplier.Id && !await PassedOn(work.Db, so.Id))
        {
            if (byTime ? work.Now < so.AcceptUntil : work.Now >= so.AcceptUntil)
                throw DomainException.NotNow("The time to answer has passed.");
            // Passed on first: a suspension by this missed order must not pass the same order on again.
            await PassOn(work, so, byTime ? PassOnReason.NoAnswer : PassOnReason.Declined, true);
            await SupplierFlow.Record(work, so, RecordKind.Missed);
            return;
        }
        if (await Offered(work.Db, so) is { } offered && offered.SupplierId == supplier.Id)
        {
            if (byTime && work.Now < offered.OfferUntil)
                return;
            BidFlow.NoThanks(work, offered);
            await work.Save();
            await OfferNext(work, so);
            return;
        }
        throw DomainException.NotNow("This order is not yours to decline any more.");
    }

    /// <summary>The winner passes the order on; the takeover starts.</summary>
    public static async Task PassOn(Work work, SupplierOrder so, PassOnReason reason, bool countsAsMissed)
    {
        work.Db.Add(new PassOn { SupplierOrderId = so.Id, SupplierId = so.SupplierId, BidId = so.BidId, Reason = reason, CountsAsMissed = countsAsMissed, At = work.Now });
        so.AcceptUntil = null;
        work.History($"passed on: {reason}", group: so.GroupId, supplier: so.SupplierId);
        await work.Save();
        await OfferNext(work, so);
    }

    /// <summary>Offers the order to the next Lost bid (P-14), or cancels it when none is left.</summary>
    public static async Task OfferNext(Work work, SupplierOrder so)
    {
        var group = so.Group;
        var rules = work.RulesOf(group);
        var winner = group.WinningBid!;
        var q1 = group.QuantityAtEnd!.Value;
        var bids = await work.Db.Bids.Include(b => b.Supplier).Where(b => b.GroupId == group.Id && b.Id != winner.Id).ToListAsync();
        if (bids.Count(b => b.OfferedAt != null) < rules.TakeoverMax)
        {
            var ways = await work.Db.Orders.Where(o => o.SupplierOrderId == so.Id && o.State == OrderState.Ordered).Select(o => o.Way).Distinct().ToListAsync();
            var next = bids.Where(b => b.State == BidState.Lost && b.OfferedAt == null)
                .OrderBy(b => b.At(q1)).ThenBy(b => b.Seq)
                .FirstOrDefault(b => b.Supplier.State == SupplierState.Active && b.DeliveryDay <= winner.DeliveryDay
                    && !Calendar.TooLate(Calendar.In(work.Now, rules.TakeoverHours), b.DeliveryDay)
                    && ways.All(w => WishFlow.Ways(b).Contains(w)) && (b.Minimum ?? 0) <= so.Quantity);
            if (next is not null)
            {
                await BidFlow.Offer(work, next, so);
                return;
            }
        }
        await Cancel(work, so, RefundReason.NoSupplier);
    }

    /// <summary>S: Accepted → Cancelled before the delivery day. Counts as missed.</summary>
    public static async Task CannotDeliver(Work work, SupplierOrder so, string reason)
    {
        if (so.State != SupplierOrderState.Accepted || so.SupplierId != work.Actor.SupplierId)
            throw DomainException.NotNow("This order cannot be cancelled now.");
        if (work.Now >= Calendar.StartOf(so.Bid.DeliveryDay))
            throw DomainException.NotNow("The delivery day has started. Deliver, or the orders count as not delivered.");
        Validation.Run(v => v.Text(reason, "reason", Validation.MaxText));
        so.CancelText = reason.Trim();
        await SupplierFlow.Record(work, so, RecordKind.Missed);
        await Cancel(work, so, RefundReason.SupplierCancelled);
    }

    /// <summary>→ Cancelled: every order not ended is refunded in full, the group stops.</summary>
    public static async Task Cancel(Work work, SupplierOrder so, RefundReason reason)
    {
        so.State = SupplierOrderState.Cancelled;
        so.CancelledAt = work.Now;
        so.EndedAt = work.Now;
        so.CancelReason = reason;
        so.AcceptUntil = null;
        work.History($"cancelled: {Texts.RefundName(reason)}", group: so.GroupId, supplier: so.SupplierId);
        if (await Offered(work.Db, so) is { } offered)
            BidFlow.NoThanks(work, offered);
        await work.Save();
        foreach (var order in await Orders(work, so))
            if (order.State is OrderState.Ordered or OrderState.ReadyForPickup or OrderState.HandedOver or OrderState.NobodyHome or OrderState.Confirmed or OrderState.NotCollected)
                await OrderFlow.RefundAll(work, order, reason);
        await GroupFlow.Stop(work, so.Group, reason == RefundReason.TooLate ? StopReason.TooLate : StopReason.SupplierFailed);
    }

    /// <summary>T at the start of the delivery day.</summary>
    public static async Task StartDelivering(Work work, SupplierOrder so)
    {
        if (so.State != SupplierOrderState.Accepted || work.Now < Calendar.StartOf(so.Bid.DeliveryDay))
            return;
        so.State = SupplierOrderState.Delivering;
        so.DeliveringAt = work.Now;
        await work.Save();
        await FinishIfDone(work, so); // every order may have ended before the day (refunds, early handovers paid out)
    }

    /// <summary>Delivering → Done when every order ended. Late counts when not missed.</summary>
    public static async Task FinishIfDone(Work work, SupplierOrder so)
    {
        if (so.State != SupplierOrderState.Delivering)
            return;
        var orders = await work.Db.Orders.Where(o => o.SupplierOrderId == so.Id).ToListAsync();
        if (orders.Any(o => !o.IsEnded))
            return;
        so.State = SupplierOrderState.Done;
        so.EndedAt = work.Now;
        await work.Save();
        if (orders.Any(o => o.Late))
            await SupplierFlow.Record(work, so, RecordKind.Late);
        else
            await SupplierFlow.CheckRecord(work, await work.SupplierRow(so.SupplierId));
        await GroupFlow.FinishIfDone(work, so.Group);
    }
}
