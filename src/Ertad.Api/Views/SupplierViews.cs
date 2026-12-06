using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>What suppliers see (TECHNICAL.md 15) and the public profile. Never who else bid, never single highest prices, households only on own accepted orders (section 10).</summary>
public static class SupplierViews
{
    private const int EndedDays = 7, ContactDays = 14, ProfileTexts = 20, NewBelow = 3;

    // ---- Public ----

    public static async Task<Dictionary<int, C.SupplierBrief>> Briefs(View v, IReadOnlyCollection<int> ids)
    {
        var suppliers = await v.Db.Suppliers.AsNoTracking().Where(s => ids.Contains(s.Id)).Select(s => new { s.Id, s.Name }).ToListAsync();
        var stars = (await v.Db.Orders.Where(o => o.Stars != null && ids.Contains(o.SupplierOrder!.SupplierId)).Select(o => new { o.SupplierOrder!.SupplierId, Stars = o.Stars!.Value }).ToListAsync())
            .ToLookup(o => o.SupplierId);
        var done = (await v.Db.SupplierOrders.Where(s => s.State == SupplierOrderState.Done && ids.Contains(s.SupplierId)).GroupBy(s => s.SupplierId)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync()).ToDictionary(x => x.Key, x => x.Count);
        return suppliers.ToDictionary(s => s.Id, s =>
        {
            var list = stars[s.Id].Select(x => x.Stars).ToList();
            return new C.SupplierBrief(s.Id, s.Name, list.Count == 0 ? null : Math.Round((decimal)list.Average(), 1), list.Count, done.GetValueOrDefault(s.Id) < NewBelow);
        });
    }

    public static async Task<C.SupplierProfile> Profile(View v, int id)
    {
        var s = await v.Db.Suppliers.AsNoTracking().Include(x => x.PickupPoints).SingleOrDefaultAsync(x => x.Id == id) ?? throw DomainException.NotFound();
        var areas = await v.Db.Areas.Where(a => s.AreaIds.Contains(a.Id)).OrderBy(a => a.Name).Select(a => a.Name).ToListAsync();
        var done = await v.Db.SupplierOrders.Where(x => x.SupplierId == id && x.State == SupplierOrderState.Done).Select(x => x.Id).ToListAsync();
        var late = await v.Db.RecordEvents.CountAsync(r => r.SupplierId == id && r.Kind == RecordKind.Late && done.Contains(r.SupplierOrderId));
        var rated = await v.Db.Orders.Where(o => o.SupplierOrder!.SupplierId == id && o.Stars != null).OrderByDescending(o => o.RatedAt)
            .Select(o => new { Stars = o.Stars!.Value, o.RatingText, o.RatedAt }).ToListAsync();
        List<Way> ways = [];
        if (s.DoorAreaIds.Count > 0)
            ways.Add(Way.Door);
        if (s.PickupPoints.Any(p => p.Active))
            ways.Add(Way.Pickup);
        return new C.SupplierProfile(s.Id, s.Name, s.Categories, areas, ways, done.Count, done.Count == 0 ? null : (done.Count - late) * 100 / done.Count,
            rated.Count == 0 ? null : Math.Round((decimal)rated.Average(r => r.Stars), 1), rated.Count, done.Count < NewBelow,
            [.. rated.Where(r => r.RatingText is not null).Take(ProfileTexts).Select(r => new C.ProfileText(r.Stars, r.RatingText!, Calendar.Day(r.RatedAt!.Value)))]);
    }

    public static async Task<C.SupplierTerms> Terms(View v)
    {
        var r = v.Rules;
        var categories = await v.Db.Categories.AsNoTracking().OrderBy(c => c.Key).Select(c => new C.CategoryTerm(c.Key, r.CommissionOn ? c.CommissionPercent : 0)).ToListAsync();
        return new C.SupplierTerms(categories, r.CommissionOn,
            r.PlansOn ? [
                new C.PlanTerm(Plan.Free, 0, r.FreeAuctions, r.FreeAreas, 0, $"Free: bid in up to {r.FreeAuctions} auctions a month, in up to {r.FreeAreas} areas."),
                new C.PlanTerm(Plan.Pro, r.ProFee, null, null, r.ProReduction, $"Pro: {Texts.Money(r.ProFee)} per 30 days, no limits, {r.ProReduction:0.##} point lower commission."),
            ] : null,
            $"You are paid per order when its report time of {r.ReportHours} hours after delivery ends and no problem is open: what the household paid, minus refunds, minus the commission. All payments go through the test provider in this version.",
            [
                "R-1: A household says no, or the group stops, before money is taken: the hold is let go.",
                "R-2: You decline or cancel and nobody takes over, the order is not delivered, or the household cancels after a takeover changed its terms: full refund.",
                "R-3: You hand over less: refund of the price times the missing amount.",
                $"R-4, R-5: A problem you accept, or do not answer in {r.SupplierAnswerHours} hours: refund of the amount concerned.",
                $"R-6: A problem you dispute: Ertad decides within {r.DecideDays} days.",
                $"R-7: Not collected, or nobody at home twice: no refund; you are paid when the report time ends.",
            ],
            [
                $"{r.SuspendMissed} missed orders in {r.RecordDays} days suspend your account for {r.SuspendDays} days.",
                $"{r.SuspendLate} late orders among your last 10 suspend your account.",
                $"An average rating below {r.SuspendRatingBelow:0.0} over your last 10 rated orders, with at least {r.SuspendMinRatings} ratings, suspends your account.",
            ]);
    }

