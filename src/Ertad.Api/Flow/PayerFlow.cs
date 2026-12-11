using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using Household = Ertad.Data.Household;
using Wish = Ertad.Data.Wish;

namespace Ertad.Flow;

/// <summary>Where an automatic yes of a household with an Active payer link is held (8.9).</summary>
/// <param name="Card">The payer's saved foreign test card; null: it pays by hand.</param>
/// <param name="Stopped">Automatic yeses stopped by card disputes decided for it (8.6 payer record).</param>
public sealed record HoldSource(Payer Payer, PayerLink Link, string Name, string? Card, decimal Room, bool Stopped);

/// <summary>A payer abroad and its links to households (TECHNICAL.md 8.9, M-12, decision 1).</summary>
public static class PayerFlow
{
    public const int InviteDays = 7;
    public const int UsedDays = 30;
    public const decimal MaxLimit = 100000m;
    public const string InviteText = "If this email belongs to a household on Ertad, it sees your invitation on its Household page.";

    // ---- Reading what counts ----

    public static Task<string> NameOf(AppDb db, int payerId) => db.Payers.Where(p => p.Id == payerId).Select(p => p.User.Name).SingleAsync();

    /// <summary>A household's sentence about money of this order: on a payer's order it names the payer's card (8.9).</summary>
    public static async Task<string> OnCard(Work work, Order order, string text) =>
        order.PayerId is { } payer ? Texts.OnPayerCard(text, await NameOf(work.Db, payer)) : text;

    public static Task<PayerLink?> Active(AppDb db, int householdId) =>
        db.PayerLinks.Include(l => l.Payer!.User).SingleOrDefaultAsync(l => l.HouseholdId == householdId && l.State == PayerLinkState.Active);

    /// <summary>Σ (total − refunded) of the payer's orders that are Held or were taken in the last 30 days; with a household, only its orders.</summary>
    public static async Task<decimal> Used(AppDb db, int payerId, int? householdId, DateTimeOffset now)
    {
        var since = now.AddDays(-UsedDays);
        return await db.Orders.Where(o => o.PayerId == payerId && (householdId == null || o.HouseholdId == householdId) && (o.State == OrderState.Held || o.TakenAt >= since))
            .SumAsync(o => o.Total - o.Refunded);
    }

    /// <summary>Fewer than newPayerConfirmed orders confirmed by its code with no card dispute (captain drops never count, decision 16).</summary>
    public static async Task<bool> IsNew(AppDb db, int payerId, Rules rules) =>
        await db.Orders.CountAsync(o => o.PayerId == payerId && o.ConfirmedBy == ConfirmedBy.Code && !db.CardDisputes.Any(d => d.OrderId == o.Id)) < rules.NewPayerConfirmed;

    /// <summary>min(limit − used by this household, while new: newPayerLimit − used over all its homes), never below 0.</summary>
    public static async Task<decimal> Room(AppDb db, PayerLink link, Rules rules, DateTimeOffset now)
    {
        var room = link.MonthlyLimit - await Used(db, link.PayerId!.Value, link.HouseholdId, now);
        if (await IsNew(db, link.PayerId.Value, rules))
            room = Math.Min(room, rules.NewPayerLimit - await Used(db, link.PayerId.Value, null, now));
        return Math.Max(0, room);
    }

    /// <summary>The limit that applies now: the link's, at most newPayerLimit while the payer is new (M-12.2).</summary>
    public static async Task<decimal> Cap(AppDb db, PayerLink link, Rules rules) =>
        await IsNew(db, link.PayerId!.Value, rules) ? Math.Min(link.MonthlyLimit, rules.NewPayerLimit) : link.MonthlyLimit;

    /// <summary>Where the household's automatic yeses are held while this payer pays (<see cref="Texts.PayerHolds"/>).</summary>
    public static async Task<string> Holds(AppDb db, PayerLink link, string name, Rules rules, DateTimeOffset now) =>
        Texts.PayerHolds(name, await db.Payers.AnyAsync(p => p.Id == link.PayerId && p.CardRef != null), await StoppedUntil(db, link.PayerId!.Value, rules, now) is not null,
            await Cap(db, link, rules));

