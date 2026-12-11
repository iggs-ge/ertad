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
        .Include(o => o.SupplierOrder!.Supplier).Include(o => o.SupplierOrder!.Bid).Include(o => o.Wish).Include(o => o.Drop).Where(o => o.HouseholdId == v.Home!.Id && (v.OrdersOf == null || o.PayerId == v.OrdersOf));

    public static async Task<C.OrderLists> Lists(View v)
    {
        var orders = await Own(v).Where(o => ComingStates.Contains(o.State) || PastStates.Contains(o.State)).ToListAsync();
        await MarkPassed(v, orders);
        var coming = orders.Where(o => ComingStates.Contains(o.State) || WithCaptain(o)).ToList();
        var inDrop = coming.Where(o => InDrop(o)).ToList();
        return new C.OrderLists(Drops(v, inDrop),
            [.. coming.Except(inDrop).OrderBy(o => o.DeliveryDay).ThenBy(o => o.Id).Select(o => Card(v, o))],
            Months(v, [.. orders.Where(o => PastStates.Contains(o.State) && !WithCaptain(o))]));
    }

    /// <summary>Past orders by month of delivery, newest first, each with its count and what was paid less refunds ("November 2026: 12 orders, 96.40").</summary>
    public static List<C.OrderMonth> Months(View v, List<Order> past) =>
        [.. past.OrderByDescending(o => o.DeliveryDay ?? o.Group.Day).ThenByDescending(o => o.Id).GroupBy(o => ((o.DeliveryDay ?? o.Group.Day).Year, (o.DeliveryDay ?? o.Group.Day).Month))
            .Select(m => new C.OrderMonth(new DateOnly(m.Key.Year, m.Key.Month, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture), m.Count(),
                m.Sum(o => o.Total - o.Refunded), [.. m.Select(o => Card(v, o))]))];

    /// <summary>In an open drop of its present supplier, not passed on and not waiting for "Keep it" (M-8.1).</summary>
    /// <summary>Confirmed by the captain code, not yet handed on: still coming for the neighbour (8.10).</summary>
    private static bool WithCaptain(Order o) => o.State == OrderState.Confirmed && o.ConfirmedBy == ConfirmedBy.Captain && o.HandedOnAt is null;

    private static bool InDrop(Order o) => WithCaptain(o) && o.Drop is not null || o.Drop is { ClosedAt: null } && PassedUntil(o) is null && o.NewWay is null && Accepted(o) && !NoDeliveryAfterTakeover(o);

    /// <summary>Home: the next 3 drops, without the orders in collect and decide; a drop with nothing left is left out.</summary>
    public static async Task<List<C.DropCard>> HomeDrops(View v, HashSet<int> skip)
    {
        var orders = await Own(v).Where(o => (ComingStates.Contains(o.State) || o.State == OrderState.Confirmed && o.ConfirmedBy == ConfirmedBy.Captain && o.HandedOnAt == null) && o.DropId != null).ToListAsync();
        await MarkPassed(v, orders);
        return [.. Drops(v, [.. orders.Where(o => InDrop(o) && !skip.Contains(o.Id))]).Take(3)];
    }

    /// <summary>One card per drop, nearest first (decision 9).</summary>
    public static List<C.DropCard> Drops(View v, List<Order> orders) =>
        [.. orders.GroupBy(o => o.DropId!.Value).Select(g => DropCard(v, g.OrderBy(o => o.Id).ToList())).OrderBy(c => c.Day).ThenBy(c => c.Delivery.Window?.From).ThenBy(c => c.Id)];

    private static C.DropCard DropCard(View v, List<Order> orders)
    {
        var first = orders[0];
        var drop = first.Drop!;
        var rules = first.Group.Rules ?? v.Rules;
        var delivery = Delivery(v, first, rules)!;
        var total = orders.Sum(o => o.Total - o.Refunded);
        // A captain drop: the neighbour's own code for the captain (M-13.3), until handed on.
        var code = first.CaptainId is not null && first.Way == Way.Captain ? orders.Where(o => o.HandedOnAt is null).Select(o => o.HandOnCode).FirstOrDefault()
            : drop.UsedAt is null && orders.Any(o => OrderFlow.CodeStates.Contains(o.State)) ? drop.Code : null;
        var supplier = first.SupplierOrder!.Supplier.Name;
        var when = drop.Way == Way.Visit && drop.DoorFrom is { } vf && drop.DoorTo is { } vt ? $"visit on {Texts.Visit(delivery.Day, vf, vt)}" // 8.11
            : drop.Way == Way.Door && drop.DoorFrom is { } f && drop.DoorTo is { } t ? $"{Texts.Day(delivery.Day)}, {Texts.Window(f, t)}" : Texts.Day(delivery.Day);
        var names = Texts.List(orders.Select(o => o.Group.Product.Name.ToLowerInvariant()));
        // Ready for pickup: where and until when, as on Home on the last day (R-7: after it nothing is refunded).
        if (drop.Way == Way.Pickup && first.PickupPoint is { } point && orders.Any(o => o.State == OrderState.ReadyForPickup))
        {
            when = $"ready at {point.Name}, collect by {CollectBy(v, drop.DeliveryDay, rules, point).By} (hours: {point.Hours})";
        }
        // Who and when only: each order stands under it as its own line (product, amount), so the sentence does not name them again.
        // The code is its own field, a chip (M-2.1), never in the sentence.
        var text = $"{supplier}, {when}";
        if (orders.All(WithCaptain))
            text = $"With your captain, collect by {Texts.Time(orders.Min(o => o.HandOnUntil!.Value), v.Now)}";
        return new C.DropCard(drop.Id, supplier, delivery.Day, delivery, [.. orders.Select(o => new C.DropOrder(o.Id, Map.Product(v, o.Group.Product), o.Amount))], total, code,
            code is not null && first.CaptainId is not null ? "Give your captain this code" : code is not null && first.Way == Way.Visit ? Texts.CodeForWorker : null, text,
            Event(v, first, rules, $"{supplier}: {names}"));
    }

    /// <summary>The last collect day as Home, Orders and the order say it: "today, Mon 7 Dec, 20:00" on the last day (R-7: after it nothing is refunded).</summary>
    private static (string By, bool Today) CollectBy(View v, DateOnly deliveryDay, Rules rules, PickupPoint point)
    {
        var last = Calendar.LastCollectDay(deliveryDay, rules, point.OpenDays);
        var today = last == Calendar.Day(v.Now);
        return ($"{(today ? "today, " : "")}{Texts.Day(last)}{(point.Closes is { } closes ? ", " + closes.ToString("HH:mm") : "")}", today);
    }

    /// <summary>The status of a pickup order that is ready: the same last day as the Orders card, and on that day what is lost after it.</summary>
    private static string ReadyText(View v, Order o, Rules rules)
    {
        if (o.PickupPoint is not { } point)
            return $"Ready for pickup. Collect by {Texts.CollectBy(Calendar.CollectUntil(o.DeliveryDay!.Value, rules, null))}, in the opening hours of the point.";
        var (by, today) = CollectBy(v, o.DeliveryDay!.Value, rules, point);
        return $"Ready for pickup. Collect by {by}{(point.Closes is null ? ", in the opening hours of the point" : "")}.{(today ? " After that the money is not returned." : "")}";
    }

    /// <summary>M-11: door: the window; pickup: from the delivery day to CollectUntil. Never another household.</summary>
    public static C.CalendarEvent Event(View v, Order o, Rules rules, string note)
    {
        var day = o.State == OrderState.NobodyHome && o.SecondTryDay is { } second ? second : o.DeliveryDay!.Value; // after "Nobody at home": the second try
        var demo = v.Settings.IsDemo ? " Ertad (made-up demo data)." : "";
        if (o.Way is Way.Door or Way.Captain or Way.Visit)
            return new C.CalendarEvent($"Ertad {(o.Way == Way.Visit ? "visit" : "delivery")}: {o.Group.Product.Name}", Calendar.At(day, o.DoorFrom ?? new TimeOnly(9, 0)), Calendar.At(day, o.DoorTo ?? new TimeOnly(20, 0)), null,
                note + (o.Way == Way.Visit ? ". " + Texts.CodeBeforeWork.TrimEnd('.') : "") + "." + demo);
        var p = o.PickupPoint;
        return new C.CalendarEvent($"Ertad pickup: {o.Group.Product.Name}", Calendar.At(day, p?.Opens ?? new TimeOnly(9, 0)), Calendar.CollectUntil(day, rules, p?.OpenDays),
            p is null ? null : $"{p.Name}, {p.Address}", note + "." + demo);
    }

    /// <summary>
    /// M-2.1 on Home: orders whose deadline passes against the household when it does nothing: a new way not kept is refunded and the order lost,
    /// a handover not answered counts as received. A cancel after a takeover is a right, not a duty: the order page offers it, Home does not ask.
    /// </summary>
    public static async Task<List<C.DecideLine>> Decide(View v)
    {
        var orders = await Own(v).Where(o => (o.State == OrderState.Ordered && o.NewWay != null && o.CancelUntil > v.Now) || o.State == OrderState.HandedOver).ToListAsync();
        await MarkPassed(v, orders);
        var lines = new List<C.DecideLine>();
        foreach (var o in orders)
        {
            var name = o.Group.Product.Name;
            var rules = o.Group.Rules ?? v.Rules;
            if (o.State == OrderState.HandedOver && ClaimOpen(o))
                continue; // "I did not get it" or "No one came" reported: nothing to decide until it is answered
            if (o.State == OrderState.HandedOver)
                lines.Add(new(o.Id, C.DecideKind.GotIt, $"{name}: {Status(v, o).Text}", o.HandedOverAt!.Value.AddHours(rules.ConfirmWithoutCodeHours)));
            else if (o.NewWay is not null && o.SupplierOrder is { State: SupplierOrderState.Accepted })
                lines.Add(new(o.Id, C.DecideKind.Keep, $"{name}: {Status(v, o).Text}", o.CancelUntil!.Value));
        }
        return [.. lines.OrderBy(x => x.Until).ThenBy(x => x.OrderId)];
    }

    private static bool Accepted(Order o) => o.SupplierOrder is { State: SupplierOrderState.Accepted or SupplierOrderState.Delivering or SupplierOrderState.Done };

    public static C.Delivery? Delivery(View v, Order o, Rules rules)
    {
        // After "Nobody at home" the coming delivery is the second try (also when it moved to the household's own door, M-13.6).
        if ((o.State == OrderState.NobodyHome && o.SecondTryDay is { } second ? second : o.DeliveryDay) is not { } day)
            return null;
        var point = Map.Point(o.PickupPoint);
        var collect = o.Way == Way.Pickup ? Calendar.CollectUntil(day, rules, o.PickupPoint?.OpenDays) : (DateTimeOffset?)null;
        // The same words as the Ready status (ReadyText), so the two lines on the order page never differ.
        var collectBy = collect is not { } until ? null
            : o.PickupPoint is { } p ? CollectBy(v, day, rules, p).By + (p.Closes is null ? ", in the opening hours" : "")
            : $"{Texts.CollectBy(until)}, in the opening hours";
        return new C.Delivery(o.Way, day, Map.Window(o.DoorFrom, o.DoorTo), point, collect,
            Texts.WayText(o.Way, day, o.DoorFrom, o.DoorTo, point is null ? null : $"{point.Name}, {point.Address}"), collectBy);
    }

    /// <summary>While its supplier order is passed on (8.4): until when other suppliers are asked. Loaded with the order.</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Order, object> Passed = [];

    /// <summary>Handed over orders with an "I did not get it" or "No one came" still open or disputed: no "Yes, I got it" and no Decide line meanwhile.</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Order, object> Claimed = [];

    /// <summary>Loads what the status of these orders needs beyond the order: passed on (8.4) and an open claim that nothing came.</summary>
    public static async Task MarkPassed(View v, IReadOnlyCollection<Order> orders)
    {
        foreach (var o in orders.Where(o => o.SupplierOrder is { State: SupplierOrderState.WaitingToAccept }))
            if (await SupplierOrderFlow.AskingUntil(v.Db, o.SupplierOrder!, o.Group.Rules ?? v.Rules) is { } until)
                Passed.AddOrUpdate(o, until);
        // R-10: a neighbour's "I did not get it" after a captain's hand-on without code is decided at once on the captain's record; the order stays Confirmed.
        var viaCaptain = orders.Where(o => o.CaptainId != null && o.State is OrderState.Confirmed or OrderState.PaidOut).Select(o => o.Id).ToList();
        if (viaCaptain.Count > 0)
        {
            var notGot = (await v.Db.Problems.Where(p => viaCaptain.Contains(p.OrderId) && p.CaptainClaim && p.Kind == ProblemKind.DidNotGet).Select(p => p.OrderId).ToListAsync()).ToHashSet();
            foreach (var o in orders.Where(o => notGot.Contains(o.Id)))
                NotGotFromCaptain.AddOrUpdate(o, true);
        }
        var handed = orders.Where(o => o.State == OrderState.HandedOver).Select(o => o.Id).ToList();
        if (handed.Count == 0)
            return;
        var claimed = (await v.Db.Problems.Where(p => handed.Contains(p.OrderId) && OrderFlow.NothingDelivered.Contains(p.Kind)
            && (p.State == ProblemState.Open || p.State == ProblemState.PartOffered || p.State == ProblemState.Disputed)).Select(p => p.OrderId).ToListAsync()).ToHashSet();
        foreach (var o in orders.Where(o => claimed.Contains(o.Id)))
            Claimed.AddOrUpdate(o, true);
    }

    /// <summary>Orders through a captain with a captain claim "I did not get it" (R-10): never "Received.".</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Order, object> NotGotFromCaptain = [];

    /// <summary>Marked by <see cref="MarkPassed"/>.</summary>
    private static bool ClaimOpen(Order o) => Claimed.TryGetValue(o, out _);

    private static DateTimeOffset? PassedUntil(Order o) => Passed.TryGetValue(o, out var until) ? (DateTimeOffset)until : null;

    /// <summary>8.9: money on the payer's card reads so on the household's screens. `withDay: false` (version 5.2): the order page of a door
    /// delivery, whose Delivery section says the day and window, so "Ordered." does not say them again.</summary>
    public static C.Status Status(View v, Order o, bool withDay = true)
    {
        var status = StatusOf(v, o, withDay);
        return v.PayerName(o.PayerId) is { } payer ? status with { Text = Texts.OnPayerCard(status.Text, payer) } : status;
    }

    private static C.Status StatusOf(View v, Order o, bool withDay = true)
    {
        var supplier = o.SupplierOrder?.Supplier.Name ?? "the supplier";
        var rules = o.Group.Rules ?? v.Rules;
        if (o.CaptainMiss)
            return new(Tone.Neutral, "Refunded by Ertad: your captain was not at home twice.");
        if (WithCaptain(o))
            return new(Tone.Good, $"With your captain. Collect it with your code by {Texts.Time(o.HandOnUntil!.Value)}.");
        if (o.State == OrderState.Ordered && PassedUntil(o) is { } asking)
            return new(Tone.Warn, Texts.PassedOn(supplier, asking));
        if (o.State == OrderState.Ordered && o.NewWay is { } newWay && o.SupplierOrder is { } taker)
            return new(Tone.Warn, $"{(o.Way == Way.Captain ? "Your captain's role ended." : Texts.OnlyWay(taker.Supplier.Name, newWay))} Keep it until {Texts.Time(o.CancelUntil!.Value)}, or {Texts.Money(o.Kept)} comes back to your card.");
        return o.State switch
        {
            OrderState.Held => new(Tone.Neutral, $"{Texts.Price(o.Total)} held on your test card, not taken."),
            OrderState.Released => new(Tone.Neutral, "Nothing is held."),
            OrderState.Ordered when !Accepted(o) => new(Tone.Neutral,
                $"Paid {Texts.Price(o.Total)}. Waiting for {supplier} to confirm{(o.SupplierOrder?.AcceptUntil is { } until ? $" by {Texts.Time(until)}" : "")}."),
            OrderState.Ordered => new(Tone.Good, $"Ordered. {Texts.Price(o.Total)} paid.{(withDay ? $" {Texts.Brings(supplier, o, o.PickupPoint)}." : "")}"),
            OrderState.ReadyForPickup => new(Tone.Warn, ReadyText(v, o, rules)),
            OrderState.NobodyHome when o.Way == Way.Visit => new(Tone.Warn, $"Nobody was at home. The second visit is {Texts.Visit(o.SecondTryDay!.Value, o.DoorFrom!.Value, o.DoorTo!.Value)}."),
            OrderState.NobodyHome => new(Tone.Warn, $"Nobody was at home. {supplier} tries again on {Texts.Day(o.SecondTryDay!.Value)}."),
            OrderState.HandedOver when ClaimOpen(o) => new(Tone.Warn, o.Way == Way.Visit
                ? "You reported that no one came. The visit does not count as done while your report is open."
                : "You reported that you did not get it. It does not count as received while your report is open."),
            OrderState.HandedOver when o.Way == Way.Visit => new(Tone.Warn,
                $"{supplier} says the worker came. Did the worker come? Without an answer it counts as done on {Texts.Time(o.HandedOverAt!.Value.AddHours(rules.ConfirmWithoutCodeHours))}."),
            OrderState.HandedOver => new(Tone.Warn,
                $"{supplier} says it handed this over. Did you get it? Without an answer it counts as received on {Texts.Time(o.HandedOverAt!.Value.AddHours(rules.ConfirmWithoutCodeHours))}."),
            OrderState.Confirmed or OrderState.PaidOut when o.Way == Way.Visit => new(Tone.Good, (o.Late ? "Done, late" : "Done") // a visit is done, not received
                + (o.Disputed > 0 ? $". {TakenBack(o)}" : o.Refunded > 0 ? $", with a refund of {Texts.Price(o.Refunded)}." : ".")),
            OrderState.Confirmed or OrderState.PaidOut when NotGotFromCaptain.TryGetValue(o, out _) => new(Tone.Warn,
                "You said you did not get it from your captain. It counts on your captain's record; Ertad cannot refund it."),
            OrderState.Confirmed or OrderState.PaidOut => new(Tone.Good, o.Disputed > 0 ? $"Received. {TakenBack(o)}"
                : o.Refunded > 0 ? $"Received, with a refund of {Texts.Price(o.Refunded)}." : "Received."),
            OrderState.NotCollected => new(Tone.Warn, o.PaidOutAt is not null || o.ReportUntil is null ? Texts.NotCollectedPaidOut(o.Way) : Texts.NotCollected(o.Way, o.ReportUntil.Value)),
            _ => new(Tone.Neutral, o.Disputed > 0 ? TakenBack(o) : o.Refunded >= o.Total ? $"Refunded in full: {Texts.Price(o.Refunded)}." : $"Refunded: {Texts.Price(o.Refunded)} of {Texts.Price(o.Total)}."),
        };
    }

    /// <summary>A card dispute took held money back before payout (6.6): "Your bank took back 1.00 ₾. 1.67 ₾ refunded."</summary>
    private static string TakenBack(Order o) =>
        $"Your bank took back {Texts.Price(o.Disputed)}.{(o.Refunded > 0 ? $" {Texts.Price(o.Refunded)} refunded." : "")}";

    public static C.OrderCard Card(View v, Order o) => new(o.Id, Map.Product(v, o.Group.Product), o.Group.Price is null ? null : o.SupplierOrder?.Supplier.Name ?? o.Group.WinningBid?.Supplier.Name,
        // No old day, way or point while it is passed on (8.4) or waits for "Keep it" of a new way, and none after a takeover refunded it: that delivery did not happen.
        o.CaptainMiss ? OrderState.Refunded : o.State, Status(v, o), PassedUntil(o) is null && o.NewWay is null && !NoDeliveryAfterTakeover(o) ? Delivery(v, o, o.Group.Rules ?? v.Rules) : null, o.Total,
        o.Refunded + o.ErtadRefunded); // a captain miss: refunded by Ertad, not from the supplier's held money

    /// <summary>The way of the order is not one of its present supplier (a new way not kept), or a cancel after a takeover refunded it before any handover.</summary>
    private static bool NoDeliveryAfterTakeover(Order o) => o.SupplierOrder is { } so
        && ((o.Way == Way.Pickup ? o.PickupPoint is { } p && p.SupplierId != so.SupplierId : o.Way == Way.Visit ? so.Bid.Windows is null : !so.Bid.HasDoor)
            || o.State == OrderState.Refunded && o.CancelUntil is not null && o.HandedOverAt is null && o.ReadyAt is null && o.NobodyHomeAt is null);

    public static async Task<C.OrderPage> Page(View v, int id)
    {
        var o = await Own(v).Include(x => x.Group.WinningBid!.Supplier).Include(x => x.SupplierOrder!.Bid.PickupPoint).Include(x => x.Household)
            .SingleOrDefaultAsync(x => x.Id == id) ?? throw DomainException.NotFound();
        await MarkPassed(v, [o]);
        var rules = o.Group.Rules ?? v.Rules;
        var card = Card(v, o);
        var shop = Map.ShopPrice(o.Group.ShopPrice, o.Group.ShopSource, o.Group.ShopSeenOn);
        var refunds = await v.Db.Payments.Where(p => p.OrderId == o.Id && p.Kind == PaymentKind.Refund && p.RetryOf == null).OrderBy(p => p.Id).ToListAsync();
        var problems = await v.Db.Problems.AsNoTracking().Where(p => p.OrderId == o.Id).OrderBy(p => p.Id).ToListAsync();
        // Shown: the household's own problems; not the captain's "I was at home" on it, nor the row by which a captain miss counts on the captain (8.10).
        var shown = problems.Where(p => p.HouseholdId == o.HouseholdId && !(p.DecidedBy == DecidedBy.Captain && p.Kind == ProblemKind.WasAtHome)).ToList();
        var captain = await CaptainViews.Order(v, o);
        var most = ProblemFlow.Most(o, refunds.Where(r => r.Reason == RefundReason.ShortHandover).Sum(r => r.Quantity ?? 0), problems);
        var canReport = ProblemFlow.CanReport(o, v.Now) && most > 0 && !await v.Db.CardDisputes.AnyAsync(d => d.OrderId == o.Id && d.State == DisputeState.Open);
        var canCancel = o.State == OrderState.Ordered && o.CancelUntil > v.Now;
        var rateUntil = o.RateFrom?.AddDays(rules.RateDays);
        var accepted = Accepted(o) && o.SupplierOrder!.SupplierId == o.SupplierOrder.Supplier.Id && o.NewWay is null;
        var n = await ProblemFlow.ClaimRecord(v.Db, o.HouseholdId, v.Now, rules);
        var ruleTexts = new Dictionary<int, string>();
        foreach (var p in problems.Where(p => p.State == ProblemState.Disputed))
        {
            p.Order = o; // not tracked: only read by the rule
            ruleTexts[p.Id] = await ProblemFlow.RuleDecides(v.Db, p, v.Now, rules, household: true);
        }
        var disputes = await v.Db.CardDisputes.AsNoTracking().Where(d => d.OrderId == o.Id).OrderBy(d => d.Id).ToListAsync();
        var dispute = disputes.LastOrDefault();
        var left = o.Drop is { NextDropId: { } next } ? await v.Db.Drops.AsNoTracking().Where(d => d.Id == next && d.ClosedAt == null && d.UsedAt == null).FirstOrDefaultAsync() : null;
        var leftProducts = left is null ? [] : await v.Db.Orders.Where(x => x.DropId == left.Id && OrderFlow.CodeStates.Contains(x.State)).Select(x => x.Group.Product.Name).ToListAsync();
        var confirmed = o.ConfirmedBy == ConfirmedBy.Code && o.DropId is { } dropId
            ? await v.Db.Orders.Where(x => x.DropId == dropId && x.ConfirmedBy == ConfirmedBy.Code && x.ConfirmedAt == o.ConfirmedAt)
                .OrderBy(x => x.Id != o.Id).ThenBy(x => x.Group.Product.Name)
                .Select(x => new { x.Group.Product.Name, x.Group.Product.Unit, x.Delivered }).ToListAsync() : null;
        var states = new List<RefundState>();
        foreach (var r in refunds)
            states.Add(r.State == PaymentState.Succeeded || await v.Db.Payments.AnyAsync(p => p.Key.StartsWith(r.Key + "#") && p.State == PaymentState.Succeeded) ? RefundState.Done
                : r.NextTryAt is not null ? RefundState.OnItsWay : RefundState.Delayed);
        C.KeepOffer? keep = null;
        if (o.State == OrderState.Ordered && o.NewWay is { } way && o.CancelUntil > v.Now && o.SupplierOrder is { State: SupplierOrderState.Accepted } so)
        {
            var needs = new List<C.KeepNeed>();
            if (way == Way.Door && o.Household.Address is null)
                needs.Add(C.KeepNeed.Address);
            if (way == Way.Door && o.Household.Phone is null)
                needs.Add(C.KeepNeed.Phone);
            keep = new C.KeepOffer(way, Texts.Keep(way, so.Bid, so.Bid.PickupPoint), o.CancelUntil.Value, needs, o.Kept);
        }
        // R-9, R-10: a captain-drop dispute decided for the household was paid by Ertad, not from the supplier's money.
        var paidByErtad = disputes.Where(d => d.FromErtad && d.State == DisputeState.ForHousehold).Sum(d => d.Amount);
        var status = paidByErtad > 0 && card.State is OrderState.Confirmed or OrderState.PaidOut
            ? new C.Status(Tone.Good, $"{(WithCaptain(o) ? "With your captain." : "Received.")} Your bank took back {Texts.Price(paidByErtad)}: Ertad paid it, not the supplier.")
            : o.Way == Way.Door && card.Delivery is not null ? Status(v, o, withDay: false) : card.Status;
        return new C.OrderPage(card.Id, card.Product, card.SupplierName, card.State, status, card.Delivery, card.Total, card.Refunded, o.Group.Code, o.Amount, o.Price,
            Map.Compare(shop, o.Price, o.Amount - o.RefundedQuantity),
            accepted && o.CaptainId is null && OrderFlow.CodeStates.Contains(o.State) && o.Drop is { UsedAt: null, ClosedAt: null } ? o.Drop.Code : null, o.DropId,
            left is null || leftProducts.Count == 0 ? null : new C.LeftCode(left.Code, leftProducts),
            confirmed is null ? null : $"Confirmed by your code at {o.ConfirmedAt!.Value.ToOffset(Calendar.Offset):HH:mm}: {string.Join(", ", confirmed.Select(x => $"{x.Name.ToLowerInvariant()} {Texts.Amount(x.Delivered ?? 0, x.Unit)}"))}",
            accepted && OrderFlow.CodeStates.Contains(o.State) && o.DeliveryDay is not null ? Event(v, o, rules, o.Group.Product.Name) : null,
            accepted && !o.IsEnded ? o.SupplierOrder!.Supplier.Phone : null, o.SupplierOrder?.SupplierId,
            [.. refunds.Zip(states).Select(x => new C.RefundRow(x.First.CreatedAt, x.First.Amount, x.First.Quantity ?? 0, x.First.Reason ?? RefundReason.Problem, x.Second, Texts.OnPayerCard(RefundText(x.First, x.Second, v.Settings), v.PayerName(o.PayerId))))],
            keep,
            [.. shown.Select(p => new C.ProblemRow(p.Id, p.Kind, p.Quantity, p.Text, p.State,
                // 8.9: the refund of a payer's order goes back to the payer's card, and its steps say so.
                [.. Steps(p, o.Group.Product.Unit, refunds.Zip(states).Where(x => x.First.ProblemId == p.Id).Select(x => (RefundState?)x.Second).FirstOrDefault(), ruleTexts.GetValueOrDefault(p.Id))
                    .Select(s => Texts.OnPayerCard(s, v.PayerName(o.PayerId)))], p.Refund,
                p.State == ProblemState.PartOffered && p.PartQuantity is { } part && p.PartUntil is { } until
                    ? new C.PartOffer(part, Math.Min(Money.Line(o.Price, part), o.Kept), until, Texts.PartOffer(o.Group.Product, part, Math.Min(Money.Line(o.Price, part), o.Kept), until), v.Now < until)
                    : null,
                null /* the rule's decision is the last of the steps already */, ProblemFlow.AcceptedByTime(p)))],
            o.State == OrderState.HandedOver && !ClaimOpen(o), canReport, canReport ? ProblemFlow.Kinds(o) : [], most, o.State == OrderState.HandedOver ? null : o.ReportUntil,
            Texts.ClaimRuleHousehold(rules, n), dispute is null ? null : new C.DisputeView(dispute.State, dispute.FromErtad ? DisputeFlow.ErtadPaid(dispute.Amount) : Texts.DisputeText(dispute.State, dispute.Amount, v.PayerName(dispute.PayerId), dispute.Shifted)),
            canCancel, canCancel ? o.CancelUntil : null, canCancel ? o.Total - o.Refunded : null,
            o.SupplierOrder is not null && o.Stars is null && rateUntil > v.Now, rateUntil, o.Stars, o.RatingText,
            disputes.Where(d => d.State != DisputeState.ForSupplier).Sum(d => d.Amount), // what the bank took back, before or after payout (6.6)
            captain, o.ConfirmedBy == ConfirmedBy.Captain && captain is not null
                ? new C.CaptainClaimInfo(canReport ? [.. ProblemFlow.Kinds(o).Where(k => k is ProblemKind.DidNotGet or ProblemKind.Missing)] : [],
                    $"Your captain {captain.Name} confirmed this at {o.ConfirmedAt!.Value.ToOffset(Calendar.Offset):H:mm} with the captain code, after checking your amount. "
                    + "\"I did not get it\" or \"missing\" now counts on your captain's record, not the supplier's; Ertad cannot refund it. Damaged, wrong or bad goods go to the supplier as usual.")
                : null,
            v.PayerName(o.PayerId) is { } payer ? $"Paid by {payer}" : null,
            // M-8, version 5.1: the problem form says where money back goes; on a payer's order its card (PRODUCT 7.1).
            $"Money back goes to {(v.PayerName(o.PayerId) is { } to ? $"{to}'s card" : "your test card")}.",
            BusinessFlow.StatementOf(o, o.Household, o.Group.Product.Name, o.Group.Product.Unit, o.SupplierOrder?.Supplier.Name ?? o.Group.WinningBid?.Supplier.Name), // M-14
            await Visit(v, o));
    }

    /// <summary>A service order (8.11): its window, the worker once named, and what to have ready.</summary>
    private static async Task<C.OrderVisit?> Visit(View v, Order o)
    {
        if (o.Way != Way.Visit || o.DoorFrom is not { } from || o.DoorTo is not { } to || (o.SupplierOrder?.Bid ?? o.Group.WinningBid) is not { Windows: { } windows } bid)
            return null;
        var index = o.WindowIndex is { } i && i < windows.Count ? i : 0;
        var booked = await ServiceFlow.Booked(v.Db, o.GroupId);
        var day = ServiceFlow.VisitDay(o);
        var window = ServiceFlow.Choices(windows, booked, ServiceFlow.Books(o) ? index : null)[index] with { Day = day, From = from, To = to, Text = Texts.Visit(day, from, to) };
        var supplier = o.SupplierOrder?.Supplier.Name ?? bid.Supplier?.Name ?? "The supplier";
        var text = o.State is OrderState.Ordered or OrderState.NobodyHome
            ? (o.WorkerName is { } worker ? ServiceFlow.WorkerText(worker, supplier, o)
                : $"{supplier} comes {window.Text}.{(o.State == OrderState.Ordered && v.Now < ServiceFlow.VisitStart(o) ? " You see the worker's first name here the day before." : "")}") + " " + Texts.CodeBeforeWork
            : $"Visit on {window.Text}.{(o.WorkerName is { } done ? $" Worker: {done}." : "")}"; // after the visit the worker is history, not someone who comes
        return new C.OrderVisit(window, o.WorkerName, text);
    }

    /// <summary>6.3: done, on its way, delayed. The web shows the reason (<c>reason</c>) before it.</summary>
    private static string RefundText(Payment r, RefundState state, Settings settings) => state switch
    {
        RefundState.Done => $"{Texts.RefundDone(r.Amount)}.",
        RefundState.OnItsWay => $"{Texts.RefundOnItsWay(r.Amount)}.",
        _ => Texts.RefundDelayed(r.Amount, settings),
    };

    /// <summary>The refund of a problem reads as its refund line does (decision 10).</summary>
    private static List<string> Steps(Problem p, Unit unit, RefundState? refund, string? rule)
    {
        var money = refund is null or RefundState.Done ? Texts.RefundDone(p.Refund ?? 0) : Texts.RefundOnItsWay(p.Refund ?? 0);
        // A captain claim (R-10): decided at once, never the supplier's, never refunded.
        if (p.DecidedBy == DecidedBy.Captain && p.Text == DisputeFlow.CaptainDisputeText && p.AdminReason is { } paid)
            return [paid]; // a captain-drop card dispute the bank decided for the household: Ertad paid it
        if (p.DecidedBy == DecidedBy.Captain)
            return [$"You reported {Texts.Amount(p.Quantity, unit)}. This is a claim about your captain.", p.AdminReason ?? "It counts on your captain's record; Ertad cannot refund it."];
        var steps = new List<string> { $"You reported {Texts.Amount(p.Quantity, unit)}. The supplier answers by {Texts.Time(p.AnswerUntil)}." };
        if (p.State == ProblemState.Accepted)
            steps.Add(ProblemFlow.AcceptedByTime(p) ? $"No answer from the supplier by then: {money}." : $"Accepted. {Texts.Cap(money)}.");
        if (p.PartQuantity is { } part)
            steps.Add($"The supplier offered a refund for {Texts.Amount(part, unit)}{(p.State == ProblemState.PartOffered ? $", until {Texts.Time(p.PartUntil!.Value)}" : p.State == ProblemState.Accepted ? ", and it was accepted" : ", and you declined it")}.");
        if (p.SupplierReason is { } reason)
            steps.Add($"The supplier disputes it: \"{reason}\"{(".!?".Contains(reason.TrimEnd().LastOrDefault()) ? "" : ".")}{(rule is null ? "" : " " + rule)}");
        if (p.State == ProblemState.Disputed && p.SupplierReason is null)
            steps.Add(rule ?? $"It is decided by {Texts.Time(p.DecideUntil!.Value)}.");
        if (p.State == ProblemState.Decided)
            steps.Add(p.DecidedBy is DecidedBy.ClaimRecord or DecidedBy.SupplierRecord ? $"{p.AdminReason}{(p.Refund > 0 ? $" {Texts.Cap(money)}." : "")}"
                : p.DecidedBy == DecidedBy.CardDispute ? "Ended by your card dispute."
                : p.DecidedQuantity is null ? $"Ertad refused it: {p.AdminReason}"
                : $"Ertad decided: {money}. {p.AdminReason}");
        return steps;
    }
}
