using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>Services with visit windows (TECHNICAL.md 8.11, S-9, decision 2): groups per building or street, the windows of the bid, the window booked at yes,
/// the worker's name and the visit times. The states stay those of wishes and orders; this file holds the service parts they call.</summary>
public static class ServiceFlow
{
    public const int MaxWindows = 3, MaxVisits = 500, MaxWorkerName = 40;
    public const string AddressText = "Add your street, number and flat first.";

    /// <summary>The orders that take a visit of a window: Held, Ordered or later (8.11 room).</summary>
    private static readonly OrderState[] Booking = [OrderState.Held, OrderState.Ordered, OrderState.ReadyForPickup, OrderState.HandedOver, OrderState.NobodyHome,
        OrderState.Confirmed, OrderState.NotCollected, OrderState.PaidOut];
    public static bool Books(Order order) => Booking.Contains(order.State);

    // ---- Groups by building or street ----

    /// <summary>The household's key for a service product: its building (Building) or street (Street); null for goods and for a household without the fields.</summary>
    public static string? PlaceKey(Product product, Household household) => product.GroupsBy switch
    {
        GroupsBy.Building => household.BuildingKey,
        GroupsBy.Street => household.StreetKey,
        _ => null,
    };

    /// <summary>A service product needs the household's building or street key (409 addressNeeded).</summary>
    public static void NeedPlace(Product product, Household household)
    {
        if (product.GroupsBy != GroupsBy.Area && PlaceKey(product, household) is null)
            throw new DomainException(ErrorCode.AddressNeeded, AddressText);
    }

    /// <summary>"14 Vine Street" (building) or "Vine Street" (street): the place of a service group, from a household with that key; null for goods.
    /// Below the privacy minimum a building reads "a building on Vine Street" (G-18) when <paramref name="few"/>.</summary>
    public static Task<string?> PlaceName(AppDb db, Group group, bool few = false) =>
        group.PlaceKey is { } key ? PlaceName(db, group.Product.GroupsBy, key, few) : Task.FromResult<string?>(null);

    /// <summary>The place of a building or street key of a service product (also the forecast's rows, 15.2).</summary>
    public static async Task<string?> PlaceName(AppDb db, GroupsBy by, string key, bool few = false)
    {
        var building = by == GroupsBy.Building;
        var home = await db.Households.AsNoTracking().Where(h => building ? h.BuildingKey == key : h.StreetKey == key).OrderBy(h => h.Id)
            .Select(h => new { h.Street, h.HouseNumber }).FirstOrDefaultAsync();
        if (home?.Street is not { } street)
            return null;
        return !building ? street : few ? $"a building on {street}" : Addresses.BuildingName(street, home.HouseNumber!);
    }

    /// <summary>A product of a Service category: bids with visit windows, orders with Way Visit (8.11).</summary>
    public static async Task<bool> IsService(Work work, Product product) => (await work.CategoryOf(product.Category)).Kind == CategoryKind.Service;

    // ---- Windows ----

    /// <summary>"Sat 19 Dec, 10:00–14:00"</summary>
    public static string WindowText(BidWindow w) => $"{Texts.Day(w.Day)}, {w.From:HH\\:mm}–{w.To:HH\\:mm}";

    /// <summary>"Visit on Sat 19 Dec, 10:00–14:00" (the winner's windows, joined with "or").</summary>
    public static string VisitText(IEnumerable<BidWindow> windows) => $"Visit on {Texts.List([.. windows.Select(WindowText)], "or")}";

    /// <summary>A bid window as given, from a day offset of a price-list row.</summary>
    public static BidWindow FromRow(RowWindow w, DateOnly day) => new(day.AddDays(-w.DayOffset), w.From, w.To, w.Visits);

    /// <summary>S-9.1, 8.3: 1 to 3 windows, each WindowOk on one of the days offered, not overlapping on one day; a minimum of at most the visits together.
    /// Field errors as BidInput.windows says.</summary>
    /// <param name="dayError">A price-list row's sentence for a day offset that is not 0, 1 or 2.</param>
    public static void CheckWindows(Validation v, IReadOnlyList<BidWindow>? windows, IReadOnlyCollection<DateOnly> days, decimal? minimum, string path = "windows", string? dayError = null)
    {
        if (!v.Check(windows is { Count: >= 1 and <= MaxWindows }, path, "1 to 3 visit windows") || windows is null)
            return;
        var first = days.Count == 0 ? (DateOnly?)null : days.Min();
        var last = days.Count == 0 ? (DateOnly?)null : days.Max();
        foreach (var (w, i) in windows.Select((w, i) => (w, i)))
        {
            v.Check(days.Contains(w.Day), $"{path}[{i}].{(dayError is null ? "day" : "dayOffset")}",
                dayError ?? (first is null ? "No day is possible in this auction." : $"A day from {Texts.Day(first.Value)} to {Texts.Day(last!.Value)}"));
            v.Check(w.From < w.To && w.To - w.From <= TimeSpan.FromHours(4), $"{path}[{i}].to", "At most 4 hours");
            v.Check(w.Visits is >= 1 and <= MaxVisits, $"{path}[{i}].visits", $"1 to {MaxVisits} visits");
            v.Check(!windows.Take(i).Any(o => o.Day == w.Day && o.From < w.To && w.From < o.To), $"{path}[{i}].from", "Windows must not overlap");
        }
        var visits = windows.Sum(w => w.Visits);
        if (minimum is { } least)
            v.Check(least <= visits, "minimum", $"Your minimum can be at most {Texts.Amount(visits, Unit.Visit)}");
    }

