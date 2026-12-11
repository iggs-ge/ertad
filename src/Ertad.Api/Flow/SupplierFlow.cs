using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using Supplier = Ertad.Data.Supplier;

namespace Ertad.Flow;

/// <summary>The counts of SU-1 for a supplier now.</summary>
public sealed record RecordCounts(int Missed, int Late, int LateOf, decimal? Rating, int Ratings);

/// <summary>Supplier accounts, profile, record and suspension (TECHNICAL.md 8.7, product 7.8).</summary>
public static class SupplierFlow
{
    /// <summary>One run: the user with role Supplier and the supplier. The password hash is made before the writer.</summary>
    public static async Task<Supplier> SignUp(Work work, SupplierSignUp input, string passwordHash)
    {
        var rows = await work.CategoryRows();
        Validation.Run(v =>
        {
            CheckProfile(v, rows, input.CompanyName, input.Contact, input.Phone, input.Categories, input.AreaIds, input.Door, input.PickupPoints);
            v.Check(System.Text.RegularExpressions.Regex.IsMatch(input.CompanyCode ?? "", "^[0-9]{9}$"), "companyCode", "The company code has exactly 9 digits.");
            v.Email(input.Email);
            v.Password(input.Password);
            v.Check(input.AcceptTerms, "acceptTerms", "Please accept the terms.");
        });
        var email = input.Email.Trim().ToLowerInvariant();
        if (await work.Db.Users.AnyAsync(u => u.Email == email))
            throw new DomainException(ErrorCode.EmailInUse, "This email has an account already. Sign in, or use another email.");
        if (await work.Db.Suppliers.AnyAsync(s => s.CompanyCode == input.CompanyCode))
            throw new DomainException(ErrorCode.CompanyCodeInUse, "A supplier with this company code exists already.");
        await CheckName(work, input.CompanyName, null);
        CheckAreas(work, input.AreaIds, Plan.Free);
        await CheckAreasExist(work, input.AreaIds);
        var user = new User { Name = input.Contact.Trim(), Email = email, PasswordHash = passwordHash, Role = Role.Supplier };
        var supplier = new Supplier
        {
            User = user, CompanyCode = input.CompanyCode, TermsAt = work.Now, CountingFrom = work.Now, State = SupplierState.Active, AutoAccept = input.AutoAccept,
        };
        Apply(supplier, input.CompanyName, input.Contact, input.Phone, input.Categories, input.AreaIds, input.Door, input.PickupPoints);
        work.Db.Add(supplier);
        await work.Save();
        work.Actor = new Actor(ActorKind.Supplier, user.Id, supplier.Id);
        work.History($"{supplier.Name} signed up", supplier: supplier.Id);
        await work.Save();
        await TellLiveAuctions(work, supplier, []);
        return supplier;
    }

    /// <summary>Live auctions it may bid in by its profile now, that it did not have before (8.7): one notice with a line each.</summary>
    private static async Task TellLiveAuctions(Work work, Supplier supplier, List<int> before)
    {
        if (supplier.State != SupplierState.Active)
            return;
        var live = await LiveAuctions(work.Db, supplier, work.Now);
        var lines = live.Where(g => !before.Contains(g.Id)).Select(g => $"{g.Product.Name}, {g.Area.Name}: live until {Texts.Time(g.EndsAt!.Value)}").ToList();
        if (lines.Count == 0)
            return;
        foreach (var line in lines)
            await work.Supplier(supplier.Id, NotificationKind.AuctionsForYou, null, "Live auctions you can bid in", line, "/supplier");
        await work.Save();
    }

    /// <summary>Groups in Auction whose category and area it serves now.</summary>
    public static async Task<List<Group>> LiveAuctions(AppDb db, Supplier supplier, DateTimeOffset now) =>
        [.. (await db.Groups.Include(g => g.Product).Include(g => g.Area).Where(g => g.State == GroupState.Auction && g.EndsAt > now).OrderBy(g => g.EndsAt).ToListAsync())
            .Where(g => GroupFlow.Serves(supplier, g.Product.Category, g.AreaId))];