    /// <summary>Card disputes decided for the payer in the last recordDays reach payerDisputesStop: its automatic yeses stop until the oldest counted one is recordDays old.</summary>
    public static async Task<DateTimeOffset?> StoppedUntil(AppDb db, int payerId, Rules rules, DateTimeOffset now)
    {
        var from = now.AddDays(-rules.RecordDays);
        var days = await db.CardDisputes.Where(d => d.PayerId == payerId && d.CountsPayer && d.DecidedAt >= from).OrderByDescending(d => d.DecidedAt).Select(d => d.DecidedAt!.Value).ToListAsync();
        return days.Count >= rules.PayerDisputesStop ? days[rules.PayerDisputesStop - 1].AddDays(rules.RecordDays) : null;
    }

    /// <summary>The payer of an Active link, its card and room; null: no Active link, the household's own card holds.</summary>
    public static async Task<HoldSource?> Source(Work work, Household household)
    {
        if (await Active(work.Db, household.Id) is not { Payer: { } payer } link)
            return null;
        return new HoldSource(payer, link, payer.User.Name, payer.CardRef, await Room(work.Db, link, work.Rules, work.Now),
            await StoppedUntil(work.Db, payer.Id, work.Rules, work.Now) is not null);
    }

    // ---- Account and links ----

    /// <summary>A visitor becomes a payer; with a household's token its link is accepted in the same run.</summary>
    public static async Task<User> SignUp(Work work, PayerSignUp input, string passwordHash)
    {
        var link = input.Token is { } token ? await FindToken(work.Db, token, work.Now) : null;
        var user = await HouseholdFlow.AddUser(work, input.Name, input.Email, passwordHash, Role.Payer);
        work.Actor = new Actor(ActorKind.Payer, user.Id);
        var payer = new Payer { User = user, UserId = user.Id };
        work.Db.Add(payer);
        await work.Save();
        if (link is not null)
            await Accept(work, link, payer);
        return user;
    }

    /// <summary>A household's invitation, Invited, not expired.</summary>
    public static async Task<PayerLink> FindToken(AppDb db, string token, DateTimeOffset now)
    {
        var hash = Tokens.Hash(token);
        return await db.PayerLinks.Include(l => l.Household.Area).SingleOrDefaultAsync(l => l.TokenHash == hash && l.State == PayerLinkState.Invited && l.InvitedBy == LinkSide.Household
            && l.ExpiresAt > now && l.Household.ClosedAt == null) ?? throw DomainException.LinkNotFound();
    }

    /// <summary>Payer → the household with that member's email. The same answer for every email, and nothing is stored for an unknown one.</summary>
    public static async Task<string> InviteHousehold(Work work, Payer payer, string email, decimal limit)
    {
        Validation.Run(v =>
        {
            v.Email(email);
            CheckLimit(v, limit);
        });
        email = email.Trim().ToLowerInvariant();
        var household = await work.Db.Users.Where(u => u.Email == email && u.DeletedAt == null && u.Role == Role.Member && u.HouseholdId != null && u.Household!.ClosedAt == null)
            .Select(u => u.Household).SingleOrDefaultAsync();
        if (household is null || await work.Db.PayerLinks.AnyAsync(l => l.HouseholdId == household.Id && (l.State == PayerLinkState.Active || l.PayerId == payer.Id && l.State == PayerLinkState.Invited)))
            return InviteText;
        work.Db.Add(new PayerLink
        {
            PayerId = payer.Id, HouseholdId = household.Id, State = PayerLinkState.Invited, InvitedBy = LinkSide.Payer, ExpiresAt = work.Now.AddDays(InviteDays), MonthlyLimit = limit,
        });
        work.History($"{payer.User.Name} offered to pay for the household from abroad", household: household.Id);
        await work.Save();
        await work.Member(household.Id, NotificationKind.PayerInvited, null, $"{payer.User.Name} wants to pay for you",
            $"{payer.User.Name} offers to pay for your orders from abroad, up to {Texts.Money(limit)} in any 30 days. Accept it on your Household page until {Texts.Time(work.Now.AddDays(InviteDays))}.",
            "/household#payer");
        return InviteText;
    }

