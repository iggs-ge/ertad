using Calendar = Ertad.Domain.Calendar;
using CultureInfo = System.Globalization.CultureInfo;
using ISOWeek = System.Globalization.ISOWeek;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>Building captains (TECHNICAL.md 8.10, product M-13, R-10): a neighbour is its building's one handover point. The supplier delivers the building's
/// "Collect from my captain" orders to the captain's door with one captain code; the captain hands each order on with the neighbour's own code.
/// The captain code closes the supplier's part, so what goes wrong after it counts on the captain, never on the supplier or Ertad's refunds.</summary>
public static class CaptainFlow
{
    public const int PeriodDays = 30;

    // ---- Who ----

    /// <summary>The captain a household can collect from (M-13.2): a household with a flat in a building that has an active captain other than itself.</summary>
    public static async Task<Captain?> For(AppDb db, Household household) =>
        household.BuildingKey is { } key && household.Flat is not null
            ? await db.Captains.Include(c => c.Household).SingleOrDefaultAsync(c => c.BuildingKey == key && c.EndedAt == null && c.HouseholdId != household.Id)
            : null;

    public static Task<Captain?> Active(AppDb db, int householdId) =>
        db.Captains.Include(c => c.Household).SingleOrDefaultAsync(c => c.HouseholdId == householdId && c.EndedAt == null);

    /// <summary>"Eka, flat 3": the first name of the captain household's first person and its flat. Shown to its neighbours and the supplier, never more (8.10).</summary>
    public static async Task<string> NameOf(AppDb db, int captainId)
    {
        var row = await db.Captains.Where(c => c.Id == captainId)
            .Select(c => new { c.Household.Flat, Person = c.Household.Members.OrderBy(m => m.Id).Select(m => m.Name).FirstOrDefault(), c.Household.Name }).SingleAsync();
        return Name(row.Person ?? row.Name, row.Flat);
    }

    public static string Name(string person, string? flat) => $"{person.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]}{(flat is null ? "" : $", flat {flat}")}";

    /// <summary>"14 Vine Street"</summary>
    public static string Building(Household h) => h.Street is { } street ? Addresses.BuildingName(street, h.HouseNumber!) : h.Address ?? "your building";

    /// <summary>The 90-day rule (M-13.5): a household may start again only when no captain claim of its roles is left in its claim record. Null: it may.</summary>
    public static async Task<DateTimeOffset?> StartsAgainAt(AppDb db, int householdId, DateTimeOffset now, Rules r)
    {
        var since = now.AddDays(-r.RecordDays);
        var last = await db.Problems.Where(p => p.CaptainClaim && p.DecidedAt >= since && db.Captains.Any(c => c.Id == p.CaptainId && c.HouseholdId == householdId))
            .MaxAsync(p => p.DecidedAt);
        return last?.AddDays(r.RecordDays);
    }

    /// <summary>AdminHousehold.captainText (version 5.2): "Captain of 14 Vine Street since Mon 19 Oct." or "Captain of 14 Vine Street until Wed 23 Dec: ended by rule,
    /// 2 captain drops missed twice. Captain claims in 90 days: 2; can start again on Tue 23 Mar." Null: never captain.</summary>
    public static async Task<string?> AdminText(AppDb db, Household h, DateTimeOffset now, Rules r)
    {
        var last = await db.Captains.AsNoTracking().Where(c => c.HouseholdId == h.Id).OrderByDescending(c => c.Id).FirstOrDefaultAsync();
        if (last is null)
            return null;
        var since = now.AddDays(-r.RecordDays);
        var claims = await db.Problems.CountAsync(p => p.CaptainClaim && p.DecidedAt >= since && db.Captains.Any(c => c.Id == p.CaptainId && c.HouseholdId == h.Id));
        var again = await StartsAgainAt(db, h.Id, now, r);
        var role = last.EndedAt is not { } ended ? $"Captain of {Building(h)} since {Texts.Day(Calendar.Day(last.StartedAt))}."
            : $"Captain of {Building(h)} until {Texts.Day(Calendar.Day(ended))}: " + last.EndReason switch
            {
                CaptainEnd.Stopped => "stopped.",
                CaptainEnd.Claims => "ended by rule, neighbours of 2 flats said they did not get what the captain code confirmed.",
                CaptainEnd.NoCodes => "ended by rule, 2 captain drops without a neighbour's code.",
                _ => "ended by rule, 2 captain drops missed twice.",
            };
        return role + $" Captain claims in {r.RecordDays} days: {claims}" + (last.EndedAt is not null && again is { } at ? $"; can start again on {Texts.Day(Calendar.Day(at))}." : ".");
    }

    /// <summary>Why a household cannot start now (CaptainBox.why), or null.</summary>
    public static async Task<(ErrorCode Code, string Text)?> WhyNot(AppDb db, Household h, DateTimeOffset now, Rules r)
    {
        if (h.Kind != HouseholdKind.Home)
            return (ErrorCode.NotPossibleNow, "A business cannot be a building captain.");
        if (h.BuildingKey is null || h.Flat is null)
            return (ErrorCode.AddressNeeded, "Add your street, number and flat first.");
        if (await db.Captains.Where(c => c.BuildingKey == h.BuildingKey && c.EndedAt == null).Select(c => new { c.Id, c.HouseholdId }).SingleOrDefaultAsync() is { } taken)
            return taken.HouseholdId == h.Id ? (ErrorCode.NotPossibleNow, "You are your building's captain already.")
                : (ErrorCode.CaptainTaken, $"{await NameOf(db, taken.Id)} is the captain of {Building(h)}.");
        if (await StartsAgainAt(db, h.Id, now, r) is { } again)
            return (ErrorCode.NotPossibleNow, $"You can start again on {Texts.Day(Calendar.Day(again))}, when your last captain claim is {r.RecordDays} days old.");
        return null;
    }

