using System.Text.RegularExpressions;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>The payer abroad (TECHNICAL.md 14.5, M-12): its own pages, and its box on the household's pages. A payer reads a household through the member
/// views with that household as Home, then the payer nulls: never a code, an address, a phone or a member's name.</summary>
public static partial class PayerViews
{
    public static Task<Payer> Me(View v) => v.Db.Payers.AsNoTracking().SingleAsync(p => p.UserId == v.User!.Id);

    public static async Task<C.PayerSelf> Self(View v)
    {
        var me = await Me(v);
        var homes = await v.Db.PayerLinks.Where(l => l.PayerId == me.Id && l.State == PayerLinkState.Active).OrderBy(l => l.AcceptedAt).ThenBy(l => l.Id)
            .Select(l => new C.PayerHouseholdBrief(l.HouseholdId, l.Household.Name, l.Household.Area.Name)).ToListAsync();
        return new C.PayerSelf(me.Id, homes, me.CardRef is not null);
    }

    // ---- The household's side ----

    /// <summary>"Dato pays for your orders, up to …": the limit that applies now, the new-payer cap included (version 5.1).</summary>
    public static async Task<C.HomePayer?> HomeLine(View v, int householdId) =>
        await v.Db.PayerLinks.AsNoTracking().Include(l => l.Payer!.User).SingleOrDefaultAsync(l => l.HouseholdId == householdId && l.State == PayerLinkState.Active) is { } link
            ? new C.HomePayer(link.Payer!.User.Name, Texts.PayerPays(link.Payer.User.Name, link.MonthlyLimit, await PayerFlow.Cap(v.Db, link, v.Rules))) : null;

    /// <summary>The Active link, else a payer's invitation to accept, else the household's own link that waits.</summary>
    public static async Task<C.PayerBox> Box(View v, int householdId)
    {
        var link = await Shown(v.Db, householdId, v.Now);
        // M-12.1, version 5.1: after a link ends the page says so, for EndedDays, until another payer pays.
        var ended = link?.State == PayerLinkState.Active ? null : await v.Db.PayerLinks
            .Where(l => l.HouseholdId == householdId && l.State == PayerLinkState.Ended && l.AcceptedAt != null && l.EndedAt > v.Now.AddDays(-EndedDays))
            .OrderByDescending(l => l.EndedAt).Select(l => new { l.Payer!.User.Name, At = l.EndedAt!.Value }).FirstOrDefaultAsync();
        var endedText = ended is null ? null : Texts.PayerEndedLine(ended.Name, ended.At);
        if (link is null)
            return new C.PayerBox(null, true, endedText);
        var name = link.Payer?.User.Name;
        var active = link.State == PayerLinkState.Active;
        // Version 5.1: an Active link shows the limit that applies now (the new-payer cap) and where automatic yeses are held.
        var cap = active ? await PayerFlow.Cap(v.Db, link, v.Rules) : link.MonthlyLimit;
        var text = active ? Texts.PayerPays(name!, link.MonthlyLimit, cap)
            : link.InvitedBy == LinkSide.Payer ? $"{name} offers to pay for your orders from abroad, up to {Texts.Money(link.MonthlyLimit)} in any 30 days. Accept it until {Texts.Time(link.ExpiresAt)}."
            : $"Your link for someone abroad works until {Texts.Time(link.ExpiresAt)}. Nobody has opened it yet.";
        return new C.PayerBox(new C.PayerLinkView(link.State, name, active || link.InvitedBy == LinkSide.Payer ? cap : null, text,
            link is { State: PayerLinkState.Invited, InvitedBy: LinkSide.Payer }, true, link.Id), false /* version 5.2: no new link while one is Active or an invitation waits */, endedText, active ? await PayerFlow.Holds(v.Db, link, name!, v.Rules, v.Now) : null);
    }

    /// <summary>How long the Household page says that a payer link ended.</summary>
    public const int EndedDays = 30;

    public static Task<PayerLink?> Shown(AppDb db, int householdId, DateTimeOffset now) =>
        db.PayerLinks.Include(l => l.Payer!.User).Where(l => l.HouseholdId == householdId && (l.State == PayerLinkState.Active || l.State == PayerLinkState.Invited && l.ExpiresAt > now))
            .OrderBy(l => l.State == PayerLinkState.Active ? 0 : l.InvitedBy == LinkSide.Payer ? 1 : 2).ThenByDescending(l => l.Id).FirstOrDefaultAsync();