    /// <summary>A member makes the link to send to its payer: the path is shown once (no email is sent).</summary>
    public static async Task<(string Path, DateTimeOffset ExpiresAt)> InviteFromHousehold(Work work, Household household, decimal? limit)
    {
        Validation.Run(v => CheckLimit(v, limit ?? work.Rules.NewPayerLimit));
        if (await work.Db.PayerLinks.AnyAsync(l => l.HouseholdId == household.Id && l.State == PayerLinkState.Active))
            throw DomainException.NotNow("Someone pays for you already. End that first on this page.");
        // Version 5.2: one waiting invitation at a time (PayerBox.canInvite false); withdraw or decline it first.
        if (await work.Db.PayerLinks.AnyAsync(l => l.HouseholdId == household.Id && l.State == PayerLinkState.Invited && l.ExpiresAt > work.Now))
            throw DomainException.NotNow("An invitation is waiting on this page. Withdraw or decline it first to make a new link.");
        var token = Tokens.New();
        var expires = work.Now.AddDays(InviteDays);
        work.Db.Add(new PayerLink
        {
            HouseholdId = household.Id, State = PayerLinkState.Invited, InvitedBy = LinkSide.Household, TokenHash = Tokens.Hash(token), ExpiresAt = expires,
            MonthlyLimit = limit ?? work.Rules.NewPayerLimit,
        });
        work.History("made a link for someone abroad to pay", household: household.Id);
        await work.Save();
        return ($"/send-home/{token}", expires);
    }

    /// <summary>H accepts the payer's offer it read (its link id), never a newer one that came in meanwhile; another household's link: linkNotFound.</summary>
    public static async Task AcceptOffer(Work work, int householdId, int linkId) =>
        await Accept(work, await work.Db.PayerLinks.SingleOrDefaultAsync(l => l.Id == linkId && l.HouseholdId == householdId && l.InvitedBy == LinkSide.Payer)
            ?? throw DomainException.LinkNotFound(), null);

    /// <summary>Invited → Active by the other side. <paramref name="payer"/>: the payer who opened a household's token; null: the household accepts the payer's invitation.</summary>
    public static async Task Accept(Work work, PayerLink link, Payer? payer)
    {
        if (link.State != PayerLinkState.Invited || work.Now >= link.ExpiresAt)
            throw DomainException.LinkNotFound();
        if (await work.Db.PayerLinks.AnyAsync(l => l.HouseholdId == link.HouseholdId && l.State == PayerLinkState.Active))
            throw DomainException.NotNow("Someone pays for this household already.");
        if (payer is not null)
            (link.PayerId, link.Payer) = (payer.Id, payer);
        else
            link.Payer = await work.Db.Payers.Include(p => p.User).SingleAsync(p => p.Id == link.PayerId);
        var name = link.Payer!.User?.Name ?? await work.Db.Users.Where(u => u.Id == link.Payer.UserId).Select(u => u.Name).SingleAsync();
        (link.State, link.AcceptedAt, link.TokenHash) = (PayerLinkState.Active, work.Now, null);
        // Other open invitations of this household end: one payer at a time.
        foreach (var other in await work.Db.PayerLinks.Where(l => l.HouseholdId == link.HouseholdId && l.Id != link.Id && l.State == PayerLinkState.Invited).ToListAsync())
            (other.State, other.EndedAt, other.TokenHash) = (PayerLinkState.Ended, work.Now, null);
        work.History($"{name} pays for the household from abroad, up to {Texts.Money(link.MonthlyLimit)} in any 30 days", household: link.HouseholdId);
        await work.Save();
        work.ForgetPayer(link.HouseholdId);
        var household = await work.Household(link.HouseholdId);
        // Version 5.1: the limit that applies now (the new-payer cap) and where automatic yeses go, by whether the payer has a card yet.
        await work.Member(link.HouseholdId, NotificationKind.PayerAdded, null, $"{name} pays for you",
            $"{Texts.PayerPays(name, link.MonthlyLimit, await Cap(work.Db, link, work.Rules))} {await Holds(work.Db, link, name, work.Rules, work.Now)}", "/household#payer");
        await work.Person(link.Payer.UserId, NotificationKind.PayerAdded, null, $"You pay for {household.Name}",
            $"You pay for {household.Name}, up to {Texts.Money(link.MonthlyLimit)} in any 30 days.", $"/payer/h/{link.HouseholdId}");
        await work.Save();
    }

