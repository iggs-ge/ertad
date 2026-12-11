using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using Group = Ertad.Data.Group;

namespace Ertad.Flow;

/// <summary>What a supplier may bid now in a group (BidForm, P-5, P-8). Never shows single highest prices.</summary>
public sealed record BidLimits(decimal Quantity, Auction.Terms? Leader, decimal? Lowest, decimal MaxPrice, decimal MinimumMost, decimal AutomaticAtLowest);

/// <summary>The states of a bid (TECHNICAL.md 8.3, product 7.3).</summary>
public static class BidFlow
{
    public static async Task<List<Bid>> Active(Work work, Group group) =>
        await work.Db.Bids.Where(b => b.GroupId == group.Id && b.State == BidState.Active).ToListAsync();

    /// <param name="now">For the business amounts that count in Q (chapter 5, M-14).</param>
    public static async Task<BidLimits> Limits(AppDb db, Group group, List<Bid> active, DateTimeOffset now)
    {
        var wishes = await Counted(db, group, now);
        var q = wishes.Sum(w => w.Amount);
        var leader = Auction.Leader(active.Select(b => b.Terms), q);
        var lowest = leader?.At(q);
        var ceiling = group.Ceiling ?? 0;
        var rules = group.Rules ?? Rules.Default;
        var max = Money.MaxAllowed(lowest, lowest is null ? 0 : Money.MinStep(lowest.Value, rules.MinStepPercent), ceiling);
        var list = wishes.Select(w => (w.Amount, w.MaxPrice, w.AutoBuy)).ToList();
        return new BidLimits(q, leader, lowest, max, Auction.AutoQuantity(list, max), Auction.AutoQuantity(list, lowest ?? ceiling));
    }

    /// <summary>The amounts of the household orders that would pay automatically at or below <paramref name="price"/> now, and of all (the bid totals,
    /// which count the commission per order).</summary>
    public static async Task<(List<decimal> Automatic, List<decimal> All)> AmountsAt(AppDb db, Group group, decimal price, DateTimeOffset now)
    {
        var wishes = await Counted(db, group, now);
        return (wishes.Where(w => w.AutoBuy && w.MaxPrice >= price).Select(w => w.Amount).ToList(), wishes.Select(w => w.Amount).ToList());
    }

    /// <summary>The InGroup wishes that count in Q: every home's, a business's only while it is "sure" (chapter 5, M-14).</summary>
    private static async Task<List<(decimal Amount, decimal? MaxPrice, bool AutoBuy)>> Counted(AppDb db, Group group, DateTimeOffset now)
    {
        var maybe = await BusinessFlow.Maybe(db, group.Rules ?? Rules.Default, now, [group.Id]);
        var wishes = await db.Wishes.Where(w => w.GroupId == group.Id && w.State == WishState.InGroup).OrderBy(w => w.JoinedGroupAt).ThenBy(w => w.Id).Select(w => new { w.Id, Amount = w.Amount!.Value, w.MaxPrice, w.AutoBuy }).ToListAsync();
        return [.. wishes.Where(w => !maybe.Contains(w.Id)).Select(w => (w.Amount, w.MaxPrice, w.AutoBuy))];
    }

    /// <summary>Plan of a supplier now: Pro while an Active Pro period covers now.</summary>
    public static async Task<Plan> PlanOf(AppDb db, int supplierId, DateTimeOffset now) =>
        await db.Periods.AnyAsync(p => p.Kind == PeriodKind.Pro && p.SupplierId == supplierId && p.State == PeriodState.Active && p.StartsAt <= now && p.EndsAt > now)
            ? Plan.Pro : Plan.Free;

    /// <summary>The start of this Tbilisi month.</summary>
    public static DateTimeOffset MonthStart(DateTimeOffset now) => Calendar.Day(now) is var day ? Calendar.StartOf(new DateOnly(day.Year, day.Month, 1)) : now;