    // ---- The payer's side ----

    /// <summary>
    /// An Active link of this payer, else its newest accepted link that ended, else 404; the view of that household as a payer reads it.
    /// Version 5.1: after the link ended the payer still reads the orders on its card (they go on and refund to it), and nothing else of the household.
    /// </summary>
    /// <returns><c>Say</c>: a sentence written for the household as this payer reads it (<see cref="Texts.ToPayer"/>).</returns>
    public static async Task<(View View, PayerLink Link, Payer Me, Func<string, string> Say)> For(View v, int householdId)
    {
        var me = await Me(v);
        var link = await v.Db.PayerLinks.AsNoTracking()
            .Where(l => l.PayerId == me.Id && l.HouseholdId == householdId && (l.State == PayerLinkState.Active || l.State == PayerLinkState.Ended && l.AcceptedAt != null))
            .OrderBy(l => l.State == PayerLinkState.Active ? 0 : 1).ThenByDescending(l => l.EndedAt).FirstOrDefaultAsync() ?? throw DomainException.NotFound();
        var ended = link.State != PayerLinkState.Active;
        var home = await v.Db.Households.AsNoTracking().Include(h => h.Area).SingleAsync(h => h.Id == householdId);
        var names = await View.PayerNamesOf(v.Db, householdId);
        var myName = names.GetValueOrDefault(me.Id) ?? v.User!.Name;
        return (v with { Home = home, PayerNames = names, AsPayer = true, ActivePayerId = ended ? null : me.Id, OrdersOf = ended ? me.Id : null }, link, me,
            text => Texts.ToPayer(text, home.Name, myName, names.Values));
    }

    /// <summary>The payer's line about a link that ended (version 5.1); null while it is Active.</summary>
    private static string? EndedText(PayerLink link, string household) => link.State == PayerLinkState.Active ? null
        : $"You no longer pay for {household} since {Texts.Time(link.EndedAt!.Value)}. Orders already placed go on with your card, and their refunds come back to it.";

    private static C.Status Say(Func<string, string> say, C.Status status) => status with { Text = say(status.Text) };

    private static C.Delivery? Say(Func<string, string> say, C.Delivery? delivery) => delivery is null ? null : delivery with { Text = say(delivery.Text) };

    private static C.OrderCard Say(Func<string, string> say, C.OrderCard card) => card with { Status = Say(say, card.Status), Delivery = Say(say, card.Delivery) };