    // ---- Auctions (S-2, S-3) ----

    private static bool Serves(Supplier s, Group g) => s.State == SupplierState.Active && s.Categories.Contains(g.Product.Category) && s.AreaIds.Contains(g.AreaId);

    private static async Task<List<(GroupFacts Facts, Bid? Own)>> Auctions(View v, IQueryable<Group> query)
    {
        var s = v.Supplier!;
        var facts = await GroupViews.Load(v, query);
        var own = (await v.Db.Bids.AsNoTracking().Where(b => b.SupplierId == s.Id && facts.Select(f => f.Group.Id).Contains(b.GroupId)).ToListAsync()).ToDictionary(b => b.GroupId);
        return [.. facts.Select(f => (f, own.GetValueOrDefault(f.Group.Id)))
            .Where(x => x.Item2 is not null || x.f.Group.Eligible.Contains(s.Id) || (x.f.Group.State == GroupState.Open && Serves(s, x.f.Group)))];
    }

    private static C.AuctionRow Row((GroupFacts Facts, Bid? Own) x)
    {
        var (f, own) = x;
        var g = f.Group;
        var leader = f.Leader;
        return new C.AuctionRow(g.Id, g.Code, Map.Product(g.Product), g.Area.Name, g.Day, g.State, g.OpensAt, g.EndsAt, f.Households, f.Quantity, f.Automatic, g.Ceiling,
            g.State == GroupState.Auction ? f.Lowest : g.Price, f.Active.Count, own is null ? null : own.At(f.Quantity),
            own is not null && (g.State == GroupState.Auction ? leader?.BidId == own.Id : g.WinningBidId == own.Id), own?.State);
    }

    public static async Task<C.AuctionsPage> AuctionsPage(View v)
    {
        var s = v.Supplier!;
        var from = v.Now.AddDays(-EndedDays);
        var rows = await Auctions(v, v.Db.Groups.Where(g => g.State == GroupState.Open || g.State == GroupState.Auction || (g.EndsAt >= from && g.Rules != null))
            .OrderBy(g => g.EndsAt ?? g.OpensAt).ThenBy(g => g.Id));
        var usage = v.Rules.PlansOn && await BidFlow.PlanOf(v.Db, s.Id, v.Now) == Plan.Free ? new C.Usage(await BidFlow.AuctionsThisMonth(v.Db, s.Id, v.Now), v.Rules.FreeAuctions) : null;
        return new C.AuctionsPage(usage,
            [.. rows.Where(x => x.Facts.Group.State == GroupState.Open).Select(Row)],
            [.. rows.Where(x => x.Facts.Group.State == GroupState.Auction).Select(Row)],
            [.. rows.Where(x => x.Facts.Group.State is not (GroupState.Open or GroupState.Auction)).OrderByDescending(x => x.Facts.Group.EndsAt).Select(Row)],
            "Interested households are not yet bound. You are paid for what households pay for.");
    }