    /// <summary>Counts from the next hold.</summary>
    public static async Task SetLimit(Work work, PayerLink link, decimal limit)
    {
        Validation.Run(v => CheckLimit(v, limit));
        link.MonthlyLimit = limit;
        work.History($"the payer's limit is {Texts.Money(limit)} in any 30 days", household: link.HouseholdId);
        await work.Save();
    }

    private static void CheckLimit(Validation v, decimal limit) =>
        v.Check(limit > 0 && limit <= MaxLimit && decimal.Round(limit, 2) == limit, "limit", $"Enter a limit above 0 and up to {Texts.Money(MaxLimit)}.");

    /// <summary>Invited or Active → Ended by either side. Held orders on the payer's card that are not bound are let go and their wishes asked again.</summary>
    public static async Task End(Work work, PayerLink link, LinkSide by)
    {
        if (link.State == PayerLinkState.Ended)
            throw DomainException.NotNow("This link has ended already.");
        var wasActive = link.State == PayerLinkState.Active;
        (link.State, link.EndedAt, link.EndedBy, link.TokenHash) = (PayerLinkState.Ended, work.Now, by, null);
        await work.Save();
        work.ForgetPayer(link.HouseholdId);
        if (!wasActive)
            return;
        var name = await work.Db.Payers.Where(p => p.Id == link.PayerId).Select(p => p.User.Name).SingleAsync();
        var household = await work.Household(link.HouseholdId);
        var reason = Texts.NoLongerPays(name);
        var (lines, released) = await LetGo(work, link.HouseholdId, link.PayerId!.Value, reason);
        lines.AddRange(await AskedAgain(work, link.HouseholdId, name, reason));
        if (lines.Count > 0)
            lines.Add(NothingTaken);
        work.History($"{name} no longer pays for the household", household: link.HouseholdId);
        await work.Save();
        await work.Member(link.HouseholdId, NotificationKind.PayerEnded, null, $"{name} no longer pays for you",
            string.Join(" ", [$"{name} no longer pays for you. Orders already placed go on with that card.", .. lines]), lines.Count > 0 ? "/pay" : "/household#payer");
        var payerUser = await work.Db.Payers.Where(p => p.Id == link.PayerId).Select(p => p.UserId).SingleAsync();
        // Version 5.1: the payer reads what was let go from its card, and that it still sees the orders it paid for.
        await work.Person(payerUser, NotificationKind.PayerEnded, null, $"You no longer pay for {household.Name}",
            string.Join(" ", new[]
            {
                $"You no longer pay for {household.Name}.",
                released > 0 ? $"{Texts.Money(released)} held on your card for orders not placed yet was let go: nothing is taken for it." : null,
                "Orders already placed go on with your card, and their refunds come back to it. You still see them here.",
            }.OfType<string>()), $"/payer/h/{link.HouseholdId}/orders");
        await work.Save();
    }

    private const string NothingTaken = "Nothing is taken from your card unless you pay.";

    /// <summary>Each Held order of the payer (of one household, or all) whose wish is not bound: released, its wish Yes → Asked with the same deadline.</summary>
    /// <returns>One line per asked row: "Milk 2 l: pay 3.40 by Mon 21 Dec, 20:00, or it is not bought."; and the sum let go.</returns>
    private static async Task<(List<string> Lines, decimal Released)> LetGo(Work work, int? householdId, int payerId, string reason)
    {
        var lines = new List<string>();
        var released = 0m;
        var held = await work.Db.Orders.Include(o => o.Wish.Product).Include(o => o.Group)
            .Where(o => o.PayerId == payerId && o.State == OrderState.Held && (householdId == null || o.HouseholdId == householdId)).OrderBy(o => o.Id).ToListAsync();
        foreach (var order in held.Where(o => !o.Wish.Bound))
        {
            await OrderFlow.Release(work, order);
            released += order.Total;
            var wish = order.Wish;
            if (wish.State == WishState.Yes)
                (wish.State, wish.AskedReason) = (WishState.Asked, reason);
            lines.Add(PayBy(wish, order.Total, order.Group));
        }
        await work.Save();
        return (lines, released);
    }

    private static string PayBy(Wish wish, decimal total, Group group) =>
        $"{wish.Product!.Name} {Texts.Amount(wish.Amount!.Value, wish.Product.Unit)}: pay {Texts.Money(total)} by {Texts.Time(group.AnswerUntil!.Value)}, or it is not bought.";