    /// <summary>P-15 counted wins of the Tbilisi month of <paramref name="now"/>, in their order (won_at, then worth desc, then group): Won, a supplier order
    /// it did not pass on, worth at least the group's freeWinFrom, plans on in the group, no Pro period at won_at.</summary>
    public static async Task<List<int>> CountedWins(AppDb db, int supplierId, DateTimeOffset now)
    {
        var from = MonthStart(now);
        var to = Calendar.StartOf(Calendar.Day(from).AddMonths(1));
        var wins = await db.Bids.Where(b => b.SupplierId == supplierId && b.State == BidState.Won && b.WonAt >= from && b.WonAt < to
                && db.SupplierOrders.Any(so => so.GroupId == b.GroupId && !db.PassOns.Any(p => p.SupplierOrderId == so.Id && p.SupplierId == supplierId))
                && !db.Periods.Any(p => p.Kind == PeriodKind.Pro && p.SupplierId == supplierId && p.StartsAt <= b.WonAt && p.EndsAt > b.WonAt))
            .Select(b => new { b.GroupId, b.WonAt, b.Group.Rules, Worth = b.Group.Price * b.Group.QuantityAtEnd }).ToListAsync();
        return [.. wins.Where(w => w.Rules is { PlansOn: true } r && w.Worth >= r.FreeWinFrom).OrderBy(w => w.WonAt).ThenByDescending(w => w.Worth).ThenBy(w => w.GroupId).Select(w => w.GroupId)];
    }

    public static async Task<int> WinsThisMonth(AppDb db, int supplierId, DateTimeOffset now) => (await CountedWins(db, supplierId, now)).Count;

    /// <summary>A fee win (P-15): number freeWins + 1 or later of its month.</summary>
    public static async Task<bool> IsFeeWin(AppDb db, int supplierId, Group group)
    {
        if (group.Rules is not { PlansOn: true } rules || await db.Bids.Where(b => b.GroupId == group.Id && b.SupplierId == supplierId && b.State == BidState.Won).Select(b => b.WonAt).SingleOrDefaultAsync() is not { } wonAt)
            return false;
        var index = (await CountedWins(db, supplierId, wonAt)).IndexOf(group.Id);
        return index >= rules.FreeWins;
    }

    /// <summary>8.3 extra-win line, on Free while plans are on: counted wins this month + live auctions it leads (this one included) ≥ freeWins + 1.</summary>
    public static async Task<string?> ExtraWinText(AppDb db, Group group, int supplierId, DateTimeOffset now, bool includeThis)
    {
        var rules = group.Rules ?? Rules.Default;
        if (!rules.PlansOn || await PlanOf(db, supplierId, now) != Plan.Free)
            return null;
        var wins = await WinsThisMonth(db, supplierId, now);
        var leading = 0;
        foreach (var g in await db.Groups.Where(g => g.State == GroupState.Auction && g.EndsAt > now && db.Bids.Any(b => b.GroupId == g.Id && b.SupplierId == supplierId && b.State == BidState.Active)).ToListAsync())
        {
            var limits = await Limits(db, g, await db.Bids.Where(b => b.GroupId == g.Id && b.State == BidState.Active).ToListAsync(), now);
            if (limits.Leader is { } l && await db.Bids.AnyAsync(b => b.Id == l.BidId && b.SupplierId == supplierId) || g.Id == group.Id && includeThis)
                leading++;
        }
        if (includeThis && !await db.Groups.AnyAsync(g => g.Id == group.Id && g.State == GroupState.Auction && db.Bids.Any(b => b.GroupId == g.Id && b.SupplierId == supplierId && b.State == BidState.Active)))
            leading++;
        return wins + leading >= rules.FreeWins + 1 ? Texts.ExtraWin(rules, wins, leading) : null;
    }

