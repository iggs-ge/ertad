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

    public static async Task<C.Session> Session(View v) => new(v.Now, v.Today, v.User is { } u ? new C.SessionUser(u.Id, u.Name, u.Role) : null, v.Home is null ? null : Map.Household(v),
        v.Supplier is { } s ? await SupplierViews.Self(v, s) : null, await Unread(v), new C.Contact(v.Settings.Phone, v.Settings.Email), v.Rules.PlusOn, v.Rules.PlansOn,
        v.Settings.IsDemo ? new C.DemoInfo(Enum.GetValues<C.DemoPerson>()) : null);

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
            $"{(asked.Count == 1 ? "1 price" : $"{asked.Count} prices")} to pay by {Texts.Time(asked.Min())}");
        return new C.HomePage(isNew, toPay, [.. (await OrderViews.Lists(v)).Coming.Take(3)],
            // What orders saved this month, with Plus returns; the Plus fee is a row of its own on Savings (P-19, M-9), so a fee paid early in a month is no "loss" here.
            (await Savings.Rows(v, home.Id, Calendar.StartOf(new DateOnly(v.Today.Year, v.Today.Month, 1)))).Where(r => r.Kind != C.SavingsKind.PlusFee).Sum(r => r.Saved ?? 0),
            [.. groups.Where(g => g.State == GroupState.Auction && g.Mine is not null)],
            [.. groups.Where(g => g.Mine is null && (home.SaveOn.Count == 0 || home.SaveOn.Contains(g.Product.Category))).OrderBy(g => g.State != GroupState.Auction).Take(3)]);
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
        return new C.HouseholdPage(home.Id, home.Name, home.AreaId, home.Area.Name, home.People, home.HasBaby, home.HasPets, home.SaveOn, home.Address, home.Phone, home.Prefers,
            Map.Area(home.Area, v.Today), card is { } saved ? new C.SavedCard(saved) : null, [.. members.Select(m => new C.HouseholdPerson(m.Id, m.Name, m.Id == owner?.Id, m.Id == v.User!.Id, Calendar.DayOf(m.JoinedHouseholdAt ?? m.CreatedAt), owner?.Id == v.User.Id && m.Id != v.User.Id))],
            [.. history.Select(h => new C.HouseholdHistory(h.CreatedAt, Map.Who(h.ActorKind, h.Name), h.Text))]);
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
        var back = await v.Db.Payments.Where(p => p.Kind == PaymentKind.PlusReturn && p.HouseholdId == home.Id && p.State == PaymentState.Succeeded).SumAsync(p => p.Amount);
        var since = active is null ? (DateTimeOffset?)null : periods.Where(p => p.Id <= active.Id).Reverse().TakeWhile(p => p.State != PeriodState.Failed).Last().StartsAt;
        var failed = active is null && periods.LastOrDefault()?.State == PeriodState.Failed;
        return new C.PlusPage(v.Rules.PlusFee, v.Rules.PlusReturnPercent, active is null ? null : new C.PlusMember(Calendar.Day(since!.Value), active.EndsAt, active.Renew),
            paid, back, active is null || !active.Renew, card is null,
            $"{v.Rules.PlusReturnPercent:0.##} % of Ertad's commission on your orders back to your card, for {Texts.Money(v.Rules.PlusFee)} per {PeriodFlow.Days} days. Paid {Texts.Price(paid)}, got back {Texts.Price(back)}.",
            failed ? "Plus ended: the charge failed. You owe nothing." : null);
    }
}