    public static async Task<C.PayerHome> Home(View v)
    {
        var me = await Me(v);
        var links = await v.Db.PayerLinks.AsNoTracking().Include(l => l.Household).Where(l => l.PayerId == me.Id && l.State == PayerLinkState.Active)
            .OrderBy(l => l.AcceptedAt).ThenBy(l => l.Id).ToListAsync();
        var homes = new List<C.PayerHomeHousehold>();
        foreach (var link in links)
        {
            var asked = await AskedUntil(v, link.HouseholdId);
            var used = await PayerFlow.Used(v.Db, me.Id, link.HouseholdId, v.Now);
            var room = await PayerFlow.Room(v.Db, link, v.Rules, v.Now);
            var cap = await PayerFlow.Cap(v.Db, link, v.Rules);
            // Version 5.2: the Card page's limit line names the new-payer cap while it applies (M-12.2), counted over all homes it pays for.
            var limitText = cap < link.MonthlyLimit
                ? $"While you are new: {Texts.Money(await PayerFlow.Used(v.Db, me.Id, null, v.Now))} used of {Texts.Money(cap)} in the last 30 days{(links.Count > 1 ? " over all homes you pay for" : "")}. "
                    + $"Your limit of {Texts.Money(link.MonthlyLimit)} for {link.Household.Name} applies after {v.Rules.NewPayerConfirmed} deliveries confirmed by code with no dispute."
                : $"{Texts.Money(used)} used of {Texts.Money(link.MonthlyLimit)} in the last 30 days.";
            homes.Add(new C.PayerHomeHousehold(link.HouseholdId, link.Household.Name, await v.Db.Areas.Where(a => a.Id == link.Household.AreaId).Select(a => a.Name).SingleAsync(),
                link.MonthlyLimit, used, asked.Count, asked.Count > 0
                    ? $"{link.Household.Name}: {(asked.Count == 1 ? "1 price" : $"{asked.Count} prices")} to pay by {Texts.Time(asked.Min(), v.Now)}"
                    : $"{link.Household.Name}: {Texts.PayerRoom(room, cap)}", null, cap, limitText));
        }
        // Version 5.1: a link that ended stays listed for EndedDays, and while orders on the payer's card still go on, so the payer can follow them and their refunds.
        var since = v.Now.AddDays(-EndedDays);
        var ended = await v.Db.PayerLinks.AsNoTracking().Include(l => l.Household.Area)
            .Where(l => l.PayerId == me.Id && l.State == PayerLinkState.Ended && l.AcceptedAt != null
                && !v.Db.PayerLinks.Any(a => a.PayerId == me.Id && a.HouseholdId == l.HouseholdId && (a.State == PayerLinkState.Active || a.State == PayerLinkState.Ended && a.EndedAt > l.EndedAt))
                && (l.EndedAt > since || v.Db.Orders.Any(o => o.PayerId == me.Id && o.HouseholdId == l.HouseholdId && GoingOn.Contains(o.State))))
            .OrderByDescending(l => l.EndedAt).ToListAsync();
        foreach (var link in ended)
        {
            var text = EndedText(link, link.Household.Name)!;
            homes.Add(new C.PayerHomeHousehold(link.HouseholdId, link.Household.Name, link.Household.Area.Name, link.MonthlyLimit,
                await PayerFlow.Used(v.Db, me.Id, link.HouseholdId, v.Now), 0, text, text));
        }
        // A household's link names no payer until it is opened and accepted, so this lists only invitations already tied to this payer.
        var invitations = await v.Db.PayerLinks.Where(l => l.PayerId == me.Id && l.State == PayerLinkState.Invited && l.InvitedBy == LinkSide.Household && l.ExpiresAt > v.Now)
            .Select(l => new C.PayerInvitation(l.Household.Name, l.ExpiresAt)).ToListAsync();
        var card = me.CardRef is { } cardRef && me.CardSavedAt is { } saved ? new C.PayerCard(saved, (await v.Db.TestProviderMethods.Where(m => m.Ref == cardRef).Select(m => (bool?)m.Foreign).SingleOrDefaultAsync()) ?? false) : null;
        var isNew = await PayerFlow.IsNew(v.Db, me.Id, v.Rules);
        var monthStart = Calendar.StartOf(new DateOnly(v.Today.Year, v.Today.Month, 1));
        var (sent, savedMoney) = await PayerFlow.Month(v.Db, me.Id, monthStart, v.Now.AddSeconds(1));
        var month = new DateOnly(v.Today.Year, v.Today.Month, 1).ToString("MMMM", System.Globalization.CultureInfo.InvariantCulture);
        return new C.PayerHome(v.User!.Name, homes, invitations, card, isNew, isNew ? Texts.NewPayer(v.Rules) : null,
            new C.PayerMonth(sent, savedMoney, Texts.PayerMonth(month, sent, savedMoney).Replace("you sent", "so far you sent")), await Record(v, me.Id),
            v.User!.RecoveryAt);
    }

    /// <summary>Orders that still go on: not taken back, paid out, refunded or let go.</summary>
    private static readonly OrderState[] GoingOn = [OrderState.Held, OrderState.Ordered, OrderState.ReadyForPickup, OrderState.HandedOver, OrderState.NobodyHome, OrderState.Confirmed];

    private static Task<List<DateTimeOffset>> AskedUntil(View v, int householdId) =>
        v.Db.Wishes.Where(w => w.HouseholdId == householdId && w.State == WishState.Asked && w.Group!.State == GroupState.Answering && w.Group.AnswerUntil > v.Now)
            .Select(w => w.Group!.AnswerUntil!.Value).ToListAsync();

