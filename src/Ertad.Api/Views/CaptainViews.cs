using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>Building captain (TECHNICAL.md 8.10, 14.6; M-13): the captain's page and the captain parts of other pages.</summary>
public static class CaptainViews
{
    /// <summary>G /captain (version 5.2): always an answer; `page` null with a sentence when the household is not captain and nothing is left with it.</summary>
    public static async Task<C.CaptainAnswer> Answer(View v) =>
        await Page(v) is { } page ? new C.CaptainAnswer(page, null)
        : new C.CaptainAnswer(null, await v.Db.Captains.AnyAsync(c => c.HouseholdId == v.Home!.Id)
            ? "You are not your building's captain now. Nothing is left with you to hand on or to answer for; orders go to each flat's own door."
            : "You are not your building's captain.");

    /// <summary>The captain page, or null unless the household is captain now, or has a drop of any of its captain rows (also an earlier role) still coming,
    /// with it, to hand on or to report on (M-13.1: drops already ordered stay with a captain who stopped, also after she starts again).</summary>
    public static async Task<C.CaptainPage?> Page(View v)
    {
        var home = v.Home!;
        var rows = await v.Db.Captains.AsNoTracking().Where(c => c.HouseholdId == home.Id).OrderByDescending(c => c.Id).ToListAsync();
        if (rows.Count == 0)
            return null;
        var captain = rows[0]; // the newest row: since, active, progress, free periods
        var rowIds = rows.Select(c => c.Id).ToList();
        var drops = await v.Db.Drops.AsNoTracking().Where(d => d.CaptainId != null && rowIds.Contains(d.CaptainId.Value)).OrderByDescending(d => d.DeliveryDay).ThenBy(d => d.Id).ToListAsync();
        var ids = drops.Select(d => d.Id).ToList();
        var orders = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).Include(o => o.Household).Include(o => o.SupplierOrder!.Supplier)
            .Where(o => o.DropId != null && ids.Contains(o.DropId.Value) && o.CaptainId != null && rowIds.Contains(o.CaptainId.Value)).ToListAsync();
        orders = [.. orders.OrderBy(o => Addresses.FlatOrder(o.Household.Flat)).ThenBy(o => o.Id)]; // flat 5 before flat 12, as the supplier's list
        var reports = await v.Db.Problems.AsNoTracking().Where(p => p.HouseholdId == home.Id && p.CaptainId != null && rowIds.Contains(p.CaptainId.Value)
                && p.Kind == ProblemKind.WasAtHome && p.DecidedBy != DecidedBy.Captain)
            .ToListAsync();
        var reported = reports.Select(p => p.OrderId).ToList();
        var list = new List<C.CaptainDrop>();
        foreach (var d in drops)
        {
            var mine = orders.Where(o => o.DropId == d.Id).ToList();
            var open = mine.Where(Open).ToList();
            var missed = mine.Where(o => o.CaptainMiss).ToList();
            var wasHome = missed.Count > 0 && missed.All(o => o.ReportUntil > v.Now && o.PayoutId is null) && !missed.Any(o => reported.Contains(o.Id)) ? missed.Min(o => o.ReportUntil) : null;
            if (open.Count == 0 && wasHome is null && d.DeliveryDay < v.Today.AddDays(-30))
                continue; // drops done more than 30 days ago
            if (mine.Count == 0)
                continue;
            var supplier = mine[0].SupplierOrder?.Supplier.Name ?? "";
            list.Add(new C.CaptainDrop(d.Id, supplier, d.DeliveryDay, Map.Window(d.DoorFrom, d.DoorTo), d.UsedAt is null && d.ClosedAt is null ? d.Code : null,
                wasHome, [.. mine.Select(o => new C.CaptainOrder(o.Id, $"flat {o.Household.Flat}", o.Group.Product.Name, o.Amount, o.Group.Product.Unit, o.State,
                    o.HandedOnAt is { } at ? o.HandOn == HandOn.Code ? $"by code at {at.ToOffset(Calendar.Offset):H:mm}" : "without code" : null,
                    o.State == OrderState.Confirmed && o.ConfirmedBy == ConfirmedBy.Captain && o.HandedOnAt is null ? o.HandOnUntil : null, OrderText(o),
                    v.Settings.IsDemo && o.State == OrderState.Confirmed && o.ConfirmedBy == ConfirmedBy.Captain && o.HandedOnAt is null ? o.HandOnCode : null))],
                DropText(v, d, supplier, mine, reports.Where(p => mine.Any(o => o.Id == p.OrderId)).ToList())));
        }
        // An ended role keeps the page while a drop is coming or missed once (Ordered, NobodyHome, HandedOver without the captain code), with the captain,
        // open for "I was at home", or reported and not yet decided.
        if (captain.EndedAt is not null && !orders.Any(Open) && list.All(d => d.WasHomeUntil is null)
            && !reports.Any(p => p.State is ProblemState.Open or ProblemState.PartOffered or ProblemState.Disputed))
            return null;
        var (neighbours, sum) = await CaptainFlow.Progress(v.Db, captain, captain.PeriodFrom);
        return new C.CaptainPage(CaptainFlow.Building(home), Calendar.Day(captain.StartedAt), captain.EndedAt is null,
            new C.CaptainProgress(neighbours, v.Rules.CaptainMinNeighbours, sum, v.Rules.CaptainMinOrders, CaptainFlow.ProgressText(neighbours, sum, v.Rules), await CaptainFlow.NotCounted(v.Db, captain)),
            captain.FreePeriods, list, CaptainFlow.Rule(v.Rules));
    }

    /// <summary>Still coming to the captain, or with her: what keeps an ended captain's page.</summary>
    private static bool Open(Order o) =>
        o.State is OrderState.Ordered or OrderState.NobodyHome or OrderState.HandedOver || o.State == OrderState.Confirmed && o.ConfirmedBy == ConfirmedBy.Captain && o.HandedOnAt is null;

    /// <summary>CaptainOrder.text: the flat's status as the captain reads it.</summary>
    private static string OrderText(Order o) =>
        o.CaptainMiss ? "Refunded by Ertad: not at home twice"
        : o.HandedOnAt is { } at ? o.HandOn == HandOn.Code ? $"Handed on by code at {at.ToOffset(Calendar.Offset):H:mm}" : "Handed on without code"
        : o.State == OrderState.Confirmed && o.ConfirmedBy == ConfirmedBy.Captain ? $"With you: hand on by {Texts.Time(o.HandOnUntil!.Value)}"
        : o.State == OrderState.NobodyHome ? $"Second try {Texts.Day(o.SecondTryDay!.Value)}"
        : o.State == OrderState.HandedOver ? "Handed to you without your captain code: give it to the flat"
        : o.State == OrderState.Ordered ? "Coming"
        : Texts.Cap(Texts.OrderStateName(o.State));

    /// <summary>CaptainDrop.text: what happened to the drop, and to the captain's "I was at home" (M-13.6).</summary>
    private static string DropText(View v, Drop d, string supplier, List<Order> orders, List<Problem> reports)
    {
        if (orders.Any(o => o.CaptainMiss))
        {
            const string missed = "Nobody was at home for both tries: your neighbours were refunded by Ertad.";
            if (reports.Count == 0)
                return $"{missed} It counts on your record.";
            var r = reports[0];
            return r.State switch
            {
                ProblemState.Open => $"{missed} You said you were at home. {supplier} answers by {Texts.Time(r.AnswerUntil, v.Now)}; without an answer it is accepted.",
                ProblemState.Disputed => $"{missed} You said you were at home. {supplier} disputes it; Ertad decides by {Texts.Time(r.DecideUntil!.Value, v.Now)}.",
                _ when reports.Sum(p => p.Refund ?? 0) > 0 => $"{missed} You said you were at home and it was accepted: it does not count on your record.",
                _ => $"{missed} You said you were at home, and it was refused: it counts on your record.",
            };
        }
        if (d.UsedAt is { } used)
            return $"Confirmed with your captain code at {used.ToOffset(Calendar.Offset):H:mm}.";
        if (orders.FirstOrDefault(o => o.State == OrderState.NobodyHome) is { } missedOnce)
            return $"Nobody was at home. {supplier} tries again on {Texts.Day(missedOnce.SecondTryDay!.Value)}{(d.DoorFrom is { } f ? ", " + Texts.Window(f, d.DoorTo!.Value) : "")}.";
        if (orders.All(o => o.IsEnded))
            return "Nothing left to receive.";
        return $"{supplier} brings it on {Texts.Day(d.DeliveryDay)}{(d.DoorFrom is { } from ? ", " + Texts.Window(from, d.DoorTo!.Value) : "")}. Check each flat's amount before you give your captain code.";
    }

    /// <summary>HouseholdPage.captain</summary>
    public static async Task<C.CaptainBox> Box(View v, Household home)
    {
        var active = await v.Db.Captains.AsNoTracking().Where(c => c.BuildingKey == home.BuildingKey && c.EndedAt == null).Select(c => new { c.Id, c.HouseholdId }).SingleOrDefaultAsync();
        var why = await CaptainFlow.WhyNot(v.Db, home, v.Now, v.Rules);
        return new C.CaptainBox(active?.HouseholdId == home.Id, active is null || home.Flat is null ? null : await CaptainFlow.NameOf(v.Db, active.Id), why is null,
            active?.HouseholdId == home.Id ? null : why?.Text);
    }

    /// <summary>HomePage.captain: the next captain drop with its captain code, or orders left to hand on.</summary>
    public static async Task<C.HomeCaptain?> Home(View v)
    {
        var rows = await v.Db.Captains.AsNoTracking().Where(c => c.HouseholdId == v.Home!.Id).OrderByDescending(c => c.Id).ToListAsync();
        if (rows.Count == 0)
            return null;
        var captain = rows[0];
        var rowIds = rows.Select(c => c.Id).ToList(); // drops of an earlier role stay with her too (M-13.1)
        var toHandOn = await v.Db.Orders.Where(o => o.CaptainId != null && rowIds.Contains(o.CaptainId.Value) && o.State == OrderState.Confirmed && o.ConfirmedBy == ConfirmedBy.Captain && o.HandedOnAt == null)
            .Select(o => new { o.HouseholdId, o.HandOnUntil }).ToListAsync();
        if (toHandOn.Count > 0)
            return new C.HomeCaptain($"{Texts.Count(toHandOn.Count, "order")} of {Texts.Count(toHandOn.Select(o => o.HouseholdId).Distinct().Count(), "flat")} to hand on, by {Texts.Time(toHandOn.Min(o => o.HandOnUntil!.Value), v.Now)}", "/captain");
        var coming = await v.Db.Drops.AsNoTracking().Where(d => d.CaptainId != null && rowIds.Contains(d.CaptainId.Value) && d.UsedAt == null && d.ClosedAt == null && d.DeliveryDay >= v.Today)
            .Select(d => new { d.Id, d.DeliveryDay, d.DoorFrom, d.DoorTo, d.Code, Supplier = v.Db.Suppliers.Where(s => s.Id == d.SupplierId).Select(s => s.Name).Single() }).ToListAsync();
        var comingIds = coming.Select(d => d.Id).ToList();
        var orders = await v.Db.Orders.Where(o => o.DropId != null && comingIds.Contains(o.DropId.Value) && o.State == OrderState.Ordered)
            .Select(o => new { DropId = o.DropId!.Value, o.HouseholdId, o.Amount, o.Group.Product.Unit }).ToListAsync();
        // The nearest day with an ordered drop; every drop of that day with its own captain code (version 5.2: two suppliers on one day are two drops).
        var day = coming.Where(d => orders.Any(o => o.DropId == d.Id)).OrderBy(d => d.DeliveryDay).Select(d => (DateOnly?)d.DeliveryDay).FirstOrDefault();
        if (day is null)
            return captain.EndedAt is null ? new C.HomeCaptain($"You are the captain of {CaptainFlow.Building(v.Home!)}. No captain drop is coming.", "/captain") : null;
        var drops = coming.Where(d => d.DeliveryDay == day && orders.Any(o => o.DropId == d.Id)).OrderBy(d => d.DoorFrom).ThenBy(d => d.Id).ToList();
        string Line(int dropId)
        {
            var mine = orders.Where(o => o.DropId == dropId).ToList();
            var units = mine.Select(o => o.Unit).Distinct().ToList();
            return $"{Texts.Count(mine.Select(o => o.HouseholdId).Distinct().Count(), "flat")}' orders" + (units.Count == 1 ? $", {Texts.Amount(mine.Sum(o => o.Amount), units[0])}" : "");
        }
        if (drops.Count == 1)
        {
            var next = drops[0];
            return new C.HomeCaptain($"{Texts.Cap(Texts.Day(next.DeliveryDay))}: {Line(next.Id)}"
                + (next.DoorFrom is { } f ? $", {Texts.Window(f, next.DoorTo!.Value)}" : "") + $". Your captain code: {Texts.Code(next.Code)}", "/captain");
        }
        return new C.HomeCaptain($"{Texts.Cap(Texts.Day(day.Value))}: {drops.Count} captain drops. "
            + string.Join(" ", drops.Select(d => $"{d.Supplier}: {Line(d.Id)}{(d.DoorFrom is { } f ? $", {Texts.Window(f, d.DoorTo!.Value)}" : "")}, captain code {Texts.Code(d.Code)}.")), "/captain");
    }

    /// <summary>OrderPage.captain for an order through a captain.</summary>
    public static async Task<C.OrderCaptain?> Order(View v, Order o)
    {
        if (o.CaptainId is not { } captainId || o.Way != Way.Captain)
            return null;
        var name = await CaptainFlow.NameOf(v.Db, captainId);
        var with = o.State == OrderState.Confirmed && o.ConfirmedBy == ConfirmedBy.Captain;
        // version 5.2: once the neighbour told us (a claim, or a card dispute decided from Ertad's balance), the order no longer asks for it
        var reported = o.HandOn == HandOn.NoCode && await v.Db.Problems.AnyAsync(p => p.OrderId == o.Id);
        var text = o.HandedOnAt is { } at ? o.HandOn == HandOn.Code ? $"Handed on by your code at {at.ToOffset(Calendar.Offset):H:mm}"
                : $"Handed on without code.{(o.ReportUntil > v.Now && !reported ? $" Not received? Tell us by {Texts.Time(o.ReportUntil!.Value)}." : "")}"
            : with ? $"With your captain since {o.ConfirmedAt!.Value.ToOffset(Calendar.Offset):H:mm}. Give your code by {Texts.Time(o.HandOnUntil!.Value)}."
            : o.CaptainMiss ? "Refunded by Ertad: your captain was not at home twice."
            : o.State == OrderState.NobodyHome ? $"Your captain was not at home. Second try {Texts.Day(o.SecondTryDay!.Value)}."
            : o.State == OrderState.HandedOver ? "The supplier says it left this with your captain without the captain code. Did you get it? \"I did not get it\" goes to the supplier, not your captain."
            : "Comes to your captain's door; collect it there with your code.";
        var own = o.State == OrderState.NobodyHome && o.SecondTryDay is { } second && v.Now < Calendar.StartOf(second) && o.SupplierOrder is { Bid.HasDoor: true };
        return new C.OrderCaptain(name, o.HandedOnAt is null && !o.IsEnded && o.State is OrderState.Ordered or OrderState.NobodyHome or OrderState.Confirmed ? o.HandOnCode : null, text, own);
    }

    /// <summary>GroupPage.ways and joinText (M-13.2, R-10). A service group (8.11) has only the visit and no captain sentence: captains do not hand on visits.</summary>
    public static async Task<(string? JoinText, List<C.WayChoice> Ways)> Ways(View v, Bid? bid, bool service = false)
    {
        if (v.Home is null)
            return (null, []);
        if (service)
            return (null, [new C.WayChoice(Way.Visit, "A visit at home")]);
        var captain = await CaptainFlow.For(v.Db, v.Home);
        var ways = bid is null ? [Way.Door, Way.Pickup, .. captain is null ? Array.Empty<Way>() : [Way.Captain]] : WishFlow.Ways(bid, captain is not null);
        return (ways.Contains(Way.Captain) ? CaptainFlow.JoinRule : null, [.. ways.Select(w => new C.WayChoice(w, w switch
        {
            Way.Door => "To my door",
            Way.Pickup => "Pick up",
            Way.Visit => "A visit at home",
            _ => $"Collect from your building's captain (flat {captain!.Household.Flat})",
        }))]);
    }
}
