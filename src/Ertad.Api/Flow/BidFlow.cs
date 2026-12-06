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

    public static async Task<BidLimits> Limits(AppDb db, Group group, List<Bid> active)
    {
        var wishes = await db.Wishes.Where(w => w.GroupId == group.Id && w.State == WishState.InGroup).Select(w => new { Amount = w.Amount!.Value, w.MaxPrice, w.AutoBuy }).ToListAsync();
        var q = wishes.Sum(w => w.Amount);
        var leader = Auction.Leader(active.Select(b => b.Terms), q);
        var lowest = leader?.At(q);
        var ceiling = group.Ceiling ?? 0;
        var rules = group.Rules ?? Rules.Default;
        var max = Money.MaxAllowed(lowest, lowest is null ? 0 : Money.MinStep(lowest.Value, rules.MinStepPercent), ceiling);
        var list = wishes.Select(w => (w.Amount, w.MaxPrice, w.AutoBuy)).ToList();
        return new BidLimits(q, leader, lowest, max, Auction.AutoQuantity(list, max), Auction.AutoQuantity(list, lowest ?? ceiling));
    }

    /// <summary>Plan of a supplier now: Pro while an Active Pro period covers now.</summary>
    public static async Task<Plan> PlanOf(AppDb db, int supplierId, DateTimeOffset now) =>
        await db.Periods.AnyAsync(p => p.Kind == PeriodKind.Pro && p.SupplierId == supplierId && p.State == PeriodState.Active && p.StartsAt <= now && p.EndsAt > now)
            ? Plan.Pro : Plan.Free;

    /// <summary>Auctions this Tbilisi month in which the supplier bid.</summary>
    public static async Task<int> AuctionsThisMonth(AppDb db, int supplierId, DateTimeOffset now)
    {
        var day = Calendar.Day(now);
        var from = Calendar.StartOf(new DateOnly(day.Year, day.Month, 1));
        return await db.Bids.CountAsync(b => b.SupplierId == supplierId && b.FirstAt >= from);
    }

    /// <summary>The commission rate a new bid of this supplier would get (P-12).</summary>
    public static async Task<decimal> RateFor(AppDb db, Group group, int supplierId, DateTimeOffset now)
    {
        var rules = group.Rules ?? Rules.Default;
        var reduction = rules.PlansOn && await PlanOf(db, supplierId, now) == Plan.Pro ? rules.ProReduction : 0;
        return Money.Rate(group.CommissionPercent ?? 0, reduction);
    }

    /// <summary>S places or lowers its bid. The lock orders bids, so the check is against the lowest price after the lock.</summary>
    public static async Task<Bid> Place(Work work, Group group, Supplier supplier, BidInput input)
    {
        Validation.Run(v =>
        {
            v.Price(input.Price, "price");
            if (input.Minimum is { } minimum)
                v.Amount(minimum, "minimum");
        });
        if (supplier.State == SupplierState.Suspended)
            throw new DomainException(ErrorCode.Suspended, $"Your account is suspended until {Texts.Time(supplier.SuspendedUntil!.Value)}. You cannot bid.");
        if (!group.Eligible.Contains(supplier.Id))
            throw new DomainException(ErrorCode.NotEligible, "You cannot bid here: when the auction opened you did not serve this category and area.");
        if (supplier.PayoutRef is null)
            throw new DomainException(ErrorCode.NoPayoutAccount, "Connect a payout account first (Money).");
        if (group.State != GroupState.Auction || work.Now >= group.EndsAt)
            throw new DomainException(ErrorCode.AuctionEnded, "The auction has ended.");
        var rules = work.RulesOf(group);
        var bid = await work.Db.Bids.SingleOrDefaultAsync(b => b.GroupId == group.Id && b.SupplierId == supplier.Id);
        if (bid is { State: not BidState.Active })
            throw DomainException.NotNow("Your bid in this auction was removed.");
        if (bid is null && work.Settings.Rules.PlansOn && await PlanOf(work.Db, supplier.Id, work.Now) == Plan.Free)
        {
            if (supplier.AreaIds.Count > work.Rules.FreeAreas)
                throw new DomainException(ErrorCode.PlanLimit, $"On Free you can serve at most {work.Rules.FreeAreas} areas. Remove areas in your profile or switch to Pro.");
            if (await AuctionsThisMonth(work.Db, supplier.Id, work.Now) >= work.Rules.FreeAuctions)
                throw new DomainException(ErrorCode.PlanLimit, $"On Free you can bid in {work.Rules.FreeAuctions} auctions a month. Switch to Pro for more.");
        }
        var active = await Active(work, group);
        var limits = await Limits(work.Db, group, active);
        var steps = bid is null ? input.Steps : [.. Auction.KeptSteps(input.Price, input.Steps)];
        var checkedInput = input with { Steps = steps };
        if (Auction.WhyRefused(checkedInput, bid?.Terms, limits.Leader, limits.Quantity, group.Ceiling!.Value, rules.MinStepPercent, limits.MinimumMost, group.Product.Unit) is { } refusal)
            throw new DomainException(refusal.Code, refusal.Text);
        Validation.Run(v =>
        {
            v.Check(Calendar.BidDays(group.Day, group.ClosesAt, rules).Contains(input.DeliveryDay), "deliveryDay", "Choose one of the delivery days offered.");
            v.Check(input.Door is not null || input.PickupPointId is not null, "door", "Offer door delivery, a pickup point, or both.");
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
        await work.Supplier(bid.SupplierId, NotificationKind.TakeoverOffered, null, $"Take over: {so.Group.Product.Name}", n => $"{n} orders to take over",
            $"{so.Group.Product.Name}, {so.Group.Area.Name}: you can take over {Texts.Amount(so.Quantity, so.Group.Product.Unit)} at {Texts.PricePer(so.Price, so.Group.Product.Unit)}, delivery {Texts.Day(bid.DeliveryDay)}. Accept by {Texts.Time(bid.OfferUntil.Value)}.",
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