    public static async Task<C.AuctionPage> AuctionPage(View v, int groupId)
    {
        var s = v.Supplier!;
        var x = (await Auctions(v, v.Db.Groups.Where(g => g.Id == groupId))).SingleOrDefault();
        if (x.Facts is null || x.Own?.State == BidState.Declined)
            throw DomainException.NotFound();
        var (f, own) = x;
        var g = f.Group;
        var row = Row(x);
        var versions = await v.Db.BidVersions.AsNoTracking().Where(b => v.Db.Bids.Any(bid => bid.Id == b.BidId && bid.GroupId == g.Id)).OrderByDescending(b => b.At).ThenByDescending(b => b.Id)
            .Select(b => new { b.Price, b.At, b.BidId }).ToListAsync();
        var history = versions.Select(b => new C.BidHistory(b.Price, b.At, b.BidId == own?.Id)).ToList();
        var point = own?.PickupPointId is { } pid ? s.PickupPoints.SingleOrDefault(p => p.Id == pid) : null;
        var myBid = own is null ? null : new C.BidView(own.Id, own.State, own.Price, own.Steps, own.Minimum, own.DeliveryDay, Map.Window(own.DoorFrom, own.DoorTo), Map.Point(point),
            own.CommissionPercent, own.PlacedAt, own.At(f.Quantity));
        var rules = g.Rules ?? v.Rules;
        string? cannot = g.State switch
        {
            GroupState.Open => $"Bidding opens {Texts.Time(g.OpensAt)}.",
            GroupState.Auction when v.Now >= g.EndsAt => "The auction has ended.",
            GroupState.Auction when s.State == SupplierState.Suspended => $"Your account is suspended until {Texts.Time(s.SuspendedUntil!.Value)}. You cannot bid.",
            GroupState.Auction when !g.Eligible.Contains(s.Id) => "You cannot bid here: when the auction opened you did not serve this category and area.",
            GroupState.Auction when s.PayoutRef is null => "Connect a payout account first (Money).",
            GroupState.Auction when own is { State: BidState.Removed } => "Your bid in this auction was removed.",
            GroupState.Auction => null,
            _ => "The auction has ended.",
        };
        C.BidForm? form = null;
        if (cannot is null)
        {
            var limits = await BidFlow.Limits(v.Db, g, f.Active);
            var rate = own?.CommissionPercent ?? await BidFlow.RateFor(v.Db, g, s.Id, v.Now);
            form = new C.BidForm(limits.MaxPrice, rate,
                $"Your commission here is {rate:0.##} %. It is fixed at your first bid and stays when you lower it.",
                [.. Calendar.BidDays(g.Day, g.ClosesAt, rules)], s.DoorAreaIds.Contains(g.AreaId) ? Map.Window(s.DoorFrom, s.DoorTo) : null,
                [.. s.PickupPoints.Where(p => p.Active).Select(p => Map.Point(p)!)], limits.MinimumMost);
        }
        string? result = g.Price is null || own is null ? null
            : own.Id == g.WinningBidId ? Won(g, f.Order, s.Id)
            : own.State == BidState.TookOver ? "You took over this order. Its state is under Orders."
            : $"Another supplier won at {Texts.PricePer(g.Price.Value, g.Product.Unit)}. Your bid may still be offered the order at that price if the winner cannot take it.";
        List<string> ruleTexts =
        [
            "The lowest price at the end wins. Equal prices: the bid whose present version was placed first leads.",
            $"A bid in the last {rules.AntiSnipingMinutes} minutes moves the end to {rules.AntiSnipingMinutes} minutes after it, at most {rules.AntiSnipingMaxMinutes} minutes after the planned end.",
            "A bid cannot be withdrawn. It binds until the auction ends; after that only the winner is bound.",
            "The winning price holds for any paid quantity at or above your minimum, also below the quantity of your lower price.",
        ];
        return new C.AuctionPage(row.GroupId, row.Code, row.Product, row.AreaName, row.Day, row.State, row.OpensAt, row.EndsAt, row.Households, row.Quantity, row.AutomaticAtLowest, row.Ceiling,
            row.Lowest, row.Bids, row.MyPrice, row.Leading, f.SupplierStateText(GroupViews.Named(v, f), rules), history, myBid, form, cannot, result, ruleTexts);
    }

    /// <summary>The winner's sentence after the end, by the state of its supplier order. Q1 and the ordered quantity, never "now".</summary>
    private static string Won(Group g, SupplierOrder? so, int me)
    {
        var unit = g.Product.Unit;
        var won = $"You won at {Texts.PricePer(g.Price!.Value, unit)}, for {Texts.Amount(g.QuantityAtEnd ?? 0, unit)} at the end.";
        if (so is null)
            return g.State == GroupState.Stopped ? $"{won} The group stopped: {Texts.Stopped(g.StopReason ?? StopReason.NobodyPaid)}"
                : $"{won} The order comes after households have paid, at {Texts.Time(g.AnswerUntil!.Value)}.";
        var ordered = $"{won} {Texts.Amount(so.Quantity, unit)} was ordered.";
        if (so.SupplierId != me)
            return $"{ordered} The order was passed on to another supplier.";
        return so.State switch
        {
            SupplierOrderState.WaitingToAccept => $"{ordered} Accept it by {Texts.Time(so.AcceptUntil!.Value)} under Orders.",
            SupplierOrderState.Accepted => $"{ordered} Deliver on {Texts.Day(so.Bid.DeliveryDay)}; see Orders.",
            SupplierOrderState.Delivering => $"{ordered} Delivery has started; see Orders.",
            SupplierOrderState.Done => $"{ordered} Delivered.",
            _ => $"{ordered} The order was cancelled: {Texts.RefundName(so.CancelReason ?? RefundReason.SupplierCancelled)}.",
        };
    }