    // ---- The role ----

    /// <summary>M: → captain (M-13.1).</summary>
    public static async Task<Captain> Start(Work work, Household household)
    {
        if (await WhyNot(work.Db, household, work.Now, work.Rules) is { } why)
            throw new DomainException(why.Code, why.Text);
        var captain = new Captain
        {
            HouseholdId = household.Id, Household = household, AreaId = household.AreaId, BuildingKey = household.BuildingKey!, StartedAt = work.Now, PeriodFrom = work.Now,
        };
        work.Db.Add(captain);
        if (household.Prefers == Way.Captain)
            household.Prefers = Way.Door;
        work.History($"became the captain of {Building(household)}", household: household.Id);
        await work.Save();
        return captain;
    }

    /// <summary>M: → ended (Stopped). Drops already ordered stay with the captain.</summary>
    public static async Task Stop(Work work, Household household)
    {
        var captain = await Active(work.Db, household.Id) ?? throw DomainException.NotNow("You are not your building's captain.");
        (captain.EndedAt, captain.EndReason) = (work.Now, CaptainEnd.Stopped);
        work.History("stopped being captain", household: household.Id);
        await work.Save();
        await Fallback(work, captain, ordered: false);
    }

    /// <summary>T: the role ends by rule (M-13.5).</summary>
    public static async Task End(Work work, Captain captain, CaptainEnd reason)
    {
        if (captain.EndedAt is not null)
            return;
        (captain.EndedAt, captain.EndReason) = (work.Now, reason);
        var rules = work.Rules;
        var why = reason switch
        {
            CaptainEnd.Claims => $"neighbours from 2 different flats said within {rules.RecordDays} days that they did not get what your captain code confirmed",
            CaptainEnd.NoCodes => "in 2 captain drops no neighbour's order was handed on with its code",
            _ => "you were not at home twice for 2 captain drops",
        };
        work.History($"captain role ended: {reason}", household: captain.HouseholdId);
        // M-13.5: only a captain claim in the record holds a new start back (a NoCodes end has none; Claims and Misses do): say the day, or that it may start now.
        var again = await StartsAgainAt(work.Db, captain.HouseholdId, work.Now, rules) is { } at
            ? $" You can start again on {Texts.Day(Calendar.Day(at))}, when your last captain claim is {rules.RecordDays} days old."
            : " You can start again at any time; the count of drops without codes then starts from 0.";
        await work.Member(captain.HouseholdId, NotificationKind.CaptainEnded, null, "Your captain role ended", $"Your captain role ended, because {why}. "
            + "Your neighbours' coming orders go to their own doors. Free Plus you earned stays." + again, "/household");
        await work.Save();
        await Fallback(work, captain, ordered: true);
    }

    /// <summary>The role ended (8.10): neighbours prefer their own door; held orders move to the door; with <paramref name="ordered"/> their ordered orders in a
    /// captain drop not yet handed over wait for "Keep it" until the cancel time, else are refunded in full (P-14, no missed mark).</summary>
    private static async Task Fallback(Work work, Captain captain, bool ordered)
    {
        var name = await NameOf(work.Db, captain.Id);
        var lines = new Dictionary<int, List<string>>();
        void Line(int household, string text)
        {
            if (!lines.TryGetValue(household, out var list))
                lines[household] = list = [];
            list.Add(text);
        }
        var neighbours = await work.Db.Households.Where(h => h.BuildingKey == captain.BuildingKey && h.Id != captain.HouseholdId && h.ClosedAt == null).ToListAsync();
        foreach (var h in neighbours.Where(h => h.Prefers == Way.Captain))
        {
            h.Prefers = Way.Door;
            Line(h.Id, h.Address is null || h.Phone is null ? "Add your address and phone for door delivery." : "");
        }
        var ids = neighbours.Select(h => h.Id).ToList();
        // Held orders (still answering): the door in the same window, or asked again for address and phone.
        foreach (var order in await work.Db.Orders.Include(o => o.Wish).Include(o => o.Household).Include(o => o.Group.Product).Include(o => o.Group.WinningBid)
                     .Where(o => ids.Contains(o.HouseholdId) && o.State == OrderState.Held && o.Way == Way.Captain).ToListAsync())
        {
            var bid = order.Group.WinningBid!;
            if (order.Household.Address is not null && order.Household.Phone is not null)
            {
                OrderFlow.SetWay(order, bid, Way.Door);
                order.Wish.Way = Way.Door;
                Line(order.HouseholdId, $"Your order of {order.Group.Product.Name.ToLowerInvariant()} for {Texts.Day(bid.DeliveryDay)} comes to your door{(bid.DoorFrom is { } f ? ", " + Texts.Window(f, bid.DoorTo!.Value) : "")}.");
            }
            else
            {
                await OrderFlow.Release(work, order);
                (order.Wish.State, order.Wish.Way, order.Wish.AskedReason) = (WishState.Asked, null, "Add your address and phone for door delivery");
                Line(order.HouseholdId, $"{order.Group.Product.Name}: add your address and phone for door delivery, then pay again by {Texts.Time(order.Group.AnswerUntil!.Value)}.");
            }
        }
        foreach (var wish in await work.Db.Wishes.Where(w => ids.Contains(w.HouseholdId) && w.State == WishState.Asked && w.Way == Way.Captain).ToListAsync())
            wish.Way = null;
        if (ordered)
            foreach (var order in await work.Db.Orders.Include(o => o.Group.Product).Include(o => o.Group.Area).Include(o => o.SupplierOrder!.Bid.PickupPoint)
                         .Where(o => o.CaptainId == captain.Id && o.State == OrderState.Ordered && o.NewWay == null && o.Drop!.UsedAt == null).ToListAsync())
            {
                var bid = order.SupplierOrder!.Bid;
                await OrderFlow.LeaveDrop(work, order);
                order.NewWay = bid.HasDoor ? Way.Door : Way.Pickup;
                order.CancelUntil = Calendar.AnswerAfterTakeover(work.Now, work.RulesOf(order.Group).CancelAfterTakeoverHours, order.DeliveryDay!.Value);
                Line(order.HouseholdId, await PayerFlow.OnCard(work, order, $"{order.Group.Product.Name}: your captain's role ended. {Texts.Keep(order.NewWay.Value, bid, bid.PickupPoint)}, or cancel for a full refund. "
                    + $"Tap it by {Texts.Time(order.CancelUntil.Value)}. Without it, {Texts.Money(order.Kept)} comes back to your card."));
            }
        await work.Save();
        foreach (var (household, list) in lines)
            await work.Member(household, NotificationKind.CaptainEnded, null, "Your building's captain changed",
                $"{name.Split(',')[0]} is no longer your building's captain. {string.Join(" ", list.Where(l => l != "").Distinct())}".TrimEnd(), "/orders");
        await work.Save();
    }

