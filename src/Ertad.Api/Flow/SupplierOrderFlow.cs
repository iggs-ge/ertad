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
        work.Db.Orders.Include(o => o.Wish).Include(o => o.Group.Product).Include(o => o.Group.Area).Include(o => o.Group.WinningBid).Include(o => o.Household)
            .Include(o => o.SupplierOrder!.Supplier).Include(o => o.SupplierOrder!.Bid).Where(o => o.SupplierOrderId == so.Id).OrderBy(o => o.Id).ToListAsync();

    public static Task<bool> PassedOn(AppDb db, int soId) => db.PassOns.AnyAsync(p => p.SupplierOrderId == soId);

    /// <summary>What the supplier delivers or delivered: its orders neither released nor refunded in full (S-4). The placed numbers when none is left.</summary>
    public static (decimal Quantity, int Households) ToDeliver(SupplierOrder so, IEnumerable<Order> orders)
    {
        var left = orders.Where(o => o.State is not (OrderState.Released or OrderState.Refunded)).ToList();
        return left.Count > 0 ? (left.Sum(o => o.Amount), left.Count) : (so.Quantity, orders.Count(o => o.State != OrderState.Released));
    }

    /// <summary>What a supplier gave up when it passed the order on at this time: its orders not released and not refunded in full before it.
    /// Refunds after it (a new way not kept, a cancel) are the taker's story, not this supplier's.</summary>
    public static (decimal Quantity, int Households) PassedOnWith(IEnumerable<Order> orders, DateTimeOffset at)
    {
        var left = orders.Where(o => o.State != OrderState.Released && !(o.State == OrderState.Refunded && o.EndedAt <= at)).ToList();
        return (left.Sum(o => o.Amount), left.Count);
    }

    /// <summary>The bid offered the order now, if any.</summary>
    public static Task<Bid?> Offered(AppDb db, SupplierOrder so) =>
        db.Bids.Include(b => b.Supplier).SingleOrDefaultAsync(b => b.GroupId == so.GroupId && b.State == BidState.Offered);

    /// <summary>Offers made in the life of the supplier order (P-14): bids of its group that were ever offered.</summary>
    public static Task<int> OffersMade(AppDb db, int groupId) => db.Bids.CountAsync(b => b.GroupId == groupId && b.OfferedAt != null);

    /// <summary>While the order is passed on (Waiting to accept after a pass-on, an offer running): until when other suppliers are asked (4 GaveUpUntil).
    /// Null when it is not passed on now.</summary>
    public static async Task<DateTimeOffset?> AskingUntil(AppDb db, SupplierOrder so, Rules rules)
    {
        if (so.State != SupplierOrderState.WaitingToAccept || !await PassedOn(db, so.Id))
            return null;
        var offer = await db.Bids.Where(b => b.GroupId == so.GroupId && b.State == BidState.Offered).Select(b => b.OfferUntil).SingleOrDefaultAsync();
        if (offer is not { } until)
            return null;
        return Calendar.GaveUpUntil(until, Math.Max(0, rules.TakeoverMax - await OffersMade(db, so.GroupId)), rules);
    }

    /// <summary>At the answer deadline: → Waiting to accept, or Accepted at once by automatic accept (S-7.4) in the same run.</summary>
    public static async Task<SupplierOrder> Place(Work work, Group group, Bid winner, decimal quantity, List<Order> orders)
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
        await work.Save();
        if (so.Supplier.State == SupplierState.Suspended)
        {
            await PassOn(work, so, PassOnReason.Suspended, false);
            return so;
        }
        if (so.Supplier.AutoAccept)
        {
            await Accept(work, so, so.Supplier);
            await work.Supplier(so.SupplierId, NotificationKind.AcceptedAutomatically, null, $"Accepted automatically: {group.Product.Name}", n => $"{n} orders accepted automatically",
                $"Accepted automatically: {group.Product.Name}, {Texts.Amount(quantity, group.Product.Unit)}, {Texts.Day(winner.DeliveryDay)}", $"/supplier/orders/{so.Id}");
            await work.Save();
            return so;
        }
        await work.Supplier(so.SupplierId, NotificationKind.OrderToAccept, null, $"Accept: {group.Product.Name}", n => $"{n} orders to accept",
            $"{group.Product.Name}, {group.Area.Name}: {Texts.Amount(quantity, group.Product.Unit)} at {Texts.PricePer(so.Price, group.Product.Unit)} for {Texts.Households(orders.Count)}, delivery {Texts.Day(winner.DeliveryDay)}. Accept by {Texts.Time(so.AcceptUntil.Value)}.",
            $"/supplier/orders/{so.Id}");
        await work.Save();
        return so;
    }

    /// <summary>S (or T by automatic accept): the winner while it has not passed the order on, or the supplier of the offered bid (always by hand, P-14).</summary>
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
        var point = so.Bid.PickupPointId is { } id ? await work.Db.PickupPoints.SingleAsync(p => p.Id == id) : null;
        foreach (var order in await Orders(work, so))
        {
            if (order.State != OrderState.Ordered)
                continue;
            if (takeover)
                await OrderFlow.TakeOverOrder(work, order, so.Bid, supplier, point);
            else
            {
                await OrderFlow.JoinDrop(work, order, supplier.Id);
                await OrderFlow.TellOrdered(work, order, supplier, point);
            }
        }
        work.History($"{supplier.Name} accepted{(takeover ? " (takeover)" : work.Actor.Kind == ActorKind.Time ? " automatically" : "")}", group: so.GroupId, supplier: supplier.Id);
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

    /// <summary>S: "I cannot deliver" before its delivery day. The order is passed on (counts as missed) and the takeover starts; orders keep code, way and money.</summary>
    public static async Task CannotDeliver(Work work, SupplierOrder so, string reason)
    {
        if (so.State != SupplierOrderState.Accepted || so.SupplierId != work.Actor.SupplierId)
            throw DomainException.NotNow("This order cannot be given up now.");
        if (work.Now >= Calendar.StartOf(so.Bid.DeliveryDay))
            throw DomainException.NotNow("The delivery day has started. Deliver, or the orders count as not delivered.");
        Validation.Run(v => v.Text(reason, "reason", Validation.MaxText));
        await PassOn(work, so, PassOnReason.CannotDeliver, true, reason.Trim());
        await SupplierFlow.Record(work, so, RecordKind.Missed);
    }

    /// <summary>The supplier gives the order up; the next bid is offered it (P-14). Members of a running offer are told until when others are asked.</summary>
    public static async Task PassOn(Work work, SupplierOrder so, PassOnReason reason, bool countsAsMissed, string? text = null)
    {
        work.Db.Add(new PassOn
        {
            SupplierOrderId = so.Id, SupplierId = so.SupplierId, BidId = so.BidId, Reason = reason, Text = text, CountsAsMissed = countsAsMissed, At = work.Now,
        });
        so.State = SupplierOrderState.WaitingToAccept;
        so.AcceptUntil = null;
        var orders = await Orders(work, so);
        foreach (var order in orders.Where(o => o.State == OrderState.Ordered))
        {
            (order.NewWay, order.CancelUntil) = (null, null); // back to its own way until the next takeover
            await OrderFlow.LeaveDrop(work, order); // the old supplier can no longer find or confirm it (8.4)
        }
        work.History($"passed on: {reason}", group: so.GroupId, supplier: so.SupplierId);
        await work.Save();
        await OfferNext(work, so);
        if (so.State != SupplierOrderState.WaitingToAccept || await AskingUntil(work.Db, so, work.RulesOf(so.Group)) is not { } until)
            return;
        foreach (var order in orders.Where(o => o.State == OrderState.Ordered))
            await work.Member(order.HouseholdId, NotificationKind.SupplierGaveUp, null, $"{so.Group.Product.Name}: the supplier cannot deliver", n => $"{n} products: the supplier cannot deliver",
                $"{so.Group.Product.Name}: {Texts.PassedOn(so.Supplier.Name, until)}", $"/orders/{order.Id}");
        await work.Save();
    }

    /// <summary>Offers the order to the next Lost bid that was never offered (P-14), at most takeoverMax in its life; cancels it when none is left.</summary>
    public static async Task OfferNext(Work work, SupplierOrder so)
    {
        var group = so.Group;
        var rules = work.RulesOf(group);
        var winner = group.WinningBid!;
        var q1 = group.QuantityAtEnd!.Value;
        var bids = await work.Db.Bids.Include(b => b.Supplier).Where(b => b.GroupId == group.Id && b.Id != winner.Id).ToListAsync();
        if (bids.Count(b => b.OfferedAt != null) < rules.TakeoverMax)
        {
            var orders = await work.Db.Orders.Where(o => o.SupplierOrderId == so.Id && o.State == OrderState.Ordered).Select(o => new { o.Way, o.Amount }).ToListAsync();
            var next = bids.Where(b => b.State == BidState.Lost && b.OfferedAt == null)
                .OrderBy(b => b.At(q1)).ThenBy(b => b.Seq)
                .FirstOrDefault(b => b.Supplier.State == SupplierState.Active && b.DeliveryDay <= winner.DeliveryDay
                    && !Calendar.TooLate(Calendar.In(work.Now, rules.TakeoverHours), b.DeliveryDay)
                    && (b.Minimum ?? 0) <= orders.Where(o => WishFlow.Ways(b).Contains(o.Way)).Sum(o => o.Amount));
            if (next is not null)
            {
                await BidFlow.Offer(work, next, so);
                return;
            }
        }
        await Cancel(work, so, RefundReason.NoSupplier);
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

    /// <summary>Delivering → Done when every order ended (Not collected only once it is paid out). Late counts when not missed.</summary>
    public static async Task FinishIfDone(Work work, SupplierOrder so)
    {
        if (so.State != SupplierOrderState.Delivering)
            return;
        var orders = await work.Db.Orders.Where(o => o.SupplierOrderId == so.Id).ToListAsync();
        if (orders.Any(o => !o.IsEnded))
            return;
        await PayoutFlow.FeeIfDue(work, so); // a fee win whose last order was refunded: the next payout covers it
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