    public static async Task ChangeProfile(Work work, Supplier supplier, SupplierProfileChange input)
    {
        var rows = await work.CategoryRows();
        Validation.Run(v =>
        {
            CheckProfile(v, rows, input.CompanyName, input.Contact, input.Phone, input.Categories, input.AreaIds, input.Door, input.PickupPoints);
            v.Email(input.Email);
            foreach (var (point, i) in input.PickupPoints.Select((p, i) => (p, i)))
                v.Check(point.Id is null || supplier.PickupPoints.Any(p => p.Id == point.Id), $"pickupPoints[{i}].id", "This pickup point is not yours.");
        });
        var email = input.Email.Trim().ToLowerInvariant();
        if (email != supplier.User.Email && await work.Db.Users.AnyAsync(u => u.Email == email))
            throw new DomainException(ErrorCode.EmailInUse, "This email has an account already.");
        await CheckName(work, input.CompanyName, supplier.Id);
        CheckAreas(work, input.AreaIds, await BidFlow.PlanOf(work.Db, supplier.Id, work.Now));
        await CheckAreasExist(work, input.AreaIds);
        var before = (await LiveAuctions(work.Db, supplier, work.Now)).Select(g => g.Id).ToList();
        supplier.User.Email = email;
        supplier.User.Name = input.Contact.Trim();
        supplier.AutoAccept = input.AutoAccept;
        Apply(supplier, input.CompanyName, input.Contact, input.Phone, input.Categories, input.AreaIds, input.Door, input.PickupPoints);
        work.History("profile changed", supplier: supplier.Id);
        await work.Save();
        await TellLiveAuctions(work, supplier, before);
    }

    private static void CheckProfile(Validation v, IReadOnlyDictionary<string, Category> rows, string name, string contact, string phone, List<string> categories, List<int> areaIds, DoorInput? door,
        List<PointInput> points)
    {
        v.Text(name, "companyName");
        v.Text(contact, "contact");
        v.Phone(phone);
        if (v.Check(categories is { Count: > 0 }, "categories", "Choose at least one category."))
            v.Categories(categories, rows.Keys.ToHashSet(), "categories");
        v.Check(areaIds is { Count: > 0 }, "areaIds", "Choose at least one area.");
        // S-9: a supplier of services only visits homes; it needs neither door delivery nor a pickup point.
        var servicesOnly = categories is { Count: > 0 } && categories.All(c => rows.GetValueOrDefault(c)?.Kind == CategoryKind.Service);
        v.Check(servicesOnly || door is not null || points.Count > 0, "door", "Offer door delivery, a pickup point, or both.");
        if (door is not null)
        {
            v.Check(door.AreaIds.Count > 0 && door.AreaIds.All(areaIds.Contains), "door.areaIds", "Door delivery only in areas you serve.");
            v.Check(door.Window.From < door.Window.To, "door.window", "The window must end after it starts.");
        }
        foreach (var (point, i) in points.Select((p, i) => (p, i)))
        {
            v.Text(point.Name, $"pickupPoints[{i}].name");
            v.Text(point.Address, $"pickupPoints[{i}].address", Validation.MaxNote);
            v.Check(point.OpenDays is { Count: > 0 }, $"pickupPoints[{i}].openDays", "Tick at least one open day.");
            v.Check(point.Opens < point.Closes, $"pickupPoints[{i}].closes", "The point must close after it opens.");
        }
        v.Check(points.Select(p => p.Name.Trim().ToLowerInvariant()).Distinct().Count() == points.Count, "pickupPoints", "Each pickup point needs its own name.");
    }

    private static async Task CheckName(Work work, string name, int? self)
    {
        var lower = name.Trim().ToLowerInvariant();
        if (await work.Db.Suppliers.AnyAsync(s => s.Name.ToLower() == lower && s.Id != self))
            throw DomainException.Invalid("companyName", "A supplier with this name exists already.");
    }

    private static void CheckAreas(Work work, List<int> areaIds, Plan plan)
    {
        if (work.Rules.PlansOn && plan == Plan.Free && areaIds.Count > work.Rules.FreeAreas)
            throw new DomainException(ErrorCode.PlanLimit, $"On Free you can serve at most {work.Rules.FreeAreas} areas. Switch to Pro for more.");
    }

