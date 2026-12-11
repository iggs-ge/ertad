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
    /// <summary>Problems that say nothing was delivered (7.8).</summary>
    public static readonly ProblemKind[] NothingDelivered = [ProblemKind.DidNotGet, ProblemKind.WasAtHome, ProblemKind.GoodsNotThere, ProblemKind.NoOneCame];

    public static async Task<Order> Load(Work work, int id) =>
        await work.Db.Orders.Include(o => o.Group.Product).Include(o => o.Group.Area).Include(o => o.Group.WinningBid).Include(o => o.Wish).Include(o => o.Household)
            .Include(o => o.SupplierOrder!.Bid).Include(o => o.SupplierOrder!.Supplier).Include(o => o.PickupPoint).Include(o => o.Drop).SingleOrDefaultAsync(o => o.Id == id) ?? throw DomainException.NotFound();

    // ---- Money before the order ----

    /// <summary>→ Held at yes (P-9). A Released order of the wish in the same group is held again; a new group always gets a new order.</summary>
    /// <returns>False: the provider refused the hold; nothing is held.</returns>
    /// <param name="payerId">The household's payer whose card holds it (8.9); null: the household's own card.</param>
    /// <param name="window">A service: the window of the bid this visit books (8.11).</param>
    public static async Task<bool> Hold(Work work, Wish wish, Group group, Bid bid, string methodRef, decimal amount, Way way, int? payerId = null, int? window = null)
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
        order.WindowIndex = window;
        SetWay(order, bid, way);
        order.HoldNumber++;
        order.State = OrderState.Released;
        await work.Save();
        var key = $"hold:{order.Id}:{order.HoldNumber}";
        var payment = await work.Payments.Run(PaymentKind.Hold, key, order.Total, p => p.Hold(key, methodRef, order.Total), row => (row.OrderId, row.HouseholdId) = (order.Id, order.HouseholdId));
        if (payment.State != PaymentState.Succeeded)
            return false;
        (order.State, order.HoldRef, order.EndedAt) = (OrderState.Held, payment.ProviderRef, null);
        var card = await work.Payments.Test.CardOf(methodRef);
        (order.PayerId, order.CardFingerprint, order.Foreign, order.ThreeDs) = (payerId, card?.Fingerprint, card?.Foreign ?? false, card?.ThreeDs ?? false);
        work.History($"{Texts.Money(order.Total)} held for {group.Product.Name}", group: group.Id, household: order.HouseholdId, order: order.Id);
        await work.Save();
        return true;
    }

    /// <summary>The day, window or point of the bid for the order's way.</summary>
    public static void SetWay(Order order, Bid bid, Way way)
    {
        if (way == Data.Way.Visit && bid.Windows is { Count: > 0 } windows)
        {
            // 8.11: the window's day and hours; after a takeover the same window number of the new bid when it has one, else its first
            ServiceFlow.SetWindow(order, bid, order.WindowIndex is { } i && i < windows.Count ? i : 0);
            return;
        }
        order.Way = way;
        order.DeliveryDay = bid.DeliveryDay;
        (order.DoorFrom, order.DoorTo) = way is Way.Door or Way.Captain ? (bid.DoorFrom, bid.DoorTo) : (null, null); // captain: the door window at the captain's (M-13.2)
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

    /// <summary>Held → Ordered at the answer deadline: the money is taken. Plus only when the household has it and the group opened with Plus on (P-18).</summary>
    /// <returns>False: the provider refused; the order is Released.</returns>
    public static async Task<bool> Take(Work work, Order order, Household household)
    {
        if (order.State != OrderState.Held)
            return false;
        var key = $"take:{order.Id}";
        // P-9: into the winning supplier's held account at the provider, never into Ertad's account.
        var winner = await work.Db.Groups.Where(g => g.Id == order.GroupId).Select(g => g.WinningBid!.Supplier).Select(x => new { x.Id, x.PayoutRef }).SingleAsync();
        var account = winner.PayoutRef ?? "";
        var payment = await work.Payments.Run(PaymentKind.Take, key, order.Total, p => p.Take(key, order.HoldRef!, order.Total, account),
            row => (row.OrderId, row.HouseholdId, row.SupplierId) = (order.Id, order.HouseholdId, winner.Id));
        if (payment.State != PaymentState.Succeeded)
        {
            await Release(work, order);
            return false;
        }
        (order.State, order.TakeRef, order.TakenAt, order.HeldBy) = (OrderState.Ordered, payment.ProviderRef, work.Now, winner.Id);
        var group = await work.Db.Groups.SingleAsync(g => g.Id == order.GroupId);
        order.Plus = group.Rules is { PlusOn: true } && order.PayerId is null && await PeriodFlow.HasPlus(work.Db, household.Id, work.Now); // no Plus return on what a payer paid (8.9)
        if (order.Way == Way.Captain)
        {
            // M-13.2: a door delivery to the captain's address; a role that ended before the take was turned into the door by CaptainFlow.Fallback.
            if (await CaptainFlow.For(work.Db, household) is { } captain)
                (order.CaptainId, order.Address, order.Phone) = (captain.Id, captain.Household.Address, captain.Household.Phone);
            else
                order.Way = Way.Door;
        }
        if (order.Way is Way.Door or Way.Visit) // a visit: the worker comes to the home (8.11)
            (order.Address, order.Phone) = (household.Address, household.Phone);
        await work.Save();
        return true;
    }

    /// <summary>P-14: the order's money still held moves to the new supplier's held account; its payout waits until the Move succeeded (6.5).</summary>
    public static async Task MoveMoney(Work work, Order order, Supplier supplier)
    {
        if (order.TakeRef is null || order.HeldBy == supplier.Id || order.PaidOutAt is not null)
            return;
        var amount = order.Total - order.Refunded - order.Disputed;
        var n = await work.Db.Payments.CountAsync(p => p.Kind == PaymentKind.Move && p.OrderId == order.Id && p.RetryOf == null) + 1;
        var key = $"move:{order.Id}:{n}";
        var account = supplier.PayoutRef ?? "";
        var takeRef = order.TakeRef;
        if (amount > 0)
        {
            var row = await work.Payments.Run(PaymentKind.Move, key, amount, p => p.Move(key, takeRef, amount, account),
                r => (r.OrderId, r.HouseholdId, r.SupplierId) = (order.Id, order.HouseholdId, supplier.Id));
            if (row.State != PaymentState.Succeeded)
                return; // retried by itself; held_by follows its success (RetryPayment)
        }
        order.HeldBy = supplier.Id;
        work.History($"{Texts.Money(amount)} moved to the held account of {supplier.Name}", group: order.GroupId, household: order.HouseholdId, order: order.Id, supplier: supplier.Id);
        await work.Save();
    }

    // ---- Accepted, and taken over ----

    /// <summary>"Ordered" with day, way and code, once a supplier accepted (or the household kept a new way).</summary>
    public static async Task TellOrdered(Work work, Order order, Supplier supplier, PickupPoint? point)
    {
        var name = order.Group.Product.Name;
        await work.Member(order.HouseholdId, NotificationKind.Ordered, null, $"{name}: ordered", n => $"{n} products ordered",
            $"{name}: {Texts.Brings(supplier.Name, order, point)}. {(order.Way == Data.Way.Captain ? "Give your captain this code" : "Your code")}: {Texts.Code(await MemberCode(work, order))}.", $"/orders/{order.Id}");
    }

    /// <summary>The way fits a bid: one of its ways, or the captain's door (M-13.2) when it delivers to the door.</summary>
    public static bool Fits(Bid bid, Data.Way way) => WishFlow.Ways(bid).Contains(way) || way == Data.Way.Captain && bid.HasDoor;

    /// <summary>P-14: a door order moves to the pickup of a bid without door delivery by itself when that bid delivers on the same day or later; the household may cancel instead.
    /// Only a move to the door waits for "Keep it": it needs an address, and someone at home.</summary>
    public static bool MovesToPickup(Order order, Bid bid) =>
        order.Way == Data.Way.Door && !bid.HasDoor && bid.PickupPointId is not null && order.DeliveryDay is { } day && bid.DeliveryDay >= day;

    /// <summary>From the accept of a takeover offer (P-14): the order keeps its way when the bid has it, or moves to its pickup (<see cref="MovesToPickup"/>);
    /// else it waits for "Keep it" until the cancel time.</summary>
    public static async Task TakeOverOrder(Work work, Order order, Bid bid, Supplier supplier, PickupPoint? point)
    {
        await MoveMoney(work, order, supplier);
        var rules = work.RulesOf(order.Group);
        var name = order.Group.Product.Name;
        DateTimeOffset CancelUntil(DateOnly day) => Calendar.AnswerAfterTakeover(work.Now, rules.CancelAfterTakeoverHours, day);
        var moves = MovesToPickup(order, bid);
        if (Fits(bid, order.Way) || moves)
        {
            var before = (order.Way, order.DeliveryDay, order.DoorFrom, order.DoorTo, order.PickupPointId);
            order.NewWay = null;
            SetWay(order, bid, moves ? Data.Way.Pickup : order.Way);
            await JoinDrop(work, order, supplier.Id);
            var changed = before != (order.Way, order.DeliveryDay, order.DoorFrom, order.DoorTo, order.PickupPointId);
            order.CancelUntil = changed ? CancelUntil(order.DeliveryDay!.Value) : null;
            var cancel = changed ? $" You can cancel with a full refund until {Texts.Time(order.CancelUntil!.Value)}." : "";
            await work.Member(order.HouseholdId, NotificationKind.SupplierChanged, null, $"{name}: your supplier changed", n => $"{n} products have a new supplier",
                $"{name}: {(order.Way is Data.Way.Door or Data.Way.Captain or Data.Way.Visit ? $"{supplier.Name} {(order.Way == Data.Way.Visit ? "now comes" : "now brings it")}: {Texts.WayText(order.Way, order.DeliveryDay!.Value, order.DoorFrom, order.DoorTo, null)}"
                    : $"{supplier.Name} took over{(moves ? " and only has pickup" : "")}. {Texts.Cap(Texts.CollectFrom(order.DeliveryDay!.Value, point))}")}. Your code: {Texts.Code(await MemberCode(work, order))}.{cancel}",
                $"/orders/{order.Id}");
        }
        else
        {
            order.NewWay = bid.HasDoor ? Data.Way.Door : Data.Way.Pickup;
            order.DeliveryDay = bid.DeliveryDay;
            order.CancelUntil = CancelUntil(bid.DeliveryDay);
            await work.Member(order.HouseholdId, NotificationKind.SupplierChanged, null, $"{name}: your supplier changed", n => $"{n} products have a new supplier",
                await PayerFlow.OnCard(work, order, $"{name}: {Texts.OnlyWay(supplier.Name, order.NewWay.Value)} {Texts.Keep(order.NewWay.Value, bid, point)}. Tap it by {Texts.Time(order.CancelUntil.Value)}. Without it, {Texts.Money(order.Kept)} comes back to your card."),
                $"/orders/{order.Id}");
        }
        await work.Save();
    }

    /// <summary>M: "Keep it" after a takeover with another way (P-14), until the cancel time.</summary>
    public static async Task Keep(Work work, Order order, Contract.AddressInput? address, string? phone)
    {
        // Delivering too: a captain's role can end on the delivery day (M-13.1).
        if (order.State != OrderState.Ordered || order.NewWay is not { } way || order.SupplierOrder is not { State: SupplierOrderState.Accepted or SupplierOrderState.Delivering } so
            || work.Now >= order.CancelUntil)
            throw DomainException.NotNow("There is no new delivery way to keep now.");
        var household = order.Household;
        if (way == Data.Way.Door)
        {
            Validation.Run(v =>
            {
                HouseholdFlow.CheckAddress(v, address);
                v.Phone(Validation.Trim(phone));
            });
            var newPhone = Validation.Trim(phone) ?? household.Phone;
            if ((address is null && household.Address is null) || newPhone is null)
                throw DomainException.Invalid(newPhone is not null ? "address" : "phone", "Add your address and phone for door delivery");
            if (address is not null)
                await HouseholdFlow.SetAddress(work, household, address);
            household.Phone = newPhone;
            (order.Address, order.Phone) = (household.Address, newPhone);
        }
        SetWay(order, so.Bid, way);
        order.NewWay = null;
        await JoinDrop(work, order, so.SupplierId);
        work.History($"kept the new delivery way: {(way == Data.Way.Door ? "door" : "pickup")}", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Save();
        await TellOrdered(work, order, so.Supplier, so.Bid.PickupPointId is { } id ? await work.Db.PickupPoints.SingleAsync(p => p.Id == id) : null);
        await work.Save();
    }

    /// <summary>T at the cancel time: a new way that was not kept → full refund, counted against nobody.</summary>
    public static async Task WayNotKept(Work work, Order order)
    {
        if (order.State != OrderState.Ordered || order.NewWay is null || work.Now < order.CancelUntil
            || order.SupplierOrder?.State is not (SupplierOrderState.Accepted or SupplierOrderState.Delivering))
            return;
        order.NewWay = null;
        work.History("the new delivery way was not kept", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await RefundAll(work, order, RefundReason.WayNotKept);
    }

    // ---- Delivery ----

    /// <summary>Delivered late or not delivered: after the delivery day, or after the second-try day; a visit after the end of its window (8.11).</summary>
    private static DateTimeOffset LateFrom(Order order) => order.Way == Data.Way.Visit ? ServiceFlow.VisitEnd(order) : Calendar.EndOf(order.SecondTryDay ?? order.DeliveryDay!.Value);
    /// <summary>From here it is Not delivered: the next day 12:00, a second door try at its day's end; a visit's second visit also the next day 12:00 (S-9.3).</summary>
    public static DateTimeOffset HandoverLimit(Order order) => order.SecondTryDay is { } second
        ? order.Way == Data.Way.Visit ? Calendar.LateUntil(second) : Calendar.EndOf(second)
        : Calendar.LateUntil(order.DeliveryDay!.Value);

    private static void CheckSupplier(Work work, Order order)
    {
        if (order.SupplierOrder is not { State: SupplierOrderState.Accepted or SupplierOrderState.Delivering } so || so.SupplierId != work.Actor.SupplierId)
            throw DomainException.NotFound();
        if (order.NewWay is not null)
            throw DomainException.NotNow($"The household has not kept the new delivery way yet. It can until {Texts.Time(order.CancelUntil!.Value)}.");
    }

    internal static void CheckLimit(Work work, Order order)
    {
        // Ready for pickup: the household may collect until the end of its last collect day (R-7), not only until the delivery limit.
        if (order.State == OrderState.ReadyForPickup)
        {
            if (work.Now >= Calendar.CollectUntil(order.DeliveryDay!.Value, work.RulesOf(order.Group), order.PickupPoint?.OpenDays))
                throw DomainException.NotNow("This is too late: the last day to collect has ended.");
            return;
        }
        if (work.Now >= HandoverLimit(order))
            throw DomainException.NotNow($"This is too late: the order counts as not delivered from {Texts.Time(HandoverLimit(order))}, and the household gets its money back.");
    }

    internal static void CheckDay(Work work, Order order)
    {
        if (order.Way == Data.Way.Visit)
        {
            ServiceFlow.CheckStarted(work, order); // a visit: from the window's start (S-9.3)
            return;
        }
        if (work.Now < Calendar.StartOf(order.DeliveryDay!.Value))
            throw DomainException.NotNow($"This is possible from the delivery day, {Texts.Day(order.DeliveryDay.Value)}.");
    }

    /// <summary>One order with the code of its drop (the drop's other orders stay unticked).</summary>
    public static async Task<HandoverResult> Handover(Work work, Order order, string code, decimal delivered)
    {
        CheckSupplier(work, order);
        if (order.DropId is not { } dropId)
            throw DomainException.NotNow($"This order is {Texts.OrderStateName(order.State)} already.");
        var drop = await work.Db.Drops.SingleAsync(d => d.Id == dropId);
        List<Contract.HandoverItem> items = [new(order.Id, delivered)];
        if (drop.CaptainId is not null) // a captain code hands over the whole captain drop at once (8.10): its other orders in full
            items.AddRange(await work.Db.Orders.Where(o => o.DropId == dropId && o.Id != order.Id && CodeStates.Contains(o.State) && o.NewWay == null).OrderBy(o => o.Id)
                .Select(o => new Contract.HandoverItem(o.Id, o.Amount)).ToListAsync());
        return (await Handover(work, drop, code, items)).Result;
    }

    /// <summary>8.5: the household's code confirms the ticked orders of its drop (S-4.3, R-3 per order); unticked orders move to a new drop with a new code.
    /// A wrong code is a result, so that its count is kept.</summary>
    public static async Task<(HandoverResult Result, Drop? Left, List<Order> Done)> Handover(Work work, Drop drop, string code, List<Contract.HandoverItem> items)
    {
        if (work.Actor.SupplierId != drop.SupplierId)
            throw DomainException.NotFound();
        if (drop.WrongCodes >= MaxWrongCodes)
            return (HandoverResult.TooManyTries, null, []);
        if (drop.UsedAt is { } used)
            throw new DomainException(ErrorCode.WrongCode, $"This code was used at {used.ToOffset(Calendar.Offset):H:mm}. Ask the household for its new code.");
        if (code != drop.Code)
        {
            drop.WrongCodes++;
            await work.Save();
            return (HandoverResult.WrongCode, null, []);
        }
        Validation.Run(v => v.Check(items.Count > 0 && items.Select(i => i.OrderId).Distinct().Count() == items.Count, "items", "Tick what you hand over."));
        var orders = new List<Order>();
        foreach (var item in items)
        {
            var order = await Load(work, item.OrderId);
            if (order.DropId != drop.Id)
                throw DomainException.NotFound();
            CheckSupplier(work, order);
            if (order.State is not (OrderState.Ordered or OrderState.ReadyForPickup or OrderState.NobodyHome) || order.NewWay is not null)
                throw DomainException.NotNow($"{order.Group.Product.Name} is {Texts.OrderStateName(order.State)} already.");
            if (order.Way == Data.Way.Visit)
            {
                ServiceFlow.CheckStarted(work, order); // the worker arrives by the code from the window's start (S-9.3)
                // A visit is one unit: the code confirms all of it; a part is only a "Not finished" offer the household answers (S-9.4, Y-9).
                Validation.Run(v => v.Check(item.Delivered == order.Amount, "delivered", "A visit is confirmed whole. If the work is not finished, the household reports it and you offer a part."));
            }
            CheckLimit(work, order);
            Validation.Run(v => v.Check(item.Delivered > 0 && item.Delivered <= order.Amount && decimal.Round(item.Delivered, 3) == item.Delivered, "delivered",
                $"Enter what you handed over, at most {Texts.Amount(order.Amount, order.Group.Product.Unit)}."));
            orders.Add(order);
        }
        foreach (var (order, item) in orders.Zip(items))
        {
            order.Delivered = item.Delivered;
            order.Late |= order.State != OrderState.ReadyForPickup && work.Now >= LateFrom(order); // a pickup order made ready in time is collected when the household comes
            (order.ConfirmedBy, order.HandoverCount) = (drop.CaptainId is null ? Data.ConfirmedBy.Code : Data.ConfirmedBy.Captain, orders.Count);
            await Confirm(work, order);
            if (drop.CaptainId is not null)
            {
                // R-10, 8.10: the captain code closes the supplier's part; the neighbour's report and rating time start at its hand-on.
                (order.ReportUntil, order.RateFrom) = (null, null);
                order.HandOnUntil = Calendar.HandOnUntil(work.Now, work.RulesOf(order.Group));
            }
            if (item.Delivered < order.Amount)
                await Refund(work, order, RefundReason.ShortHandover, order.Amount - item.Delivered);
            work.History($"handed over {Texts.Amount(item.Delivered, order.Group.Product.Unit)} with the code", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        }
        drop.UsedAt = work.Now;
        await work.Save();
        Drop? left = null;
        var rest = await work.Db.Orders.Include(o => o.Group.Product).Where(o => o.DropId == drop.Id && CodeStates.Contains(o.State)).ToListAsync();
        foreach (var order in rest)
        {
            order.DropId = null;
            order.Drop = null;
            await work.Save();
            await JoinDrop(work, order, drop.SupplierId);
            left = order.Drop;
        }
        if (left is not null)
            drop.NextDropId = left.Id;
        drop.ClosedAt = work.Now;
        await work.Save();
        var supplierName = await work.Db.Suppliers.Where(s => s.Id == drop.SupplierId).Select(s => s.Name).SingleAsync();
        var newCode = left is null ? "" : $" Your new code for {string.Join(", ", rest.Select(o => o.Group.Product.Name.ToLowerInvariant()))}: {Texts.Code(left.Code)}.";
        if (drop.CaptainId is not null)
        {
            await CaptainFlow.HandedToCaptain(work, drop, orders, supplierName, newCode);
            return (HandoverResult.Done, left, orders);
        }
        var report = orders.Select(o => o.ReportUntil!.Value).Max();
        var products = string.Join(", ", orders.Select(o => $"{o.Group.Product.Name.ToLowerInvariant()} {Texts.Amount(o.Delivered!.Value, o.Group.Product.Unit)}"));
        await work.Member(drop.HouseholdId, NotificationKind.CodeUsed, null, "Your code was used", n => "Your code was used",
            $"{supplierName} confirmed with your code at {work.Now.ToOffset(Calendar.Offset):H:mm}: {products}. Not received? Tell us by {Texts.Time(report)}.{newCode}", $"/orders/{orders[0].Id}");
        await work.Save();
        return (HandoverResult.Done, left, orders);
    }

    private static async Task Confirm(Work work, Order order)
    {
        order.State = OrderState.Confirmed;
        order.ConfirmedAt = order.RateFrom = work.Now;
        order.ReportUntil = Calendar.In(work.Now, work.RulesOf(order.Group).ReportHours);
        WishFlow.SetReceived(work, order.Wish);
        await work.Save();
        if (order.DropId is { } dropId)
            await CloseIfEmpty(work, dropId);
    }

    /// <summary>Ordered or Nobody at home → Handed over without code (M-8.3), only from the start of the delivery day.</summary>
    public static async Task WithoutCode(Work work, Order order)
    {
        CheckSupplier(work, order);
        if (order.State is not (OrderState.Ordered or OrderState.NobodyHome))
            throw DomainException.NotNow($"This order is {Texts.OrderStateName(order.State)} already.");
        CheckDay(work, order);
        CheckLimit(work, order);
        (order.State, order.HandedOverAt, order.Delivered) = (OrderState.HandedOver, work.Now, order.Amount);
        order.Late |= work.Now >= LateFrom(order);
        var supplier = order.SupplierOrder!.Supplier.Name;
        var confirms = work.Now.AddHours(work.RulesOf(order.Group).ConfirmWithoutCodeHours);
        work.History("handed over without code", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Member(order.HouseholdId, NotificationKind.HandedOverWithoutCode, null, $"{order.Group.Product.Name}: did you get it?", n => $"{n} deliveries: did you get them?",
            $"{order.Group.Product.Name}: {supplier} says it delivered on {Texts.Time(work.Now)}. Did you get it? No answer: confirmed on {Texts.Time(confirms)}.", $"/orders/{order.Id}");
        // A captain drop without the captain code (M-13): the captain is told; the neighbour's "I did not get it" goes to the supplier, never the captain (R-10).
        if (order.CaptainId is { } captainId && order.Way == Data.Way.Captain)
        {
            var flat = await work.Db.Households.Where(h => h.Id == order.HouseholdId).Select(h => h.Flat).SingleAsync();
            await CaptainFlow.TellCaptain(work, captainId, "Left with you without your captain code",
                $"{supplier} says it left flat {flat}'s {order.Group.Product.Name.ToLowerInvariant()} with you on {Texts.Time(work.Now)}, without your captain code. Give it to the flat. "
                + "If you did not get it, your neighbour can say so: it does not count on your record.");
        }
        await work.Save();
    }

    /// <summary>Door: Ordered → Nobody at home (second try the next day); Nobody at home → Not collected on the second try (R-7). A late mark stays.</summary>
    public static async Task NobodyHome(Work work, Order order)
    {
        CheckSupplier(work, order);
        var rules = work.RulesOf(order.Group);
        var supplier = order.SupplierOrder!.Supplier;
        if (order.Way == Data.Way.Captain && order.Drop?.CaptainId is not null)
        {
            await CaptainFlow.NobodyHome(work, order);
            return;
        }
        if (order.Way is not (Data.Way.Door or Data.Way.Visit))
            throw DomainException.NotNow("Nobody at home is for door delivery and visits.");
        if (order.Way == Data.Way.Visit)
        {
            // S-9.3: only inside the window; the second visit is the next day in the same hours, nobody at home again → Not collected
            if (order.State is not (OrderState.Ordered or OrderState.NobodyHome))
                throw DomainException.NotNow($"This order is {Texts.OrderStateName(order.State)} already.");
            ServiceFlow.CheckInside(work, order);
            if (order.State == OrderState.Ordered)
            {
                (order.State, order.NobodyHomeAt, order.SecondTryDay) = (OrderState.NobodyHome, work.Now, order.DeliveryDay!.Value.AddDays(1));
                await work.Member(order.HouseholdId, NotificationKind.NobodyHome, null, $"{order.Group.Product.Name}: nobody was at home", n => $"{n} visits: nobody was at home",
                    $"{order.Group.Product.Name}: " + Texts.NobodyHomeVisit(supplier.Name, order, supplier.Phone), $"/orders/{order.Id}");
            }
            else
                await SetNotCollected(work, order, rules);
        }
        else if (order.State == OrderState.Ordered)
        {
            CheckDay(work, order);
            CheckLimit(work, order);
            order.Late |= work.Now >= Calendar.EndOf(order.DeliveryDay!.Value);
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
        await work.Save();
        if (order.DropId is { } dropId)
            await CloseIfEmpty(work, dropId);
        await WishFlow.OrderEnded(work, order.Wish, order.Group, WishEnd.NotCollected);
        if (order.Way == Data.Way.Visit && order.Wish.State == WishState.Ended)
            order.Wish.EndText = Texts.NobodyHomeTwice;
        await work.Member(order.HouseholdId, NotificationKind.NotCollected, null, $"{order.Group.Product.Name}: {(order.Way == Data.Way.Visit ? "nobody at home twice" : "not collected")}", n => $"{n} orders not collected",
            $"{order.Group.Product.Name}: {Texts.NotCollected(order.Way, order.ReportUntil.Value)}", $"/orders/{order.Id}");
    }

    /// <summary>Pickup: Ordered → Ready for pickup, from the delivery day until the next day 12:00.</summary>
    public static async Task Ready(Work work, Order order)
    {
        CheckSupplier(work, order);
        if (order.Way != Data.Way.Pickup || order.State != OrderState.Ordered)
            throw DomainException.NotNow(order.Way != Data.Way.Pickup ? "Ready for pickup is for pickup orders." : $"This order is {Texts.OrderStateName(order.State)} already.");
        CheckDay(work, order);
        CheckLimit(work, order);
        order.Late |= work.Now >= Calendar.EndOf(order.DeliveryDay!.Value);
        (order.State, order.ReadyAt) = (OrderState.ReadyForPickup, work.Now);
        var point = await work.Db.PickupPoints.SingleAsync(p => p.Id == order.PickupPointId);
        var until = Calendar.CollectUntil(order.DeliveryDay.Value, work.RulesOf(order.Group), point.OpenDays);
        work.History("ready for pickup", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Member(order.HouseholdId, NotificationKind.ReadyForPickup, null, $"Ready for pickup: {order.Group.Product.Name}", n => $"{n} orders ready for pickup",
            $"{order.Group.Product.Name}: ready at {point.Name}, {point.Address}, {point.Hours}. Collect by {Texts.CollectBy(until)}, in its opening hours. Your code: {Texts.Code(await CodeOf(work, order))}", $"/orders/{order.Id}");
        await work.Save();
    }

    /// <summary>T at 10:00 of the last collect day: one reminder (M-2.1).</summary>
    public static async Task LastDayToCollect(Work work, Order order)
    {
        if (order.State != OrderState.ReadyForPickup || order.LastDayTold)
            return;
        var rules = work.RulesOf(order.Group);
        var point = await work.Db.PickupPoints.SingleAsync(p => p.Id == order.PickupPointId);
        var day = Calendar.LastCollectDay(order.DeliveryDay!.Value, rules, point.OpenDays);
        if (work.Now < Calendar.At(day, new TimeOnly(10, 0)) || work.Now >= Calendar.CollectUntil(order.DeliveryDay.Value, rules, point.OpenDays))
            return;
        order.LastDayTold = true;
        await work.Member(order.HouseholdId, NotificationKind.LastDayToCollect, day, $"Last day to collect: {order.Group.Product.Name}", n => $"{n} orders: last day to collect",
            Texts.LastDay(order.Group.Product.Name, point, await CodeOf(work, order)), $"/orders/{order.Id}");
        await work.Save();
    }

    /// <summary>M: Handed over → Confirmed.</summary>
    public static async Task GotIt(Work work, Order order)
    {
        if (order.State != OrderState.HandedOver)
            throw DomainException.NotNow($"This order is {Texts.OrderStateName(order.State)} already.");
        if (await work.Db.Problems.AnyAsync(p => p.OrderId == order.Id && NothingDelivered.Contains(p.Kind)
                && (p.State == ProblemState.Open || p.State == ProblemState.PartOffered || p.State == ProblemState.Disputed)))
            throw DomainException.NotNow("You reported that nothing came. It is decided by that report now.");
        work.History("confirmed that it arrived", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        order.ConfirmedBy = Data.ConfirmedBy.GotIt;
        await Confirm(work, order);
    }

    /// <summary>T at handed over + 48 h, while no "I did not get it" is open or disputed.</summary>
    public static async Task AutoConfirm(Work work, Order order)
    {
        if (order.State != OrderState.HandedOver || work.Now < order.HandedOverAt!.Value.AddHours(work.RulesOf(order.Group).ConfirmWithoutCodeHours)
            || await work.Db.Problems.AnyAsync(p => p.OrderId == order.Id && (p.Kind == ProblemKind.DidNotGet || p.Kind == ProblemKind.NoOneCame) && (p.State == ProblemState.Open || p.State == ProblemState.Disputed)))
            return;
        work.History("confirmed by time", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        order.ConfirmedBy = Data.ConfirmedBy.Time;
        await Confirm(work, order);
    }

    /// <summary>An "I did not get it" ended without a full refund: Confirmed now, and paid out without a new report time (8.6).</summary>
    public static async Task ConfirmAfterClaim(Work work, Order order)
    {
        if (order.State != OrderState.HandedOver)
            return;
        order.State = OrderState.Confirmed;
        order.ConfirmedAt = order.RateFrom = order.ReportUntil = work.Now;
        order.ConfirmedBy = Data.ConfirmedBy.AfterClaim;
        WishFlow.SetReceived(work, order.Wish);
        await work.Save();
        if (order.DropId is { } dropId)
            await CloseIfEmpty(work, dropId);
    }

    /// <summary>T: no handover by the limit: full refund (R-2), a missed order unless the deadline passed while the app was off. An order waiting for "Keep it" is not touched.</summary>
    public static async Task NotDelivered(Work work, Order order, bool passedWhileOff)
    {
        if (order.State is not (OrderState.Ordered or OrderState.NobodyHome) || order.NewWay is not null
            || order.SupplierOrder?.State is not (SupplierOrderState.Accepted or SupplierOrderState.Delivering) || work.Now < HandoverLimit(order))
            return;
        await RefundAll(work, order, RefundReason.NotDelivered);
        if (!passedWhileOff)
            await SupplierFlow.Record(work, order.SupplierOrder, RecordKind.Missed);
    }

    /// <summary>T: Ready for pickup → Not collected at the end of the pickup time.</summary>
    public static async Task NotCollected(Work work, Order order)
    {
        var rules = work.RulesOf(order.Group);
        if (order.State != OrderState.ReadyForPickup || work.Now < Calendar.CollectUntil(order.DeliveryDay!.Value, rules, order.PickupPoint?.OpenDays))
            return;
        await SetNotCollected(work, order, rules);
        await work.Save();
    }

    /// <summary>M after a takeover that changed the terms, until the time of section 4: full refund, not counted.</summary>
    public static async Task CancelAfterTakeover(Work work, Order order)
    {
        if (order.State != OrderState.Ordered || order.CancelUntil is not { } until || work.Now >= until)
            throw DomainException.NotNow("This order cannot be cancelled any more.");
        order.NewWay = null;
        work.History("cancelled after the supplier changed", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await RefundAll(work, order, RefundReason.CancelledAfterTakeover);
    }

    // ---- Refunds ----

    /// <summary>P × quantity back to the card, never more than is kept (money a card dispute took back is not refunded again). When the whole quantity is back,
    /// all that is kept, so rounding never leaves a cent. The refund counts at once; a failed provider call tries again by itself (R-8).</summary>
    /// <param name="keyTail">Makes the key differ for a second refund of the same reason and problem (the rest after a card dispute decided for the supplier).</param>
    public static async Task<decimal> Refund(Work work, Order order, RefundReason reason, decimal quantity, Problem? problem = null, decimal? byMoney = null, string? keyTail = null)
    {
        if (order.State is OrderState.PaidOut or OrderState.Refunded or OrderState.Held or OrderState.Released || order.PaidOutAt is not null || order.TakeRef is null)
            throw DomainException.NotNow("After the payout no refund is possible in the app. Please use Help.");
        quantity = Math.Min(quantity, order.Amount - order.RefundedQuantity);
        var amount = order.RefundedQuantity + quantity >= order.Amount ? order.Kept : Math.Min(Money.Line(order.Price, quantity), order.Kept);
        if (byMoney is { } m)
            amount = Math.Min(m, amount);
        amount = Math.Max(0, amount);
        var done = true;
        if (amount > 0)
        {
            var key = $"refund:{order.Id}:{reason}:{problem?.Id ?? 0}{keyTail}";
            // P-22, 8.15: an order paid early and not settled has only K − E left in the held account. What a refund takes below that comes out of
            // Ertad's own balance (key ":ertad"), so the household is paid at once whatever the supplier's other held money is; the supplier owes it at settlement.
            var fronted = FrontedByErtad(order, order.Kept - amount) - FrontedByErtad(order, order.Kept);
            var held = amount - fronted;
            if (held > 0)
                done = (await work.Payments.Run(PaymentKind.Refund, key, held, p => p.Refund(key, order.TakeRef, held),
                    row => (row.OrderId, row.HouseholdId, row.ProblemId, row.Reason, row.Quantity) = (order.Id, order.HouseholdId, problem?.Id, reason, quantity))).State == PaymentState.Succeeded;
            if (fronted > 0)
            {
                var ertadKey = key + ErtadPart;
                done &= (await work.Payments.Run(PaymentKind.Refund, ertadKey, fronted, p => p.Refund(ertadKey, order.TakeRef, fronted, fromErtad: true),
                    row => (row.OrderId, row.HouseholdId, row.ProblemId, row.Reason, row.Quantity) = (order.Id, order.HouseholdId, problem?.Id, reason, held > 0 ? 0 : quantity))).State == PaymentState.Succeeded;
            }
        }
        var stateBefore = order.State;
        order.Refunded += amount;
        order.RefundedQuantity += quantity;
        var name = order.Group.Product.Name;
        var money = Texts.OnPayerCard((done ? Texts.RefundDone(amount) : Texts.RefundOnItsWay(amount)) + ".", order.PayerId is { } payer ? await PayerFlow.NameOf(work.Db, payer) : null); // 8.9: back to the payer's card
        var why = reason == RefundReason.WayNotKept && order.CaptainId is not null ? "Your captain's role ended, and you did not keep door delivery."
            : reason == RefundReason.WayNotKept ? Texts.WayNotKept(order.SupplierOrder?.Supplier.Name ?? "The new supplier") : $"{Texts.Cap(Texts.RefundName(reason))}.";
        work.History($"{Texts.Money(amount)} refunded: {Texts.RefundName(reason)}", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        if (order.Kept <= 0)
        {
            (order.State, order.EndedAt, order.NewWay) = (OrderState.Refunded, work.Now, null);
            await work.Save();
            if (order.DropId is { } dropId)
                await CloseIfEmpty(work, dropId);
            if (problem is { Kind: ProblemKind.DidNotGet or ProblemKind.WasAtHome or ProblemKind.GoodsNotThere or ProblemKind.NoOneCame } && stateBefore is OrderState.HandedOver or OrderState.NotCollected)
                order.RateFrom = work.Now;
            await WishFlow.OrderEnded(work, order.Wish, order.Group, WishEnd.Refunded);
            var waits = order.Wish.State is WishState.Waiting or WishState.InGroup;
            await work.Member(order.HouseholdId, NotificationKind.Refunded, null, $"{name}: {Texts.Money(amount)} back", n => $"{n} refunds",
                $"{name}: {why} {money} {(order.Wish.SubscriptionId is null ? waits ? "Your wish waits for the next group." : "" : "Your wish ended.")}".TrimEnd(), $"/orders/{order.Id}");
            if (order.SupplierOrder is { } so)
                await SupplierOrderFlow.FinishIfDone(work, so);
        }
        else if (amount > 0)
            await work.Member(order.HouseholdId, NotificationKind.Refunded, null, $"{name}: {Texts.Money(amount)} back", n => $"{n} refunds",
                $"{name}: {why} {money}", $"/orders/{order.Id}");
        await work.Save();
        return amount;
    }

    /// <summary>The key ending of a refund's part out of Ertad's own balance (P-22).</summary>
    public const string ErtadPart = ":ertad";

    /// <summary>P-22: of an order paid early and not settled with kept K, what refunds took beyond the K − E left in the held account: max(0, E − K),
    /// paid out of Ertad's balance. At settlement it goes back to Ertad's line, and the supplier owes it (EarlySettle).</summary>
    public static decimal FrontedByErtad(Order order, decimal kept) =>
        order.EarlyAmount is { } early && order.EarlySettledAt is null ? Math.Max(0, early - Math.Max(0, kept)) : 0;

    public static Task<decimal> RefundAll(Work work, Order order, RefundReason reason) => Refund(work, order, reason, order.Amount - order.RefundedQuantity);

    /// <summary>A failed chain tries again (6.3): the worker at next_try_at, the admin's "Retry" at any time, a new payout account. Then the payout of its order.</summary>
    public static async Task RetryPayment(Work work, int rootId, bool byTime = false)
    {
        var root = await Payments.Payments.Unpaid(work.Db).SingleOrDefaultAsync(p => p.Id == rootId);
        if (root is null || (byTime && !(root.NextTryAt <= work.Now)))
        {
            if (byTime)
                return;
            throw DomainException.NotNow("This payment does not wait for a retry.");
        }
        var order = root.OrderId is { } id ? await Load(work, id) : null;
        var account = root.SupplierId is { } sid ? await work.Db.Suppliers.Where(s => s.Id == sid).Select(s => s.PayoutRef).SingleOrDefaultAsync() : null;
        // A release lets go of the hold it was made for ("release:{order}:{holdNumber}:{n}"), never of a newer hold of the same order.
        var released = root.Kind == PaymentKind.Release ? await HoldOf(work, root) : null;
        Func<IPaymentProvider, string, Task<ProviderResult>>? call = root.Kind switch
        {
            PaymentKind.Payout when account is not null => async (p, key) => await p.Payout(key, account, await PayoutFlow.Split(work.Db, root.PayoutId!.Value)),
            PaymentKind.Move when account is not null && order?.TakeRef is { } take => (p, key) => p.Move(key, take, root.Amount, account),
            PaymentKind.Refund when order?.TakeRef is { } take => (p, key) => p.Refund(key, take, root.Amount, root.Reason == RefundReason.CaptainMiss || root.Key.EndsWith(ErtadPart)),
            PaymentKind.Release when released is { } hold => (p, key) => p.Release(key, hold, root.Amount),
            _ => null,
        };
        var now = await work.Payments.Retry(root, call);
        work.History($"tried {root.Kind} of {Texts.Money(root.Amount)} again", order: root.OrderId, household: root.HouseholdId, supplier: root.SupplierId);
        await work.Save();
        if (now.State != PaymentState.Succeeded)
            return;
        if (root.Kind == PaymentKind.Move && order is not null)
            order.HeldBy = root.SupplierId;
        if (root.Kind == PaymentKind.Payout)
            await PayoutFlow.Done(work, await work.Db.Payouts.SingleAsync(x => x.Id == root.PayoutId));
        await work.Save();
    }

    /// <summary>The provider ref of the hold a release row was made for: the succeeded hold row with the same order and hold number.</summary>
    public static async Task<string?> HoldOf(Work work, Payment release)
    {
        var parts = release.Key.Split(':', '#');
        if (parts is ["release", "orphan", var orphan, ..])
            return orphan; // reconciliation (6.7): the key names the hold
        if (parts is not ["release", var order, var number, ..])
            return null;
        var key = $"hold:{order}:{number}";
        return await work.Db.Payments.Where(p => p.Key == key && p.State == PaymentState.Succeeded).Select(p => p.ProviderRef).SingleOrDefaultAsync();
    }

    /// <summary>Told once per chain: a failed payout to the supplier (S-6); a refund after its last automatic try to the household (R-8).</summary>
    public static async Task PaymentFailed(Work work, Payment root)
    {
        if (root.Kind == PaymentKind.Payout && root.Tries == 1 && root.SupplierId is { } supplier)
            await work.Supplier(supplier, NotificationKind.PayoutFailed, null, "Payout failed", Texts.PayoutFailed(root.NextTryAt), "/supplier/money");
        if (root.Kind == PaymentKind.Refund && root.NextTryAt is null && root.Tries == 4 && root.OrderId is { } orderId)
        {
            var name = await work.Db.Orders.Where(o => o.Id == orderId).Select(o => o.Group.Product.Name).SingleAsync();
            await work.Member(root.HouseholdId!.Value, NotificationKind.RefundDelayed, null, $"{name}: refund delayed", n => $"{n} refunds delayed",
                $"{name}: {Texts.RefundDelayed(root.Amount, work.Settings)}", $"/orders/{orderId}");
        }
    }

    /// <summary>M once, within the rating days from rate_from (M-8.6): confirmed, or refunded after a claim that nothing came.</summary>
    public static async Task Rate(Work work, Order order, int stars, string? text)
    {
        if (order.RateFrom is not { } from || work.Now >= from.AddDays(work.RulesOf(order.Group).RateDays) || order.Stars is not null || order.SupplierOrder is null)
            throw DomainException.NotNow("This order cannot be rated now.");
        Validation.Run(v =>
        {
            v.Check(stars is >= 1 and <= 5, "stars", "Choose 1 to 5 stars.");
            v.OptionalText(text, "text", Validation.MaxText);
        });
        (order.Stars, order.RatingText, order.RatedAt) = (stars, Validation.Trim(text), work.Now);
        await work.Save();
        await SupplierFlow.CheckRecord(work, await work.SupplierRow(order.SupplierOrder.SupplierId));
    }

    // ---- Codes ----

    /// <summary>The states in which an order is in a drop and its code can confirm it.</summary>
    public static readonly OrderState[] CodeStates = [OrderState.Ordered, OrderState.ReadyForPickup, OrderState.NobodyHome];

    /// <summary>6 random digits, unique among the open drops.</summary>
    public static async Task<string> NewCode(Work work)
    {
        while (true)
        {
            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("000000");
            if (!await work.Db.Drops.AnyAsync(d => d.Code == code && d.ClosedAt == null) && !work.Db.Drops.Local.Any(d => d.Code == code && d.ClosedAt == null))
                return code;
        }
    }

    /// <summary>8.5: the open, unused drop of (household, supplier, day, way, window or point), else a new one with a new code.
    /// A captain order (M-13) joins the captain drop of (captain household, supplier, day, window): one captain code; the neighbour gets its own hand-on code,
    /// the same for all its orders of that drop.</summary>
    public static async Task JoinDrop(Work work, Order order, int supplierId)
    {
        if (order.Way == Data.Way.Captain && order.CaptainId is null)
        {
            var household = order.Household ?? await work.Household(order.HouseholdId);
            if (await CaptainFlow.For(work.Db, household) is { } captain)
                (order.CaptainId, order.Address, order.Phone) = (captain.Id, captain.Household.Address, captain.Household.Phone);
            else
                order.Way = Data.Way.Door;
        }
        if (order.Way != Data.Way.Captain)
            (order.CaptainId, order.HandOnCode) = (null, null);
        var (day, way, from, to, point) = (order.DeliveryDay!.Value, order.Way, order.DoorFrom, order.DoorTo, order.PickupPointId);
        var owner = order.CaptainId is { } captainId ? await work.Db.Captains.Where(c => c.Id == captainId).Select(c => c.HouseholdId).SingleAsync() : order.HouseholdId;
        if (order.DropId is { } current)
        {
            var now = order.Drop ?? await work.Db.Drops.SingleAsync(d => d.Id == current);
            if (now.SupplierId == supplierId && now.DeliveryDay == day && now.Way == way && now.DoorFrom == from && now.DoorTo == to && now.PickupPointId == point && now.ClosedAt is null
                && now.HouseholdId == owner && now.CaptainId == order.CaptainId)
                return;
            await LeaveDrop(work, order);
        }
        var drop = await work.Db.Drops.Where(d => d.HouseholdId == owner && d.SupplierId == supplierId && d.DeliveryDay == day && d.Way == way && d.DoorFrom == from
                && d.DoorTo == to && d.PickupPointId == point && d.CaptainId == order.CaptainId && d.ClosedAt == null && d.UsedAt == null).OrderBy(d => d.Id).FirstOrDefaultAsync();
        if (drop is null)
        {
            drop = new Drop
            {
                HouseholdId = owner, SupplierId = supplierId, DeliveryDay = day, Way = way, DoorFrom = from, DoorTo = to, PickupPointId = point, Code = await NewCode(work),
                CaptainId = order.CaptainId,
            };
            work.Db.Add(drop);
            await work.Save();
        }
        (order.DropId, order.Drop) = (drop.Id, drop);
        if (order.CaptainId is not null)
            order.HandOnCode = await work.Db.Orders.Where(o => o.DropId == drop.Id && o.HouseholdId == order.HouseholdId && o.Id != order.Id && o.HandOnCode != null)
                .Select(o => o.HandOnCode).FirstOrDefaultAsync() ?? order.HandOnCode ?? RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("000000");
        await work.Save();
    }

    /// <summary>The code a member is shown and told: its drop's code, or for a captain order its own hand-on code (the captain code is the captain's, M-13.3).</summary>
    public static async Task<string> MemberCode(Work work, Order order) => order.Way == Data.Way.Captain && order.HandOnCode is { } own ? own : await CodeOf(work, order);

    /// <summary>8.5: the order leaves its drop; a drop left without orders in a code state closes.</summary>
    public static async Task LeaveDrop(Work work, Order order)
    {
        if (order.DropId is not { } id)
            return;
        (order.DropId, order.Drop) = (null, null);
        await work.Save();
        await CloseIfEmpty(work, id);
    }

    public static async Task CloseIfEmpty(Work work, int dropId)
    {
        var drop = await work.Db.Drops.SingleAsync(d => d.Id == dropId);
        if (drop.ClosedAt is null && !await work.Db.Orders.AnyAsync(o => o.DropId == dropId && (CodeStates.Contains(o.State) || o.State == OrderState.HandedOver)))
            drop.ClosedAt = work.Now;
        await work.Save();
    }

    /// <summary>The code of the order's drop.</summary>
    public static async Task<string> CodeOf(Work work, Order order) =>
        order.Drop?.Code ?? await work.Db.Drops.Where(d => d.Id == order.DropId).Select(d => d.Code).SingleOrDefaultAsync() ?? "";
}
