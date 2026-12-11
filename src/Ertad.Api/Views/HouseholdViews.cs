using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

public static class HouseholdViews
{
    public const int NotificationDays = 90;

    // ---- Session, home ----

    private static IQueryable<Notification> Own(View v)
    {
        var (user, home, from) = (v.User!.Id, v.Home?.Id, v.Now.AddDays(-NotificationDays));
        return v.Db.Notifications.Where(n => n.UserId == user && (v.User.Role != Role.Member || n.HouseholdId == home) && n.UpdatedAt >= from);
    }

    public static Task<int> Unread(View v) => v.User is null ? Task.FromResult(0) : Own(v).CountAsync(n => n.ReadAt == null);

    /// <summary>A-4: every category in seeded order, then the ones an admin added by age; names, kinds and drawings come from here, not from code.</summary>
    public static List<C.CategoryInfo> Categories(View v)
    {
        var seeded = Seed.Catalogue.Seeded.Select(c => c.Key).ToList();
        return [.. v.Categories.Values.OrderBy(c => seeded.IndexOf(c.Key) is var i and >= 0 ? i : int.MaxValue).ThenBy(c => c.CreatedAt).ThenBy(c => c.Key)
            .Select(c => new C.CategoryInfo(c.Key, c.Name, c.Kind, c.Drawing))];
    }

    public static async Task<C.Session> Session(View v) => new(v.Now, v.Today, v.User is { } u ? new C.SessionUser(u.Id, u.Name, u.Role) : null, v.Home is null ? null : Map.Household(v, await v.Db.Captains.AnyAsync(c => c.HouseholdId == v.Home.Id && c.EndedAt == null),
            await v.Db.PayerLinks.AnyAsync(l => l.HouseholdId == v.Home.Id && l.State == PayerLinkState.Active)),
        v.Supplier is { } s ? await SupplierViews.Self(v, s) : null, await Unread(v), new C.Contact(v.Settings.Phone, v.Settings.Email), v.Rules.PlusOn, v.Rules.PlansOn,
        v.Settings.IsDemo ? new C.DemoInfo(Enum.GetValues<C.DemoPerson>()) : null, Categories(v),
        new C.Terms(v.Rules.AnswerHours, v.Rules.ReportHours, v.Rules.SupplierAnswerHours, v.Rules.PartAnswerHours, v.Rules.ConfirmWithoutCodeHours,
            v.Rules.CancelAfterTakeoverHours, v.Rules.HandOnHours, v.Rules.CollectDays, v.Rules.DecideDays, Texts.ClaimRuleHow(v.Rules)),
        v.User?.Role == Role.Payer ? await PayerViews.Self(v) : null);

    public static async Task<List<C.Notification>> Notifications(View v) => v.User is null ? []
        : await Own(v).OrderByDescending(n => n.UpdatedAt).ThenByDescending(n => n.Id).Select(n => new C.Notification(n.Id, n.Kind, n.UpdatedAt, n.Title, n.Lines, n.Link, n.ReadAt != null)).ToListAsync();