    private static async Task CheckAreasExist(Work work, List<int> areaIds)
    {
        if (await work.Db.Areas.CountAsync(a => areaIds.Contains(a.Id)) != areaIds.Distinct().Count())
            throw DomainException.Invalid("areaIds", "Choose areas from the list.");
    }

    private static void Apply(Supplier supplier, string name, string contact, string phone, List<string> categories, List<int> areaIds, DoorInput? door, List<PointInput> points)
    {
        supplier.Name = name.Trim();
        supplier.Contact = contact.Trim();
        supplier.Phone = phone.Trim();
        supplier.Categories = [.. categories.Distinct()];
        supplier.AreaIds = [.. areaIds.Distinct()];
        supplier.DoorAreaIds = door is null ? [] : [.. door.AreaIds.Distinct()];
        (supplier.DoorFrom, supplier.DoorTo) = door is null ? ((TimeOnly?)null, (TimeOnly?)null) : (door.Window.From, door.Window.To);
        foreach (var point in supplier.PickupPoints)
            point.Active = points.Any(p => p.Id == point.Id);
        foreach (var input in points)
        {
            var point = input.Id is { } id ? supplier.PickupPoints.Single(p => p.Id == id) : null;
            if (point is null)
                supplier.PickupPoints.Add(point = new Data.PickupPoint());
            var days = Calendar.Days(input.OpenDays);
            (point.Name, point.Address, point.OpenDays, point.Opens, point.Closes, point.Active) = (input.Name.Trim(), input.Address.Trim(), days, input.Opens, input.Closes, true);
            (point.Hours, point.DaysChecked) = (Calendar.HoursText(days, input.Opens, input.Closes), true);
        }
    }

    // ---- Record (SU-1) ----

    /// <summary>A Missed replaces a Late of the same supplier order; a Late never replaces a Missed.</summary>
    public static async Task Record(Work work, SupplierOrder so, RecordKind kind)
    {
        var row = await work.Db.RecordEvents.SingleOrDefaultAsync(r => r.SupplierId == so.SupplierId && r.SupplierOrderId == so.Id);
        if (row is null)
            work.Db.Add(new RecordEvent { SupplierId = so.SupplierId, SupplierOrderId = so.Id, Kind = kind, At = work.Now });
        else if (kind == RecordKind.Missed && row.Kind == RecordKind.Late)
            (row.Kind, row.At) = (kind, work.Now);
        else
            return;
        await work.Save();
        await CheckRecord(work, await work.SupplierRow(so.SupplierId));
    }

    public static async Task<RecordCounts> Counts(AppDb db, Supplier supplier, Rules rules, DateTimeOffset now)
    {
        var since = supplier.CountingFrom > now.AddDays(-rules.RecordDays) ? supplier.CountingFrom : now.AddDays(-rules.RecordDays);
        var events = await db.RecordEvents.Where(r => r.SupplierId == supplier.Id && r.At >= since).ToListAsync();
        var lastTen = await db.SupplierOrders.Where(s => s.SupplierId == supplier.Id && s.EndedAt >= since && (s.State == SupplierOrderState.Done || s.State == SupplierOrderState.Cancelled))
            .Select(s => new { s.Id, At = s.EndedAt!.Value })
            .Concat(db.PassOns.Where(p => p.SupplierId == supplier.Id && p.At >= since).Select(p => new { Id = p.SupplierOrderId, p.At }))
            .OrderByDescending(s => s.At).Select(s => s.Id).Take(10).ToListAsync();
        var late = events.Count(e => e.Kind == RecordKind.Late && lastTen.Contains(e.SupplierOrderId));
        var stars = await db.Orders.Where(o => o.SupplierOrder!.SupplierId == supplier.Id && o.Stars != null && o.RatedAt >= since)
            .OrderByDescending(o => o.RatedAt).Select(o => o.Stars!.Value).Take(10).ToListAsync();
        decimal? rating = stars.Count == 0 ? null : Math.Round((decimal)stars.Average(), 1);
        return new RecordCounts(events.Count(e => e.Kind == RecordKind.Missed), late, lastTen.Count, rating, stars.Count);
    }