    /// <summary>
    /// Version 5.1: rows already Asked because of this payer ("Over Dato's monthly limit: pay yourself or ask Dato", "Dato pays by hand for now") get the new reason,
    /// and so do the unread and read lines of their payNeeded notices, so nothing still tells the household to ask a payer who no longer pays.
    /// </summary>
    /// <returns>One "pay … by …" line per such row that can still be paid.</returns>
    private static async Task<List<string>> AskedAgain(Work work, int householdId, string name, string reason)
    {
        string[] stale = [$"Over {name}'s monthly limit: pay yourself or ask {name}", $"{name} pays by hand for now"];
        var asked = await work.Db.Wishes.Include(w => w.Product).Include(w => w.Group)
            .Where(w => w.HouseholdId == householdId && w.State == WishState.Asked && stale.Contains(w.AskedReason!) && w.Group!.State == GroupState.Answering && w.Group.AnswerUntil > work.Now)
            .OrderBy(w => w.Id).ToListAsync();
        if (asked.Count == 0)
            return [];
        foreach (var wish in asked)
            wish.AskedReason = reason;
        var days = asked.Select(w => (DateOnly?)w.Group!.Day).Distinct().ToList();
        var notices = await work.Db.Notifications.Where(n => n.HouseholdId == householdId && n.Kind == NotificationKind.PayNeeded && days.Contains(n.Day)).ToListAsync();
        foreach (var notice in notices.Where(n => n.Lines.Any(l => stale.Any(l.Contains))))
            notice.Lines = [.. notice.Lines.Select(l => stale.Aggregate(l, (text, old) => text.Replace(old, reason)))];
        await work.Save();
        return [.. asked.Select(w => PayBy(w, Money.Line(w.Group!.Price!.Value, w.Amount!.Value), w.Group))];
    }

    public static async Task SaveCard(Work work, Payer payer, string cardRef)
    {
        payer.CardRef = cardRef;
        payer.CardFingerprint = await work.Payments.Test.FingerprintOf(cardRef);
        payer.CardSavedAt = work.Now;
        await work.Save();
    }

    /// <summary>Its automatic holds become Asked, as for a household, except bound ones, which stay held.</summary>
    public static async Task RemoveCard(Work work, Payer payer)
    {
        if (payer.CardRef is not { } card)
            throw DomainException.NotNow("There is no saved test card.");
        await work.Payments.Test.RemoveMethod(card, work.Now);
        (payer.CardRef, payer.CardSavedAt) = (null, null);
        await work.Save();
        var byHousehold = await work.Db.Orders.Where(o => o.PayerId == payer.Id && o.State == OrderState.Held && !o.Wish.Bound).Select(o => o.HouseholdId).Distinct().ToListAsync();
        var name = await work.Db.Users.Where(u => u.Id == payer.UserId).Select(u => u.Name).SingleAsync();
        foreach (var householdId in byHousehold)
        {
            var (lines, _) = await LetGo(work, householdId, payer.Id, $"{name} pays by hand for now");
            await work.Member(householdId, NotificationKind.PayNeeded, null, "Please pay or say no", n => $"{n} prices to pay",
                string.Join(" ", [$"{name} removed the card that paid for you.", .. lines, NothingTaken]), "/pay");
        }
        await work.Save();
    }

    // ---- What a payer does for a household ----

    /// <summary>
    /// Version 5.1: the payer's add form has no highest price, so a product row without one gets the product's recent shop price as its highest price and,
    /// unless the payer chose "ask me", automatic yes (held on the payer's card within its room). Without a recent shop price the row stays as sent.
    /// </summary>
    public static async Task<(decimal? MaxPrice, bool AutoBuy, LimitFrom LimitFrom)> Defaults(Work work, int productId, decimal? maxPrice, bool autoBuy, LimitFrom limitFrom, bool askMe = false)
    {
        if (maxPrice is not null || await GroupFlow.RecentShopPrice(work, productId) is not { } shop)
            return (maxPrice, autoBuy, limitFrom);
        return askMe ? (shop.Price, false, LimitFrom.Typed) : (shop.Price, true, LimitFrom.ShopPrice);
    }

