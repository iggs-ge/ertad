using System.Security.Cryptography;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Payments;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

public enum HandoverResult { Done, WrongCode, TooManyTries }

/// <summary>The states of an order: one household in one group (TECHNICAL.md 8.5, product 7.5).</summary>
public static class OrderFlow
{
    public const int MaxWrongCodes = 5;
    public static readonly OrderState[] WithCode = [OrderState.Ordered, OrderState.ReadyForPickup, OrderState.HandedOver, OrderState.NobodyHome];
    public static readonly OrderState[] NotEnded = [OrderState.Held, OrderState.Ordered, OrderState.ReadyForPickup, OrderState.HandedOver, OrderState.NobodyHome,
        OrderState.Confirmed, OrderState.NotCollected];

    public static async Task<Order> Load(Work work, int id) =>
        await work.Db.Orders.Include(o => o.Group.Product).Include(o => o.Group.Area).Include(o => o.Group.WinningBid).Include(o => o.Wish).Include(o => o.Household)
            .Include(o => o.SupplierOrder!.Bid).Include(o => o.SupplierOrder!.Supplier).SingleOrDefaultAsync(o => o.Id == id) ?? throw DomainException.NotFound();

    // ---- Money before the order ----

    /// <summary>→ Held at yes (P-9). A Released order of the wish in the same group is held again; a new group always gets a new order.</summary>
    /// <returns>False: the provider refused the hold; nothing is held.</returns>
    public static async Task<bool> Hold(Work work, Wish wish, Group group, Bid bid, string methodRef, decimal amount, Way way)
    {
        var order = await work.Db.Orders.Where(o => o.WishId == wish.Id && o.GroupId == group.Id).SingleOrDefaultAsync();
        if (order is { State: not OrderState.Released })
            throw DomainException.NotNow("This is held already.");
        if (order is null)
        {
            order = new Order { WishId = wish.Id, HouseholdId = wish.HouseholdId, GroupId = group.Id };
            work.Db.Add(order);
        }
        (order.Amount, order.Price, order.Total) = (amount, group.Price!.Value, Money.Line(group.Price.Value, amount));
        SetWay(order, bid, way);
        order.HoldNumber++;
        order.State = OrderState.Released;
        await work.Save();
        var key = $"hold:{order.Id}:{order.HoldNumber}";
        var payment = await work.Payments.Run(PaymentKind.Hold, key, order.Total, p => p.Hold(key, methodRef, order.Total), row => (row.OrderId, row.HouseholdId) = (order.Id, order.HouseholdId));
        if (payment.State != PaymentState.Succeeded)
            return false;
        (order.State, order.HoldRef, order.EndedAt) = (OrderState.Held, payment.ProviderRef, null);
        work.History($"{Texts.Money(order.Total)} held for {group.Product.Name}", group: group.Id, household: order.HouseholdId, order: order.Id);
        await work.Save();
        return true;
    }

    /// <summary>The day, window or point of the bid for the order's way.</summary>
    public static void SetWay(Order order, Bid bid, Way way)
    {
        order.Way = way;
        order.DeliveryDay = bid.DeliveryDay;
        (order.DoorFrom, order.DoorTo) = way == Way.Door ? (bid.DoorFrom, bid.DoorTo) : (null, null);
        order.PickupPointId = way == Way.Pickup ? bid.PickupPointId : null;
    }

    private static async Task<int> Releases(Work work, Order order) =>
        await work.Db.Payments.CountAsync(p => p.Kind == PaymentKind.Release && p.Key.StartsWith($"release:{order.Id}:{order.HoldNumber}:")) + 1;

    /// <summary>Held: a lower amount, the difference is let go (P-9).</summary>
    public static async Task Lower(Work work, Order order, decimal amount)
    {
        if (order.State != OrderState.Held)
            throw DomainException.NotNow("This order is not held any more.");
        var total = Money.Line(order.Price, amount);
        var key = $"release:{order.Id}:{order.HoldNumber}:{await Releases(work, order)}";
        var difference = order.Total - total;
        if (difference > 0)
            await work.Payments.Run(PaymentKind.Release, key, difference, p => p.Release(key, order.HoldRef!, difference), row => (row.OrderId, row.HouseholdId) = (order.Id, order.HouseholdId));
        (order.Amount, order.Total) = (amount, total);
        await work.Save();
    }