    /// <summary>The visits booked per window of a group: orders Held, Ordered or later with that window_index.</summary>
    public static async Task<Dictionary<int, int>> Booked(AppDb db, int groupId) =>
        (await db.Orders.Where(o => o.GroupId == groupId && o.WindowIndex != null && Booking.Contains(o.State)).Select(o => new { o.Id, Index = o.WindowIndex!.Value }).ToListAsync())
        .GroupBy(o => o.Index).ToDictionary(g => g.Key, g => g.Count());

    /// <summary>Visits not booked in each window of the bid (with this order's own visit counted as free).</summary>
    public static async Task<List<(BidWindow Window, int Index, int Left)>> Room(AppDb db, Bid bid, int? ownOrderId = null)
    {
        var booked = await Booked(db, bid.GroupId);
        var own = ownOrderId is { } id ? await db.Orders.Where(o => o.Id == id && Booking.Contains(o.State)).Select(o => o.WindowIndex).SingleOrDefaultAsync() : null;
        return [.. (bid.Windows ?? []).Select((w, i) => (w, i, w.Visits - booked.GetValueOrDefault(i) + (own == i ? 1 : 0)))];
    }

    public static Contract.WindowChoice Choice(BidWindow w, int index, int left) => new(w.Day, w.From, w.To, w.Visits, index, Math.Max(0, left), WindowText(w));

    /// <summary>Every window of the bid as this household sees it: <c>left</c> counts its own booked visit (<paramref name="ownIndex"/>) as free,
    /// so its own window is never full to it; a window full for it has left 0 and is shown, not choosable (8.11).</summary>
    public static List<Contract.WindowChoice> Choices(IReadOnlyList<BidWindow> windows, Dictionary<int, int>? booked, int? ownIndex) =>
        [.. windows.Select((w, i) => Choice(w, i, w.Visits - (booked?.GetValueOrDefault(i) ?? 0) + (ownIndex == i ? 1 : 0)))];

    /// <summary>"This supplier can visit 12 homes. Your wish waits for the next group." (S-9.1)</summary>
    public static string FullText(Bid bid) => $"This supplier can visit {(bid.Windows ?? []).Sum(w => w.Visits)} homes. Your wish waits for the next group.";

    /// <summary>S-9.1 (version 5.2): once no window of the winner has room, every Asked row of the group ends as No, kept for the next group,
    /// with <see cref="FullText"/>; it has nothing to pay for (no dead Pay button). Called after the auction's end and after each paid visit.</summary>
    public static async Task CloseFull(Work work, Group group, Bid bid)
    {
        if (bid.Windows is null || (await Room(work.Db, bid)).Any(r => r.Left > 0))
            return;
        foreach (var wish in await work.Wishes(group, WishState.Asked))
            await WishFlow.Full(work, wish, group, bid);
    }

    /// <summary>409 windowFull, naming the windows with room.</summary>
    public static DomainException Full(IEnumerable<(BidWindow Window, int Index, int Left)> room)
    {
        var free = room.Where(r => r.Left > 0).Select(r => WindowText(r.Window)).ToList();
        return new DomainException(ErrorCode.WindowFull, free.Count == 0 ? "No visit time has room any more." : $"This visit time is full. Times with room: {Texts.List(free, "and")}.");
    }

    /// <summary>The window an order books: the one asked if it has room (windowFull else), or the first with room; null: none has room.</summary>
    public static async Task<int?> Pick(AppDb db, Bid bid, int? asked, int? ownOrderId = null)
    {
        var room = await Room(db, bid, ownOrderId);
        if (asked is { } index)
        {
            if (index < 0 || index >= room.Count)
                throw DomainException.Invalid("windowIndex", "Choose one of the visit times.");
            return room[index].Left > 0 ? index : throw Full(room);
        }
        return room.FirstOrDefault(r => r.Left > 0) is { Window: not null } first ? first.Index : null;
    }