    /// <summary>M-12.4: the household hears what its payer added to its list (payerAdded, to the side that did not act).</summary>
    public static async Task TellAdded(Work work, int householdId, int payerId, IReadOnlyCollection<string> things)
    {
        if (things.Count == 0)
            return;
        var name = await NameOf(work.Db, payerId);
        await work.Member(householdId, NotificationKind.PayerAdded, null, $"{name} added {Texts.List(things)}", _ => $"{name} added to your list",
            Texts.PayerAdded(name, things), "/list");
        await work.Save();
    }

    /// <summary>A row a payer added (M-12.4), not yet Ordered: one-tap Remove for the household and that payer.</summary>
    public static bool CanRemove(Wish wish) =>
        wish.AddedByPayerId is not null && !wish.Bound && wish.State is WishState.Waiting or WishState.InGroup or WishState.Asked or WishState.Yes or WishState.No;

    /// <summary>Only a row a payer added, before Ordered; a payer only its own. A Yes lets its hold go.</summary>
    public static async Task Remove(Work work, Wish wish, Payer? payer)
    {
        // Only while the payer that added it still pays: after its link ends the row is the household's own (version 5.1).
        if (!CanRemove(wish) || wish.AddedByPayerId != (payer?.Id ?? (await Active(work.Db, wish.HouseholdId))?.PayerId))
            throw DomainException.NotNow("Only what the payer added can be removed, until it is ordered.");
        work.History($"removed {wish.Product?.Name ?? $"\"{wish.FreeText}\""} that the payer added", group: wish.GroupId, household: wish.HouseholdId);
        await WishFlow.End(work, wish, wish.GroupId is null ? WishEnd.Cancelled : WishEnd.LeftGroup);
    }

    /// <summary>M-12.3: a payer pays the household's Asked rows only, never over its No. The refusal speaks to the payer as its Pay page does (Texts.ToPayer):
    /// "Tamar said no", not "You said no".</summary>
    public static async Task CheckPayable(Work work, Wish wish, Group? group, Household household, Payer me)
    {
        if (group is not null && wish.State == WishState.Asked && WishFlow.Can(wish, group, work.Now).Pay)
            return;
        var names = await Views.View.PayerNamesOf(work.Db, household.Id);
        var status = Texts.ToPayer(Texts.WishStatus(wish, group, null, work.Now).Text, household.Name, names.GetValueOrDefault(me.Id) ?? "", names.Values);
        throw DomainException.NotNow($"{wish.Product?.Name ?? "This"} cannot be paid any more. {status}");
    }

    /// <summary>A payer's checkout approved: each item is held on the payer's card while it fits the room, checked now, after the lock.</summary>
    public static async Task Paid(Work work, Checkout checkout, int payerId, bool saveCard)
    {
        var payer = await work.Db.Payers.Include(p => p.User).SingleAsync(p => p.Id == payerId);
        var household = await work.Household(checkout.HouseholdId!.Value);
        var link = await Active(work.Db, household.Id);
        var card = payer.CardRef ?? await work.Payments.Test.AddMethod(MethodKind.Card, $"payer:{payer.Id}", foreign: true);
        if (saveCard && payer.CardRef is null)
            await SaveCard(work, payer, card);
        var results = new List<CheckoutItem>();
        foreach (var item in checkout.Items!)
        {
            var wish = await work.Db.Wishes.Include(w => w.Household).Include(w => w.Product).Include(w => w.Group!.WinningBid).Include(w => w.Group!.Product)
                .SingleOrDefaultAsync(w => w.Id == item.WishId && w.HouseholdId == household.Id);
            string? result;
            if (link?.PayerId != payer.Id)
                result = $"You no longer pay for {household.Name}. Nothing is held.";
            else if (wish is null)
                result = "This item does not exist any more.";
            else if (wish.State == WishState.Yes && await work.Db.Orders.AnyAsync(o => o.WishId == wish.Id && o.GroupId == wish.GroupId && o.PayerId == payer.Id && o.State == OrderState.Held))
                result = $"{wish.Product!.Name}: {WishFlow.AlreadyPaid}"; // the payer's own earlier checkout holds it (double tap, two tabs)
            else if (wish.State != WishState.Asked) // M-12.3: the household answered between checkout and approval; its answer stands
                result = $"{wish.Product!.Name}: {household.Name} has answered this already. Nothing is held for it.";
            else if (await Room(work.Db, link, work.Rules, work.Now) is var room && room < Money.Line(item.Price, item.Amount))
                result = $"{wish.Product!.Name}: {Texts.OverLimit(household.Name, room, link.MonthlyLimit)} Nothing is held for it.";
            else
                result = await WishFlow.Pay(work, wish, item, card, payer.Id);
            results.Add(item with { Result = result });
        }
        checkout.Items = results;
        var held = results.Where(r => r.Result is null).ToList();
        if (held.Count > 0)
            await work.Member(household.Id, NotificationKind.Paid, null, $"Held on {payer.User.Name}'s card", n => $"Held on {payer.User.Name}'s card",
                $"{payer.User.Name} paid: {Texts.Money(held.Sum(i => Money.Line(i.Price, i.Amount)))} held for {Texts.Products(held.Count)}. It is taken at the pay deadline.", "/pay");
    }