    public static async Task<C.HomePage> Home(View v)
    {
        var home = v.Home!;
        var asked = await v.Db.Wishes.Where(w => w.HouseholdId == home.Id && w.State == WishState.Asked && w.Group!.State == GroupState.Answering && w.Group.AnswerUntil > v.Now)
            .Select(w => w.Group!.AnswerUntil!.Value).ToListAsync();
        var isNew = !await v.Db.Wishes.AnyAsync(w => w.HouseholdId == home.Id) && !await v.Db.Subscriptions.AnyAsync(s => s.HouseholdId == home.Id);
        var groups = await GroupViews.Open(v, null, null, C.GroupSort.Closing);
        var toPay = asked.Count == 0 ? null : new C.ToPay(asked.Count, asked.Min(),
            $"{(asked.Count == 1 ? "1 price" : $"{asked.Count} prices")} to pay by {Texts.Time(asked.Min(), v.Now)}");
        // M-2.1: pickup orders ready on their last collect day, first.
        var ready = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).Include(o => o.PickupPoint).Include(o => o.Drop).Where(o => o.HouseholdId == home.Id && o.State == OrderState.ReadyForPickup).OrderBy(o => o.Id).ToListAsync();
        var collect = new List<C.CollectLine>();
        foreach (var o in ready.Where(o => Calendar.LastCollectDay(o.DeliveryDay!.Value, o.Group.Rules ?? v.Rules, o.PickupPoint!.OpenDays) == v.Today))
            collect.Add(new C.CollectLine(o.Id, Texts.LastDay(o.Group.Product.Name, o.PickupPoint!), o.Drop?.Code, OrderViews.Event(v, o, o.Group.Rules ?? v.Rules, o.Group.Product.Name)));
        var decide = await OrderViews.Decide(v);
        var skip = collect.Select(c => c.OrderId).Concat(decide.Select(d => d.OrderId)).ToHashSet();
        return new C.HomePage(isNew, toPay, collect, decide, await OrderViews.HomeDrops(v, skip),
            // What orders saved this month, with Plus returns; the Plus fee is a row of its own on Savings (P-19, M-9), so a fee paid early in a month is no "loss" here.
            (await Savings.Rows(v, home.Id, Calendar.StartOf(new DateOnly(v.Today.Year, v.Today.Month, 1)))).Where(r => r.Kind != C.SavingsKind.PlusFee).Sum(r => r.Saved ?? 0),
            [.. groups.Where(g => g.State == GroupState.Auction && g.Mine is not null)],
            [.. groups.Where(g => g.Mine is null && (home.SaveOn.Count == 0 || home.SaveOn.Contains(g.Product.Category)))
                .OrderBy(g => g.State != GroupState.Auction).ThenBy(g => g.WaitingFor is not null).ThenBy(g => Texts.NoBidRecord(g.Record)).ThenByDescending(g => g.Households).ThenBy(g => g.ClosesAt).Take(3)],
            // as the start page: lit windows first; a group still waiting to be big enough after the groups that will run; a product whose last rounds all had no bid after those that were ordered
            await Header(v), await v.Db.Orders.AnyAsync(o => o.HouseholdId == home.Id) ? null : PublicViews.FirstDelivery(v, home.Area), await CaptainViews.Home(v),
            await PayerViews.HomeLine(v, home.Id));
    }

    /// <summary>M-2.1, G-18: households of the area with a wish in a group still running or an order delivered this week (Monday to Sunday).</summary>
    private static async Task<string> Header(View v)
    {
        var area = v.Home!.Area;
        var monday = v.Today.AddDays(-(((int)v.Today.DayOfWeek + 6) % 7));
        var sunday = monday.AddDays(6);
        var running = v.Db.Wishes.Where(w => w.Group!.AreaId == area.Id && (w.Group.State == GroupState.Open || w.Group.State == GroupState.Auction || w.Group.State == GroupState.Answering)
                && (w.State == WishState.InGroup || w.State == WishState.Asked || w.State == WishState.Yes))
            .Select(w => w.HouseholdId);
        var delivered = v.Db.Orders.Where(o => o.Group.AreaId == area.Id && o.TakenAt != null && o.DeliveryDay >= monday && o.DeliveryDay <= sunday).Select(o => o.HouseholdId);
        var households = await running.Union(delivered).CountAsync();
        return PublicViews.Few(households, v.Rules) ? $"{area.Name} · a few neighbours" : $"{area.Name} · {households} households this week";
    }

    // ---- Household (M-10) ----

    public static async Task<C.HouseholdPage> Page(View v)
    {
        var home = v.Home!;
        var members = await v.Db.Users.AsNoTracking().Where(u => u.HouseholdId == home.Id).OrderBy(u => u.JoinedHouseholdAt).ThenBy(u => u.Id).ToListAsync();
        var owner = HouseholdFlow.Owner(members);
        var history = await v.Db.History.Where(h => h.HouseholdId == home.Id).OrderByDescending(h => h.Id).Take(50)
            .Select(h => new { h.CreatedAt, h.ActorKind, h.ActorUser!.Name, h.Text }).ToListAsync();
        var card = await v.Db.Households.Where(h => h.Id == home.Id).Select(h => h.CardSavedAt).SingleAsync();
        return new C.HouseholdPage(home.Id, home.Name, home.AreaId, home.Area.Name, home.People, home.HasBaby, home.HasPets, home.SaveOn,
            home.Street is { } street ? new C.AddressInput(street, home.HouseNumber!, home.Flat) : null, home.Address, home.Phone, home.Prefers,
            Map.Area(home.Area, v.Today), card is { } saved ? new C.SavedCard(saved) : null, [.. members.Select(m => new C.HouseholdPerson(m.Id, m.Name, m.Id == owner?.Id, m.Id == v.User!.Id, Calendar.DayOf(m.JoinedHouseholdAt ?? m.CreatedAt), owner?.Id == v.User.Id && m.Id != v.User.Id, m.Id != v.User.Id))],
            v.User!.RecoveryAt, [.. history.Select(h => new C.HouseholdHistory(h.CreatedAt, Map.Who(h.ActorKind, h.Name), h.Text))], Map.AskDelivery(home), await CaptainViews.Box(v, home),
            await PayerViews.Box(v, home.Id), home.Kind,
            home.Kind == HouseholdKind.Business ? new C.Company(home.CompanyName!, home.CompanyCode!, home.UsualOrder ?? "") : null);
    }

    public static async Task<C.AccountInfo> Account(View v)
    {
        var (refused, texts) = v.Home is null ? (null, new List<string>()) : await HouseholdFlow.WhatLeavingDoes(v.Db, v.Home, await v.Db.Users.CountAsync(u => u.HouseholdId == v.Home.Id), true, v.Now);
        return new C.AccountInfo(refused, refused is not null ? [] : [.. texts, "Your name, email, phone and address are erased. Numbers of past orders stay without a person."]);
    }

    public static async Task<C.InvitationView> Invitation(View v, string token)
    {
        var invitation = await HouseholdFlow.FindInvitation(v.Db, token, v.Now);
        C.Leaving? leaving = null;
        var already = v.Home?.Id == invitation.HouseholdId;
        if (v.Home is { } home && !already)
        {
            var (refused, texts) = await HouseholdFlow.WhatLeavingDoes(v.Db, home, await v.Db.Users.CountAsync(u => u.HouseholdId == home.Id), false, v.Now);
            leaving = new C.Leaving(home.Name, refused, texts);
        }
        return new C.InvitationView(invitation.InvitedByUser.Name, invitation.Household.Name, ["List", "Subscriptions", "Orders", "Address", "Phone", "Saved test card"], invitation.ExpiresAt, already, leaving);
    }

    /// <summary>What a change of the area does, before it is saved (M-10.4).</summary>
    public static async Task<C.AreaChange> AreaChange(View v, int areaId)
    {
        var home = v.Home!;
        var area = await v.Db.Areas.AsNoTracking().SingleOrDefaultAsync(a => a.Id == areaId) ?? throw DomainException.NotFound();
        if (area.Id == home.AreaId)
            return new C.AreaChange($"You already live in {area.Name}.", [], []);
        if (await HouseholdFlow.WhyAreaCannotChange(v.Db, home) is { } refused)
            return new C.AreaChange(refused, [], []);

        var wishes = await v.Db.Wishes.Where(w => w.HouseholdId == home.Id && w.ProductId != null && (w.State == WishState.Waiting || w.State == WishState.InGroup || w.State == WishState.Ordered)).OrderBy(w => w.Id)
            .Select(w => new { w.State, w.SubscriptionId, w.Product!.Name, w.Day }).ToListAsync();
        var subscriptions = await v.Db.Subscriptions.AsNoTracking().Include(s => s.Days).Where(s => s.HouseholdId == home.Id && s.State != SubscriptionState.Cancelled).OrderBy(s => s.Id).ToListAsync();
        var texts = new List<string>();
        if (wishes.Where(w => w.State != WishState.Ordered && w.SubscriptionId is null).Select(w => w.Name).ToList() is { Count: > 0 } one)
            texts.Add($"{(one.Count == 1 ? "This one-time wish looks" : "These one-time wishes look")} for a group in {area.Name}: {Texts.List(one)}.");
        if (wishes.Where(w => w.State == WishState.InGroup && w.SubscriptionId is not null).Select(w => w.Name).Distinct().ToList() is { Count: > 0 } made)
            texts.Add($"{Texts.List(made)} of your subscriptions leave their groups in {home.Area.Name}. The subscriptions go on with the delivery days of {area.Name}.");
        if (subscriptions.Any(s => s.Days.Any(d => d.Day >= v.Today && d.SkippedAt is not null)))
            texts.Add("Days that you skipped are not skipped any more, because the delivery days are new.");
        DateOnly? Next(Subscription s, Area where, bool skips) => SubscriptionFlow.NextDays(s, where, v.Now).Take(52).Where(d => !skips || s.Days.All(x => x.Day != d || x.SkippedAt is null)).Select(d => (DateOnly?)d).FirstOrDefault();
        return new C.AreaChange(null, texts, [.. subscriptions.Select(s => new C.AreaSubscription(s.Id, s.Name, Next(s, home.Area, true), Next(s, area, false),
            [.. wishes.Where(w => w.SubscriptionId == s.Id && w.State == WishState.Ordered).Select(w => $"{w.Name} is ordered for {Texts.Day(w.Day!.Value)}")]))]);
    }

    // ---- Plus (M-10.3) ----

    public static async Task<C.PlusPage> Plus(View v)
    {
        if (!v.Rules.PlusOn)
            throw DomainException.NotFound();
        var home = v.Home!;
        var card = await v.Db.Households.Where(h => h.Id == home.Id).Select(h => h.CardRef).SingleAsync();
        var periods = await v.Db.Periods.AsNoTracking().Where(p => p.Kind == PeriodKind.Plus && p.HouseholdId == home.Id).OrderBy(p => p.Id).ToListAsync();
        var active = periods.LastOrDefault(p => p.State == PeriodState.Active);
        var paid = await v.Db.Payments.Where(p => p.Kind == PaymentKind.Charge && p.HouseholdId == home.Id && p.State == PaymentState.Succeeded).SumAsync(p => p.Amount);
        // Plus returns are part of the daily payout (orders.plus_return); succeeded PlusReturn payments are version-2 history, counted once (as AdminViews.Overview).
        var paidOut = v.Db.Orders.Where(o => o.HouseholdId == home.Id && o.PaidOutAt != null && o.PlusReturn > 0);
        var back = await paidOut.SumAsync(o => o.PlusReturn ?? 0)
            + await v.Db.Payments.Where(p => p.Kind == PaymentKind.PlusReturn && p.HouseholdId == home.Id && p.State == PaymentState.Succeeded && !paidOut.Any(o => o.Id == p.OrderId))
                .SumAsync(p => p.Amount);
        var since = active is null ? (DateTimeOffset?)null : periods.Where(p => p.Id <= active.Id).Reverse().TakeWhile(p => p.State != PeriodState.Failed).Last().StartsAt;
        var failed = active is null && periods.LastOrDefault()?.State == PeriodState.Failed;
        var percent = v.Rules.PlusReturnPercent;
        var fee = PeriodFlow.PlusFee(home.Kind, v.Rules); // a business: businessPlusFee (P-11)
        var paysOff = Money.PaysOffFrom(fee, percent);
        var from30 = v.Now.AddDays(-PeriodFlow.Days);
        // P-20: own-card orders only; what a payer paid gets no return (P-18) and is not counted.
        var last30 = (await v.Db.Orders.Where(o => o.HouseholdId == home.Id && o.TakenAt >= from30 && o.PayerId == null).Select(o => new { o.Total, o.Refunded }).ToListAsync()).Sum(o => o.Total - o.Refunded);
        // M-10.3 (version 5.2): while a payer link is active the page says that its orders get no return; Join is not offered when every order
        // of the last 30 days was paid by the payer, as Plus would return nothing on them.
        var (payer, allByPayer) = await PeriodFlow.PayerOrders(v.Db, home.Id, v.Now);
        var payerText = payer is null ? null : "Orders your payer pays get no Plus return."
            + (allByPayer ? $" Every order of your last {PeriodFlow.Days} days was paid by {payer}, so Plus would return nothing on them." : "");
        var net = paid - back;
        var netText = $"Paid {Texts.Money(paid)}, got back {Texts.Money(back)}"
            + (net > 0 ? $": {Texts.Money(net)} more paid than returned" : net < 0 ? $": {Texts.Money(-net)} more returned than paid" : "");
        C.PlusPeriod? present = null;
        if (active is not null)
        {
            var (returned, coming, _) = await PeriodFlow.PlusReturns(v.Db, home.Id, active.StartsAt, active.EndsAt, PeriodFlow.Cap(active, v.Rules));
            present = new C.PlusPeriod(Calendar.Day(active.StartsAt), Calendar.Day(active.EndsAt.AddMinutes(-1)), returned, coming,
                $"{Texts.Money(returned)} returned, {Texts.Money(coming)} coming after delivery");
        }
        C.PlusReview? review = null;
        if (active is { Renew: true } && periods.Where(p => p.ReviewedAt is not null).MaxBy(p => p.EndsAt) is { } reviewed)
        {
            var (returned, _, _) = await PeriodFlow.PlusReturns(v.Db, home.Id, reviewed.StartsAt, reviewed.EndsAt);
            if (returned < reviewed.Fee)
                review = new C.PlusReview(PeriodFlow.ReviewText(reviewed, returned));
        }
        // M-13.4: an earned captain period waives the next Plus fee (PeriodFlow.Start); the page says so before the join or the renewal.
        var free = await v.Db.Captains.Where(c => c.HouseholdId == home.Id).SumAsync(c => c.FreePeriods);
        var freeText = free == 0 ? null
            : (active is null ? $"Your next {PeriodFlow.Days} days of Plus are free: you earned them as your building's captain. Nothing is charged when you join."
                : $"Your next {PeriodFlow.Days} days from {Texts.Day(Calendar.Day(active.EndsAt))} are free: you earned them as your building's captain. Nothing is charged then.")
            + (free > 1 ? $" {free} free periods are left." : "");
        return new C.PlusPage(fee, percent, active is null ? null : new C.PlusMember(Calendar.Day(since!.Value), active.EndsAt, active.Renew),
            paysOff, last30, $"Pays off from about {Texts.Number(paysOff)} ₾ of orders per {PeriodFlow.Days} days. Your last {PeriodFlow.Days} days: {Texts.Money(last30)}",
            paid, back, netText, present, review, (active is null || !active.Renew) && !allByPayer, card is null,
            await v.Db.Payments.AnyAsync(p => p.HouseholdId == home.Id && p.Kind == PaymentKind.Charge && p.State == PaymentState.Pending),
            $"{Texts.Number(percent)} % of what you pay for orders back to your card, up to {Texts.Money(fee * v.Rules.PlusCapFees)} per {PeriodFlow.Days} days, for {Texts.Money(fee)} per {PeriodFlow.Days} days.",
            failed ? "Plus ended: the charge failed. You owe nothing." : null, freeText, payerText);
    }
}