    /// <summary>6.6: a card-dispute share owed for more than 30 days.</summary>
    public static Task<SupplierCharge?> Debt(AppDb db, int supplierId, DateTimeOffset now) =>
        db.SupplierCharges.Where(c => c.SupplierId == supplierId && (c.Kind == ChargeKind.CardDispute || c.Kind == ChargeKind.EarlySettle) && c.EndedAt == null && c.Covered < c.Amount && c.CreatedAt <= now.AddDays(-DebtDays))
            .OrderBy(c => c.CreatedAt).FirstOrDefaultAsync();

    public const int DebtDays = 30;

    /// <summary>6.6: why bids stop, on Auctions and in the record: "You owe 9.95 for an early payout since Sat 26 Dec. Pay it on Money to bid again."</summary>
    public static string DebtText(SupplierCharge debt) =>
        $"You owe {Texts.Money(debt.Owed)} for {(debt.Kind == ChargeKind.EarlySettle ? "an early payout" : "a card dispute")} since {Texts.Day(Calendar.Day(debt.CreatedAt))}. Pay it on Money to bid again.";

    /// <summary>P-4a: the record is short (the order limit counts) until newSupplierDeliveries Done supplier orders without Missed, each worth at least freeWinFrom,
    /// or at least that many worth newSupplierDeliveries × freeWinFrom together (150.00), so a small farm with many small deliveries is not held back for ever.</summary>
    public static async Task<bool> RecordShort(AppDb db, int supplierId, Rules rules)
    {
        var done = await db.SupplierOrders.Where(so => so.SupplierId == supplierId && so.State == SupplierOrderState.Done
                && !db.RecordEvents.Any(r => r.SupplierOrderId == so.Id && r.Kind == RecordKind.Missed))
            .Select(so => new { so.Group.Rules, Worth = so.Group.Price * so.Group.QuantityAtEnd ?? 0 }).ToListAsync();
        var big = done.Count(d => d.Worth >= (d.Rules ?? Rules.Default).FreeWinFrom);
        return big < rules.NewSupplierDeliveries && !(done.Count >= rules.NewSupplierDeliveries && done.Sum(d => d.Worth) >= rules.NewSupplierDeliveries * rules.FreeWinFrom);
    }

    /// <summary>P-4a use of a category: Active bids (Q now × ceiling) and open supplier orders it is the current supplier of (quantity × price).</summary>
    public static async Task<decimal> CategoryUse(AppDb db, int supplierId, string category, DateTimeOffset now)
    {
        var bids = await db.Bids.Where(b => b.SupplierId == supplierId && b.State == BidState.Active && b.Group.Product.Category == category)
            .Select(b => new { b.GroupId, Ceiling = b.Group.Ceiling ?? 0 }).ToListAsync();
        var use = 0m;
        foreach (var b in bids)
            use += Money.Worth(await BusinessFlow.Quantity(db, Rules.Default, now, b.GroupId), b.Ceiling);
        var orders = await db.SupplierOrders.Where(so => so.SupplierId == supplierId && so.Group.Product.Category == category
                && (so.State == SupplierOrderState.WaitingToAccept || so.State == SupplierOrderState.Accepted || so.State == SupplierOrderState.Delivering))
            .Select(so => new { so.Quantity, so.Price }).ToListAsync();
        return use + orders.Sum(o => Money.Worth(o.Quantity, o.Price));
    }

    /// <summary>Areas of the month (8.3): the areas of its Active bids and of the auctions it won this month.</summary>
    public static async Task<List<Data.Area>> AreasThisMonth(AppDb db, int supplierId, DateTimeOffset now)
    {
        var from = MonthStart(now);
        return await db.Bids.Where(b => b.SupplierId == supplierId && (b.State == BidState.Active || (b.State == BidState.Won && b.WonAt >= from)))
            .Select(b => b.Group.Area).Distinct().OrderBy(a => a.Name).ToListAsync();
    }

    /// <summary>May bid (S-1.5, 8.3), from the supplier's present profile, at every bid; the Free limits only for a new bid. Null: it may.</summary>
    private static async Task<string> CategoryName(AppDb db, string key) => await db.Categories.Where(c => c.Key == key).Select(c => c.Name).SingleOrDefaultAsync() ?? key;