    // ---- Worker ----

    /// <summary>T: Invited past expires_at → Ended.</summary>
    public static async Task Expire(Work work)
    {
        foreach (var link in await work.Db.PayerLinks.Where(l => l.State == PayerLinkState.Invited && l.ExpiresAt <= work.Now).ToListAsync())
            (link.State, link.EndedAt, link.TokenHash) = (PayerLinkState.Ended, work.Now, null);
        await work.Save();
    }

    /// <summary>
    /// The money of a month: sent = Σ taken − refunded of its orders taken in the month; saved = the savings of its orders paid out in the month (P-17, as the Savings page,
    /// version 5.1: a saving counts when the supplier is paid, so Home and Savings never disagree).
    /// </summary>
    public static async Task<(decimal Sent, decimal Saved)> Month(AppDb db, int payerId, DateTimeOffset from, DateTimeOffset to)
    {
        var sent = await db.Orders.Where(o => o.PayerId == payerId && o.TakenAt >= from && o.TakenAt < to).SumAsync(o => o.Total - o.Refunded);
        var paid = await db.Orders.Where(o => o.PayerId == payerId && o.State == OrderState.PaidOut && o.PaidOutAt >= from && o.PaidOutAt < to)
            .Select(o => new { o.Price, Kept = o.Amount - o.RefundedQuantity, o.Group.ShopPrice }).ToListAsync();
        return (sent, paid.Sum(o => o.ShopPrice is { } shop && o.Kept > 0 ? Money.Saving(shop, o.Price, o.Kept) : 0));
    }

    /// <summary>The next 1st of a month, 10:00, after this time.</summary>
    public static DateTimeOffset MonthAt(DateTimeOffset after)
    {
        var day = Calendar.Day(after);
        var at = Calendar.At(new DateOnly(day.Year, day.Month, 1), new TimeOnly(10, 0));
        return at > after ? at : Calendar.At(new DateOnly(day.Year, day.Month, 1).AddMonths(1), new TimeOnly(10, 0));
    }

    /// <summary>T on the 1st of a month from 10:00: each payer with orders taken in the month before gets payerMonth once.</summary>
    public static async Task TellMonth(Work work)
    {
        if (work.Now < MonthAt(work.Now.AddDays(-1)) || Calendar.Day(work.Now).Day != 1)
            return;
        var start = Calendar.StartOf(new DateOnly(work.Today.Year, work.Today.Month, 1));
        var from = Calendar.StartOf(new DateOnly(work.Today.Year, work.Today.Month, 1).AddMonths(-1));
        var month = from.ToOffset(Calendar.Offset).ToString("MMMM", System.Globalization.CultureInfo.InvariantCulture);
        var payers = await work.Db.Orders.Where(o => o.PayerId != null && (o.TakenAt >= from && o.TakenAt < start || o.PaidOutAt >= from && o.PaidOutAt < start))
            .Select(o => o.PayerId!.Value).Distinct().ToListAsync();
        foreach (var payerId in payers)
        {
            var user = await work.Db.Payers.Where(p => p.Id == payerId).Select(p => p.UserId).SingleAsync();
            if (await work.Db.Notifications.AnyAsync(n => n.UserId == user && n.Kind == NotificationKind.PayerMonth && n.Day == work.Today))
                continue;
            var (sent, saved) = await Month(work.Db, payerId, from, start);
            await work.Person(user, NotificationKind.PayerMonth, work.Today, $"{month} for your family", Texts.PayerMonth(month, sent, saved), "/payer");
        }
        await work.Save();
    }
}