    // ---- Supplier orders (S-4) ----

    /// <summary>The supplier orders this supplier may see: current, passed on by it, or offered to it.</summary>
    private static IQueryable<SupplierOrder> Mine(View v) => v.Db.SupplierOrders.Where(so => so.SupplierId == v.Supplier!.Id
        || v.Db.PassOns.Any(p => p.SupplierOrderId == so.Id && p.SupplierId == v.Supplier.Id)
        || v.Db.Bids.Any(b => b.GroupId == so.GroupId && b.SupplierId == v.Supplier.Id && b.State == BidState.Offered));

    /// <param name="Held">Per order: the open or disputed problem that holds its payout back.</param>
    private sealed record SoFacts(SupplierOrder So, List<Order> Orders, bool PassedOnByMe, Bid? OfferedToMe, PassOn? PassOn, Dictionary<int, Problem> Held);

    /// <summary>The open or disputed problem of each order: OrderFlow.PayOut waits for it. Of several, the one that ends last.</summary>
    private static async Task<Dictionary<int, Problem>> HeldBy(View v, List<int> orderIds) =>
        (await v.Db.Problems.AsNoTracking().Include(p => p.Order.Household)
            .Where(p => orderIds.Contains(p.OrderId) && (p.State == ProblemState.Open || p.State == ProblemState.Disputed)).ToListAsync())
        .GroupBy(p => p.OrderId).ToDictionary(g => g.Key, g => g.MaxBy(HeldUntil)!);

    /// <summary>Open: the supplier answers by then, else it is accepted. Disputed: Ertad decides by then at the latest.</summary>
    private static DateTimeOffset HeldUntil(Problem p) => p.State == ProblemState.Disputed ? p.DecideUntil!.Value : p.AnswerUntil;

    private static string HeldText(Problem p) => $"Held: {p.Order.Household.Name} reported a problem. " + (p.State == ProblemState.Disputed
        ? $"Ertad decides by {Texts.Time(HeldUntil(p))}." : $"Answer it by {Texts.Time(HeldUntil(p))} under Problems, or it is accepted.") + " A refund lowers the payout.";

    private static async Task<List<SoFacts>> LoadOrders(View v, IQueryable<SupplierOrder> query)
    {
        var s = v.Supplier!;
        var list = await query.AsNoTracking().Include(so => so.Group.Product).Include(so => so.Group.Area).Include(so => so.Bid.PickupPoint).OrderByDescending(so => so.Id).ToListAsync();
        var ids = list.Select(so => so.Id).ToList();
        var orders = (await v.Db.Orders.AsNoTracking().Include(o => o.Household).Where(o => ids.Contains(o.SupplierOrderId!.Value)).OrderBy(o => o.Id).ToListAsync()).ToLookup(o => o.SupplierOrderId!.Value);
        var passOns = (await v.Db.PassOns.AsNoTracking().Where(p => ids.Contains(p.SupplierOrderId)).ToListAsync()).ToLookup(p => p.SupplierOrderId);
        var groupIds = list.Select(so => so.GroupId).ToList();
        var offered = (await v.Db.Bids.AsNoTracking().Include(b => b.PickupPoint).Where(b => groupIds.Contains(b.GroupId) && b.SupplierId == s.Id && b.State == BidState.Offered).ToListAsync())
            .ToDictionary(b => b.GroupId);
        var held = await HeldBy(v, [.. orders.SelectMany(g => g).Select(o => o.Id)]);
        return [.. list.Select(so => new SoFacts(so, [.. orders[so.Id]], passOns[so.Id].Any(p => p.SupplierId == s.Id), offered.GetValueOrDefault(so.GroupId), passOns[so.Id].FirstOrDefault(),
            held))];
    }