    /// <summary>Held → Released: the whole hold is let go (R-1).</summary>
    public static async Task Release(Work work, Order order)
    {
        if (order.State != OrderState.Held)
            return;
        var key = $"release:{order.Id}:{order.HoldNumber}:{await Releases(work, order)}";
        await work.Payments.Run(PaymentKind.Release, key, order.Total, p => p.Release(key, order.HoldRef!, order.Total), row => (row.OrderId, row.HouseholdId) = (order.Id, order.HouseholdId));
        (order.State, order.EndedAt) = (OrderState.Released, work.Now);
        work.History($"hold of {Texts.Money(order.Total)} let go", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Save();
    }

    /// <summary>Held → Ordered at the answer deadline: the money is taken.</summary>
    /// <returns>False: the provider refused; the order is Released.</returns>
    public static async Task<bool> Take(Work work, Order order, Household household)
    {
        if (order.State != OrderState.Held)
            return false;
        var key = $"take:{order.Id}";
        var payment = await work.Payments.Run(PaymentKind.Take, key, order.Total, p => p.Take(key, order.HoldRef!, order.Total), row => (row.OrderId, row.HouseholdId) = (order.Id, order.HouseholdId));
        if (payment.State != PaymentState.Succeeded)
        {
            await Release(work, order);
            return false;
        }
        (order.State, order.TakeRef, order.TakenAt) = (OrderState.Ordered, payment.ProviderRef, work.Now);
        order.Plus = await PeriodFlow.HasPlus(work.Db, household.Id, work.Now);
        if (order.Way == Way.Door)
            (order.Address, order.Phone) = (household.Address, household.Phone);
        await work.Save();
        return true;
    }

    // ---- Delivery ----

    /// <summary>Delivered late or not delivered: after the delivery day, or after the second-try day.</summary>
    private static DateTimeOffset LateFrom(Order order) => Calendar.EndOf(order.SecondTryDay ?? order.DeliveryDay!.Value);
    /// <summary>From here it is Not delivered.</summary>
    public static DateTimeOffset HandoverLimit(Order order) => order.SecondTryDay is { } second ? Calendar.EndOf(second) : Calendar.LateUntil(order.DeliveryDay!.Value);

    private static void CheckSupplier(Work work, Order order)
    {
        if (order.SupplierOrder is not { State: SupplierOrderState.Accepted or SupplierOrderState.Delivering } so || so.SupplierId != work.Actor.SupplierId)
            throw DomainException.NotFound();
    }

    private static void CheckLimit(Work work, Order order)
    {
        if (work.Now >= HandoverLimit(order))
            throw DomainException.NotNow($"This is too late: the order counts as not delivered from {Texts.Time(HandoverLimit(order))}, and the household gets its money back.");
    }

    /// <summary>The household's code and what was delivered (S-4.3). A wrong code is a result, so that its count is kept.</summary>
    public static async Task<HandoverResult> Handover(Work work, Order order, string code, decimal delivered)
    {
        CheckSupplier(work, order);
        if (order.State is not (OrderState.Ordered or OrderState.ReadyForPickup or OrderState.NobodyHome))
            throw DomainException.NotNow($"This order is {Texts.OrderStateName(order.State)} already.");
        if (order.WrongCodes >= MaxWrongCodes)
            return HandoverResult.TooManyTries;
        if (code != order.Code)
        {
            order.WrongCodes++;
            await work.Save();
            return HandoverResult.WrongCode;
        }
        CheckLimit(work, order);
        Validation.Run(v => v.Check(delivered > 0 && delivered <= order.Amount && decimal.Round(delivered, 3) == delivered, "delivered",
            $"Enter what you handed over, at most {Texts.Amount(order.Amount, order.Group.Product.Unit)}."));
        order.Delivered = delivered;
        order.Late = work.Now >= LateFrom(order);
        await Confirm(work, order);
        if (delivered < order.Amount)
            await Refund(work, order, RefundReason.ShortHandover, order.Amount - delivered);
        work.History($"handed over {Texts.Amount(delivered, order.Group.Product.Unit)} with the code", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Save();
        return HandoverResult.Done;
    }

    private static async Task Confirm(Work work, Order order)
    {
        order.State = OrderState.Confirmed;
        order.ConfirmedAt = work.Now;
        order.ReportUntil = Calendar.In(work.Now, work.RulesOf(order.Group).ReportHours);
        WishFlow.SetReceived(work, order.Wish);
        await work.Save();
    }

    /// <summary>Ordered or Nobody at home → Handed over without code (M-8.3).</summary>
    public static async Task WithoutCode(Work work, Order order)
    {
        CheckSupplier(work, order);
        if (order.State is not (OrderState.Ordered or OrderState.NobodyHome))
            throw DomainException.NotNow($"This order is {Texts.OrderStateName(order.State)} already.");
        CheckLimit(work, order);
        (order.State, order.HandedOverAt, order.Delivered) = (OrderState.HandedOver, work.Now, order.Amount);
        order.Late = work.Now >= LateFrom(order);
        var supplier = order.SupplierOrder!.Supplier.Name;
        var confirms = work.Now.AddHours(work.RulesOf(order.Group).ConfirmWithoutCodeHours);
        work.History("handed over without code", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Member(order.HouseholdId, NotificationKind.HandedOverWithoutCode, null, $"{order.Group.Product.Name}: did you get it?", n => $"{n} deliveries: did you get them?",
            $"{order.Group.Product.Name}: {supplier} says it delivered on {Texts.Time(work.Now)}. Did you get it? No answer: confirmed on {Texts.Time(confirms)}.", $"/orders/{order.Id}");
        await work.Save();
    }

    /// <summary>Door: Ordered → Nobody at home (second try the next day); Nobody at home → Not collected on the second try (R-7).</summary>
    public static async Task NobodyHome(Work work, Order order)
    {
        CheckSupplier(work, order);
        var rules = work.RulesOf(order.Group);
        var supplier = order.SupplierOrder!.Supplier;
        if (order.Way != Way.Door)
            throw DomainException.NotNow("Nobody at home is for door delivery.");
        if (order.State == OrderState.Ordered)
        {
            if (work.Now < Calendar.StartOf(order.DeliveryDay!.Value))
                throw DomainException.NotNow($"This is possible from the delivery day, {Texts.Day(order.DeliveryDay.Value)}.");
            CheckLimit(work, order);
            order.Late = work.Now >= Calendar.EndOf(order.DeliveryDay.Value);
            (order.State, order.NobodyHomeAt) = (OrderState.NobodyHome, work.Now);
            order.SecondTryDay = work.Today == order.DeliveryDay ? order.DeliveryDay.Value.AddDays(1) : work.Today.AddDays(1);
            await work.Member(order.HouseholdId, NotificationKind.NobodyHome, null, $"{order.Group.Product.Name}: nobody was at home", n => $"{n} deliveries: nobody was at home",
                $"{order.Group.Product.Name}: " + Texts.NobodyHome(supplier.Name, order, supplier.Phone), $"/orders/{order.Id}");
        }
        else if (order.State == OrderState.NobodyHome)
        {
            if (work.Now < Calendar.StartOf(order.SecondTryDay!.Value) || work.Now >= Calendar.EndOf(order.SecondTryDay.Value))
                throw DomainException.NotNow($"The second try is on {Texts.Day(order.SecondTryDay.Value)}.");
            await SetNotCollected(work, order, rules);
        }
        else
            throw DomainException.NotNow($"This order is {Texts.OrderStateName(order.State)} already.");
        work.History("nobody at home", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Save();
    }

    private static async Task SetNotCollected(Work work, Order order, Rules rules)
    {
        (order.State, order.NotCollectedAt, order.ReportUntil) = (OrderState.NotCollected, work.Now, Calendar.In(work.Now, rules.ReportHours));
        await WishFlow.OrderEnded(work, order.Wish, order.Group, WishEnd.NotCollected);
        await work.Member(order.HouseholdId, NotificationKind.NotCollected, null, $"{order.Group.Product.Name}: not collected", n => $"{n} orders not collected",
            $"{order.Group.Product.Name}: not collected. The money is not refunded. If you were at home, tell us by {Texts.Time(order.ReportUntil.Value)}.", $"/orders/{order.Id}");
    }

    /// <summary>Pickup: Ordered → Ready for pickup, from the delivery day until the next day 12:00.</summary>
    public static async Task Ready(Work work, Order order)
    {
        CheckSupplier(work, order);
        if (order.Way != Way.Pickup || order.State != OrderState.Ordered)
            throw DomainException.NotNow(order.Way != Way.Pickup ? "Ready for pickup is for pickup orders." : $"This order is {Texts.OrderStateName(order.State)} already.");
        if (work.Now < Calendar.StartOf(order.DeliveryDay!.Value))
            throw DomainException.NotNow($"This is possible from the delivery day, {Texts.Day(order.DeliveryDay.Value)}.");
        CheckLimit(work, order);
        order.Late = work.Now >= Calendar.EndOf(order.DeliveryDay.Value);
        (order.State, order.ReadyAt) = (OrderState.ReadyForPickup, work.Now);
        var point = await work.Db.PickupPoints.SingleAsync(p => p.Id == order.PickupPointId);
        var until = Calendar.CollectUntil(order.DeliveryDay.Value, work.RulesOf(order.Group));
        work.History("ready for pickup", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Member(order.HouseholdId, NotificationKind.ReadyForPickup, null, $"Ready for pickup: {order.Group.Product.Name}", n => $"{n} orders ready for pickup",
            $"{order.Group.Product.Name}: ready at {point.Name}, {point.Address}, {point.Hours}. Collect by {Texts.CollectBy(until)}, in its opening hours. Your code: {Texts.Code(order.Code!)}", $"/orders/{order.Id}");
        await work.Save();
    }

    /// <summary>M: Handed over → Confirmed.</summary>
    public static async Task GotIt(Work work, Order order)
    {
        if (order.State != OrderState.HandedOver)
            throw DomainException.NotNow($"This order is {Texts.OrderStateName(order.State)} already.");
        work.History("confirmed that it arrived", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await Confirm(work, order);
    }

    /// <summary>T at handed over + 48 h.</summary>
    public static async Task AutoConfirm(Work work, Order order)
    {
        if (order.State != OrderState.HandedOver || work.Now < order.HandedOverAt!.Value.AddHours(work.RulesOf(order.Group).ConfirmWithoutCodeHours))
            return;
        work.History("confirmed by time", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await Confirm(work, order);
    }

    /// <summary>T: no handover by the limit: full refund (R-2), a missed order unless the deadline passed while the app was off.</summary>
    public static async Task NotDelivered(Work work, Order order, bool passedWhileOff)
    {
        if (order.State is not (OrderState.Ordered or OrderState.NobodyHome) || order.SupplierOrder?.State is not (SupplierOrderState.Accepted or SupplierOrderState.Delivering)
            || work.Now < HandoverLimit(order))
            return;
        await RefundAll(work, order, RefundReason.NotDelivered);
        if (!passedWhileOff)
            await SupplierFlow.Record(work, order.SupplierOrder, RecordKind.Missed);
    }

    /// <summary>T: Ready for pickup → Not collected at the end of the pickup time.</summary>
    public static async Task NotCollected(Work work, Order order)
    {
        var rules = work.RulesOf(order.Group);
        if (order.State != OrderState.ReadyForPickup || work.Now < Calendar.CollectUntil(order.DeliveryDay!.Value, rules))
            return;
        await SetNotCollected(work, order, rules);
        await work.Save();
    }

    /// <summary>M after a takeover that changed the terms, until the time of section 4: full refund, not counted.</summary>
    public static async Task CancelAfterTakeover(Work work, Order order)
    {
        if (order.State != OrderState.Ordered || order.CancelUntil is not { } until || work.Now >= until)
            throw DomainException.NotNow("This order cannot be cancelled any more.");
        work.History("cancelled after the supplier changed", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await RefundAll(work, order, RefundReason.CancelledAfterTakeover);
    }

    // ---- Refunds ----

    /// <summary>P × quantity back to the card, never more than is left. When the whole quantity is back, the rest of the total, so rounding never leaves a cent.</summary>
    public static async Task<decimal> Refund(Work work, Order order, RefundReason reason, decimal quantity, Problem? problem = null)
    {
        if (order.State is OrderState.PaidOut or OrderState.Refunded or OrderState.Held or OrderState.Released || order.TakeRef is null)
            throw DomainException.NotNow("After the payout no refund is possible in the app. Please use Help.");
        quantity = Math.Min(quantity, order.Amount - order.RefundedQuantity);
        var amount = order.RefundedQuantity + quantity >= order.Amount ? order.Total - order.Refunded : Math.Min(Money.Line(order.Price, quantity), order.Total - order.Refunded);
        if (amount > 0)
        {
            var key = $"refund:{order.Id}:{reason}:{problem?.Id ?? 0}";
            await work.Payments.Run(PaymentKind.Refund, key, amount, p => p.Refund(key, order.TakeRef, amount),
                row => (row.OrderId, row.HouseholdId, row.ProblemId, row.Reason, row.Quantity) = (order.Id, order.HouseholdId, problem?.Id, reason, quantity));
        }
        order.Refunded += amount;
        order.RefundedQuantity += quantity;
        var name = order.Group.Product.Name;
        work.History($"{Texts.Money(amount)} refunded: {Texts.RefundName(reason)}", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        if (order.Refunded >= order.Total)
        {
            (order.State, order.EndedAt) = (OrderState.Refunded, work.Now);
            await WishFlow.OrderEnded(work, order.Wish, order.Group, WishEnd.Refunded);
            var waits = order.Wish.State is WishState.Waiting or WishState.InGroup;
            await work.Member(order.HouseholdId, NotificationKind.Refunded, null, $"{name}: {Texts.Money(amount)} refunded", n => $"{n} refunds",
                $"{name}: {Texts.RefundName(reason)}. {Texts.Money(amount)} refunded to your card. {(order.Wish.SubscriptionId is null ? waits ? "Your wish waits for the next group." : "" : "Your wish ended.")}".TrimEnd(), $"/orders/{order.Id}");
            if (order.SupplierOrder is { } so)
                await SupplierOrderFlow.FinishIfDone(work, so);
        }
        else if (amount > 0)
            await work.Member(order.HouseholdId, NotificationKind.Refunded, null, $"{name}: {Texts.Money(amount)} refunded", n => $"{n} refunds",
                $"{name}: {Texts.RefundName(reason)}. {Texts.Money(amount)} refunded to your card.", $"/orders/{order.Id}");
        await work.Save();
        return amount;
    }

    public static Task<decimal> RefundAll(Work work, Order order, RefundReason reason) => Refund(work, order, reason, order.Amount - order.RefundedQuantity);

    // ---- Payout ----

    /// <summary>T at the end of the report time and each minute after until done (6.3). Stores the numbers once, finishes when every operation succeeded.</summary>
    public static async Task PayOut(Work work, Order order)
    {
        if (order.State is not (OrderState.Confirmed or OrderState.NotCollected) || order.ReportUntil > work.Now
            || await work.Db.Problems.AnyAsync(p => p.OrderId == order.Id && (p.State == ProblemState.Open || p.State == ProblemState.Disputed)))
            return;
        var so = order.SupplierOrder!;
        var rules = work.RulesOf(order.Group);
        if (order.Commission is null)
        {
            order.Commission = Money.Commission(order.Kept, so.Bid.CommissionPercent);
            order.Payout = Money.Payout(order.Kept, order.Commission.Value);
            order.PlusReturn = order.Plus ? Money.PlusReturn(order.Commission.Value, rules.PlusReturnPercent) : 0;
            await work.Save();
        }
        var done = true;
        foreach (var refund in await work.Db.Payments.Where(p => p.OrderId == order.Id && p.Kind == PaymentKind.Refund && p.RetryOf == null).ToListAsync())
            done &= (await work.Payments.Effective(refund)).State == PaymentState.Succeeded;
        if (order.Payout > 0)
        {
            var key = $"payout:{order.Id}";
            var payout = order.Payout.Value;
            var account = so.Supplier.PayoutRef ?? "";
            done &= (await work.Payments.Run(PaymentKind.Payout, key, payout, p => p.Payout(key, account, payout),
                row => (row.OrderId, row.SupplierId) = (order.Id, so.SupplierId))).State == PaymentState.Succeeded;
        }
        if (order.PlusReturn > 0)
        {
            var key = $"plusReturn:{order.Id}";
            var back = order.PlusReturn.Value;
            done &= (await work.Payments.Run(PaymentKind.PlusReturn, key, back, p => p.Refund(key, order.TakeRef!, back),
                row => (row.OrderId, row.HouseholdId) = (order.Id, order.HouseholdId))).State == PaymentState.Succeeded;
        }
        if (!done)
            return; // a case; tried again each minute and by the admin
        (order.State, order.PaidOutAt, order.EndedAt) = (OrderState.PaidOut, work.Now, work.Now);
        WishFlow.SetReceived(work, order.Wish);
        var name = order.Group.Product.Name;
        work.History($"paid out {Texts.Money(order.Payout!.Value)} to {so.Supplier.Name}", group: order.GroupId, household: order.HouseholdId, order: order.Id, supplier: so.SupplierId);
        if (order.PlusReturn > 0)
            await work.Member(order.HouseholdId, NotificationKind.PaidOut, null, $"{name}: {Texts.Money(order.PlusReturn.Value)} back with Plus", n => $"{n} Plus returns",
                $"{name}: {Texts.Money(order.PlusReturn.Value)} of Ertad's commission went back to your card with Plus.", $"/orders/{order.Id}");
        await work.Supplier(so.SupplierId, NotificationKind.SupplierPaid, work.Today, "Payouts made", n => "Payouts made",
            $"{name}, {so.Group.Area.Name}: {Texts.Money(order.Payout.Value)} paid out (kept {Texts.Money(order.Kept)}, commission {Texts.Money(order.Commission!.Value)}).", "/supplier/money");
        await work.Save();
        await SupplierOrderFlow.FinishIfDone(work, so);
    }

    /// <summary>A: "Retry" of a failed refund, Plus return or payout (A-6), then the payout of its order when it waits for it.</summary>
    public static async Task RetryPayment(Work work, int paymentId)
    {
        var failed = await Payments.Payments.Open(work.Db).SingleOrDefaultAsync(p => p.Id == paymentId) ?? throw DomainException.NotNow("This payment does not wait for a retry.");
        var order = failed.OrderId is { } id ? await Load(work, id) : null;
        var reference = failed.Kind == PaymentKind.Payout ? order?.SupplierOrder?.Supplier.PayoutRef : order?.TakeRef;
        await work.Payments.Retry(failed, reference);
        work.History($"retried {failed.Kind} of {Texts.Money(failed.Amount)}", order: failed.OrderId, household: failed.HouseholdId, supplier: failed.SupplierId);
        await work.Save();
        if (order is not null)
            await PayOut(work, order);
    }

    /// <summary>M once, within the rating days after it was confirmed (M-8.6).</summary>
    public static async Task Rate(Work work, Order order, int stars, string? text)
    {
        if (order.State is not (OrderState.Confirmed or OrderState.PaidOut) || order.ConfirmedAt is not { } at || work.Now >= at.AddDays(work.RulesOf(order.Group).RateDays) || order.Stars is not null)
            throw DomainException.NotNow("This order cannot be rated now.");
        Validation.Run(v =>
        {
            v.Check(stars is >= 1 and <= 5, "stars", "Choose 1 to 5 stars.");
            v.OptionalText(text, "text", Validation.MaxText);
        });
        (order.Stars, order.RatingText, order.RatedAt) = (stars, Validation.Trim(text), work.Now);
        await work.Save();
        await SupplierFlow.CheckRecord(work, await work.SupplierRow(order.SupplierOrder!.SupplierId));
    }

    // ---- Codes ----

    /// <summary>6 random digits, unique among the orders that take a code.</summary>
    public static async Task<string> NewCode(Work work)
    {
        while (true)
        {
            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("000000");
            if (!await work.Db.Orders.AnyAsync(o => o.Code == code && WithCode.Contains(o.State)) && !work.Db.Orders.Local.Any(o => o.Code == code))
                return code;
        }
    }
}