    /// <summary>After each record event and rating: suspend at a threshold, warn one step before (once per kind).</summary>
    public static async Task CheckRecord(Work work, Supplier supplier)
    {
        if (supplier.State != SupplierState.Active)
            return;
        var r = work.Rules;
        var c = await Counts(work.Db, supplier, r, work.Now);
        var lowRating = c.Ratings >= r.SuspendMinRatings && c.Rating < r.SuspendRatingBelow;
        if (c.Missed >= r.SuspendMissed || c.Late >= r.SuspendLate || lowRating)
        {
            var why = c.Missed >= r.SuspendMissed ? $"{c.Missed} missed orders" : c.Late >= r.SuspendLate ? $"{c.Late} late orders of the last {c.LateOf}" : $"average rating {c.Rating:0.0}";
            await Suspend(work, supplier, $"{why} in the last {r.RecordDays} days", false);
            return;
        }
        WarnedFor? warn = c.Missed == r.SuspendMissed - 1 ? WarnedFor.Missed : c.Late == r.SuspendLate - 1 ? WarnedFor.Late
            : c.Ratings > 0 && c.Rating < r.WarnRatingBelow ? WarnedFor.Rating : null;
        if (warn != supplier.WarnedFor && warn is not null)
            await work.Supplier(supplier.Id, NotificationKind.RecordWarning, null, "Warning about your record", Warning(warn.Value, r), "/supplier/profile");
        supplier.WarnedFor = warn;
        await work.Save();
    }

    public static string Warning(WarnedFor kind, Rules r) => kind switch
    {
        WarnedFor.Missed => $"One more missed order in {r.RecordDays} days and your account is suspended for {r.SuspendDays} days.",
        WarnedFor.Late => $"One more late order among your last 10 and your account is suspended for {r.SuspendDays} days.",
        _ => $"Your average rating is below {r.WarnRatingBelow:0.0}. Below {r.SuspendRatingBelow:0.0} your account is suspended for {r.SuspendDays} days.",
    };

    /// <summary>Active → Suspended (T at a threshold, or A with a reason).</summary>
    public static async Task Suspend(Work work, Supplier supplier, string reason, bool byAdmin)
    {
        if (supplier.State != SupplierState.Active)
            throw DomainException.NotNow("This supplier is suspended already.");
        if (byAdmin)
            Validation.Run(v => v.Text(reason, "reason", Validation.MaxText));
        supplier.State = SupplierState.Suspended;
        supplier.SuspendedUntil = work.Now.AddDays(work.Rules.SuspendDays);
        supplier.SuspendedReason = reason.Trim();
        supplier.SuspendedByAdmin = byAdmin;
        work.History($"suspended: {reason.Trim()}", supplier: supplier.Id);
        foreach (var bid in await work.Db.Bids.Where(b => b.SupplierId == supplier.Id && b.State == BidState.Active).ToListAsync())
            BidFlow.Remove(work, bid, "supplier suspended");
        await work.Save();
        foreach (var bid in await work.Db.Bids.Where(b => b.SupplierId == supplier.Id && b.State == BidState.Offered).ToListAsync())
        {
            BidFlow.NoThanks(work, bid);
            await work.Save();
            var so = await work.Db.SupplierOrders.SingleAsync(s => s.GroupId == bid.GroupId);
            await SupplierOrderFlow.OfferNext(work, await SupplierOrderFlow.Load(work, so.Id));
        }
        foreach (var so in await work.Db.SupplierOrders.Where(s => s.SupplierId == supplier.Id && s.State == SupplierOrderState.WaitingToAccept).ToListAsync())
            if (!await SupplierOrderFlow.PassedOn(work.Db, so.Id))
                await SupplierOrderFlow.PassOn(work, await SupplierOrderFlow.Load(work, so.Id), PassOnReason.Suspended, false);
        await work.Supplier(supplier.Id, NotificationKind.Suspended, null, "Your account is suspended",
            $"Suspended until {Texts.Time(supplier.SuspendedUntil.Value)}: {reason.Trim()}. You cannot bid or accept new orders. Deliver the orders you accepted.", "/supplier/profile");
        await work.Save();
    }