    /// <summary>T after each captain claim, hand-on by time and captain miss (M-13.5): Misses, then Claims, then NoCodes.</summary>
    /// <remarks>Version 5.2: an event of a drop of an earlier role counts on the role active when it happens (<see cref="CountsOn"/>), so stopping and
    /// starting again does not wipe what the drops still on their way do.</remarks>
    public static async Task CheckRole(Work work, int captainId)
    {
        if (await CountsOn(work.Db, captainId) is not { } captain)
            return;
        var since = work.Now.AddDays(-work.Rules.RecordDays);
        var claims = await Claims(work.Db, captain);
        if (await claims.CountAsync(p => p.DecidedBy == DecidedBy.Captain && p.Kind == ProblemKind.WasAtHome) >= 2)
            await End(work, captain, CaptainEnd.Misses);
        else if (await claims.Where(p => p.DecidedAt >= since).Select(p => p.HouseholdId).Distinct().CountAsync() >= 2)
            await End(work, captain, CaptainEnd.Claims);
        else if (await NoCodeDrops(work.Db, captain) >= 2)
            await End(work, captain, CaptainEnd.NoCodes);
    }

    /// <summary>The role a captain event of a drop of <paramref name="captainId"/> counts on (version 5.2): that role while it is active, else the household's
    /// role active now (she stopped and started again while the drop was on its way); null when she is not captain now.</summary>
    private static async Task<Captain?> CountsOn(AppDb db, int captainId)
    {
        var own = await db.Captains.SingleAsync(c => c.Id == captainId);
        return own.EndedAt is null ? own : await db.Captains.SingleOrDefaultAsync(c => c.HouseholdId == own.HouseholdId && c.EndedAt == null);
    }

    /// <summary>The captain claims that count on <paramref name="role"/>: its own, and those of the household's earlier roles decided since it started.</summary>
    private static async Task<IQueryable<Problem>> Claims(AppDb db, Captain role)
    {
        var rows = await db.Captains.Where(c => c.HouseholdId == role.HouseholdId).Select(c => (int?)c.Id).ToListAsync();
        return db.Problems.Where(p => p.CaptainClaim && rows.Contains(p.CaptainId) && (p.CaptainId == role.Id || p.DecidedAt >= role.StartedAt));
    }

    // ---- Captain drops ----

    /// <summary>From OrderFlow.Handover with the captain code: the captain is told per flat, each neighbour "With your captain" with its own code (M-13.3).</summary>
    public static async Task HandedToCaptain(Work work, Drop drop, List<Order> orders, string supplierName, string newCode)
    {
        var flats = await work.Db.Households.Where(h => orders.Select(o => o.HouseholdId).Contains(h.Id)).ToDictionaryAsync(h => h.Id, h => h.Flat);
        var at = work.Now.ToOffset(Calendar.Offset).ToString("H:mm", CultureInfo.InvariantCulture);
        var until = orders.Max(o => o.HandOnUntil!.Value);
        var products = string.Join("; ", orders.GroupBy(o => o.HouseholdId).OrderBy(g => Addresses.FlatOrder(flats[g.Key])).Select(g => $"flat {flats[g.Key]}: "
            + string.Join(", ", g.Select(o => $"{o.Group.Product.Name.ToLowerInvariant()} {Texts.Amount(o.Delivered!.Value, o.Group.Product.Unit)}"))));
        await work.Member(drop.HouseholdId, NotificationKind.CodeUsed, null, "Your captain code was used", n => "Your captain code was used",
            $"{supplierName} confirmed with your captain code at {at}: {products}. Hand each on with your neighbour's code by {Texts.Time(until)}.{newCode}", "/captain");
        var name = await NameOf(work.Db, drop.CaptainId!.Value);
        foreach (var g in orders.GroupBy(o => o.HouseholdId))
            await work.Member(g.Key, NotificationKind.WithCaptain, null, "With your captain", n => "With your captain",
                $"{Texts.List(g.Select(o => o.Group.Product.Name))}: {supplierName} handed it to {name} at {at}. Give your code {Texts.Code(g.First().HandOnCode!)} when you collect, by {Texts.Time(g.Max(o => o.HandOnUntil!.Value))}.",
                $"/orders/{g.First().Id}");
        await work.Save();
    }