    private static C.SupplierOrderRow Row(View v, SoFacts x)
    {
        var (so, orders) = (x.So, x.Orders);
        var bid = x.OfferedToMe ?? so.Bid;
        var counted = orders.Where(o => o.State != OrderState.Released).ToList();
        var total = counted.Sum(o => o.Kept);
        var commission = counted.Sum(o => o.Commission ?? Domain.Money.Commission(o.Kept, bid.CommissionPercent));
        var current = so.SupplierId == v.Supplier!.Id && !x.PassedOnByMe;
        var state = x.OfferedToMe is not null || x.PassedOnByMe && so.State == SupplierOrderState.WaitingToAccept ? SupplierOrderState.WaitingToAccept : so.State;
        var acceptUntil = x.OfferedToMe?.OfferUntil ?? (current ? so.AcceptUntil : null);
        var done = counted.Count(Delivered);
        var status = x.OfferedToMe is { } offer ? new C.Status(Tone.Warn, $"Offered to you at {Texts.PricePer(so.Price, so.Group.Product.Unit)}. Accept by {Texts.Time(offer.OfferUntil!.Value)}.")
            : x.PassedOnByMe ? new C.Status(Tone.Neutral, $"Passed on {Texts.Time(x.PassOn!.At)}.")
            : so.State switch
            {
                SupplierOrderState.WaitingToAccept => new C.Status(Tone.Warn, $"Accept by {Texts.Time(so.AcceptUntil!.Value)}."),
                SupplierOrderState.Accepted or SupplierOrderState.Delivering when NothingToDeliver(x) => AllDelivered(counted, bid.CommissionPercent, x.Held, v.Now),
                SupplierOrderState.Accepted => new C.Status(Tone.Good, $"Accepted. Deliver on {Texts.Day(so.Bid.DeliveryDay)}."),
                SupplierOrderState.Delivering => new C.Status(Tone.Good, $"Delivering: {done} of {counted.Count} done."),
                SupplierOrderState.Done => new C.Status(Tone.Neutral, "Done."),
                _ => new C.Status(Tone.Bad, $"Cancelled: {Texts.RefundName(so.CancelReason ?? RefundReason.SupplierCancelled)}."),
            };
        return new C.SupplierOrderRow(so.Id, so.GroupId, Map.Product(so.Group.Product), so.Group.Area.Name, state, bid.Id != so.Group.WinningBidId, so.Quantity, counted.Count, so.Price,
            total, commission, total - commission, bid.DeliveryDay, WishFlow.Ways(bid), acceptUntil, status);
    }

    /// <summary>Handed over (with or without code, or marked not collected) or ended: the supplier has nothing more to do for it.</summary>
    private static bool Delivered(Order o) => o.IsEnded || o.State is OrderState.Confirmed or OrderState.NotCollected or OrderState.HandedOver;

    /// <summary>The current supplier delivered every order, and the payouts are still to come.</summary>
    private static bool NothingToDeliver(SoFacts x) => x.OfferedToMe is null && !x.PassedOnByMe && x.So.State is SupplierOrderState.Accepted or SupplierOrderState.Delivering
        && x.Orders.Where(o => o.State != OrderState.Released).ToList() is { Count: > 0 } counted && counted.All(Delivered);

    /// <summary>The payouts still to come: those an open problem holds back apart, with its answer or decision time (OrderFlow.PayOut waits for it).</summary>
    private static C.Status AllDelivered(List<Order> counted, decimal percent, Dictionary<int, Problem> held, DateTimeOffset now)
    {
        var waiting = counted.Where(o => o.State != OrderState.PaidOut && o.State != OrderState.Refunded).ToList();
        if (waiting.Count == 0)
            return new C.Status(Tone.Good, "All delivered and paid out.");
        string Payout(IEnumerable<Order> some) => Texts.Money(some.Sum(o => o.Payout ?? Domain.Money.Payout(o.Kept, Domain.Money.Commission(o.Kept, percent))));
        var free = waiting.Where(o => !held.ContainsKey(o.Id)).ToList();
        var problems = waiting.Where(o => held.ContainsKey(o.Id)).Select(o => held[o.Id]).ToList();
        List<string> texts = ["All delivered."];
        if (free.Count > 0)
            texts.Add(free.Any(o => o.ReportUntil is null)
                ? $"A payout of {Payout(free)} comes when the households have confirmed and the report time has ended, if no problem is reported."
                : free.Max(o => o.ReportUntil!.Value) is var by && by > now ? $"A payout of {Payout(free)} comes by {Texts.Time(by)}, if no problem is reported."
                : $"A payout of {Payout(free)} is being made.");
        if (problems.Count > 0)
        {
            texts.Add($"A payout of at most {Payout(waiting.Where(o => held.ContainsKey(o.Id)))} is held while a problem is open; a refund lowers it.");
            var open = problems.Where(p => p.State == ProblemState.Open).ToList();
            if (open.Count > 0)
                texts.Add($"Answer {(open.Count == 1 ? "it" : "them")} by {Texts.Time(open.Max(HeldUntil))} under Problems, or {(open.Count == 1 ? "it is" : "they are")} accepted.");
            if (problems.Any(p => p.State == ProblemState.Disputed))
                texts.Add($"Ertad decides by {Texts.Time(problems.Where(p => p.State == ProblemState.Disputed).Max(HeldUntil))}.");
        }
        return new C.Status(problems.Count > 0 ? Tone.Warn : Tone.Good, string.Join(" ", texts));
    }