    /// <summary>8.11 ChangeWindow: M, a service Yes until the deadline, another window of the winner with room. The order moves at once; no new approval.</summary>
    public static async Task ChangeWindow(Work work, Wish wish, int index)
    {
        var group = wish.Group;
        if (wish.State != WishState.Yes || group is not { State: GroupState.Answering } || work.Now >= group.AnswerUntil || group.WinningBid?.Windows is null)
            throw DomainException.NotNow("The visit time can be changed only after a yes, until the pay deadline.");
        var order = await WishFlow.OrderOf(work, wish);
        if (order is not { State: OrderState.Held })
            throw DomainException.NotNow("The visit time can be changed only while the money is held.");
        if (order.WindowIndex == index)
            return;
        var picked = await Pick(work.Db, group.WinningBid, index, order.Id);
        SetWindow(order, group.WinningBid, picked!.Value);
        wish.WindowIndex = picked;
        work.History($"visit moved to {WindowText(group.WinningBid.Windows[picked.Value])}", group: group.Id, household: wish.HouseholdId, order: order.Id);
        await work.Save();
    }

    /// <summary>Way Visit: the day and hours of the window (8.11).</summary>
    public static void SetWindow(Order order, Bid bid, int index)
    {
        var w = bid.Windows![index];
        (order.Way, order.WindowIndex, order.DeliveryDay, order.DoorFrom, order.DoorTo, order.PickupPointId) = (Way.Visit, index, w.Day, w.From, w.To, null);
    }

    // ---- Visit times (chapter 4, S-9.3) ----

    /// <summary>The day of the visit now: the second visit's day after "Nobody at home", else the window's day.</summary>
    public static DateOnly VisitDay(Order order) => order.SecondTryDay ?? order.DeliveryDay!.Value;
    public static DateTimeOffset VisitStart(Order order) => Calendar.At(VisitDay(order), order.DoorFrom!.Value);
    public static DateTimeOffset VisitEnd(Order order) => Calendar.At(VisitDay(order), order.DoorTo!.Value);

    /// <summary>Not before the window starts: "Arrived" is possible from the window's start (S-9.3).</summary>
    public static void CheckStarted(Work work, Order order)
    {
        if (work.Now < VisitStart(order))
            throw DomainException.NotNow($"The visit is possible from {Texts.Time(VisitStart(order))}.");
    }

    /// <summary>"Nobody at home" only inside the window of the visit (S-9.3).</summary>
    public static void CheckInside(Work work, Order order)
    {
        if (work.Now < VisitStart(order) || work.Now >= VisitEnd(order))
            throw DomainException.NotNow($"Nobody at home can be marked from {order.DoorFrom:HH\\:mm} to {order.DoorTo:HH\\:mm} on {Texts.Day(VisitDay(order))}.");
    }

    // ---- The worker (S-9.2) ----

    /// <summary>Due by 10:00 the day before the window (the supplier's Due while missing).</summary>
    public static DateTimeOffset WorkerDue(Order order) => Calendar.AddressFrom(order.DeliveryDay!.Value);

    /// <summary>NameWorker is possible now (DeliveryRow.can.nameWorker): a visit still to come of an accepted supplier order, before its window starts.</summary>
    public static bool CanNameWorker(Order order, SupplierOrder so, DateTimeOffset now) =>
        order is { Way: Way.Visit, State: OrderState.Ordered, NewWay: null } && so.State is SupplierOrderState.Accepted or SupplierOrderState.Delivering && now < VisitStart(order);

    /// <summary>S: the worker's first name for one visit; accepted and changed until the window starts. Only that household is told.</summary>
    public static async Task NameWorker(Work work, Order order, string firstName)
    {
        if (order.SupplierOrder is not { State: SupplierOrderState.Accepted or SupplierOrderState.Delivering } so || so.SupplierId != work.Actor.SupplierId)
            throw DomainException.NotFound();
        if (order.Way != Way.Visit || order.State != OrderState.Ordered || order.NewWay is not null)
            throw DomainException.NotNow("A worker can be named only for a visit still to come.");
        if (work.Now >= VisitStart(order))
            throw DomainException.NotNow($"The visit started at {Texts.Time(VisitStart(order))}; the worker can no longer be changed.");
        var name = Validation.Trim(firstName);
        Validation.Run(v => v.Check(name is { Length: >= 1 and <= MaxWorkerName }, "firstName", "Type the worker's first name."));
        if (order.WorkerName == name)
            return;
        order.WorkerName = name;
        work.History($"worker named: {name}", group: order.GroupId, household: order.HouseholdId, order: order.Id, supplier: so.SupplierId);
        await work.Member(order.HouseholdId, NotificationKind.WorkerNamed, order.DeliveryDay, $"{order.Group.Product.Name}: who comes", n => $"{n} visits: who comes",
            WorkerText(name!, so.Supplier.Name, order), $"/orders/{order.Id}");
        await work.Save();
    }

    /// <summary>"Giorgi from Warm Home Service comes Sat 19 Dec, 10:00–14:00."</summary>
    public static string WorkerText(string worker, string supplier, Order order) =>
        $"{worker} from {supplier} comes {Texts.Day(VisitDay(order))}, {order.DoorFrom:HH\\:mm}–{order.DoorTo:HH\\:mm}.";
}