    public static async Task<Auction.Refusal?> MayNotBid(AppDb db, Group group, Supplier supplier, Rules now, DateTimeOffset at, bool newBid)
    {
        if (supplier.State == SupplierState.Suspended)
            return new(ErrorCode.Suspended, $"Your account is suspended until {Texts.Time(supplier.SuspendedUntil!.Value)}. You cannot bid.");
        if (!GroupFlow.Serves(supplier, group.Product.Category, group.AreaId))
            return new(ErrorCode.NotEligible, $"You cannot bid here: you do not deliver {(await CategoryName(db, group.Product.Category)).ToLowerInvariant()} in {group.Area.Name}. Add them in your profile.");
        if (supplier.PayoutRef is null)
            return new(ErrorCode.NoPayoutAccount, "Connect a payout account first (your profile).");
        if (await Debt(db, supplier.Id, at) is { } debt)
            return new(ErrorCode.DebtOwed, DebtText(debt));
        if (!newBid)
            return null;
        var rules = group.Rules ?? now;
        if (await RecordShort(db, supplier.Id, rules))
        {
            var limit = await db.Categories.Where(c => c.Key == group.Product.Category).Select(c => (decimal?)c.NewSupplierLimit).SingleOrDefaultAsync() ?? 300;
            var with = await CategoryUse(db, supplier.Id, group.Product.Category, at) + Money.Worth(await BusinessFlow.Quantity(db, rules, at, group.Id), group.Ceiling ?? 0);
            if (with > limit)
                return new(ErrorCode.NewSupplierLimit, $"Limit while your record is short ({Texts.ShortRecordUntil(rules)}): your auctions and open orders in "
                    + $"{await CategoryName(db, group.Product.Category)} can be worth up to {Texts.Money(limit)} together. With this one: about {Texts.Money(with)}.");
        }
        if (!now.PlansOn || await PlanOf(db, supplier.Id, at) != Plan.Free)
            return null;
        if (supplier.AreaIds.Count > now.FreeAreas)
            return new(ErrorCode.PlanLimit, $"On Free you keep at most {now.FreeAreas} areas. Change your areas in your profile to bid in new auctions.");
        var areas = await AreasThisMonth(db, supplier.Id, at);
        if (areas.Select(a => a.Id).Append(group.AreaId).Distinct().Count() > now.FreeAreas)
            return new(ErrorCode.PlanLimit, $"On Free you bid in at most {now.FreeAreas} areas a month (this month: {string.Join(", ", areas.Select(a => a.Name))}).");
        return null;
    }

    /// <summary>The commission rate a new bid of this supplier would get (P-12).</summary>
    public static async Task<decimal> RateFor(AppDb db, Group group, int supplierId, DateTimeOffset now)
    {
        var rules = group.Rules ?? Rules.Default;
        var reduction = rules.PlansOn && await PlanOf(db, supplierId, now) == Plan.Pro ? rules.ProReduction : 0;
        return Money.Rate(group.CommissionPercent ?? 0, reduction);
    }