    /// <summary>Suspended → Active (A early, or T at suspended_until). Counting starts again.</summary>
    public static async Task Lift(Work work, Supplier supplier, bool byAdmin)
    {
        if (supplier.State != SupplierState.Suspended || (!byAdmin && work.Now < supplier.SuspendedUntil))
        {
            if (byAdmin)
                throw DomainException.NotNow("This supplier is not suspended.");
            return;
        }
        supplier.State = SupplierState.Active;
        supplier.SuspendedUntil = null;
        supplier.SuspendedReason = null;
        supplier.SuspendedByAdmin = false;
        supplier.CountingFrom = work.Now;
        supplier.WarnedFor = null;
        work.History("suspension lifted", supplier: supplier.Id);
        await work.Supplier(supplier.Id, NotificationKind.Lifted, null, "Your account is active again", "You can bid and accept orders again. Your record counts from now.", "/supplier/profile");
        await work.Save();
    }

    /// <summary>"Approve (test)" on the hosted page for a payout account.</summary>
    public static void ConnectPayout(Work work, Supplier supplier, string accountRef)
    {
        supplier.PayoutRef = accountRef;
        work.History("payout account connected", supplier: supplier.Id);
    }

    /// <summary>Removes the saved test card. Pro then does not renew.</summary>
    public static async Task RemoveCard(Work work, Supplier supplier)
    {
        if (supplier.CardRef is not { } card)
            throw DomainException.NotNow("There is no saved test card.");
        await work.Payments.Test.RemoveMethod(card, work.Now);
        (supplier.CardRef, supplier.CardSavedAt) = (null, null);
        if (await PeriodFlow.ActiveOf(work.Db, PeriodKind.Pro, supplier.Id, null) is { } pro)
            pro.Renew = false;
        work.History("removed the saved test card", supplier: supplier.Id);
        await work.Save();
    }

    /// <summary>P-22, 8.15: early payout on (only while allowed) or off (at any time; orders already paid early settle at their report time).</summary>
    public static async Task SetEarly(Work work, Supplier supplier, bool on)
    {
        if (on && !supplier.EarlyPayout && await EarlyWhy(work.Db, supplier, work.Rules, work.Now) is { } why)
            throw DomainException.NotNow($"Early payout is not available yet: {why}.");
        if (supplier.EarlyPayout == on)
            return;
        supplier.EarlyPayout = on;
        work.History(on ? "early payout on" : "early payout off", supplier: supplier.Id);
        await work.Save();
    }

    /// <summary>8.15 EarlyAllowed: null when the supplier may be paid early at t, else what is missing ("3 more done orders; a lost dispute on Wed 2 Dec").</summary>
    public static async Task<string?> EarlyWhy(AppDb db, Supplier supplier, Rules rules, DateTimeOffset t)
    {
        var missing = new List<string>();
        var done = await db.SupplierOrders.CountAsync(so => so.SupplierId == supplier.Id && so.State == SupplierOrderState.Done);
        if (done < rules.EarlyMinDone)
            missing.Add(rules.EarlyMinDone - done == 1 ? "1 more done order" : $"{rules.EarlyMinDone - done} more done orders");
        var since = t.AddDays(-rules.RecordDays);
        if (await db.RecordEvents.Where(r => r.SupplierId == supplier.Id && r.Kind == RecordKind.Missed && r.At >= since).MaxAsync(r => (DateTimeOffset?)r.At) is { } missed)
            missing.Add($"a missed order on {Texts.Day(Calendar.Day(missed))}");
        if (await db.Problems.Where(p => p.Order.SupplierOrder!.SupplierId == supplier.Id && p.State == ProblemState.Decided && p.DecidedAt >= since && p.Refund > 0
                && (p.DecidedBy == DecidedBy.Admin || p.DecidedBy == DecidedBy.ClaimRecord || p.DecidedBy == DecidedBy.SupplierRecord)).MaxAsync(p => p.DecidedAt) is { } lost)
            missing.Add($"a lost dispute on {Texts.Day(Calendar.Day(lost))}");
        if (await db.SupplierCharges.AnyAsync(c => c.SupplierId == supplier.Id && (c.Kind == ChargeKind.CardDispute || c.Kind == ChargeKind.EarlySettle) && c.EndedAt == null && c.Covered < c.Amount))
            missing.Add("an open card dispute or early-payout debt");
        if (await BidFlow.RecordShort(db, supplier.Id, rules))
            missing.Add("the new-supplier limit still counts for you");
        return missing.Count == 0 ? null : string.Join("; ", missing);
    }
}