    /// <summary>Its own claim record (R-6) over all homes it pays for, and its card disputes of the last recordDays.</summary>
    private static async Task<C.PayerRecord> Record(View v, int payerId)
    {
        var from = v.Now.AddDays(-v.Rules.RecordDays);
        var disputes = await v.Db.CardDisputes.Where(d => d.PayerId == payerId && d.CreatedAt >= from).OrderByDescending(d => d.CreatedAt)
            .Join(v.Db.Orders, d => d.OrderId, o => o.Id, (d, o) => new { d.CreatedAt, d.State, d.Amount, d.CountsPayer, d.DecidedAt, Household = o.Household.Name, Product = o.Group.Product.Name })
            .ToListAsync();
        var until = await PayerFlow.StoppedUntil(v.Db, payerId, v.Rules, v.Now);
        return new C.PayerRecord(disputes.Count(d => d.CountsPayer && d.DecidedAt >= from),
            [.. disputes.Select(d => new C.PayerDispute(d.CreatedAt, d.Household, d.Product, d.State, d.State switch
            {
                DisputeState.Open => $"Your bank took back {Texts.Money(d.Amount)}. The bank decides.",
                DisputeState.ForHousehold => $"Decided for you: {Texts.Money(d.Amount)} went back to your card.{(d.CountsPayer ? " It counts on your record." : "")}",
                _ => $"Decided for the supplier: {Texts.Money(d.Amount)} stays paid.",
            }))],
            until is { } u ? new C.AutosStopped(u, $"After {v.Rules.PayerDisputesStop} card disputes decided for you, your automatic yeses stop until {Texts.Day(Calendar.Day(u))}. Pay each order on Pay.") : null);
    }

    public static async Task<C.PayerHousehold> Household(View v, int householdId)
    {
        var (pv, link, me, say) = await For(v, householdId);
        var used = await PayerFlow.Used(v.Db, me.Id, householdId, v.Now);
        var saved = (await Views.Savings.Rows(pv, householdId, Calendar.StartOf(new DateOnly(v.Today.Year, v.Today.Month, 1)), payerId: me.Id)).Sum(r => r.Saved ?? 0);
        // Version 5.1: after the link ended, nothing of the household's list; its orders and savings stay readable.
        if (EndedText(link, pv.Home!.Name) is { } ended)
            return new C.PayerHousehold(householdId, pv.Home.Name, pv.Home.Area.Name, link.MonthlyLimit, used, 0, ended, [], [], saved, ended);
        var room = await PayerFlow.Room(v.Db, link, v.Rules, v.Now);
        var lists = await WishViews.Lists(pv);
        var mine = (await v.Db.Wishes.Where(w => w.HouseholdId == householdId && w.AddedByPayerId == me.Id).Select(w => w.Id).ToListAsync()).ToHashSet();
        var asked = lists.NeedAnswer.Select(w => w.Id).ToHashSet(); // M-12.3: the payer pays Asked rows only
        var wishes = lists.NeedAnswer.Concat(lists.Active)
            .Select(w => w with
            {
                Can = new C.WishCan(false, false, false, false, false, w.Can.Pay && asked.Contains(w.Id), false, false, w.Can.Remove && mine.Contains(w.Id)),
                Status = Say(say, w.Status), AddedBy = w.AddedBy is { } added ? say(added) : null, PaidBy = w.PaidBy is { } paid ? say(paid) : null,
            }).ToList();
        return new C.PayerHousehold(householdId, pv.Home!.Name, pv.Home.Area.Name, link.MonthlyLimit, used, room, Texts.PayerRoom(room, await PayerFlow.Cap(v.Db, link, v.Rules)), wishes,
            [.. (await SubscriptionViews.List(pv)).Select(s => s with { Status = Say(say, s.Status) })], saved);
    }

    public static async Task<C.PayerOrders> Orders(View v, int householdId)
    {
        var (pv, _, _, say) = await For(v, householdId);
        var lists = await OrderViews.Lists(pv);
        return new C.PayerOrders([.. lists.Coming.Select(d => Drop(d) with { Delivery = Say(say, d.Delivery)! })],
            [.. lists.Months.Select(m => m with { Orders = [.. m.Orders.Select(o => Say(say, o))] })], [.. lists.Waiting.Select(o => Say(say, o))]);
    }

    /// <summary>A drop without its code, the captain's code label and the pickup place in the calendar.</summary>
    private static C.DropCard Drop(C.DropCard d) => d with
    {
        Code = null, CodeFor = null, Calendar = d.Calendar with { Place = null },
        Text = d.Text.StartsWith("With your captain") ? $"{d.SupplierName}, {Texts.Day(d.Day)}, via the building's captain" : d.Text,
    };