    /// <summary>S places or lowers its bid. The lock orders bids, so the check is against the lowest price after the lock.
    /// A hand bid lets the price lists answer (8.8) unless <paramref name="settle"/> is false (the preview).</summary>
    public static async Task<Bid> Place(Work work, Group group, Supplier supplier, BidInput input, PriceRow? row = null, bool settle = true)
    {
        Validation.Run(v =>
        {
            v.Price(input.Price, "price");
            if (input.Minimum is { } minimum)
                v.Amount(minimum, "minimum");
        });
        var bid = await work.Db.Bids.SingleOrDefaultAsync(b => b.GroupId == group.Id && b.SupplierId == supplier.Id);
        var ended = group.State != GroupState.Auction || work.Now >= group.EndsAt;
        if (await MayNotBid(work.Db, group, supplier, work.Rules, work.Now, bid is null) is { } cannot && !(ended && cannot.Code == ErrorCode.PlanLimit))
            throw new DomainException(cannot.Code, cannot.Text);
        if (ended)
            throw new DomainException(ErrorCode.AuctionEnded, "The auction has ended.");
        var rules = work.RulesOf(group);
        if (bid is { State: not BidState.Active })
            throw DomainException.NotNow("Your bid in this auction was removed.");
        var active = await Active(work, group);
        var limits = await Limits(work.Db, group, active, work.Now);
        var steps = bid is null ? input.Steps : [.. Auction.KeptSteps(input.Price, input.Steps)];
        var checkedInput = input with { Steps = steps };
        if (Auction.WhyRefused(checkedInput, bid?.Terms, limits.Leader, limits.Quantity, group.Ceiling!.Value, rules.MinStepPercent, rules.BidFloorPercent, limits.MinimumMost, group.Product.Unit) is { } refusal)
            throw new DomainException(refusal.Code, refusal.Text);
        if (row is null && !input.Confirmed)
        {
            var reference = limits.Lowest ?? group.Ceiling.Value;
            var at = Money.PriceAt(input.Price, steps, limits.Quantity);
            var lowestStep = steps.Count == 0 ? at : steps.Min(s => s.Price);
            var far = new[] { Money.FarBelow(at, reference, rules.ConfirmBelowPercent), Money.FarBelow(lowestStep, reference, rules.ConfirmBelowPercent) }.Max();
            if (far is { } p)
                throw new DomainException(ErrorCode.ConfirmNeeded,
                    $"You bid {Texts.Money(Math.Min(at, lowestStep))}, {p} % below the {(limits.Lowest is null ? "ceiling" : "lowest price")} {Texts.Money(reference)}. You cannot take this back.");
        }
        var service = await ServiceFlow.IsService(work, group.Product);
        var windows = input.Windows?.Select(w => new BidWindow(w.Day, w.From, w.To, w.Visits)).ToList();
        if (service)
        {
            // 8.11: visit windows in place of day, door and point; the delivery day is the earliest window's
            Validation.Run(v =>
            {
                ServiceFlow.CheckWindows(v, windows, Calendar.BidDays(group.Day, group.ClosesAt, rules), input.Minimum);
                v.Check(input.Door is null && input.PickupPointId is null, "door", "A service has visit windows, not door delivery or a pickup point.");
            });
            windows = [.. windows!.OrderBy(w => w.Day).ThenBy(w => w.From)]; // stored in time order: window_index counts in it
            input = input with { DeliveryDay = windows[0].Day, Door = null, PickupPointId = null };
        }
        Validation.Run(v =>
        {
            v.Check(Calendar.BidDays(group.Day, group.ClosesAt, rules).Contains(input.DeliveryDay), "deliveryDay", "Choose one of the delivery days offered.");
            v.Check(service || input.Windows is null, "windows", "Visit windows are for services.");
            v.Check(service || input.Door is not null || input.PickupPointId is not null, "door", "Offer door delivery, a pickup point, or both.");
            if (input.Door is { } door)
            {
                v.Check(supplier.DoorAreaIds.Contains(group.AreaId), "door", $"You do not deliver to the door in {group.Area.Name}.");
                v.Check(door.From < door.To, "door", "The window must end after it starts.");
            }
            if (input.PickupPointId is { } point)
                v.Check(supplier.PickupPoints.Any(p => p.Id == point && p.Active), "pickupPointId", "Choose one of your pickup points.");
        });

        var leaderBefore = limits.Leader is { } l ? active.Single(b => b.Id == l.BidId) : null;
        if (bid is null)
        {
            bid = new Bid
            {
                Group = group, GroupId = group.Id, Supplier = supplier, SupplierId = supplier.Id, State = BidState.Active, FirstAt = work.Now,
                CommissionPercent = await RateFor(work.Db, group, supplier.Id, work.Now),
            };
            work.Db.Add(bid);
        }
        bid.Price = input.Price;
        bid.Steps = steps;
        bid.Minimum = input.Minimum;
        bid.DeliveryDay = input.DeliveryDay;
        (bid.DoorFrom, bid.DoorTo) = input.Door is { } w ? (w.From, w.To) : ((TimeOnly?)null, (TimeOnly?)null);
        bid.PickupPointId = input.PickupPointId;
        bid.Windows = service ? windows : null;
        bid.PriceRowId = row?.Id;
        bid.Seq = await work.Db.NextSeqAsync();
        bid.PlacedAt = work.Now;
        await work.Save();
        work.Db.Add(new BidVersion { BidId = bid.Id, Price = bid.Price, Steps = steps, At = work.Now });
        group.EndsAt = Calendar.Extended(group.EndsAt!.Value, work.Now, group.ClosesAt, rules);
        work.History($"bid {Texts.Price(input.Price)}", group: group.Id, supplier: supplier.Id);
        await work.Save();

        if (leaderBefore is not null && leaderBefore.SupplierId != supplier.Id && (leaderBefore.OutbidToldAt is null || leaderBefore.OutbidToldAt <= work.Now.AddHours(-1)))
        {
            var after = Auction.Leader((await Active(work, group)).Select(b => b.Terms), limits.Quantity);
            if (after?.BidId != leaderBefore.Id)
            {
                leaderBefore.OutbidToldAt = work.Now;
                await work.Supplier(leaderBefore.SupplierId, NotificationKind.Outbid, null, $"Outbid: {group.Product.Name}", n => $"Outbid in {n} auctions",
                    $"{group.Product.Name}, {group.Area.Name}: someone bid lower. The auction ends {Texts.Time(group.EndsAt.Value)}.", $"/supplier/auctions/{group.Id}");
                await work.Save();
            }
        }
        if (row is null && settle)
            await PriceListFlow.Settle(work, group);
        return bid;
    }