    public static async Task<C.SupplierOrderLists> OrderLists(View v)
    {
        var all = (await LoadOrders(v, Mine(v))).Select(x => (x, Row: Row(v, x))).ToList();
        return new C.SupplierOrderLists(
            [.. all.Where(a => a.Row.State == SupplierOrderState.WaitingToAccept && !a.x.PassedOnByMe).Select(a => a.Row)],
            [.. all.Where(a => a.Row.State is SupplierOrderState.Accepted or SupplierOrderState.Delivering && !a.x.PassedOnByMe && !NothingToDeliver(a.x)).Select(a => a.Row)],
            [.. all.Where(a => a.Row.State is SupplierOrderState.Done or SupplierOrderState.Cancelled || a.x.PassedOnByMe).Select(a => a.Row)],
            [.. all.Where(a => NothingToDeliver(a.x)).Select(a => a.Row)]);
    }

    public static async Task<C.SupplierOrderPage> OrderPage(View v, int id)
    {
        var x = (await LoadOrders(v, Mine(v).Where(so => so.Id == id))).SingleOrDefault() ?? throw DomainException.NotFound();
        var (so, orders) = (x.So, x.Orders);
        var row = Row(v, x);
        var current = so.SupplierId == v.Supplier!.Id && !x.PassedOnByMe;
        var accepted = current && so.State is not SupplierOrderState.WaitingToAccept && so.AcceptedAt is not null;
        var bid = x.OfferedToMe ?? so.Bid;
        var winnerWaiting = current && so.State == SupplierOrderState.WaitingToAccept && v.Now < so.AcceptUntil;
        var offerOpen = x.OfferedToMe is { } o && v.Now < o.OfferUntil;
        var can = new C.SupplierOrderCan(winnerWaiting || offerOpen, winnerWaiting || offerOpen,
            current && so.State == SupplierOrderState.Accepted && v.Now < Calendar.StartOf(so.Bid.DeliveryDay));
        return new C.SupplierOrderPage(row.Id, row.GroupId, row.Product, row.AreaName, row.State, row.Takeover, row.Quantity, row.Households, row.Price, row.Total, row.Commission, row.Payout,
            row.DeliveryDay, row.Ways, row.AcceptUntil, row.Status, Map.Window(bid.DoorFrom, bid.DoorTo), Map.Point(bid.PickupPoint),
            accepted ? [.. orders.Where(o => o.State != OrderState.Released).Select(o => Delivery(v, o, so, x.Held.GetValueOrDefault(o.Id)))] : [],
            can, offerOpen ? "Declining an offered order does not count against you." : "Declining counts as a missed order.",
            x.PassedOnByMe || (current && x.PassOn is not null) ? new C.PassedOn(x.PassOn!.At, x.PassOn.Reason) : null, NothingToDeliver(x));
    }

    /// <param name="held">The open or disputed problem of the order, if any: its payout waits for it.</param>
    public static C.DeliveryRow Delivery(View v, Order o, SupplierOrder so, Problem? held = null)
    {
        var contact = o.EndedAt is not { } ended || v.Now < ended.AddDays(ContactDays);
        var door = o.Way == Way.Door && contact;
        var limit = OrderFlow.HandoverLimit(o);
        var open = v.Now < limit;
        var dayStarted = v.Now >= Calendar.StartOf(o.DeliveryDay!.Value);
        var can = new C.DeliveryCan(
            o.State is OrderState.Ordered or OrderState.ReadyForPickup or OrderState.NobodyHome && open && o.WrongCodes < OrderFlow.MaxWrongCodes,
            o.State is OrderState.Ordered or OrderState.NobodyHome && open,
            o.Way == Way.Door && open && (o.State == OrderState.Ordered && dayStarted
                || o.State == OrderState.NobodyHome && v.Now >= Calendar.StartOf(o.SecondTryDay!.Value)),
            o.Way == Way.Pickup && o.State == OrderState.Ordered && dayStarted && open);
        var status = o.State switch
        {
            OrderState.Ordered => new C.Status(Tone.Neutral, $"To deliver on {Texts.Day(o.DeliveryDay.Value)}."),
            OrderState.NobodyHome => new C.Status(Tone.Warn, $"Nobody at home. Second try on {Texts.Day(o.SecondTryDay!.Value)}."),
            OrderState.ReadyForPickup => new C.Status(Tone.Neutral, "Ready for pickup."),
            OrderState.HandedOver => new C.Status(Tone.Neutral, "Handed over without code. The household confirms."),
            OrderState.Confirmed => new C.Status(Tone.Good, $"Confirmed{(o.Late ? ", late" : "")}."),
            OrderState.NotCollected => new C.Status(Tone.Warn, "Not collected."),
            OrderState.PaidOut => new C.Status(Tone.Good, "Paid out."),
            _ => new C.Status(Tone.Bad, $"{Texts.OrderStateName(o.State)}."),
        };
        if (held is not null)
            status = new C.Status(Tone.Warn, $"{status.Text} {HeldText(held)}");
        _ = so;
        return new C.DeliveryRow(o.Id, o.Amount, o.Way, contact ? o.Household.Name : null, door ? o.Address ?? o.Household.Address : null, door ? o.Phone ?? o.Household.Phone : null,
            o.State, status, o.Delivered, o.SecondTryDay, can);
    }