    public static async Task<C.OrderPage> Order(View v, int householdId, int orderId)
    {
        var (pv, _, _, say) = await For(v, householdId);
        var page = await OrderViews.Page(pv, orderId);
        return page with
        {
            Code = null, LeftCode = null, Captain = null, Calendar = null, SupplierPhone = null, Keep = null, Dispute = null, Problems = [], ClaimRule = "",
            CanGotIt = false, CanReport = false, ReportKinds = [], CanCancel = false, CancelUntil = null, CancelRefund = null, CanRate = false, RateUntil = null, CaptainClaim = null,
            ConfirmedText = page.ConfirmedText is { } text && ConfirmedAt().Match(text) is { Success: true } at ? $"Confirmed by code {at.Value}" : null,
            Status = Say(say, page.Status), Delivery = Say(say, page.Delivery), Refunds = [.. page.Refunds.Select(r => r with { Text = say(r.Text) })],
            PaidBy = page.PaidBy is { } paid ? say(paid) : null, RefundTo = page.RefundTo is { } to ? say(to) : null,
        };
    }

    [GeneratedRegex(@"at \d{1,2}:\d{2}")]
    private static partial Regex ConfirmedAt();

    public static async Task<C.SavingsPage> Savings(View v, int householdId)
    {
        var (pv, _, me, _) = await For(v, householdId);
        return await Views.Savings.Page(pv, me.Id);
    }

    /// <summary>The household's Asked rows as the payer pays them (M-12.3): the household's way, never chosen by the payer; nothing but Pay.
    /// The terms speak to the payer: no "be at home", no address, no captain's name (version 5.1).</summary>
    public static async Task<C.PayPage> Pay(View v, int householdId, string? checkout)
    {
        var (pv, link, _, say) = await For(v, householdId);
        if (link.State != PayerLinkState.Active)
            return new C.PayPage([], 0, 0, [], null, false); // version 5.1: after the link ended there is nothing to pay here
        var page = await PayViews.Page(pv, checkout);
        var home = pv.Home!;
        var wishes = await v.Db.Wishes.Where(w => w.HouseholdId == householdId).Select(w => new { w.Id, w.Way }).ToDictionaryAsync(w => w.Id, w => w.Way);
        var items = page.Items.Select(i =>
        {
            var way = WayFor(wishes.GetValueOrDefault(i.WishId), i.Ways, home);
            var why = way is null ? $"{home.Name} needs to choose door or pickup first."
                : way == Way.Door && (home.Address is null || home.Phone is null) ? $"{home.Name} needs to add an address first." : null;
            return i with
            {
                Way = way, Calendar = null, CanNo = false, CanLower = false, CanKeepWish = false, NextTime = null,
                // M-12.3: the payer pays the household's Asked rows, never over its No
                CanPay = i.CanPay && i.Answer == C.PayAnswer.Asked && why is null, Status = why is not null && i.CanPay && i.Answer == C.PayAnswer.Asked ? new C.Status(Tone.Warn, why) : Say(say, i.Status),
                PaidBy = i.PaidBy is { } paid ? say(paid) : null,
            };
        }).ToList();
        List<string> terms = page.Terms.Count == 0 ? [] :
        [
            // The payer pays here with its own card; the household's card sentence (which may name the payer) is not its.
            ("Your card is only held now, not charged. " + page.Terms[0][(page.Terms[0].IndexOf(" The payment provider", StringComparison.Ordinal) + 1)..])
                .Replace("until then you can say no", $"until then {home.Name} can say no").Replace("After the order you cannot cancel.", "After the order it cannot be cancelled."),
            $"{home.Name} receives the delivery. If nobody is at home twice or it is not collected, the money is not returned.",
            $"If the goods do not come, are missing or bad, {home.Name} reports it, and the money comes back to the card that paid it, your card for what you pay, by the rules in How it works.",
        ];
        return page with
        {
            Items = items, NeedsAddress = false, ToPayTotal = items.Where(i => i.CanPay && i.Answer == C.PayAnswer.Asked).Sum(i => i.Total), Terms = terms,
            HeldText = page.HeldText is { } held ? say(held) : null,
            // Version 5.2: the payer approved on its own foreign card, never "your test card" (the household's).
            Checkout = page.Checkout is { } c ? c with { Text = c.Text.Replace("your test card", "your card") } : null,
        };
    }

    /// <summary>The household's chosen way, else its preferred way when the winner offers it, else the only way.</summary>
    public static Way? WayFor(Way? chosen, List<Way> ways, Data.Household home) =>
        chosen is { } c && ways.Contains(c) ? c : ways.Contains(home.Prefers) && !Map.AskDelivery(home) ? home.Prefers : ways.Count == 1 ? ways[0] : null;
}