    /// <summary>M of the captain household (also after its role ended): Confirmed (Captain) stays, hand_on Code, with the neighbour's own code.
    /// A wrong code is a result, so that its count is kept; 5 wrong per order, then no more tries.</summary>
    public static async Task<HandoverResult> HandOn(Work work, Household captainHome, int orderId, string code)
    {
        var order = await OrderFlow.Load(work, orderId);
        if (order.CaptainId is not { } captainId || !await work.Db.Captains.AnyAsync(c => c.Id == captainId && c.HouseholdId == captainHome.Id))
            throw DomainException.NotFound();
        if (order.State != OrderState.Confirmed || order.ConfirmedBy != ConfirmedBy.Captain || order.HandedOnAt is not null)
            throw DomainException.NotNow(order.HandedOnAt is { } at ? $"This was handed on at {at.ToOffset(Calendar.Offset):H:mm}." : "This order is not with you now.");
        if (work.Now >= order.HandOnUntil)
            throw DomainException.NotNow($"The time to hand on ended at {Texts.Time(order.HandOnUntil!.Value)}.");
        if (order.HandOnWrongCodes >= OrderFlow.MaxWrongCodes)
            return HandoverResult.TooManyTries;
        if (code.Replace(" ", "") != order.HandOnCode)
        {
            order.HandOnWrongCodes++;
            await work.Save();
            return HandoverResult.WrongCode;
        }
        await HandedOn(work, order, Data.HandOn.Code);
        return HandoverResult.Done;
    }

    /// <summary>T at hand_on_until: handed on without code, confirmed by itself; then CheckRole.</summary>
    public static async Task HandOnByTime(Work work, Order order)
    {
        if (order.State != OrderState.Confirmed || order.ConfirmedBy != ConfirmedBy.Captain || order.HandedOnAt is not null || work.Now < order.HandOnUntil)
            return;
        await HandedOn(work, order, Data.HandOn.NoCode);
        // The captain is told when the drop now has no neighbour's code at all (M-13.5: 2 such drops end the role).
        var captainId = order.CaptainId!.Value;
        if (!await work.Db.Orders.AnyAsync(o => o.DropId == order.DropId && o.ConfirmedBy == ConfirmedBy.Captain && (o.HandedOnAt == null || o.HandOn == Data.HandOn.Code)))
        {
            // The whole drop, never one flat: every order of it lapsed (5.1 findings). Once the role has ended (an earlier drop of the same moment, or a stop)
            // no count is sent: "3 of 2" would read as a new end.
            var drop = await work.Db.Drops.Where(d => d.Id == order.DropId).Select(d => new { d.DeliveryDay, d.SupplierId }).SingleAsync();
            var supplier = await work.Db.Suppliers.Where(s => s.Id == drop.SupplierId).Select(s => s.Name).SingleAsync();
            var inDrop = await work.Db.Orders.Where(o => o.DropId == order.DropId && o.ConfirmedBy == ConfirmedBy.Captain)
                .Select(o => new { o.Household.Flat, Product = o.Group.Product.Name }).ToListAsync();
            var flats = inDrop.Select(o => o.Flat ?? "").Distinct().OrderBy(Addresses.FlatOrder).ToList();
            var role = await CountsOn(work.Db, captainId);
            var ended = role is null;
            var drops = role is null ? 0 : await NoCodeDrops(work.Db, role);
            await TellCaptain(work, captainId, "A captain drop without codes",
                $"Your {supplier} drop of {Texts.Day(drop.DeliveryDay)} ({(flats.Count == 1 ? "flat" : "flats")} {string.Join(", ", flats)}; "
                + $"{string.Join(", ", inDrop.Select(o => o.Product.ToLowerInvariant()).Distinct())}): the hand-on time ended and no neighbour of this drop gave a code."
                + (ended ? "" : $" It counts on your record: {drops} of 2 drops without codes{(drops >= 2 ? ", so your captain role ends" : "")}."));
        }
        await CheckRole(work, captainId);
    }

    /// <summary>Drops in which no neighbour gave a code that count on <paramref name="role"/>: its own, and those of earlier roles that lapsed since it started.</summary>
    private static async Task<int> NoCodeDrops(AppDb db, Captain role)
    {
        var rows = await db.Captains.Where(c => c.HouseholdId == role.HouseholdId).Select(c => (int?)c.Id).ToListAsync();
        return await db.Drops.CountAsync(d => rows.Contains(d.CaptainId) && d.UsedAt != null
            && (d.CaptainId == role.Id || db.Orders.Any(o => o.DropId == d.Id && o.HandedOnAt >= role.StartedAt))
            && db.Orders.Any(o => o.DropId == d.Id && o.ConfirmedBy == ConfirmedBy.Captain)
            && !db.Orders.Any(o => o.DropId == d.Id && o.ConfirmedBy == ConfirmedBy.Captain && o.HandOn != Data.HandOn.NoCode));
    }

    /// <summary>A neighbour's captain claim or a drop without codes counts on the captain's record: the captain reads it at once (flat, product, amount only).</summary>
    public static async Task TellCaptain(Work work, int captainId, string title, string line)
    {
        var home = await work.Db.Captains.Where(c => c.Id == captainId).Select(c => c.HouseholdId).SingleAsync();
        await work.Member(home, NotificationKind.CaptainRecord, null, title, n => $"{n} notes on your captain record", line, "/captain");
        await work.Save();
    }

    /// <summary>After a neighbour's captain claim: the captain reads what was claimed and how many flats claimed in the last 90 days.</summary>
    public static async Task TellClaim(Work work, Order order, string what)
    {
        var captainId = order.CaptainId!.Value;
        var since = work.Now.AddDays(-work.Rules.RecordDays);
        var role = await CountsOn(work.Db, captainId);
        var ended = role is null;
        var flats = role is null ? await work.Db.Problems.Where(p => p.CaptainId == captainId && p.CaptainClaim && p.DecidedAt >= since).Select(p => p.HouseholdId).Distinct().CountAsync()
            : await (await Claims(work.Db, role)).Where(p => p.DecidedAt >= since).Select(p => p.HouseholdId).Distinct().CountAsync();
        var flat = await work.Db.Households.Where(h => h.Id == order.HouseholdId).Select(h => h.Flat).SingleAsync();
        await TellCaptain(work, captainId, "A neighbour's claim counts on your record",
            $"Flat {flat}, {order.Group.Product.Name.ToLowerInvariant()}: {what} after your captain code. It counts on your record"
            + (ended ? $" ({Texts.Count(flats, "flat")} in {work.Rules.RecordDays} days)." // the role ended already: no "so it ends" again
                : $": {Texts.Count(flats, "flat")} in {work.Rules.RecordDays} days{(flats >= 2 ? ", so your captain role ends" : "; claims from 2 flats end the role")}."));
    }