    /// <summary>The order of a delivery code, only among the own accepted orders that still use a code.</summary>
    public static async Task<C.CodeHit?> Code(View v, string code)
    {
        var o = await v.Db.Orders.AsNoTracking().Include(x => x.Household).Include(x => x.Group.Product).Include(x => x.SupplierOrder)
            .Where(x => x.Code == code && x.SupplierOrder!.SupplierId == v.Supplier!.Id && OrderFlow.WithCode.Contains(x.State)
                && (x.SupplierOrder.State == SupplierOrderState.Accepted || x.SupplierOrder.State == SupplierOrderState.Delivering)).OrderBy(x => x.Id).FirstOrDefaultAsync();
        return o is null ? null : new C.CodeHit(o.SupplierOrderId!.Value, Map.Product(o.Group.Product), Delivery(v, o, o.SupplierOrder!));
    }

    // ---- Problems, money, profile ----

    public static async Task<List<C.SupplierProblem>> Problems(View v)
    {
        var s = v.Supplier!;
        var problems = await v.Db.Problems.AsNoTracking().Include(p => p.Order.Group.Product).Include(p => p.Order.Household)
            .Where(p => p.Order.SupplierOrder!.SupplierId == s.Id).OrderBy(p => p.State == ProblemState.Open ? 0 : 1).ThenByDescending(p => p.Id).ToListAsync();
        return [.. problems.Select(p => Problem(v, p))];
    }

    public static C.SupplierProblem Problem(View v, Problem p) => new(p.Id, p.OrderId, Map.Product(p.Order.Group.Product), p.Order.Household.Name, p.Kind, p.Quantity, p.Text,
        p.Refund ?? Math.Min(Domain.Money.Line(p.Order.Price, p.Quantity), p.Order.Total - p.Order.Refunded), p.State, p.AnswerUntil, p.SupplierReason,
        p.State == ProblemState.Decided ? (p.DecidedQuantity is null ? $"Refused: {p.AdminReason}" : $"{Texts.Money(p.Refund ?? 0)} refunded: {p.AdminReason}") : null,
        p.State == ProblemState.Open && v.Now < p.AnswerUntil);

