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
        // On time (version 5.2): its Done supplier orders and those with a Missed mark (not delivered, Not done visits, a lost "I was at home" or dispute),
        // less every one with a Late or Missed mark. Delivered counts the Done ones only.
        var marked = await v.Db.RecordEvents.Where(r => r.SupplierId == id).Select(r => new { r.SupplierOrderId, r.Kind }).ToListAsync();
        var counted = done.Union(marked.Where(r => r.Kind == RecordKind.Missed).Select(r => r.SupplierOrderId)).ToList();
        var onTime = counted.Count(c => !marked.Any(r => r.SupplierOrderId == c));
        var rated = await v.Db.Orders.Where(o => o.SupplierOrder!.SupplierId == id && o.Stars != null).OrderByDescending(o => o.RatedAt)
            .Select(o => new { Stars = o.Stars!.Value, o.RatingText, o.RatedAt }).ToListAsync();
        List<Way> ways = [];
        if (s.DoorAreaIds.Count > 0)
            ways.Add(Way.Door);
        if (s.PickupPoints.Any(p => p.Active))
            ways.Add(Way.Pickup);
        if (await v.Db.Categories.AnyAsync(c => s.Categories.Contains(c.Key) && c.Kind == CategoryKind.Service))
            ways.Add(Way.Visit); // S-9: it visits homes for its services
        return new C.SupplierProfile(s.Id, s.Name, s.Categories, areas, ways, done.Count, counted.Count == 0 ? null : onTime * 100 / counted.Count,
            rated.Count == 0 ? null : Math.Round((decimal)rated.Average(r => r.Stars), 1), rated.Count, done.Count < NewBelow,
            [.. rated.Where(r => r.RatingText is not null).Take(ProfileTexts).Select(r => new C.ProfileText(r.Stars, r.RatingText!, Calendar.Day(r.RatedAt!.Value)))]);
    }

    public const int NoBidDays = 30;

    /// <summary>S-1.1: what a supplier could win, from real groups. Self-signup is the only way suppliers come, so /sell shows the demand.</summary>
    public static async Task<C.SellDemand> Demand(View v)
    {
        var since = v.Now.AddDays(-NoBidDays);
        var open = await v.Db.Groups.Where(g => g.State == GroupState.Open || g.State == GroupState.Auction)
            .Select(g => new { g.Id, Area = g.Area.Name, g.Product.Category }).ToListAsync();
        var ids = open.Select(g => g.Id).ToList();
        var homes = (await v.Db.Wishes.Where(w => ids.Contains(w.GroupId!.Value) && w.State == WishState.InGroup).Select(w => new { Group = w.GroupId!.Value, w.HouseholdId }).ToListAsync())
            .ToLookup(w => w.Group, w => w.HouseholdId);
        var stopped = await v.Db.Groups.Where(g => g.State == GroupState.Stopped && g.EndedAt >= since && (g.StopReason == StopReason.NoValidBid || g.StopReason == StopReason.NoSupplier))
            .Select(g => new { Area = g.Area.Name, g.Product.Category }).ToListAsync();
        var keys = open.Select(g => (g.Area, g.Category)).Concat(stopped.Select(g => (g.Area, g.Category))).Distinct();
        return new C.SellDemand([.. keys.Select(k =>
            {
                var groups = open.Where(g => (g.Area, g.Category) == k).ToList();
                return new C.DemandRow(k.Area, k.Category, groups.Count, groups.SelectMany(g => homes[g.Id]).Distinct().Count(), stopped.Count(g => (g.Area, g.Category) == k));
            }).OrderBy(r => r.Area).ThenByDescending(r => r.Households).ThenBy(r => r.Category)], NoBidDays);
    }

    public static async Task<C.SupplierTerms> Terms(View v)
    {
        var r = v.Rules;
        await Task.CompletedTask;
        // G-12: no rate and no word for Ertad's part here; a supplier sees its rates after sign-up (SupplierOwnProfile.rates, BidForm).
        return new C.SupplierTerms(r.CommissionOn,
            r.PlansOn ? [
                new C.PlanTerm(Plan.Free, 0, r.FreeWins, r.FreeAreas, 0,
                    $"{Texts.Money(0)}. {r.FreeWins} won auctions of {Texts.Money(r.FreeWinFrom)} or more a month without a fee; each further one: {Texts.Money(r.FreeExtraWinFee)} off its payout. Smaller wins do not count. At most {r.FreeAreas} areas a month."),
                new C.PlanTerm(Plan.Pro, r.ProFee, null, null, r.ProReduction,
                    $"{Texts.Money(r.ProFee)} per 30 days. No limits, and a rate {Texts.Number(r.ProReduction)} {(r.ProReduction == 1 ? "point" : "points")} lower on every new bid."),
            ] : null,
            Texts.PayoutText + " All payments go through the test provider in this version.", Texts.NewSupplierText(r),
            [
                "A household says no, or the group stops, before money is taken: the hold is let go.",
                "You decline or give up and nobody takes over, the order is not delivered, or the household cancels after a takeover changed its terms or does not keep a new delivery way: full refund.",
                "You hand over less: refund of the price times the missing amount.",
                $"A problem you accept, or do not answer in {r.SupplierAnswerHours} hours: refund of the amount concerned.",
                $"For missing, damaged, wrong or bad-quality goods you may offer a refund for a part; the household answers within {r.PartAnswerHours} hours.",
                Texts.ClaimRuleSupplier(r),
                "Not collected, or nobody at home twice: no refund; you are paid when the report time ends.",
                "A refund or payout that fails is tried again by itself after 15 minutes, 2 hours and 24 hours; nothing is paid twice.",
            ],
            Thresholds(r), Texts.EarlyTerms(r), Texts.NoDirectDeals);
    }

    /// <summary>SU-1 with missed and late as in 7.8; the same lines on the record.</summary>
    public static List<string> Thresholds(Rules r) =>
            [
                $"{r.SuspendMissed} missed orders in {r.RecordDays} days suspend your account for {r.SuspendDays} days. Missed: declined, not accepted in time, given up (\"I cannot deliver\"), not delivered, or a claim that nothing came that you accepted, left unanswered, or Ertad decided for the household.",
                $"{r.SuspendLate} late orders among your last 10 suspend your account.",
                $"An average rating below {r.SuspendRatingBelow:0.0} over your last 10 rated orders, with at least {r.SuspendMinRatings} ratings, suspends your account.",
            ];

    // ---- Auctions (S-2, S-3) ----

    private static async Task<List<(GroupFacts Facts, Bid? Own)>> Auctions(View v, IQueryable<Group> query)
    {
        var s = v.Supplier!;
        var facts = await GroupViews.Load(v, query);
        var own = (await v.Db.Bids.AsNoTracking().Where(b => b.SupplierId == s.Id && facts.Select(f => f.Group.Id).Contains(b.GroupId)).ToListAsync()).ToDictionary(b => b.GroupId);
        return [.. facts.Select(f => (f, own.GetValueOrDefault(f.Group.Id)))
            .Where(x => x.Item2 is not null || (x.f.Group.State is GroupState.Open or GroupState.Auction && GroupFlow.Serves(s, x.f.Group.Product.Category, x.f.Group.AreaId)))];
    }

    /// <summary>7.2: the other open or live groups of the same area, category and delivery day among <paramref name="all"/>, biggest first; none once the group has ended.</summary>
    private static List<C.TripMate> Trip(View v, Group g, IEnumerable<(GroupFacts Facts, Bid? Own)> all) =>
        g.State is not (GroupState.Open or GroupState.Auction) || g.PlaceKey is not null ? [] : [.. all.Select(x => x.Facts) // 8.11: a service has no trip
            .Where(o => o.Group.Id != g.Id && o.Group.State is GroupState.Open or GroupState.Auction && o.Group.AreaId == g.AreaId && o.Group.Day == g.Day
                && o.Group.Product.Category == g.Product.Category)
            .OrderByDescending(o => o.Quantity).Select(o => new C.TripMate(o.Group.Id, Map.Product(v, o.Group.Product), o.Quantity, o.Group.State))];

    private static C.AuctionRow Row(View v, (GroupFacts Facts, Bid? Own) x, IEnumerable<(GroupFacts Facts, Bid? Own)> all, IReadOnlyDictionary<int, string>? over = null)
    {
        var (f, own) = x;
        var g = f.Group;
        var leader = f.Leader;
        return new C.AuctionRow(g.Id, g.Code, Map.Product(v, g.Product), g.Area.Name, g.Day, g.State, g.OpensAt, g.EndsAt, f.Households, f.Quantity, f.Automatic, g.Ceiling,
            g.State == GroupState.Auction ? f.Lowest : g.Price, f.Placed, own is null ? null : own.At(f.Quantity),
            own is not null && (g.State == GroupState.Auction ? leader?.BidId == own.Id : g.WinningBidId == own.Id), own?.State,
            own?.PriceRowId is not null, over?.GetValueOrDefault(g.Id), f.Record,
            f.SupplierWaiting, Trip(v, g, all), f.Sure, f.Maybe, f.Place);
    }

    /// <summary>P-4a for a new supplier: its use per category, and the groups without its bid that would go above the limit.</summary>
    private static async Task<(List<C.NewSupplierUse> Uses, Dictionary<int, string> Over)> NewSupplier(View v, IEnumerable<(GroupFacts Facts, Bid? Own)> rows)
    {
        var s = v.Supplier!;
        if (!await BidFlow.RecordShort(v.Db, s.Id, v.Rules))
            return ([], []);
        var limits = await v.Db.Categories.ToDictionaryAsync(c => c.Key, c => c.NewSupplierLimit);
        var uses = new List<C.NewSupplierUse>();
        var over = new Dictionary<int, string>();
        foreach (var category in s.Categories.Order())
        {
            var limit = limits.GetValueOrDefault(category, 300);
            var used = await BidFlow.CategoryUse(v.Db, s.Id, category, v.Now);
            uses.Add(new C.NewSupplierUse(category, limit, used, $"Limit while your record is short ({Texts.ShortRecordUntil(v.Rules)}): your auctions "
                + $"and open orders in {v.Categories.GetValueOrDefault(category)?.Name ?? category} can be worth up to {Texts.Money(limit)} together; now {Texts.Money(used)}."));
            foreach (var (f, own) in rows.Where(r => r.Own is null && r.Facts.Group.State is GroupState.Open or GroupState.Auction && r.Facts.Group.Product.Category == category))
                if (used + Domain.Money.Worth(f.Quantity, f.Group.Ceiling ?? f.CeilingNow ?? 0) is var with && with > limit)
                    over[f.Group.Id] = $"Above your order limit: {Texts.Money(limit)} in {v.Categories.GetValueOrDefault(category)?.Name ?? category}, with this one about {Texts.Money(with)}.";
        }
        return (uses, over);
    }

    public static async Task<C.AuctionsPage> AuctionsPage(View v)
    {
        var s = v.Supplier!;
        var from = v.Now.AddDays(-EndedDays);
        var rows = await Auctions(v, v.Db.Groups.Where(g => g.State == GroupState.Open || g.State == GroupState.Auction || (g.EndsAt >= from && g.Rules != null))
            .OrderBy(g => g.EndsAt ?? g.OpensAt).ThenBy(g => g.Id));
        C.Usage? usage = null;
        if (v.Rules.PlansOn && await BidFlow.PlanOf(v.Db, s.Id, v.Now) == Plan.Free)
        {
            var won = await BidFlow.WinsThisMonth(v.Db, s.Id, v.Now);
            var monthFrom = BidFlow.MonthStart(v.Now);
            var fees = await v.Db.SupplierCharges.Where(c => c.SupplierId == s.Id && c.Kind == ChargeKind.ExtraWinFee && c.CreatedAt >= monthFrom).SumAsync(c => c.Amount);
            usage = new C.Usage(won, v.Rules.FreeWins, fees, [.. (await BidFlow.AreasThisMonth(v.Db, s.Id, v.Now)).Select(a => a.Name)],
                $"Counted wins this month: {won} of {v.Rules.FreeWins} without a fee (wins of {Texts.Money(v.Rules.FreeWinFrom)} or more). Each further win: {Texts.Money(v.Rules.FreeExtraWinFee)} off its payout.");
        }
        var (uses, over) = await NewSupplier(v, rows);
        var debt = await BidFlow.Debt(v.Db, s.Id, v.Now);
        return new C.AuctionsPage(usage, uses,
            debt is null ? null : BidFlow.DebtText(debt),
            [.. rows.Where(x => x.Facts.Group.State == GroupState.Open).Select(x => Row(v, x, rows, over))],
            [.. rows.Where(x => x.Facts.Group.State == GroupState.Auction).Select(x => Row(v, x, rows, over))],
            [.. rows.Where(x => x.Facts.Group.State is not (GroupState.Open or GroupState.Auction)).OrderByDescending(x => x.Facts.Group.EndsAt).Select(x => Row(v, x, rows))],
            "Interested households are not yet bound. You are paid for what households pay for.");
    }

    private static async Task<string> OwnTotals(AppDb db, Group g, Bid own, DateTimeOffset now)
    {
        var (automatic, all) = await BidFlow.AmountsAt(db, g, own.Price, now);
        return Texts.BidTotals(own.Price, own.Steps, own.CommissionPercent, g.MinCommission(), automatic, all, g.Product.Unit, own.Windows?.Sum(w => w.Visits));
    }

    public static async Task<C.AuctionPage> AuctionPage(View v, int groupId)
    {
        var s = v.Supplier!;
        var x = (await Auctions(v, v.Db.Groups.Where(g => g.Id == groupId))).SingleOrDefault();
        if (x.Facts is null || x.Own?.State == BidState.Declined)
            throw DomainException.NotFound();
        var (f, own) = x;
        var g = f.Group;
        var trip = g.State is GroupState.Open or GroupState.Auction
            ? await Auctions(v, v.Db.Groups.Where(o => o.Id != g.Id && o.AreaId == g.AreaId && o.Day == g.Day && o.Product.Category == g.Product.Category
                && (o.State == GroupState.Open || o.State == GroupState.Auction)))
            : [];
        var row = Row(v, x, trip, (await NewSupplier(v, [x])).Over);
        var versions = await v.Db.BidVersions.AsNoTracking().Where(b => v.Db.Bids.Any(bid => bid.Id == b.BidId && bid.GroupId == g.Id)).OrderByDescending(b => b.At).ThenByDescending(b => b.Id)
            .Select(b => new { b.Price, b.At, b.BidId }).ToListAsync();
        var history = versions.Select(b => new C.BidHistory(b.Price, b.At, b.BidId == own?.Id)).ToList();
        var point = own?.PickupPointId is { } pid ? s.PickupPoints.SingleOrDefault(p => p.Id == pid) : null;
        var myBid = own is null ? null : new C.BidView(own.Id, own.State, own.Price, own.Steps, own.Minimum, own.DeliveryDay, Map.Window(own.DoorFrom, own.DoorTo), Map.Point(point),
            own.CommissionPercent, own.PlacedAt, own.At(f.Quantity),
            // While households can still join or pay automatically: the money of this bid (DESIGN.md 9).
            g.State is GroupState.Open or GroupState.Auction && own.State == BidState.Active
                ? await OwnTotals(v.Db, g, own, v.Now) : null,
            own.Windows?.Select(w => new C.ServiceWindow(w.Day, w.From, w.To, w.Visits)).ToList());
        var rules = g.Rules ?? v.Rules;
        var stateText = f.SupplierStateText(GroupViews.Named(v, f), rules);
        string? cannot = g.State switch
        {
            GroupState.Open => stateText, // the same sentence: the page says it once
            GroupState.Auction when v.Now >= g.EndsAt => "The auction has ended.",
            GroupState.Auction when (await BidFlow.MayNotBid(v.Db, g, s, v.Rules, v.Now, own is null))?.Text is { } why => why,
            GroupState.Auction when own is { State: BidState.Removed } => "Your bid in this auction was removed.",
            GroupState.Auction => null,
            _ => "The auction has ended.",
        };
        C.BidForm? form = null;
        if (cannot is null)
        {
            var limits = await BidFlow.Limits(v.Db, g, f.Active, v.Now);
            var rate = own?.CommissionPercent ?? await BidFlow.RateFor(v.Db, g, s.Id, v.Now);
            var reference = limits.Lowest ?? g.Ceiling!.Value;
            form = new C.BidForm(limits.MaxPrice, Domain.Money.BidFloor(g.Ceiling!.Value, rules.BidFloorPercent), Domain.Money.Down(reference * (100 - rules.ConfirmBelowPercent) / 100), rate,
                Texts.RateText(rate, g.MinCommission()), await BidFlow.ExtraWinText(v.Db, g, s.Id, v.Now, true),
                [.. Calendar.BidDays(g.Day, g.ClosesAt, rules)], s.DoorAreaIds.Contains(g.AreaId) ? Map.Window(s.DoorFrom, s.DoorTo) : null,
                [.. s.PickupPoints.Where(p => p.Active).Select(p => Map.Point(p)!)], limits.MinimumMost,
                v.Categories.GetValueOrDefault(g.Product.Category)?.Kind == CategoryKind.Service, null);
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
            row.Lowest, row.Bids, row.MyPrice, row.Leading, row.ByPriceList, row.OverLimit, row.Record, stateText, history,
            f.Price() is C.LivePrice live ? live.CeilingText : g.Ceiling is { } ceiling ? $"Never above {Texts.Money(ceiling)}" : null, myBid, form, cannot, result, ruleTexts, row.Trip, row.Sure, row.Maybe, row.Place);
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
            _ => $"{ordered} The order was cancelled: {Texts.RefundName(so.CancelReason ?? RefundReason.NoSupplier)}.",
        };
    }

    // ---- Supplier orders (S-4) ----

    /// <summary>The supplier orders this supplier may see: current, passed on by it, or offered to it.</summary>
    private static IQueryable<SupplierOrder> Mine(View v) => v.Db.SupplierOrders.Where(so => so.SupplierId == v.Supplier!.Id
        || v.Db.PassOns.Any(p => p.SupplierOrderId == so.Id && p.SupplierId == v.Supplier.Id)
        || v.Db.Bids.Any(b => b.GroupId == so.GroupId && b.SupplierId == v.Supplier.Id && b.State == BidState.Offered));

    /// <param name="Held">Per order: the open or disputed problem that holds its payout back.</param>
    /// <param name="MyBid">This supplier's own bid in the group, if any.</param>
    /// <param name="Money">What the payouts still to come take off, as the Money page counts them.</param>
    private sealed record SoFacts(SupplierOrder So, List<Order> Orders, bool PassedOnByMe, Bid? OfferedToMe, PassOn? PassOn, Dictionary<int, HeldProblem> Held, Bid? MyBid, PayoutFacts Money)
    {
        /// <summary>It passed the order on and nothing is offered to it now: it gets nothing for it (8.4).</summary>
        public bool Gone => PassedOnByMe && OfferedToMe is null;
    }

    /// <summary>As the Money page counts a coming payout: the early-payout fee of the plan, tonight's early lines, when each early payout was sent, and per order
    /// the part of a captain miss that goes to Ertad.</summary>
    private sealed record PayoutFacts(decimal EarlyFeePercent, Dictionary<int, decimal> EarlyTonight, Dictionary<int, DateTimeOffset> EarlySentAt, Dictionary<int, decimal> ToErtad);

    /// <summary>The open or disputed problem of each order: OrderFlow.PayOut waits for it. Of several, the one that ends last.</summary>
    private static async Task<Dictionary<int, HeldProblem>> HeldBy(View v, List<int> orderIds)
    {
        var held = (await v.Db.Problems.AsNoTracking().Include(p => p.Order.Household).Include(p => p.Order.Group)
            .Where(p => orderIds.Contains(p.OrderId) && (p.State == ProblemState.Open || p.State == ProblemState.PartOffered || p.State == ProblemState.Disputed)).ToListAsync())
            .GroupBy(p => p.OrderId).ToDictionary(g => g.Key, g => g.MaxBy(HeldUntil)!);
        var result = new Dictionary<int, HeldProblem>();
        foreach (var (orderId, p) in held)
            result[orderId] = new(p, p.State == ProblemState.Disputed ? await ProblemFlow.RuleDecides(v.Db, p, v.Now, p.Order.Group.Rules ?? v.Rules, household: false) : null);
        return result;
    }

    /// <summary>A problem that holds a payout back, with R-6's sentence when it is disputed.</summary>
    public sealed record HeldProblem(Problem P, string? Rule);

    /// <summary>Open: the supplier answers by then, else it is accepted. Disputed: the rule decides then at the latest.</summary>
    private static DateTimeOffset HeldUntil(Problem p) => p.State switch { ProblemState.Disputed => p.DecideUntil!.Value, ProblemState.PartOffered => p.PartUntil!.Value, _ => p.AnswerUntil };

    private static string HeldText(HeldProblem h) => $"Held: {h.P.Order.Household.Name} reported a problem. "
        + (h.Rule ?? (h.P.State == ProblemState.PartOffered ? $"The household answers your part offer by {Texts.Time(HeldUntil(h.P))}."
            : $"Answer it by {Texts.Time(HeldUntil(h.P))} under Problems, or it is accepted.")) + " A refund lowers the payout.";

    private static async Task<List<SoFacts>> LoadOrders(View v, IQueryable<SupplierOrder> query)
    {
        var s = v.Supplier!;
        var list = await query.AsNoTracking().Include(so => so.Group.Product).Include(so => so.Group.Area).Include(so => so.Bid.PickupPoint).OrderByDescending(so => so.Id).ToListAsync();
        var ids = list.Select(so => so.Id).ToList();
        var orders = (await v.Db.Orders.AsNoTracking().Include(o => o.Household).Where(o => ids.Contains(o.SupplierOrderId!.Value)).OrderBy(o => o.Id).ToListAsync()).ToLookup(o => o.SupplierOrderId!.Value);
        var passOns = (await v.Db.PassOns.AsNoTracking().Where(p => ids.Contains(p.SupplierOrderId)).ToListAsync()).ToLookup(p => p.SupplierOrderId);
        var groupIds = list.Select(so => so.GroupId).ToList();
        var mine = (await v.Db.Bids.AsNoTracking().Include(b => b.PickupPoint).Where(b => groupIds.Contains(b.GroupId) && b.SupplierId == s.Id).ToListAsync())
            .ToDictionary(b => b.GroupId);
        var orderIds = orders.SelectMany(g => g).Select(o => o.Id).ToList();
        var held = await HeldBy(v, orderIds);
        var (feePercent, _, earlyTonight) = await EarlyNow(v, s);
        var earlyIds = orders.SelectMany(g => g).Where(o => o.EarlyPayoutId is not null).Select(o => o.EarlyPayoutId!.Value).Distinct().ToList();
        var money = new PayoutFacts(feePercent, earlyTonight, await v.Db.Payouts.AsNoTracking().Where(p => earlyIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.At),
            await ToErtad(v, orderIds));
        return [.. list.Select(so => new SoFacts(so, [.. orders[so.Id]], passOns[so.Id].Any(p => p.SupplierId == s.Id),
            mine.GetValueOrDefault(so.GroupId) is { State: BidState.Offered } offered ? offered : null,
            passOns[so.Id].Where(p => p.SupplierId == s.Id).MaxBy(p => p.At) ?? passOns[so.Id].FirstOrDefault(),
            held, mine.GetValueOrDefault(so.GroupId), money))];
    }

    private static C.SupplierOrderRow Row(View v, SoFacts x)
    {
        var (so, orders) = (x.So, x.Orders);
        var bid = x.OfferedToMe ?? (x.Gone ? x.MyBid ?? so.Bid : so.Bid);
        var counted = orders.Where(o => o.State != OrderState.Released).ToList();
        var total = counted.Sum(o => o.Kept);
        var commission = counted.Sum(o => o.Commission ?? Domain.Money.Commission(o.Kept, bid.CommissionPercent, so.Group.MinCommission()));
        var (quantity, households) = x.Gone ? SupplierOrderFlow.PassedOnWith(orders, x.PassOn!.At) : SupplierOrderFlow.ToDeliver(so, orders);
        var current = so.SupplierId == v.Supplier!.Id && !x.PassedOnByMe;
        // Passed on by this supplier: "Passed on" (WaitingToAccept, as the page), never the state of the supplier that took it over.
        var state = x.OfferedToMe is not null || x.PassedOnByMe ? SupplierOrderState.WaitingToAccept : so.State;
        var acceptUntil = x.OfferedToMe?.OfferUntil ?? (current ? so.AcceptUntil : null);
        var done = counted.Count(Delivered);
        var status = x.OfferedToMe is { } offer ? new C.Status(Tone.Warn, $"Offered to you at {Texts.PricePer(so.Price, so.Group.Product.Unit)}. Accept by {Texts.Time(offer.OfferUntil!.Value)}.")
            : x.PassedOnByMe ? new C.Status(Tone.Neutral, $"Passed on {Texts.Time(x.PassOn!.At)}. You get nothing for this order.")
            : so.State switch
            {
                SupplierOrderState.WaitingToAccept => new C.Status(Tone.Warn, so.AcceptUntil is { } until ? $"Accept by {Texts.Time(until)}." : "Passed on."),
                SupplierOrderState.Accepted when so.AcceptedAt == so.PlacedAt && so.BidId == so.Group.WinningBidId && !NothingToDeliver(x) => new C.Status(Tone.Good, $"Accepted automatically on {Texts.Time(so.AcceptedAt!.Value)}."),
                SupplierOrderState.Accepted or SupplierOrderState.Delivering when NothingToDeliver(x) => AllDelivered(counted, bid.CommissionPercent, so.Group.MinCommission(), x.Held, x.Money, v.Now),
                SupplierOrderState.Accepted => new C.Status(Tone.Good, $"Accepted. Deliver on {Texts.Day(so.Bid.DeliveryDay)}."),
                SupplierOrderState.Delivering => new C.Status(Tone.Neutral, $"Delivering: {done} of {counted.Count} done."), // under way, not finished
                SupplierOrderState.Done => new C.Status(Tone.Neutral, "Done."),
                _ => new C.Status(Tone.Bad, $"Cancelled: {Texts.RefundName(so.CancelReason ?? RefundReason.NoSupplier)}."),
            };
        return new C.SupplierOrderRow(so.Id, so.GroupId, Map.Product(v, so.Group.Product), so.Group.Area.Name, state, bid.Id != so.Group.WinningBidId && !x.PassedOnByMe, quantity, households, so.Price,
            x.Gone ? null : total, x.Gone ? null : commission, x.Gone ? null : total - commission, bid.DeliveryDay, WishFlow.Ways(bid), acceptUntil, status);
    }

    /// <summary>Handed over (with or without code, or marked not collected) or ended: the supplier has nothing more to do for it.</summary>
    private static bool Delivered(Order o) => o.IsEnded || o.State is OrderState.Confirmed or OrderState.NotCollected or OrderState.HandedOver;

    /// <summary>The current supplier delivered every order, and the payouts are still to come.</summary>
    private static bool NothingToDeliver(SoFacts x) => x.OfferedToMe is null && !x.PassedOnByMe && x.So.State is SupplierOrderState.Accepted or SupplierOrderState.Delivering
        && x.Orders.Where(o => o.State != OrderState.Released).ToList() is { Count: > 0 } counted && counted.All(Delivered);

    /// <summary>The payouts still to come: those an open problem holds back apart, with its answer or decision time (OrderFlow.PayOut waits for it).
    /// Each counts as the Money page and PayoutFlow do: less what was (or tonight is) paid early and its fee (P-22, 8.15), less a captain miss's part for Ertad (M-13.6).</summary>
    private static C.Status AllDelivered(List<Order> counted, decimal percent, decimal minimum, Dictionary<int, HeldProblem> held, PayoutFacts money, DateTimeOffset now)
    {
        var waiting = counted.Where(o => o.PaidOutAt is null && o.State != OrderState.Refunded).ToList(); // a Not collected order paid out stays Not collected (P-17)
        if (waiting.Count == 0)
            return new C.Status(Tone.Good, "All delivered and paid out.");
        decimal Kept(Order o) => o.Kept - Math.Min(money.ToErtad.GetValueOrDefault(o.Id), o.Kept);
        decimal Full(Order o) => o.Payout ?? Domain.Money.Payout(Kept(o), Domain.Money.Commission(Kept(o), percent, minimum));
        decimal Early(Order o) => o.EarlyAmount ?? money.EarlyTonight.GetValueOrDefault(o.Id);
        decimal Fee(Order o) => Early(o) == 0 ? 0 : o.EarlyFee ?? (Kept(o) == 0 ? 0 : Domain.Money.EarlyFee(Full(o), money.EarlyFeePercent));
        decimal Due(Order o) => Early(o) == 0 ? Full(o) : Math.Max(Domain.Money.EarlyRest(Full(o), Fee(o), Early(o)), 0); // below 0 it is owed, as on Money
        string Payout(IEnumerable<Order> some) => Texts.Money(some.Sum(Due));
        // "It is the rest after 6.28 ₾ paid early on Wed 9 Dec, 20:00 and the early-payout fee of 0.08 ₾." (as the Money page's early line)
        string? EarlyPart(List<Order> some)
        {
            var sent = some.Where(o => o.EarlyAmount is not null).ToList();
            var tonight = some.Where(o => o.EarlyAmount is null && money.EarlyTonight.ContainsKey(o.Id)).ToList();
            if (sent.Count + tonight.Count == 0)
                return null;
            var days = sent.Select(o => o.EarlyPayoutId is { } id && money.EarlySentAt.TryGetValue(id, out var at) ? at : (DateTimeOffset?)null).Distinct().ToList();
            List<string> parts = [];
            if (sent.Count > 0)
                parts.Add($"{Texts.Money(sent.Sum(Early))} paid early{(days is [{ } at] ? $" on {Texts.Time(at)}" : "")}");
            if (tonight.Count > 0)
                parts.Add($"{Texts.Money(tonight.Sum(Early))} paid early tonight at 20:00");
            return $"It is the rest after {Texts.List(parts)} and the early-payout fee of {Texts.Money(sent.Concat(tonight).Sum(Fee))}.";
        }
        var free = waiting.Where(o => !held.ContainsKey(o.Id)).ToList();
        var problems = waiting.Where(o => held.ContainsKey(o.Id)).Select(o => held[o.Id]).ToList();
        List<string> texts = ["All delivered."];
        if (free.Count > 0)
            texts.Add(free.Any(o => o.ReportUntil is null)
                ? $"A payout of {Payout(free)} comes when the households have confirmed and the report time has ended, if no problem is reported."
                : Calendar.PayoutAt(free.Max(o => o.ReportUntil!.Value)) is var by && by > now ? $"A payout of {Payout(free)} comes at {Texts.Time(by)}, if no problem is reported."
                : $"A payout of {Payout(free)} is being made.");
        if (EarlyPart(free) is { } freeEarly)
            texts.Add(freeEarly);
        if (problems.Count > 0)
        {
            var heldOrders = waiting.Where(o => held.ContainsKey(o.Id)).ToList();
            texts.Add($"A payout of at most {Payout(heldOrders)} is held while a problem is open; a refund lowers it.");
            if (EarlyPart(heldOrders) is { } heldEarly)
                texts.Add(heldEarly);
            var open = problems.Where(h => h.P.State == ProblemState.Open).Select(h => h.P).ToList();
            if (open.Count > 0)
                texts.Add($"Answer {(open.Count == 1 ? "it" : "them")} by {Texts.Time(open.Max(HeldUntil))} under Problems, or {(open.Count == 1 ? "it is" : "they are")} accepted.");
            if (problems.Where(h => h.P.State == ProblemState.Disputed).MaxBy(h => HeldUntil(h.P)) is { Rule: { } rule })
                texts.Add(rule);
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
        var captains = await CaptainNames(v, orders);
        var bid = x.OfferedToMe ?? so.Bid;
        var winnerWaiting = current && so.State == SupplierOrderState.WaitingToAccept && v.Now < so.AcceptUntil;
        var offerOpen = x.OfferedToMe is { } o && v.Now < o.OfferUntil;
        var can = new C.SupplierOrderCan(winnerWaiting || offerOpen, winnerWaiting || offerOpen,
            current && so.State == SupplierOrderState.Accepted && v.Now < Calendar.StartOf(so.Bid.DeliveryDay));
        return new C.SupplierOrderPage(row.Id, row.GroupId, row.Product, row.AreaName, row.State, row.Takeover, row.Quantity, row.Households, row.Price, row.Total, row.Commission, row.Payout,
            row.DeliveryDay, row.Ways, row.AcceptUntil, row.Status, Map.Window(bid.DoorFrom, bid.DoorTo), Map.Point(bid.PickupPoint),
            accepted ? [.. orders.Where(o => o.State != OrderState.Released).Select(o => Delivery(v, o, so, x.Held.GetValueOrDefault(o.Id), captains))] : [],
            can, offerOpen ? "Declining an offered order does not count against you." : "Declining counts as a missed order.",
            x.PassedOnByMe && x.PassOn is { } passOn ? new C.PassedOn(passOn.At, passOn.Reason, await PassedOnText(v, so, passOn)) : null, NothingToDeliver(x),
            x.OfferedToMe is { } offered ? OfferText(so, orders, offered) : null);
    }

    /// <summary>8.4: what really happened after it passed the order on, never who took it over (S-3.5).</summary>
    private static async Task<string> PassedOnText(View v, SupplierOrder so, PassOn passOn)
    {
        var given = $"Given up on {Texts.Time(passOn.At)}.";
        if (so.State == SupplierOrderState.Cancelled)
            return $"{given} No other bid could take it; the households got their money back.";
        if (so.SupplierId != passOn.SupplierId && so.State != SupplierOrderState.WaitingToAccept)
            return $"{given} Another supplier took over.";
        return await SupplierOrderFlow.AskingUntil(v.Db, so, so.Group.Rules ?? v.Rules) is { } until ? $"{given} We are asking other suppliers until {Texts.Time(until)}." : given;
    }

    /// <summary>S-4.1: what a takeover offer keeps, and what households may cancel.</summary>
    private static string OfferText(SupplierOrder so, List<Order> orders, Bid offered)
    {
        var unit = so.Group.Product.Unit;
        var open = orders.Where(o => !o.IsEnded).ToList();
        var keep = open.Where(o => OrderFlow.Fits(offered, o.Way)).Sum(o => o.Amount);
        var move = open.Where(o => OrderFlow.MovesToPickup(o, offered)).Sum(o => o.Amount);
        var other = open.Where(o => !OrderFlow.Fits(offered, o.Way) && !OrderFlow.MovesToPickup(o, offered)).Sum(o => o.Amount);
        var text = $"{Texts.Amount(keep, unit)} keep their way"
            + (move > 0 ? $", {Texts.Amount(move, unit)} move to your pickup point (the households may cancel)" : "")
            + (other > 0 ? $", {Texts.Amount(other, unit)} stay only if the households keep the new way." : ".");
        var winner = so.Bid;
        if (offered.DeliveryDay != winner.DeliveryDay || offered.DoorFrom != winner.DoorFrom || offered.DoorTo != winner.DoorTo || offered.PickupPointId != winner.PickupPointId)
            text += " Households may cancel because the day or window changed.";
        return text;
    }

    /// <param name="held">The open or disputed problem of the order, if any: its payout waits for it.</param>
    public static C.DeliveryRow Delivery(View v, Order o, SupplierOrder so, HeldProblem? held = null, IReadOnlyDictionary<int, string>? captains = null)
    {
        var contact = o.EndedAt is not { } ended || v.Now < ended.AddDays(ContactDays);
        var addressFrom = Calendar.AddressFrom(o.DeliveryDay!.Value);
        var visit = o.Way == Way.Visit; // 8.11: the worker comes to the home in the window
        var door = o.Way is Way.Door or Way.Captain or Way.Visit && contact && AddressOpen(v.Now, o);
        var limit = OrderFlow.HandoverLimit(o);
        var open = v.Now < limit;
        var dayStarted = visit ? v.Now >= ServiceFlow.VisitStart(o) : v.Now >= Calendar.StartOf(o.DeliveryDay!.Value);
        open &= o.NewWay is null; // all false while the household may keep a new way
        var can = new C.DeliveryCan(
            o.State is OrderState.Ordered or OrderState.ReadyForPickup or OrderState.NobodyHome && open && o.DropId is not null && (o.Drop?.WrongCodes ?? 0) < OrderFlow.MaxWrongCodes
                && (!visit || dayStarted),
            o.State is OrderState.Ordered or OrderState.NobodyHome && open && dayStarted,
            visit ? o.State is OrderState.Ordered or OrderState.NobodyHome && open && dayStarted && v.Now < ServiceFlow.VisitEnd(o)
            : o.Way is Way.Door or Way.Captain && open && (o.State == OrderState.Ordered && dayStarted
                || o.State == OrderState.NobodyHome && v.Now >= Calendar.StartOf(o.SecondTryDay!.Value)),
            o.Way == Way.Pickup && o.State == OrderState.Ordered && dayStarted && open,
            ServiceFlow.CanNameWorker(o, so, v.Now));
        var status = o.State switch
        {
            OrderState.Ordered when o.NewWay is { } way => new C.Status(Tone.Warn,
                $"Waiting until {Texts.Time(o.CancelUntil!.Value)} for the household to keep {(way == Way.Door ? "door delivery" : "pickup")}."),
            OrderState.Ordered when visit => new C.Status(Tone.Neutral, $"Visit on {Texts.Visit(o.DeliveryDay!.Value, o.DoorFrom!.Value, o.DoorTo!.Value)}. {Texts.AskCodeFirst}"),
            OrderState.NobodyHome when visit => new C.Status(Tone.Warn, $"Nobody at home. Second visit on {Texts.Visit(o.SecondTryDay!.Value, o.DoorFrom!.Value, o.DoorTo!.Value)}."),
            OrderState.Ordered => new C.Status(Tone.Neutral, $"To deliver on {Texts.Day(o.DeliveryDay!.Value)}."),
            OrderState.NobodyHome => new C.Status(Tone.Warn, $"Nobody at home. Second try on {Texts.Day(o.SecondTryDay!.Value)}."),
            OrderState.ReadyForPickup => new C.Status(Tone.Neutral, "Ready for pickup."),
            OrderState.HandedOver when visit => new C.Status(Tone.Neutral, $"Arrived without code{(o.Late ? ", late" : "")}. The household confirms."),
            OrderState.HandedOver => new C.Status(Tone.Neutral, "Handed over without code. The household confirms."),
            OrderState.Confirmed => new C.Status(Tone.Good, $"Confirmed{(o.Late ? ", late" : "")}."),
            OrderState.NotCollected => new C.Status(Tone.Warn, $"{(visit ? "Nobody at home twice" : "Not collected")}.{(o.PaidOutAt is null ? "" : " Paid out.")}"),
            OrderState.PaidOut => new C.Status(Tone.Good, "Paid out."),
            _ => new C.Status(Tone.Bad, $"{Texts.Cap(Texts.OrderStateName(o.State))}."),
        };
        if (held is not null)
            status = new C.Status(Tone.Warn, $"{status.Text} {HeldText(held)}");
        _ = so;
        // A captain order (8.10): the stop is the captain's (name, address, phone); the neighbour is only its flat.
        var household = o.CaptainId is { } c && captains?.GetValueOrDefault(c) is { } captain ? captain : o.Household.Name;
        return new C.DeliveryRow(o.Id, o.DropId, o.Amount, o.Way, contact ? household : null, door ? o.Address ?? o.Household.Address : null, door ? o.Phone ?? o.Household.Phone : null,
            o.Way is Way.Door or Way.Captain or Way.Visit && v.Now < addressFrom ? addressFrom : null, o.State, status, o.Delivered, o.SecondTryDay, can, Flat(o), o.PayerId is not null,
            BusinessFlow.InvoiceTo(o.Household), BusinessFlow.StatementOf(o, o.Household, (o.Group ?? so.Group).Product.Name, (o.Group ?? so.Group).Product.Unit, v.Supplier?.Name), // M-14
            VisitWindow(o, so.Bid.Windows), visit ? o.WorkerName : null, can.NameWorker && o.WorkerName is null ? ServiceFlow.WorkerDue(o) : null);
    }

    /// <summary>The window of a visit (8.11): its day (the second visit's after nobody at home), hours and the visits of that window of the bid.</summary>
    private static C.ServiceWindow? VisitWindow(Order o, List<BidWindow>? windows) => o.Way == Way.Visit && o.DoorFrom is { } from && o.DoorTo is { } to
        ? new C.ServiceWindow(ServiceFlow.VisitDay(o), from, to, windows is not null && o.WindowIndex is { } i && i < windows.Count ? windows[i].Visits : 1)
        : null;

    /// <summary>10 (decision 3e): a door household's address and phone reach the supplier from 10:00 the day before until the report time ends
    /// (before a report time exists: until LateUntil of its day, or the end of the second-try day).</summary>
    public static bool AddressOpen(DateTimeOffset now, Order o)
    {
        if (o.DeliveryDay is not { } day || now < Calendar.AddressFrom(day))
            return false;
        var until = o.ReportUntil ?? (o.SecondTryDay is { } second ? Calendar.EndOf(second) : Calendar.LateUntil(day));
        return now < until;
    }

    /// <summary>The open drop of this supplier with that code (S-4.3).</summary>
    public static async Task<C.CodeHit?> Code(View v, string code)
    {
        var drop = await v.Db.Drops.AsNoTracking().Where(d => d.Code == code && d.SupplierId == v.Supplier!.Id && d.ClosedAt == null && d.UsedAt == null).FirstOrDefaultAsync();
        return drop is null ? null : await Hit(v, drop.Id);
    }

    /// <summary>A drop with its orders not yet handed over, of supplier orders this supplier has and accepted; nothing ticked.</summary>
    public static async Task<C.CodeHit?> Hit(View v, int dropId)
    {
        var drop = await v.Db.Drops.AsNoTracking().SingleAsync(d => d.Id == dropId);
        var orders = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).Include(o => o.Household).Where(o => o.DropId == dropId && OrderFlow.CodeStates.Contains(o.State)
                && o.SupplierOrder!.SupplierId == v.Supplier!.Id && (o.SupplierOrder.State == SupplierOrderState.Accepted || o.SupplierOrder.State == SupplierOrderState.Delivering))
            .ToListAsync();
        orders = [.. orders.OrderBy(o => o.CaptainId == null ? default : Addresses.FlatOrder(o.Household.Flat)).ThenBy(o => o.Id)]; // a captain code: by flat number, as on /captain
        if (orders.Count == 0)
            return null;
        var household = drop.CaptainId is { } captainId ? await CaptainFlow.NameOf(v.Db, captainId) : await v.Db.Households.Where(h => h.Id == drop.HouseholdId).Select(h => h.Name).SingleAsync();
        var point = drop.PickupPointId is { } p ? Map.Point(await v.Db.PickupPoints.AsNoTracking().SingleAsync(x => x.Id == p)) : null;
        return new C.CodeHit(drop.Id, household, drop.DeliveryDay, drop.Way, Map.Window(drop.DoorFrom, drop.DoorTo), point,
            [.. orders.Select(o => new C.CodeHitOrder(o.Id, Map.Product(v, o.Group.Product), o.Amount, o.State, Flat(o)))]);
    }

    /// <summary>S-4.2: the delivery list of one day by drop; drops of a second try on that day too.</summary>
    public static async Task<C.DropList> Drops(View v, DateOnly? day)
    {
        var s = v.Supplier!;
        var orders = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).Include(o => o.Household).Include(o => o.Drop).Include(o => o.SupplierOrder!.Bid)
            .Where(o => o.DropId != null && o.Drop!.ClosedAt == null && o.SupplierOrder!.SupplierId == s.Id
                && (o.SupplierOrder.State == SupplierOrderState.Accepted || o.SupplierOrder.State == SupplierOrderState.Delivering)
                && (OrderFlow.CodeStates.Contains(o.State) || o.State == OrderState.HandedOver)).ToListAsync();
        var days = orders.Select(o => o.Drop!.DeliveryDay).Concat(orders.Where(o => o.State == OrderState.NobodyHome && o.SecondTryDay != null).Select(o => o.SecondTryDay!.Value))
            .Distinct().Order().ToList();
        var d = day ?? days.FirstOrDefault(x => x >= v.Today, days.LastOrDefault(v.Today));
        var points = (await v.Db.PickupPoints.AsNoTracking().Where(p => p.SupplierId == s.Id).ToListAsync()).ToDictionary(p => p.Id);
        var drops = new List<C.DropListDrop>();
        foreach (var g in orders.GroupBy(o => o.DropId!.Value).OrderBy(g => g.First().Drop!.Way).ThenBy(g => g.First().Drop!.DoorFrom).ThenBy(g => g.Key))
        {
            var drop = g.First().Drop!;
            bool Second(Order o) => o.State == OrderState.NobodyHome && o.SecondTryDay == d;
            var mine = g.Where(o => drop.DeliveryDay == d || Second(o)).ToList();
            if (mine.Count == 0)
                continue;
            mine = [.. mine.OrderBy(o => o.CaptainId == null ? default : Addresses.FlatOrder(o.Household.Flat)).ThenBy(o => o.Id)];
            var first = mine[0];
            var door = drop.Way is Way.Door or Way.Captain or Way.Visit && AddressOpen(v.Now, first);
            var from = Calendar.AddressFrom(first.DeliveryDay!.Value);
            C.DropCaptain? captain = null;
            var household = first.Household.Name;
            if (drop.CaptainId is { } captainId)
            {
                // One stop at the captain's (8.10): the captain's name, address and phone; per flat the orders, never a neighbour's name.
                household = await CaptainFlow.NameOf(v.Db, captainId);
                var building = CaptainFlow.Building(await v.Db.Households.AsNoTracking().SingleAsync(h => h.Id == drop.HouseholdId));
                var homes = mine.Select(o => o.HouseholdId).Distinct().Count();
                var units = mine.Select(o => o.Group.Product.Unit).Distinct().ToList();
                var quantity = mine.Sum(o => o.Amount);
                captain = new C.DropCaptain(building, homes, quantity,
                    $"Captain: {building}, {Texts.Count(homes, "household")}{(units.Count == 1 ? ", " + Texts.Amount(quantity, units[0]) : "")}");
            }
            drops.Add(new C.DropListDrop(drop.Id, household, drop.Way, Map.Window(drop.DoorFrom, drop.DoorTo), drop.PickupPointId is { } p ? Map.Point(points[p]) : null,
                door ? first.Address ?? first.Household.Address : null, door ? first.Phone ?? first.Household.Phone : null, drop.Way is Way.Door or Way.Captain or Way.Visit && v.Now < from ? from : null,
                [.. mine.Select(o => new C.DropListOrder(o.Id, o.SupplierOrderId!.Value, Map.Product(v, o.Group.Product), o.Amount, o.State, Second(o), Delivery(v, o, o.SupplierOrder!).Can, Flat(o), o.PayerId is not null,
                    BusinessFlow.InvoiceTo(o.Household), VisitWindow(o, o.SupplierOrder?.Bid.Windows), o.Way == Way.Visit ? o.WorkerName : null))],
                captain));
        }
        return new C.DropList(d, days, drops);
    }

    /// <summary>"flat 5" for an order through a captain (8.10).</summary>
    public static string? Flat(Order o) => o.CaptainId is not null && o.Way == Way.Captain ? $"flat {o.Household.Flat}" : null;

    /// <summary>The captain names ("Eka, flat 3") of these orders' captains: the one stop the supplier sees for them (8.10).</summary>
    public static async Task<Dictionary<int, string>> CaptainNames(View v, IEnumerable<Order> orders)
    {
        var names = new Dictionary<int, string>();
        foreach (var id in orders.Where(o => o.CaptainId is not null).Select(o => o.CaptainId!.Value).Distinct())
            names[id] = await CaptainFlow.NameOf(v.Db, id);
        return names;
    }

    // ---- Problems, money, profile ----

    public static async Task<C.SupplierProblems> Problems(View v)
    {
        var s = v.Supplier!;
        var problems = await v.Db.Problems.AsNoTracking().Include(p => p.Order.Group.Product).Include(p => p.Order.Household)
            .Where(p => p.Order.SupplierOrder!.SupplierId == s.Id && p.DecidedBy != DecidedBy.Captain) // captain claims are never the supplier's (R-10)
            .OrderBy(p => p.State == ProblemState.Open ? 0 : 1).ThenByDescending(p => p.Id).ToListAsync();
        var lost = await ProblemFlow.LostTo(v.Db, s.Id, v.Now, v.Rules);
        // The captain's one "I was at home" is one row per captain drop (M-13.6), at the place of its first problem.
        var rows = problems.Where(p => !CaptainFlow.IsDropReport(p)).Select(p => (p.Id, Row: Problem(v, p)))
            .Concat(problems.Where(CaptainFlow.IsDropReport).GroupBy(p => (p.Order.DropId, p.State)).Select(g => (Id: g.Min(p => p.Id), Row: CaptainDrop(v, [.. g]))));
        return new C.SupplierProblems([.. rows.OrderBy(r => r.Row.State == ProblemState.Open ? 0 : 1).ThenByDescending(r => r.Id).Select(r => r.Row)], Texts.ClaimRuleSupplier(v.Rules),
            $"Lost to {lost} household{(lost == 1 ? "" : "s")}. From {v.Rules.SupplierLostHouseholds} households, your disputes are refunded in full.");
    }

    /// <summary>One problem row as the list shows it: a captain drop's report with every flat of the drop (in the same state).</summary>
    public static async Task<C.SupplierProblem> ProblemRow(View v, int id)
    {
        var p = await v.Db.Problems.AsNoTracking().Include(x => x.Order.Group.Product).Include(x => x.Order.Household).SingleAsync(x => x.Id == id);
        if (!CaptainFlow.IsDropReport(p))
            return Problem(v, p);
        var group = await v.Db.Problems.AsNoTracking().Include(x => x.Order.Group.Product).Include(x => x.Order.Household)
            .Where(x => x.CaptainId == p.CaptainId && x.HouseholdId == p.HouseholdId && x.Kind == ProblemKind.WasAtHome && x.State == p.State && x.Order.DropId == p.Order.DropId)
            .OrderBy(x => x.Id).ToListAsync();
        return CaptainDrop(v, group);
    }

    /// <summary>M-13.6: the captain's "I was at home" on a drop missed twice. The neighbours have their money from Ertad already, so what ends with a refund
    /// moves from this supplier's payout to Ertad, and counts as missed.</summary>
    private static C.SupplierProblem CaptainDrop(View v, List<Problem> group)
    {
        var first = group.MinBy(p => p.Id)!;
        var flats = group.OrderBy(p => Addresses.FlatOrder(p.Order.Household.Flat)).ThenBy(p => p.Id).Select(p => new C.CaptainDropFlat(p.OrderId, p.Order.Household.Flat ?? "", p.Order.Group.Product.Name, p.Quantity, p.Order.Group.Product.Unit,
            p.Refund ?? p.Order.Kept)).ToList();
        var sum = flats.Sum(f => f.ToErtad);
        var flatCount = flats.Select(f => f.Flat.Trim().ToLowerInvariant()).Distinct().Count(); // a flat with milk and yoghurt is one flat (version 5.2)
        var day = first.Order.DeliveryDay ?? Calendar.Day(first.CreatedAt);
        var accept = $"You agree the captain was at home. {Texts.Money(sum)} of your payout for this drop goes to Ertad, which refunded the neighbours of "
            + $"{Texts.Count(flatCount, "flat")} already; nothing more goes back to anyone. Each order counts as missed on your record, and the drop no longer counts on the captain's.";
        var row = Problem(v, first);
        var toErtad = group.Sum(p => p.Refund ?? 0);
        var decided = first.State != ProblemState.Decided ? null
            : toErtad == 0 ? (first.DecidedBy is DecidedBy.ClaimRecord or DecidedBy.SupplierRecord ? "Decided by the captain household's claim record: nothing goes to Ertad." : $"Refused: {first.AdminReason}")
            : first.DecidedBy is DecidedBy.ClaimRecord or DecidedBy.SupplierRecord
                ? $"{Texts.Money(toErtad)} of your payout goes to Ertad: decided by {(first.DecidedBy == DecidedBy.SupplierRecord ? "your record" : "the captain household's claim record")}."
            : $"{Texts.Money(toErtad)} of your payout goes to Ertad: {first.AdminReason}";
        return row with
        {
            Household = $"The building's captain ({Texts.Count(flatCount, "flat")})", RefundIfAccepted = sum, Decision = decided,
            CaptainDrop = new C.CaptainDropProblem(day, flats, accept),
        };
    }

    public static C.SupplierProblem Problem(View v, Problem p) => new(p.Id, p.OrderId, Map.Product(v, p.Order.Group.Product),
        p.CaptainId is not null && p.HouseholdId != p.Order.HouseholdId ? "The building's captain" : p.Order.Household.Name, p.Kind, p.Quantity, p.Text,
        p.Refund ?? Math.Min(Domain.Money.Line(p.Order.Price, p.Quantity), p.Order.Kept), p.State, p.AnswerUntil, p.SupplierReason,
        p.State == ProblemState.Decided ? (p.DecidedBy is DecidedBy.ClaimRecord or DecidedBy.SupplierRecord
                ? $"{Texts.Money(p.Refund ?? 0)} refunded: decided by {(p.DecidedBy == DecidedBy.SupplierRecord ? "your record" : "the household's claim record")}."
            : p.DecidedQuantity is null ? $"Refused: {p.AdminReason}"
            : $"{Texts.Money(p.Refund ?? 0)} refunded: {p.AdminReason}") : null,
        p.State == ProblemState.Open && v.Now < p.AnswerUntil, p.State == ProblemState.Open && v.Now < p.AnswerUntil && ProblemFlow.PartKinds.Contains(p.Kind),
        p.PartQuantity is { } part && p.PartUntil is { } until ? new C.SupplierPart(part, Math.Min(Domain.Money.Line(p.Order.Price, part), p.Order.Kept), until) : null,
        ProblemFlow.AcceptedByTime(p));

    // ---- Price list (S-8) ----

    public static async Task<C.PriceListPage> PriceList(View v)
    {
        var s = v.Supplier!;
        var rows = await v.Db.PriceRows.AsNoTracking().Include(r => r.Product).Where(r => r.SupplierId == s.Id).OrderBy(r => r.Product.Name).ThenBy(r => r.Id).ToListAsync();
        var areas = await v.Db.Areas.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.Name);
        var productIds = rows.Select(r => r.ProductId).Distinct().ToList();
        var live = await v.Db.Groups.AsNoTracking().Include(g => g.Product).Include(g => g.Area)
            .Where(g => g.State == GroupState.Auction && g.EndsAt > v.Now && productIds.Contains(g.ProductId)).OrderBy(g => g.EndsAt).ToListAsync();
        var lives = new Dictionary<int, (decimal? Mine, decimal? Lowest, bool Leading)>();
        foreach (var g in live)
        {
            var active = await v.Db.Bids.AsNoTracking().Where(b => b.GroupId == g.Id && b.State == BidState.Active).ToListAsync();
            var limits = await BidFlow.Limits(v.Db, g, active, v.Now);
            var mine = active.SingleOrDefault(b => b.SupplierId == s.Id);
            lives[g.Id] = (mine is null ? null : Domain.Money.PriceAt(mine.Price, mine.Steps, limits.Quantity), limits.Lowest, mine is not null && limits.Leader?.BidId == mine.Id);
        }
        var products = await v.Db.Products.AsNoTracking().Where(p => s.Categories.Contains(p.Category)).OrderBy(p => p.Name).ToListAsync();
        var plans = v.Rules.PlansOn && await BidFlow.PlanOf(v.Db, s.Id, v.Now) == Plan.Free;
        var wins = plans ? await BidFlow.WinsThisMonth(v.Db, s.Id, v.Now) : 0;
        return new C.PriceListPage(
            [.. rows.Select(r => new C.PriceRowView(r.ProductId, r.AreaIds, r.LimitPrice, r.Door, r.PickupPointId, r.DayOffset, r.Minimum, r.On, r.Id, Map.Product(v, r.Product),
                [.. r.AreaIds.Select(a => areas.GetValueOrDefault(a, ""))], r.Door ? Map.Window(s.DoorFrom, s.DoorTo) : null, r.Note,
                [.. live.Where(g => g.ProductId == r.ProductId && r.AreaIds.Contains(g.AreaId)).Select(g => new C.PriceRowLive(g.Id, g.Area.Name, lives[g.Id].Mine, lives[g.Id].Lowest, lives[g.Id].Leading))],
                r.Windows?.Select(w => new C.PriceRowWindow(w.DayOffset, w.From, w.To, w.Visits)).ToList()))],
            [.. products.Select(p => Map.Product(v, p))],
            "When an auction for a row's product opens in its areas, the row bids just under the lowest price; with no other bid, the ceiling or the last winning price there in 90 days, whichever is lower. Each time it is outbid it bids again just under the lowest price, "
            + "never under your limit. The same rules bind it as a bid by hand. Nobody ever sees your limit; a bid you change by hand stays yours.",
            plans ? $"On Free, from your {Texts.Nth(v.Rules.FreeWins + 1)} counted win in a month ({Texts.Money(v.Rules.FreeWinFrom)} or more), {Texts.Money(v.Rules.FreeExtraWinFee)} comes off its payout. Counted wins this month: {wins}." : null);
    }

    /// <summary>A captain miss whose captain's "I was at home" ended with a refund: per order, the part that goes to Ertad at payout, not to the supplier (PayoutFlow, M-13.6).</summary>
    private static async Task<Dictionary<int, decimal>> ToErtad(View v, List<int> orderIds) =>
        (await v.Db.Problems.Where(p => orderIds.Contains(p.OrderId) && p.Order.CaptainMiss && p.CaptainId != null && p.Kind == ProblemKind.WasAtHome
                && p.DecidedBy != DecidedBy.Captain && (p.State == ProblemState.Accepted || p.State == ProblemState.Decided) && p.Refund > 0)
            .Select(p => new { p.OrderId, Refund = p.Refund!.Value }).ToListAsync()).GroupBy(p => p.OrderId).ToDictionary(g => g.Key, g => g.Sum(p => p.Refund));

    /// <summary>Early payout (P-22, 8.15): the fee of the supplier's plan, tonight's 20:00, and the early lines it will pay (none once today's payout is made).
    /// <paramref name="noCover"/> gets the orders the cover rule leaves out.</summary>
    private static async Task<(decimal FeePercent, DateTimeOffset Tonight, Dictionary<int, decimal> Lines)> EarlyNow(View v, Supplier s, List<int>? noCover = null)
    {
        var feePercent = await BidFlow.PlanOf(v.Db, s.Id, v.Now) == Plan.Pro ? v.Rules.EarlyFeeProPercent : v.Rules.EarlyFeePercent;
        var tonight = Calendar.PayoutAt(v.Now);
        var lines = Calendar.Day(tonight) == v.Today && !await v.Db.Payouts.AnyAsync(p => p.SupplierId == s.Id && p.Day == v.Today)
            ? (await PayoutFlow.Early(v.Db, s, tonight, v.Rules, noCover)).ToDictionary(e => e.Order.Id, e => e.Amount) : [];
        return (feePercent, tonight, lines);
    }

    public static async Task<C.SupplierMoney> Money(View v, DateOnly? from, DateOnly? to)
    {
        var s = v.Supplier!;
        // Without days: the last 30 days, so that the first look early in a month does not read 0.00 while orders were paid out days ago.
        var last = to ?? (from is { } start0 ? start0.AddMonths(1).AddDays(-1) : v.Today);
        var first = from ?? last.AddDays(-29);
        var (start, end) = (Calendar.StartOf(first), Calendar.EndOf(last));
        var orders = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).Include(o => o.SupplierOrder!.Bid)
            .Where(o => o.SupplierOrder!.SupplierId == s.Id && o.TakenAt >= start && o.TakenAt < end).OrderBy(o => o.TakenAt).ThenBy(o => o.Id).ToListAsync();
        var coming = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).Include(o => o.SupplierOrder!.Bid)
            .Where(o => o.SupplierOrder!.SupplierId == s.Id && (o.State == OrderState.ReadyForPickup || o.State == OrderState.HandedOver || o.State == OrderState.Confirmed || (o.State == OrderState.NotCollected && o.PaidOutAt == null)))
            .OrderBy(o => o.ReportUntil == null).ThenBy(o => o.ReportUntil).ThenBy(o => o.Id).ToListAsync();
        // G-14 "Paid out": the payouts sent in these days (done), each with the orders in it: paid out, paid early (P-22) or settled after an early payout.
        var payoutRows = await v.Db.Payouts.AsNoTracking().Where(p => p.SupplierId == s.Id && p.At >= start && p.At < end).OrderByDescending(p => p.At).ToListAsync();
        var sentIds = payoutRows.Where(p => p.DoneAt != null).Select(p => p.Id).ToList();
        var paid = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).Include(o => o.SupplierOrder!.Bid)
            .Where(o => o.PayoutId != null && sentIds.Contains(o.PayoutId.Value) || o.EarlyPayoutId != null && sentIds.Contains(o.EarlyPayoutId.Value)).OrderBy(o => o.Id).ToListAsync();
        var ids = orders.Concat(coming).Select(o => o.Id).Distinct().ToList();
        var unpaid = await Ertad.Payments.Payments.Unpaid(v.Db).Where(p => p.Kind == PaymentKind.Payout && p.SupplierId == s.Id && p.PayoutId != null).OrderByDescending(p => p.Id).ToListAsync();
        var failedPayouts = unpaid.ToDictionary(p => p.PayoutId!.Value, p => p.NextTryAt);
        var failed = coming.Where(o => o.PayoutId is { } pid && failedPayouts.ContainsKey(pid)).ToDictionary(o => o.Id, o => failedPayouts[o.PayoutId!.Value]);
        var held = await HeldBy(v, ids);
        // A captain miss whose captain's "I was at home" ended with a refund: that part goes to Ertad at payout, not to the supplier (PayoutFlow, M-13.6).
        var allIds = ids.Concat(paid.Select(o => o.Id)).ToList();
        var toErtad = await ToErtad(v, allIds);
        decimal Back(Order o) => Math.Min(toErtad.GetValueOrDefault(o.Id), o.Kept);
        // Early payout (P-22, 8.15): the lines tonight's 20:00 will pay (no payout of today yet), the orders it leaves out for the cover rule, and the fee of the plan.
        var plan = await BidFlow.PlanOf(v.Db, s.Id, v.Now);
        var noCover = new List<int>();
        var (feePercent, tonight, earlyTonight) = await EarlyNow(v, s, noCover);
        var earlyIds = orders.Concat(coming).Concat(paid).Where(o => o.EarlyPayoutId is not null).Select(o => o.EarlyPayoutId!.Value).Distinct().ToList();
        var earlyAt = await v.Db.Payouts.AsNoTracking().Where(p => earlyIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.At);
        var services = (await v.Db.Categories.AsNoTracking().Where(c => c.Kind == CategoryKind.Service).Select(c => c.Key).ToListAsync()).ToHashSet();
        C.MoneyEarly? Early(Order o, decimal? payout)
        {
            if (earlyTonight.TryGetValue(o.Id, out var tonightAmount))
                return new C.MoneyEarly(tonightAmount, Domain.Money.EarlyFee(payout ?? 0, feePercent), null, null,
                    $"{Texts.Money(tonightAmount)} is paid early tonight at 20:00; the rest after the report time, less the early-payout fee.");
            if (o.EarlyAmount is not { } e)
                return null;
            var fee = o.EarlyFee ?? (o.Kept == 0 ? 0 : Domain.Money.EarlyFee(payout ?? 0, feePercent));
            var rest = o.State == OrderState.Refunded ? -e : Domain.Money.EarlyRest(payout ?? 0, fee, e);
            var paidAt = o.EarlyPayoutId is { } id && earlyAt.TryGetValue(id, out var at) ? $" on {Texts.Time(at)}" : " at 20:00";
            var restText = rest < 0 ? $"A refund took more than was left: {Texts.Money(-rest)} {(o.EarlySettledAt is null ? "comes" : "came")} off your next payouts."
                : o.EarlySettledAt is not null ? $"The rest, {Texts.Money(rest)} after the fee of {Texts.Money(fee)}, was paid at the report time."
                : $"The rest, {Texts.Money(rest)} after the fee of {Texts.Money(fee)}, {(o.ReportUntil is { } until ? $"on {Texts.Time(Calendar.PayoutAt(until))}" : "after the report time")}.";
            return new C.MoneyEarly(e, fee, rest, o.EarlySettledAt, $"{Texts.Money(e)} paid early{paidAt}. {restText}");
        }
        var newPayer = new HashSet<int>();
        foreach (var o in coming.Where(o => o.PayerId is not null && o.ConfirmedAt is not null && o.EarlyAmount is null))
            if (await v.Db.Orders.CountAsync(x => x.PayerId == o.PayerId && x.ConfirmedBy == ConfirmedBy.Code && x.ConfirmedAt < o.ConfirmedAt && !v.Db.CardDisputes.Any(d => d.OrderId == x.Id))
                < v.Rules.NewPayerConfirmed)
                newPayer.Add(o.Id);
        // 8.15: why an order confirmed while early payout is on is paid at the normal time; null when it is (or will be tonight) paid early, or early payout is off.
        string? EarlyText(Order o)
        {
            if (!s.EarlyPayout || o.EarlyAmount is not null || earlyTonight.ContainsKey(o.Id) || o.PayoutId is not null)
                return null;
            // Handed over without code (decision 8): the household may still give its code until the 20:00 of that day; after it, only the normal time is left.
            if (o.State == OrderState.HandedOver && o.HandedOverAt is { } handed)
                return Calendar.PayoutAt(handed) <= v.Now ? "Paid at the normal time: not confirmed by the household's code." : null;
            if (o.State != OrderState.Confirmed || o.ConfirmedAt is not { } confirmed)
                return null;
            if (o.ConfirmedBy is not (ConfirmedBy.Code or ConfirmedBy.Captain))
                return "Paid at the normal time: not confirmed by the household's code.";
            if (services.Contains(o.Group.Product.Category))
                return "Paid at the normal time: services are not paid early.";
            const string cover = "Paid at the normal time: not enough other orders held to cover early payouts.";
            if (noCover.Contains(o.Id))
                return cover;
            if (Calendar.PayoutAt(confirmed) is var at && at > v.Now)
                return null; // its 20:00 is still to come (an open problem holds it, or it is tonight's)
            if (Calendar.Day(at) != Calendar.Day(confirmed))
                return "Paid at the normal time: confirmed after 20:00.";
            return newPayer.Contains(o.Id) ? "Paid at the normal time: paid by a new payer's card." : cover;
        }
        C.MoneyRow Row(Order o, decimal? commission, decimal? payout)
        {
            var problem = held.GetValueOrDefault(o.Id);
            var state = o.PaidOutAt is not null ? C.MoneyRowState.Paid : o.State == OrderState.Refunded ? C.MoneyRowState.Refunded : failed.ContainsKey(o.Id) ? C.MoneyRowState.Failed
                : problem is not null ? C.MoneyRowState.Held : C.MoneyRowState.Waiting;
            return new C.MoneyRow(o.Id, o.SupplierOrderId!.Value, o.Group.Product.Name, o.DeliveryDay ?? o.Group.Day, o.Total, o.Refunded, o.Disputed, commission, payout, state,
                state == C.MoneyRowState.Held ? HeldUntil(problem!.P) : state == C.MoneyRowState.Failed ? failed[o.Id] : o.ReportUntil, o.PaidOutAt, state == C.MoneyRowState.Held ? HeldText(problem!) : null,
                Back(o) is > 0 and var back ? $"{Texts.Money(back)} to Ertad: the building's captain was at home for both tries, and Ertad had refunded the neighbours." : null,
                Early(o, payout ?? Domain.Money.Payout(o.Kept - Back(o), commission ?? Domain.Money.Commission(o.Kept - Back(o), o.SupplierOrder?.Bid.CommissionPercent ?? 0, o.Group.MinCommission()))),
                EarlyText(o));
        }
        var rows = orders.Select(o => Row(o, o.Commission, o.Payout)).ToList();
        var paidRows = paid.ToDictionary(o => o.Id, o => Row(o, o.Commission, o.Payout));
        var paidDays = payoutRows.Where(p => p.DoneAt != null).Select(p => new C.PaidDay(p.Day, p.SupplierAmount,
            [.. paid.Where(o => o.PayoutId == p.Id || o.EarlyPayoutId == p.Id).Select(o => paidRows[o.Id])],
            paid.Where(o => o.EarlyPayoutId == p.Id).Sum(o => o.EarlyAmount ?? 0), p.Covered.Sum(c => c.Amount))).ToList();
        var pro = await PeriodFlow.ActiveOf(v.Db, PeriodKind.Pro, s.Id, null);
        var charges = await v.Db.Payments.Where(p => p.Kind == PaymentKind.Charge && p.SupplierId == s.Id).OrderByDescending(p => p.Id).Select(p => new C.ChargeRow(p.CreatedAt, p.Amount, p.State))
            .ToListAsync();
        // Coming payouts: per 20:00, as PayoutFlow will make them (6.5); an order held by a problem or a dispute, handed over without code, or ready for pickup and not
        // collected yet, has no time yet (collected or not, it is paid out).
        // An order paid early (8.15) comes with what is left of it (never below 0: a rest below 0 is owed), and tonight's early line is a payout of its own.
        var comingList = new List<(DateTimeOffset? At, C.MoneyRow Row, decimal Amount)>();
        foreach (var o in coming)
        {
            var commission = o.Commission ?? Domain.Money.Commission(o.Kept - Back(o), o.SupplierOrder!.Bid.CommissionPercent, o.Group.MinCommission()); // as PayoutFlow will store it
            var row = Row(o, commission, o.Payout ?? Domain.Money.Payout(o.Kept - Back(o), commission));
            DateTimeOffset? at = row.State is C.MoneyRowState.Held || o.State is OrderState.HandedOver or OrderState.ReadyForPickup || o.ReportUntil is null ? null
                : o.PayoutId is not null ? null : Calendar.PayoutAt(Calendar.Max(o.ReportUntil.Value, v.Now));
            var amount = row.Payout ?? 0;
            if (row.Early is { } e)
            {
                if (e.Rest is null)
                    comingList.Add((tonight, row, e.Amount));
                amount = Math.Max(e.Rest ?? Domain.Money.EarlyRest(amount, e.Fee, e.Amount), 0);
            }
            comingList.Add((at, row, amount));
        }
        var comingPayouts = comingList.GroupBy(c => c.At).OrderBy(g => g.Key is null).ThenBy(g => g.Key)
            .Select(g => new C.ComingPayout(g.Key, g.Sum(c => c.Amount), [.. g.Select(c => c.Row)],
                // Only the when: the page shows the amount and the number of orders beside it.
                g.Key is { } at ? Texts.Time(at) : "When the problem, the handover or the pickup ends")).ToList();
        var payoutIds = payoutRows.Select(p => p.Id).ToList();
        var payoutPayments = await v.Db.Payments.AsNoTracking().Where(p => p.PayoutId != null && payoutIds.Contains(p.PayoutId.Value)).ToListAsync();
        PaymentState PayoutState(Payout p) => p.DoneAt is not null ? PaymentState.Succeeded
            : payoutPayments.Where(x => x.PayoutId == p.Id).OrderBy(x => x.Id).Select(x => (PaymentState?)x.State).LastOrDefault() ?? PaymentState.Pending;
        var charges5 = await v.Db.SupplierCharges.AsNoTracking().Where(c => c.SupplierId == s.Id && (c.EndedAt == null && c.Covered < c.Amount || c.CreatedAt >= start && c.CreatedAt < end))
            .OrderByDescending(c => c.CreatedAt).ToListAsync();
        var chargeOrders = await v.Db.SupplierOrders.Where(so => charges5.Select(c => c.SupplierOrderId).Contains(so.Id)).Select(so => new { so.Id, so.Group.Product.Name, so.Group.Day }).ToDictionaryAsync(x => x.Id);
        var disputeOrders = await v.Db.CardDisputes.Where(d => charges5.Select(c => c.CardDisputeId).Contains(d.Id))
            .Select(d => new { d.Id, Name = v.Db.Orders.Where(o => o.Id == d.OrderId).Select(o => o.Group.Product.Name).Single(), Day = v.Db.Orders.Where(o => o.Id == d.OrderId).Select(o => o.DeliveryDay).Single() })
            .ToDictionaryAsync(x => x.Id);
        string OwedText(SupplierCharge c)
        {
            var (name, day) = c.CardDisputeId is { } did && disputeOrders.TryGetValue(did, out var d) ? (d.Name, d.Day)
                : c.SupplierOrderId is { } sid && chargeOrders.TryGetValue(sid, out var so) ? (so.Name, (DateOnly?)so.Day) : ("", null);
            var kind = c.Kind switch { ChargeKind.ExtraWinFee => "Extra-win fee", ChargeKind.CardDispute => "Card dispute", ChargeKind.EarlySettle => "Early payout settled", _ => "Card dispute given back" };
            return $"{kind}, {name}{(day is { } x ? $", {Texts.Day(x)}" : "")}: {(c.Amount < 0 ? "+" : "−")}{Texts.Money(Math.Abs(c.Amount))}";
        }
        var debt = await BidFlow.Debt(v.Db, s.Id, v.Now);
        // Fees: extra-win fees and the early-payout fees of the chosen orders (P-15, P-22).
        var fees = charges5.Where(c => c.Kind == ChargeKind.ExtraWinFee && c.CreatedAt >= start && c.CreatedAt < end).Sum(c => c.Amount) + orders.Sum(o => o.EarlyFee ?? 0);
        // "Together" is one sum over the orders taken in these days (5.1 tester's findings, web 2): a dispute charged after a payout is under "What you owe".
        var disputes = rows.Sum(r => r.Disputes);
        // An order paid early (8.15) has no payout until its report time, but its E already reached the bank: "paid early", not "not paid out yet" (5.1 findings, backend).
        var paidEarly = rows.Where(r => r.Payout is null && r.State != C.MoneyRowState.Refunded && r.Early is { Rest: not null })
            .Sum(r => Math.Min(r.Early!.Amount, Math.Max(r.Taken - r.Refunds - r.Disputes, 0)));
        var notPaidOut = rows.Where(r => r.Payout is null).Sum(r => r.Taken - r.Refunds - r.Disputes) - paidEarly;
        var back =orders.Where(o => o.Payout is not null).Sum(Back); // a paid-out captain miss: its payout is Kept − Back − Commission (PayoutFlow, 8.10)
        return new C.SupplierMoney(first, last,
            new C.MoneyTotals(rows.Sum(r => r.Taken), rows.Sum(r => r.Refunds), rows.Sum(r => r.Commission ?? 0), rows.Sum(r => r.Payout ?? 0), fees, disputes, comingList.Sum(c => c.Amount), notPaidOut, back, paidEarly), rows,
            unpaid.Count == 0 ? null : Texts.PayoutFailed(unpaid[0].NextTryAt),
            plan, v.Rules.PlansOn, pro is null ? null : new C.ProInfo(pro.Fee, pro.EndsAt, pro.Renew), v.Rules.ProFee, charges,
            s.CardSavedAt is { } saved ? new C.SavedCard(saved) : null, comingPayouts,
            [.. payoutRows.Select(p => new C.PayoutRow(p.At, p.SupplierAmount, p.Orders, p.Covered.Sum(c => c.Amount), PayoutState(p)))],
            paidDays, paidDays.Sum(d => d.Total),
            [.. charges5.Select(c => new C.OwedRow(c.CreatedAt, c.Kind, c.Amount, c.Covered, OwedText(c)))],
            debt is null ? null : new C.DebtView(debt.Id, debt.Owed, debt.CreatedAt, $"Pay {Texts.Money(debt.Owed)} now"),
            plan == Plan.Free && v.Rules.PlansOn ? await ProCompare(v, s.Id) : null,
            await v.Db.Payments.AnyAsync(p => p.SupplierId == s.Id && p.Kind == PaymentKind.Charge && p.State == PaymentState.Pending),
            await EarlyView(v, s, feePercent));
    }

    /// <summary>S-6, P-22: the early-payout switch, what is missing, and the example from the supplier's own last order confirmed by a code.</summary>
    private static async Task<C.EarlyView> EarlyView(View v, Supplier s, decimal feePercent)
    {
        var why = await SupplierFlow.EarlyWhy(v.Db, s, v.Rules, v.Now);
        var last = await v.Db.Orders.AsNoTracking().Include(o => o.Group.Product).Include(o => o.SupplierOrder!.Bid)
            .Where(o => o.SupplierOrder!.SupplierId == s.Id && o.ConfirmedAt != null && (o.ConfirmedBy == ConfirmedBy.Code || o.ConfirmedBy == ConfirmedBy.Captain)
                && !v.Db.Categories.Any(c => c.Key == o.Group.Product.Category && c.Kind == CategoryKind.Service))
            .OrderByDescending(o => o.ConfirmedAt).ThenByDescending(o => o.Id).FirstOrDefaultAsync();
        string text;
        if (last is null)
            text = $"{v.Rules.EarlyPayoutPercent:0.##} % of an order's payout at 20:00 on the day of the household's code, the rest at the normal payout. "
                + $"Fee: {feePercent:0.##} % of the order's payout, taken from the rest.";
        else
        {
            var kept = last.Total;
            var payout = Domain.Money.Payout(kept, Domain.Money.Commission(kept, last.SupplierOrder!.Bid.CommissionPercent, last.Group.MinCommission()));
            var early = Domain.Money.EarlyAmount(payout, v.Rules.EarlyPayoutPercent);
            var fee = Domain.Money.EarlyFee(payout, feePercent);
            var normal = Calendar.Day(Calendar.PayoutAt(Calendar.In(last.ConfirmedAt!.Value, v.Rules.ReportHours)));
            text = $"{last.Group.Product.Name}, your last order: paid at 20:00 on the day of the code instead of {Texts.Day(normal)}: "
                + $"{Texts.Money(early)} then, {Texts.Money(Domain.Money.EarlyRest(payout, fee, early))} on {Texts.Day(normal)} (fee {Texts.Money(fee)}).";
        }
        return new C.EarlyView(s.EarlyPayout, why is null, why, feePercent, text);
    }

    /// <summary>On Free: what the last 30 days would have cost on Pro.</summary>
    private static async Task<string?> ProCompare(View v, int supplierId)
    {
        var from = v.Now.AddDays(-30);
        var fees = await v.Db.SupplierCharges.Where(c => c.SupplierId == supplierId && c.Kind == ChargeKind.ExtraWinFee && c.CreatedAt >= from).SumAsync(c => c.Amount);
        var kept = await v.Db.Orders.Where(o => o.SupplierOrder!.SupplierId == supplierId && o.PaidOutAt >= from).Select(o => o.Total - o.Refunded - o.Disputed).ToListAsync();
        var less = Domain.Money.Half(kept.Sum() * v.Rules.ProReduction / 100);
        if (fees == 0 && less == 0)
            return null;
        return $"Last 30 days on Pro: {Texts.Money(v.Rules.ProFee)} for the plan, {Texts.Money(fees)} less in fees and {Texts.Money(less)} less commission.";
    }

    public static async Task<C.RecordView> Record(View v, Supplier s)
    {
        var r = v.Rules;
        var c = await SupplierFlow.Counts(v.Db, s, r, v.Now);
        var tone = s.State == SupplierState.Suspended ? Tone.Bad : s.WarnedFor is not null ? Tone.Warn : Tone.Good;
        var lost = await ProblemFlow.LostTo(v.Db, s.Id, v.Now, r);
        var debt = await BidFlow.Debt(v.Db, s.Id, v.Now);
        // The rule counts the last 10 rated orders; households see the average of all ratings (Briefs). Say both, so "from 10" never reads as all (5.2 tester).
        var shown = (await Briefs(v, [s.Id]))[s.Id];
        var rated = c.Rating is not { } rating ? "Rating: none yet."
            : $"Rating: {rating:0.0} over your last {(c.Ratings == 1 ? "rated order" : $"{c.Ratings} rated orders")}{(shown.Ratings > c.Ratings ? $"; households see {shown.Rating:0.0} from {shown.Ratings} ratings in all" : "")}.";
        return new C.RecordView(s.State, tone, c.Missed, c.Late, c.LateOf, c.Rating, c.Ratings, lost,
            debt is null ? null : BidFlow.DebtText(debt),
            // "of at most 1" read as if one missed order were the limit: the count, then what suspends.
            [$"Missed: {c.Missed} in {r.RecordDays} days; {r.SuspendMissed} suspend you.", $"Late: {c.Late} of your last {c.LateOf}; {r.SuspendLate} suspend you.",
                $"{rated} Below {r.SuspendRatingBelow:0.0} over the last 10, with at least {r.SuspendMinRatings} ratings, suspends you."],
            s.WarnedFor is { } w ? SupplierFlow.Warning(w, r) : null,
            s.State == SupplierState.Suspended ? new C.SuspendedView(s.SuspendedReason ?? "", s.SuspendedUntil!.Value, s.SuspendedByAdmin,
                $"Your account is active again on {Texts.Time(s.SuspendedUntil.Value)}. Ertad can lift it earlier.") : null);
    }

    public static async Task<C.SupplierOwnProfile> OwnProfile(View v)
    {
        var s = await v.Db.Suppliers.AsNoTracking().Include(x => x.PickupPoints).Include(x => x.User).SingleAsync(x => x.Id == v.Supplier!.Id);
        var plan = await BidFlow.PlanOf(v.Db, s.Id, v.Now);
        // P-12, S-7.1: the rate a new bid gets in each of its categories at its present plan; none while commission is off.
        var reduction = v.Rules.PlansOn && plan == Plan.Pro ? v.Rules.ProReduction : 0;
        var rates = !v.Rules.CommissionOn ? [] : (await v.Db.Categories.AsNoTracking().Where(c => s.Categories.Contains(c.Key)).OrderBy(c => c.Key).ToListAsync())
            .Select(c => new C.RateRow(c.Key, Domain.Money.Rate(c.CommissionPercent, reduction))).ToList();
        return new C.SupplierOwnProfile(s.Name, s.Contact, s.Phone, s.Categories, s.AreaIds,
            s.DoorAreaIds.Count > 0 && s.DoorFrom is { } f ? new C.DoorInput(s.DoorAreaIds, new C.Window(f, s.DoorTo!.Value)) : null,
            [.. s.PickupPoints.Where(p => p.Active).OrderBy(p => p.Id).Select(p => new C.PointInput(p.Id, p.Name, p.Address, Calendar.Weekdays(p.OpenDays ?? Calendar.EveryDay), p.Opens ?? new TimeOnly(9, 0), p.Closes ?? new TimeOnly(19, 0)))], s.AutoAccept,
            s.CompanyCode, s.User.Email ?? "", s.PayoutRef is not null, plan,
            [.. s.PickupPoints.Where(p => p.Active && !p.DaysChecked).OrderBy(p => p.Id).Select(p => p.Id)], s.User.RecoveryAt, rates, await Profile(v, s.Id), await Record(v, s));
    }

    public static async Task<C.SupplierSelf> Self(View v, Supplier s) => new(s.Id, s.Name, s.State, await BidFlow.PlanOf(v.Db, s.Id, v.Now), s.PayoutRef is not null);
}