    /// <summary>T: the hand-on window ended while Ertad was off (9): it gets back the time off, and the captain is told once.</summary>
    public static async Task HandOnAgain(Work work, Order order, TimeSpan off)
    {
        if (order.State != OrderState.Confirmed || order.ConfirmedBy != ConfirmedBy.Captain || order.HandedOnAt is not null)
            return;
        order.HandOnUntil = order.HandOnUntil!.Value + off;
        work.History("hand-on time moved: Ertad was off", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        var flat = await work.Db.Households.Where(h => h.Id == order.HouseholdId).Select(h => h.Flat).SingleAsync();
        var captainHome = await work.Db.Captains.Where(c => c.Id == order.CaptainId).Select(c => c.HouseholdId).SingleAsync();
        if (off >= TimeSpan.FromHours(1))
            await work.Member(captainHome, NotificationKind.HandOnAgain, null, "Ertad was off", n => "Ertad was off",
                $"Ertad was off. Hand on flat {flat} by {Texts.Time(order.HandOnUntil.Value)}.", "/captain");
        await work.Save();
    }

    private static async Task HandedOn(Work work, Order order, Data.HandOn how)
    {
        var rules = work.RulesOf(order.Group);
        (order.HandedOnAt, order.HandOn, order.RateFrom) = (work.Now, how, work.Now);
        order.ReportUntil = Calendar.In(work.Now, rules.ReportHours);
        work.History(how == Data.HandOn.Code ? "handed on by the neighbour's code" : "handed on without code", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        var name = order.Group.Product.Name;
        await work.Member(order.HouseholdId, NotificationKind.HandedOn, null, $"{name}: handed on", n => $"{n} orders handed on",
            how == Data.HandOn.Code ? $"{name}: handed on by your code at {work.Now.ToOffset(Calendar.Offset):H:mm}."
                : $"{name}: handed on without code. Not received? Tell us by {Texts.Time(order.ReportUntil.Value)}.", $"/orders/{order.Id}");
        await work.Save();
    }

    /// <summary>S marks "Nobody at home" on a captain drop (M-13.6): the first try marks every order of the drop and tells each neighbour; the second try ends
    /// the orders still in it as captain misses, refunded by Ertad.</summary>
    public static async Task NobodyHome(Work work, Order marked)
    {
        var drop = marked.Drop!;
        var orders = await work.Db.Orders.Where(o => o.DropId == drop.Id && (o.State == OrderState.Ordered || o.State == OrderState.NobodyHome) && o.NewWay == null)
            .OrderBy(o => o.Id).Select(o => o.Id).ToListAsync();
        var supplier = marked.SupplierOrder!.Supplier;
        if (marked.State == OrderState.Ordered)
        {
            OrderFlow.CheckDay(work, marked);
            OrderFlow.CheckLimit(work, marked);
            var second = work.Today == marked.DeliveryDay ? marked.DeliveryDay!.Value.AddDays(1) : work.Today.AddDays(1);
            var window = marked.DoorFrom is { } f ? $", {Texts.Window(f, marked.DoorTo!.Value)}" : "";
            foreach (var id in orders)
            {
                var order = await OrderFlow.Load(work, id);
                if (order.State != OrderState.Ordered)
                    continue;
                order.Late |= work.Now >= Calendar.EndOf(order.DeliveryDay!.Value);
                (order.State, order.NobodyHomeAt, order.SecondTryDay) = (OrderState.NobodyHome, work.Now, second);
                work.History("nobody at home at the captain's", group: order.GroupId, household: order.HouseholdId, order: order.Id);
                await work.Member(order.HouseholdId, NotificationKind.CaptainNotHome, null, $"{order.Group.Product.Name}: your captain was not at home", n => $"{n} orders: your captain was not at home",
                    $"{order.Group.Product.Name}: your captain was not at home. Second try {Texts.Day(second)}{window}. Want it at your own door instead? Choose it on the order before {Texts.Day(second)}.",
                    $"/orders/{order.Id}");
            }
            await work.Member(drop.HouseholdId, NotificationKind.NobodyHome, null, "Your captain drop: nobody was at home", n => "Your captain drops: nobody was at home",
                $"{supplier.Name} came with your neighbours' orders and nobody was at home. They try again on {Texts.Day(second)}{window}. Call {supplier.Phone} to agree a time. "
                + "If nobody is at home again, your neighbours get their money back and it counts on your record.", "/captain");
            await work.Save();
            return;
        }
        if (marked.State != OrderState.NobodyHome)
            throw DomainException.NotNow($"This order is {Texts.OrderStateName(marked.State)} already.");
        if (work.Now < Calendar.StartOf(marked.SecondTryDay!.Value) || work.Now >= Calendar.EndOf(marked.SecondTryDay.Value))
            throw DomainException.NotNow($"The second try is on {Texts.Day(marked.SecondTryDay.Value)}.");
        Order? first = null;
        foreach (var id in orders)
        {
            var order = await OrderFlow.Load(work, id);
            if (order.State != OrderState.NobodyHome)
                continue;
            await Miss(work, order);
            first ??= order;
        }
        if (first is not null)
        {
            // The drop counts once as a captain claim and once for Misses (M-13.6); WasHome can drop it again.
            work.Db.Add(new Problem
            {
                OrderId = first.Id, HouseholdId = first.HouseholdId, Kind = ProblemKind.WasAtHome, Quantity = first.Amount, Text = "The captain was not at home twice.",
                State = ProblemState.Decided, AnswerUntil = work.Now, DecidedAt = work.Now, DecidedBy = DecidedBy.Captain, Refund = 0, CaptainClaim = true, CaptainId = drop.CaptainId,
            });
            await work.Save();
            await work.Member(drop.HouseholdId, NotificationKind.NobodyHome, null, "Your captain drop: nobody was at home again", n => "Your captain drops: nobody was at home",
                $"{supplier.Name} came twice and nobody was at home. Your neighbours got their money back from Ertad, and this counts on your record. "
                + $"Were you at home? Tell us by {Texts.Time(first.ReportUntil!.Value)}.", "/captain");
            await CheckRole(work, drop.CaptainId!.Value);
        }
    }

    /// <summary>NobodyHome → NotCollected on the second try of a captain drop: refunded in full by Ertad, the supplier is paid as for Not collected (no missed mark).</summary>
    private static async Task Miss(Work work, Order order)
    {
        var rules = work.RulesOf(order.Group);
        (order.State, order.NotCollectedAt, order.ReportUntil, order.CaptainMiss) = (OrderState.NotCollected, work.Now, Calendar.In(work.Now, rules.ReportHours), true);
        var amount = order.Total - order.Refunded;
        order.ErtadRefunded = amount;
        var done = true;
        if (amount > 0)
        {
            var key = $"refund:{order.Id}:{RefundReason.CaptainMiss}:0";
            var take = order.TakeRef!;
            done = (await work.Payments.Run(PaymentKind.Refund, key, amount, p => p.Refund(key, take, amount, fromErtad: true),
                row => (row.OrderId, row.HouseholdId, row.Reason, row.Quantity) = (order.Id, order.HouseholdId, RefundReason.CaptainMiss, order.Amount - order.RefundedQuantity))).State == PaymentState.Succeeded;
        }
        work.History($"{Texts.Money(amount)} refunded by Ertad: the captain was not at home twice", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Save();
        if (order.DropId is { } dropId)
            await OrderFlow.CloseIfEmpty(work, dropId);
        await WishFlow.OrderEnded(work, order.Wish, order.Group, WishEnd.Refunded);
        var name = order.Group.Product.Name;
        await work.Member(order.HouseholdId, NotificationKind.Refunded, null, $"{name}: {Texts.Money(amount)} back", n => $"{n} refunds",
            await PayerFlow.OnCard(work, order, $"{name}: your captain was not at home twice. {Texts.Money(amount)} {(done ? "refunded in full by Ertad" : "is on its way back to your card from Ertad")}."), $"/orders/{order.Id}");
        await work.Save();
    }

    /// <summary>M of the neighbour after "Nobody at home" on its captain drop, before the second-try day: the second try comes to its own door (M-13.6).</summary>
    public static async Task OwnDoor(Work work, Order order, Contract.AddressInput? address, string? phone)
    {
        if (order.State != OrderState.NobodyHome || order.Way != Way.Captain || order.SecondTryDay is not { } second || work.Now >= Calendar.StartOf(second)
            || order.SupplierOrder is not { State: SupplierOrderState.Accepted or SupplierOrderState.Delivering } so)
            throw DomainException.NotNow("This order cannot move to your door now.");
        if (!so.Bid.HasDoor)
            throw DomainException.NotNow("The supplier does not deliver to the door.");
        var household = order.Household;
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
        order.Way = Way.Door;
        (order.Address, order.Phone) = (household.Address, newPhone);
        await OrderFlow.JoinDrop(work, order, so.SupplierId);
        work.History("moved the second try to its own door", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Save();
        await OrderFlow.TellOrdered(work, order, so.Supplier, null);
        await work.Save();
    }

    /// <summary>M of the captain household, once per drop within the report time of its missed orders: "I was at home" (M-13.6). One wasAtHome problem per
    /// captain-miss order, on the captain household's claim record; a refund it ends with goes to Ertad at payout (6.5), never again to the neighbour.</summary>
    public static async Task WasHome(Work work, Household captainHome, int dropId, string text)
    {
        var drop = await work.Db.Drops.SingleOrDefaultAsync(d => d.Id == dropId && d.CaptainId != null && work.Db.Captains.Any(c => c.Id == d.CaptainId && c.HouseholdId == captainHome.Id))
            ?? throw DomainException.NotFound();
        Validation.Run(v => v.Text(text, "text", Validation.MaxText));
        var orders = await work.Db.Orders.Include(o => o.Group.Product).Include(o => o.SupplierOrder).Where(o => o.DropId == drop.Id && o.CaptainMiss).OrderBy(o => o.Id).ToListAsync();
        if (orders.Count == 0 || orders.Any(o => work.Now >= o.ReportUntil || o.PayoutId is not null)
            || await work.Db.Problems.AnyAsync(p => p.HouseholdId == captainHome.Id && p.CaptainId == drop.CaptainId && orders.Select(o => o.Id).Contains(p.OrderId) && p.DecidedBy != DecidedBy.Captain))
            throw DomainException.NotNow("This can no longer be reported.");
        var rules = work.RulesOf(orders[0].Group);
        foreach (var order in orders)
            work.Db.Add(new Problem
            {
                OrderId = order.Id, HouseholdId = captainHome.Id, Kind = ProblemKind.WasAtHome, Quantity = order.Amount, Text = text.Trim(), State = ProblemState.Open,
                AnswerUntil = Calendar.In(work.Now, rules.SupplierAnswerHours), CaptainId = drop.CaptainId,
            });
        work.History("the captain reports being at home", household: captainHome.Id);
        await work.Save();
        var until = Calendar.In(work.Now, rules.SupplierAnswerHours);
        await work.Supplier(drop.SupplierId, NotificationKind.ProblemReported, null, "Problem: a captain drop", n => $"{n} problems reported",
            $"The captain reports being at home for your two tries of {Texts.Day(drop.DeliveryDay)}: \"{text.Trim()}\". Answer by {Texts.Time(until)}, else it is accepted.", "/supplier/problems");
        await work.Save();
    }

    /// <summary>The captain's "I was at home" on one order of a drop missed twice (not the captain-claim row of the miss). Loaded with its order.</summary>
    public static bool IsDropReport(Problem p) =>
        p.CaptainId is not null && p.Kind == ProblemKind.WasAtHome && p.DecidedBy != DecidedBy.Captain && p.HouseholdId != p.Order.HouseholdId;

    /// <summary>S answers the captain's report once for the whole drop (M-13.6): the open reports of the other flats of the drop get the same answer.</summary>
    public static async Task<List<Problem>> DropReports(Work work, Problem problem)
    {
        if (!IsDropReport(problem))
            return [problem];
        var ids = await work.Db.Problems.Where(p => p.CaptainId == problem.CaptainId && p.HouseholdId == problem.HouseholdId && p.Kind == ProblemKind.WasAtHome
                && p.DecidedBy != DecidedBy.Captain && p.State == problem.State && p.Order.DropId == problem.Order.DropId)
            .OrderBy(p => p.Id).Select(p => p.Id).ToListAsync();
        var reports = new List<Problem>();
        foreach (var id in ids)
            reports.Add(id == problem.Id ? problem : await ProblemFlow.Load(work, id));
        return reports;
    }

    /// <summary>A WasHome problem ended with a refund (8.10): the drop's captain-claim row and its Misses count are dropped.</summary>
    public static async Task WasHomeRefunded(Work work, Problem problem)
    {
        var dropId = await work.Db.Orders.Where(o => o.Id == problem.OrderId).Select(o => o.DropId).SingleAsync();
        foreach (var claim in await work.Db.Problems.Where(p => p.CaptainId == problem.CaptainId && p.DecidedBy == DecidedBy.Captain && p.CaptainClaim
                     && work.Db.Orders.Any(o => o.Id == p.OrderId && o.DropId == dropId)).ToListAsync())
            claim.CaptainClaim = false;
        await work.Save();
    }

    // ---- Captain claims (R-10) ----

    /// <summary>"I did not get it" (not after a hand-on by the neighbour's code) or "missing" on an order confirmed by a captain code: decided at once, nothing refunded,
    /// it counts on the captain. Then CheckRole.</summary>
    public static async Task<Problem> Claim(Work work, Order order, ProblemKind kind, decimal quantity, string text)
    {
        var problem = new Problem
        {
            Order = order, OrderId = order.Id, HouseholdId = order.HouseholdId, Kind = kind, Quantity = quantity, Text = text.Trim(), State = ProblemState.Decided,
            AnswerUntil = work.Now, DecidedAt = work.Now, DecidedBy = DecidedBy.Captain, Refund = 0, CaptainClaim = true, CaptainId = order.CaptainId,
            AdminReason = ClaimText(order),
        };
        work.Db.Add(problem);
        work.History("a captain claim", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        await work.Save();
        await work.Member(order.HouseholdId, NotificationKind.ProblemAnswered, null, $"{order.Group.Product.Name}: your problem was answered", n => $"{n} problems answered",
            $"{order.Group.Product.Name}: {ClaimText(order)}", $"/orders/{order.Id}");
        await TellClaim(work, order, kind == ProblemKind.DidNotGet ? "your neighbour says it did not get it"
            : $"your neighbour reports {Texts.Amount(quantity, order.Group.Product.Unit)} missing");
        await CheckRole(work, order.CaptainId!.Value);
        return problem;
    }

    public static string ClaimText(Order order) =>
        $"Your captain confirmed this at {order.ConfirmedAt!.Value.ToOffset(Calendar.Offset):H:mm}. It counts on the captain's record; Ertad cannot refund it.";

    /// <summary>The join text for "Collect from my captain" (R-10).</summary>
    public const string JoinRule = "If your captain does not hand it on, a refund depends on your captain, not on Ertad or the supplier.";

    /// <summary>R-10 for captains (CaptainPage.rule).</summary>
    public static string Rule(Rules r) =>
        $"Check each flat's amount before you give your captain code: a shortfall is entered then. Neighbours' claims after it count on your record; 2 from different flats in {r.RecordDays} days end the role, "
        + "and so do 2 captain drops with no neighbour's code, or 2 in which you were not at home twice.";

    // ---- Free Plus (M-13.4) ----

    /// <summary>Counted neighbours and the sum of their orders handed on by code through this captain in [from, from + 30 days).</summary>
    public static async Task<(int Neighbours, decimal Sum)> Progress(AppDb db, Captain captain, DateTimeOffset from)
    {
        var to = from.AddDays(PeriodDays);
        var counted = (await Neighbours(db, captain)).Where(h => h.Counts).ToList();
        var ids = counted.Select(h => h.Id).ToList();
        // Version 5.2: a hand-on counts for the household's role active at its time (a drop of an earlier role handed on after she started again counts
        // for the new role); with none active then, for its own role.
        var rows = await db.Captains.AsNoTracking().Where(c => c.HouseholdId == captain.HouseholdId).Select(c => new { c.Id, c.StartedAt, c.EndedAt }).ToListAsync();
        var rowIds = rows.Select(r => (int?)r.Id).ToList();
        var handed = (await db.Orders.AsNoTracking().Where(o => rowIds.Contains(o.CaptainId) && o.HandOn == Data.HandOn.Code && o.HandedOnAt >= from && o.HandedOnAt < to && ids.Contains(o.HouseholdId))
            .Select(o => new { o.HouseholdId, o.CaptainId, At = o.HandedOnAt!.Value, Kept = o.Total - o.Refunded }).ToListAsync())
            .Where(o => (rows.FirstOrDefault(r => r.StartedAt <= o.At && (r.EndedAt == null || o.At < r.EndedAt))?.Id ?? o.CaptainId) == captain.Id).ToList();
        var earlier = await db.Orders.AsNoTracking().Where(o => ids.Contains(o.HouseholdId) && o.ConfirmedAt < from && o.PayerId == null && o.TakenAt != null
                && (o.ConfirmedBy == ConfirmedBy.Code || o.HandOn == Data.HandOn.Code))
            .Select(o => new { o.HouseholdId, o.CardFingerprint, TakenAt = o.TakenAt!.Value }).ToListAsync();
        var neighbours = counted.Where(h => handed.Any(o => o.HouseholdId == h.Id)
            && earlier.Where(o => o.HouseholdId == h.Id && o.CardFingerprint == h.CardFingerprint).Select(o => Week(o.TakenAt)).Distinct().Count() >= 2).Select(h => h.Id).ToHashSet();
        return (neighbours.Count, handed.Where(o => neighbours.Contains(o.HouseholdId)).Sum(o => o.Kept));
    }

    private sealed record Neighbour(int Id, string Flat, string? CardFingerprint, bool Counts);

    /// <summary>The households of the captain's building with a flat, and whether each may count toward free Plus. Two with one flat or one card: neither (8.10);
    /// the flat is shared also with a household without a saved card, and the captain's own card counts for no neighbour (version 5.2).</summary>
    private static async Task<List<Neighbour>> Neighbours(AppDb db, Captain captain)
    {
        var captainCard = await db.Households.AsNoTracking().Where(h => h.Id == captain.HouseholdId).Select(h => h.CardFingerprint).SingleAsync();
        var homes = await db.Households.AsNoTracking().Where(h => h.BuildingKey == captain.BuildingKey && h.Id != captain.HouseholdId && h.Flat != null)
            .Select(h => new { h.Id, h.Flat, h.CardFingerprint }).ToListAsync();
        string Key(string flat) => flat.Trim().ToLowerInvariant();
        return [.. homes.Select(h => new Neighbour(h.Id, h.Flat!.Trim(), h.CardFingerprint, h.CardFingerprint != null && h.CardFingerprint != captainCard
            && homes.Count(x => Key(x.Flat!) == Key(h.Flat!)) == 1 && homes.Count(x => x.CardFingerprint == h.CardFingerprint) == 1))];
    }

    /// <summary>CaptainProgress.notCounted (version 5.2): the flats that collect through her (an order through any of her captain rows, or "Collect from my captain"
    /// as their way) but cannot count, because they share a flat or a card with another household. Null when there is none. Names no household and no card.</summary>
    public static async Task<string?> NotCounted(AppDb db, Captain captain)
    {
        var rowIds = await db.Captains.Where(c => c.HouseholdId == captain.HouseholdId).Select(c => c.Id).ToListAsync();
        var through = (await db.Orders.Where(o => o.CaptainId != null && rowIds.Contains(o.CaptainId.Value)).Select(o => o.HouseholdId).Distinct().ToListAsync())
            .Concat(await db.Households.Where(h => h.BuildingKey == captain.BuildingKey && h.Prefers == Way.Captain).Select(h => h.Id).ToListAsync()).ToHashSet();
        var flats = (await Neighbours(db, captain)).Where(h => !h.Counts && h.CardFingerprint != null && through.Contains(h.Id))
            .Select(h => h.Flat).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(Addresses.FlatOrder).ThenBy(f => f).ToList();
        return flats.Count == 0 ? null
            : $"{(flats.Count == 1 ? "Flat" : "Flats")} {Texts.List(flats)} {(flats.Count == 1 ? "does" : "do")} not count toward free Plus: two households on one flat, or one card used by two households, count for neither.";
    }

    private static (int, int) Week(DateTimeOffset at)
    {
        var day = Calendar.Day(at).ToDateTime(TimeOnly.MinValue);
        return (ISOWeek.GetYear(day), ISOWeek.GetWeekOfYear(day));
    }

    /// <summary>T at period_from + 30 days, also once for an ended role's last period: reached → one free Plus period (M-13.4); then the next period.</summary>
    public static async Task Review(Work work, Captain captain)
    {
        if (work.Now < captain.PeriodFrom.AddDays(PeriodDays) || captain.EndedAt is { } ended && ended <= captain.PeriodFrom)
            return;
        var (neighbours, sum) = await Progress(work.Db, captain, captain.PeriodFrom);
        if (Reached(neighbours, sum, work.Rules))
        {
            captain.FreePeriods++;
            work.History($"earned a free Plus period as captain: {neighbours} neighbours, {Texts.Money(sum)}", household: captain.HouseholdId);
            await work.Member(captain.HouseholdId, NotificationKind.FreePlus, null, "Plus is free for your next period",
                $"{neighbours} neighbours collected {Texts.Money(sum)} through you with their codes. Plus is free for your next period.", "/plus");
        }
        captain.PeriodFrom = captain.PeriodFrom.AddDays(PeriodDays);
        await work.Save();
    }

    /// <summary>Both goals of the period met: the review at its end gives one free Plus period (M-13.4).</summary>
    public static bool Reached(int neighbours, decimal sum, Rules r) => neighbours >= r.CaptainMinNeighbours && sum >= r.CaptainMinOrders;

    /// <summary>"3 of 4 neighbours, 214.00 of 300.00 ₾"; once both are met the outcome instead (version 5.2): "Reached: Plus is free for your next period."</summary>
    public static string ProgressText(int neighbours, decimal sum, Rules r) =>
        Reached(neighbours, sum, r) ? "Reached: Plus is free for your next period."
            : $"{neighbours} of {r.CaptainMinNeighbours} neighbours, {Texts.Money(sum)} of {Texts.Money(r.CaptainMinOrders)}";
}