    public static async Task<C.SupplierMoney> Money(View v, DateOnly? from, DateOnly? to)
    {
        var s = v.Supplier!;
        var first = from ?? new DateOnly(v.Today.Year, v.Today.Month, 1);
        var last = to ?? first.AddMonths(1).AddDays(-1);
        var (start, end) = (Calendar.StartOf(first), Calendar.EndOf(last));
        var orders = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).Include(o => o.SupplierOrder!.Bid)
            .Where(o => o.SupplierOrder!.SupplierId == s.Id && o.TakenAt >= start && o.TakenAt < end).OrderBy(o => o.TakenAt).ThenBy(o => o.Id).ToListAsync();
        var coming = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).Include(o => o.SupplierOrder!.Bid)
            .Where(o => o.SupplierOrder!.SupplierId == s.Id && (o.State == OrderState.HandedOver || o.State == OrderState.Confirmed || o.State == OrderState.NotCollected))
            .OrderBy(o => o.ReportUntil == null).ThenBy(o => o.ReportUntil).ThenBy(o => o.Id).ToListAsync();
        var paid = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product)
            .Where(o => o.SupplierOrder!.SupplierId == s.Id && o.State == OrderState.PaidOut && o.PaidOutAt >= start && o.PaidOutAt < end).OrderByDescending(o => o.PaidOutAt).ThenBy(o => o.Id).ToListAsync();
        var ids = orders.Concat(coming).Select(o => o.Id).Distinct().ToList();
        var failed = await Ertad.Payments.Payments.Open(v.Db).Where(p => p.Kind == PaymentKind.Payout && ids.Contains(p.OrderId!.Value)).Select(p => p.OrderId!.Value).ToListAsync();
        var held = await HeldBy(v, ids);
        C.MoneyRow Row(Order o, decimal? commission, decimal? payout)
        {
            var problem = held.GetValueOrDefault(o.Id);
            var state = o.State == OrderState.PaidOut ? C.MoneyRowState.Paid : o.State == OrderState.Refunded ? C.MoneyRowState.Refunded : failed.Contains(o.Id) ? C.MoneyRowState.Failed
                : problem is not null ? C.MoneyRowState.Held : C.MoneyRowState.Waiting;
            return new C.MoneyRow(o.Id, o.SupplierOrderId!.Value, o.Group.Product.Name, o.DeliveryDay ?? o.Group.Day, o.Total, o.Refunded, commission, payout, state,
                state == C.MoneyRowState.Held ? HeldUntil(problem!) : o.ReportUntil, o.PaidOutAt, state == C.MoneyRowState.Held ? HeldText(problem!) : null);
        }
        var rows = orders.Select(o => Row(o, o.Commission, o.Payout)).ToList();
        var paidRows = paid.Select(o => Row(o, o.Commission, o.Payout)).ToList();
        var pro = await PeriodFlow.ActiveOf(v.Db, PeriodKind.Pro, s.Id, null);
        var charges = await v.Db.Payments.Where(p => p.Kind == PaymentKind.Charge && p.SupplierId == s.Id).OrderByDescending(p => p.Id).Select(p => new C.ChargeRow(p.CreatedAt, p.Amount, p.State))
            .ToListAsync();
        var comingRows = coming.Select(o =>
        {
            var commission = o.Commission ?? Domain.Money.Commission(o.Kept, o.SupplierOrder!.Bid.CommissionPercent); // as PayOut will store it
            return Row(o, commission, o.Payout ?? Domain.Money.Payout(o.Kept, commission));
        }).ToList();
        return new C.SupplierMoney(first, last,
            new C.MoneyTotals(rows.Sum(r => r.Taken), rows.Sum(r => r.Refunds), rows.Sum(r => r.Commission ?? 0), rows.Sum(r => r.Payout ?? 0), comingRows.Sum(r => r.Payout ?? 0)), rows,
            await BidFlow.PlanOf(v.Db, s.Id, v.Now), v.Rules.PlansOn, pro is null ? null : new C.ProInfo(pro.Fee, pro.EndsAt, pro.Renew), v.Rules.ProFee, charges,
            s.CardSavedAt is { } saved ? new C.SavedCard(saved) : null, comingRows, paidRows, paidRows.Sum(r => r.Payout ?? 0));
    }

    public static async Task<C.RecordView> Record(View v, Supplier s)
    {
        var r = v.Rules;
        var c = await SupplierFlow.Counts(v.Db, s, r, v.Now);
        var tone = s.State == SupplierState.Suspended ? Tone.Bad : s.WarnedFor is not null ? Tone.Warn : Tone.Good;
        return new C.RecordView(s.State, tone, c.Missed, c.Late, c.LateOf, c.Rating, c.Ratings,
            [$"Missed: {c.Missed} of at most {r.SuspendMissed - 1} in {r.RecordDays} days.", $"Late: {c.Late} of your last {c.LateOf} (at most {r.SuspendLate - 1}).",
                $"Rating: {(c.Rating is { } rating ? $"{rating:0.0} from {c.Ratings}" : "none yet")} (suspended below {r.SuspendRatingBelow:0.0} with at least {r.SuspendMinRatings} ratings)."],
            s.WarnedFor is { } w ? SupplierFlow.Warning(w, r) : null,
            s.State == SupplierState.Suspended ? new C.SuspendedView(s.SuspendedReason ?? "", s.SuspendedUntil!.Value, s.SuspendedByAdmin,
                $"Your account is active again on {Texts.Time(s.SuspendedUntil.Value)}. Ertad can lift it earlier.") : null);
    }

    public static async Task<C.SupplierOwnProfile> OwnProfile(View v)
    {
        var s = await v.Db.Suppliers.AsNoTracking().Include(x => x.PickupPoints).Include(x => x.User).SingleAsync(x => x.Id == v.Supplier!.Id);
        return new C.SupplierOwnProfile(s.Name, s.Contact, s.Phone, s.Categories, s.AreaIds,
            s.DoorAreaIds.Count > 0 && s.DoorFrom is { } f ? new C.DoorInput(s.DoorAreaIds, new C.Window(f, s.DoorTo!.Value)) : null,
            [.. s.PickupPoints.Where(p => p.Active).OrderBy(p => p.Id).Select(p => new C.PointInput(p.Id, p.Name, p.Address, p.Hours))],
            s.CompanyCode, s.User.Email ?? "", s.PayoutRef is not null, await BidFlow.PlanOf(v.Db, s.Id, v.Now), await Profile(v, s.Id), await Record(v, s));
    }

    public static async Task<C.SupplierSelf> Self(View v, Supplier s) => new(s.Id, s.Name, s.State, await BidFlow.PlanOf(v.Db, s.Id, v.Now), s.PayoutRef is not null);
}