    /// <summary>Active → Removed: its supplier was suspended.</summary>
    public static void Remove(Work work, Bid bid, string reason)
    {
        if (bid.State != BidState.Active)
            return;
        bid.State = BidState.Removed;
        bid.RemovedReason = reason;
        work.History($"bid removed: {reason}", group: bid.GroupId, supplier: bid.SupplierId);
    }

    /// <summary>Lost → Offered in a takeover (P-14).</summary>
    public static async Task Offer(Work work, Bid bid, SupplierOrder so)
    {
        bid.State = BidState.Offered;
        bid.OfferedAt = work.Now;
        bid.OfferUntil = Calendar.In(work.Now, work.RulesOf(so.Group).TakeoverHours);
        work.History("takeover offered", group: bid.GroupId, supplier: bid.SupplierId);
        var (quantity, _) = SupplierOrderFlow.ToDeliver(so, await work.Db.Orders.Where(o => o.SupplierOrderId == so.Id).ToListAsync());
        await work.Supplier(bid.SupplierId, NotificationKind.TakeoverOffered, null, $"Take over: {so.Group.Product.Name}", n => $"{n} orders to take over",
            $"{so.Group.Product.Name}, {so.Group.Area.Name}: you can take over {Texts.Amount(quantity, so.Group.Product.Unit)} at {Texts.PricePer(so.Price, so.Group.Product.Unit)}, delivery {Texts.Day(bid.DeliveryDay)}. Accept by {Texts.Time(bid.OfferUntil.Value)}.",
            $"/supplier/orders/{so.Id}");
        await work.Save();
    }

    /// <summary>Offered → TookOver.</summary>
    public static void TakeOver(Work work, Bid bid)
    {
        bid.State = BidState.TookOver;
        bid.AnsweredAt = work.Now;
    }

    /// <summary>Offered → Declined (S, T at offer_until, or suspension). Does not count against it.</summary>
    public static void NoThanks(Work work, Bid bid)
    {
        if (bid.State != BidState.Offered)
            return;
        bid.State = BidState.Declined;
        bid.AnsweredAt = work.Now;
        work.History("takeover declined", group: bid.GroupId, supplier: bid.SupplierId);
    }
}
