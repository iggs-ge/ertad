using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>The states of a group (TECHNICAL.md 8.2, product 7.2).</summary>
public static class GroupFlow
{
    /// <summary>Suppliers that may bid by their present profile (8.3): active, serving the category and the area. The payout account is checked at the bid (S-1.2).</summary>
    public static async Task<List<int>> Eligible(AppDb db, string category, int areaId) =>
        [.. (await db.Suppliers.AsNoTracking().Where(s => s.State == SupplierState.Active).OrderBy(s => s.Id).ToListAsync())
            .Where(s => Serves(s, category, areaId)).Select(s => s.Id)]; // lists in columns: checked here

    public static bool Serves(Supplier s, string category, int areaId) => s.Categories.Contains(category) && s.AreaIds.Contains(areaId);

    /// <summary>The newest shop price (P-16: the admin's entry or the receipts median, 8.14), if it is not older than the rules allow.</summary>
    public static Task<Contract.ShopPrice?> RecentShopPrice(Work work, int productId) => RecentShopPrice(work.Db, work.Rules, work.Now, productId);

    /// <summary>A service's reference price may be referenceDays old (8.11); receipts count only for goods.</summary>
    public static async Task<Contract.ShopPrice?> RecentShopPrice(AppDb db, Rules rules, DateTimeOffset now, int productId) =>
        (await Views.ShopPrices.Recent(db, rules, Calendar.Day(now), [productId])).GetValueOrDefault(productId);

    /// <summary>How long a winning price stands in for a missing shop price (P-3).</summary>
    public const int LastWinDays = 90;

    /// <summary>The newest winning price of the product in the group's area, not older than <see cref="LastWinDays"/>.</summary>
    public static Task<decimal?> LastWin(AppDb db, DateTimeOffset now, int productId, int areaId, int groupId)
    {
        var from = now.AddDays(-LastWinDays);
        return db.Groups.Where(g => g.ProductId == productId && g.AreaId == areaId && g.Id != groupId && g.Price != null && g.EndsAt >= from
                && (g.State == GroupState.Ordered || g.State == GroupState.Done))
            .OrderByDescending(g => g.EndsAt).Select(g => g.Price).FirstOrDefaultAsync();
    }

    /// <summary>7.2: the value of the trip a group belongs to: its own and that of the other open or live groups of the same area, category and delivery day,
    /// each its quantity times its ceiling (the one it would have now while open). One supplier can win them all and bring them in one trip, so small groups ride along.</summary>
    public static async Task<decimal> TripValue(AppDb db, Rules rules, DateTimeOffset now, Group group)
    {
        var groups = await db.Groups.AsNoTracking().Where(g => g.AreaId == group.AreaId && g.Day == group.Day && g.Product.Category == group.Product.Category
                && (g.State == GroupState.Open || g.State == GroupState.Auction))
            .Select(g => new { g.Id, g.ProductId, g.State, g.Ceiling }).ToListAsync();
        var ids = groups.Select(g => g.Id).ToList();
        var maybe = await BusinessFlow.Maybe(db, rules, now, ids);
        var wishes = (await db.Wishes.AsNoTracking().Where(w => ids.Contains(w.GroupId!.Value) && w.State == WishState.InGroup)
            .Select(w => new { w.Id, GroupId = w.GroupId!.Value, Amount = w.Amount ?? 0, w.MaxPrice, w.LimitFrom }).ToListAsync()).ToLookup(w => w.GroupId);
        var total = 0m;
        foreach (var g in groups)
        {
            var own = wishes[g.Id].ToList();
            var ceiling = g.Ceiling;
            if (g.State == GroupState.Open)
            {
                var shop = await RecentShopPrice(db, rules, now, g.ProductId);
                ceiling = CeilingOf(shop?.Price, shop is null ? await LastWin(db, now, g.ProductId, group.AreaId, g.Id) : null,
                    [.. own.Where(w => w.MaxPrice is not null).Select(w => (w.MaxPrice!.Value, w.Amount, w.LimitFrom))], rules.CeilingMarginPercent);
            }
            if (ceiling is { } c)
                total += Money.Line(c, own.Where(w => !maybe.Contains(w.Id)).Sum(w => w.Amount)); // Q: a business only while "sure" (chapter 5)
        }
        return total;
    }

    /// <summary>P-3 with the stand-in: without a recent shop price, the last winning price of the product in the area plus the margin stands in for (a); no saving is claimed from it.
    /// Plus the margin, so the ceiling can follow a rising market instead of only falling with each win (a win is never above its ceiling).</summary>
    public static decimal? CeilingOf(decimal? shop, decimal? lastWin, IReadOnlyList<(decimal Max, decimal Amount, LimitFrom From)> limits, decimal margin) =>
        Money.Ceiling(shop is { } s ? Money.ShopLimit(s, margin) : lastWin is { } last ? Money.LastWinLimit(last, margin) : null, limits, margin);

    /// <summary>7.2: how much more of its product a group waiting for more households needs for its trip to reach the minimum group value, at the ceiling it would have now,
    /// rounded up to the smallest amount.</summary>
    public static decimal? MoreNeeded(decimal? ceiling, decimal tripValue, decimal minGroupValue, decimal smallest) =>
        ceiling is { } c && c > 0 && minGroupValue - tripValue is var missing and > 0 ? Money.RoundUpTo(missing / c, smallest) : null;

    /// <summary>T at opens_at: Open → Auction, or it stays Open with the reason (late start, product 4). Below the minimum group value it waits for more households (7.2).</summary>
    public static async Task OpenAuction(Work work, Group group)
    {
        if (group.State != GroupState.Open || work.Now < group.OpensAt || work.Now >= group.ClosesAt)
            return;
        var wishes = await work.Wishes(group, WishState.InGroup);
        if (wishes.Count == 0)
            return; // StopOpen at C
        if (!Calendar.CanStartLate(group.ClosesAt, work.Now))
            return; // too late to start; StopOpen at C with the reason it has
        var eligible = await Eligible(work.Db, group.Product.Category, group.AreaId);
        var shop = await RecentShopPrice(work, group.ProductId);
        var margin = work.Rules.CeilingMarginPercent;
        var limits = wishes.Where(w => w.MaxPrice is not null).Select(w => (w.MaxPrice!.Value, w.Amount!.Value, w.LimitFrom)).ToList();
        // A service group (8.11) has no trip: it needs serviceMinHouseholds different households of its building or street, and no last win stands in for its reference price.
        var service = await ServiceFlow.IsService(work, group.Product);
        var ceiling = CeilingOf(shop?.Price, shop is null && !service ? await LastWin(work.Db, work.Now, group.ProductId, group.AreaId, group.Id) : null, limits, margin);
        var maybe = await BusinessFlow.Maybe(work.Db, work.Rules, work.Now, [group.Id]);
        var q = wishes.Where(w => !maybe.Contains(w.Id)).Sum(w => w.Amount!.Value); // Q: a business only while "sure" (chapter 5)
        var value = ceiling is { } c ? Money.Line(c, q) : 0;
        var min = work.Rules.MinGroupValue;
        var waiting = eligible.Count == 0 ? WaitingFor.NoSupplier : ceiling is null ? WaitingFor.NoPriceLimit
            : service ? (wishes.Select(w => w.HouseholdId).Distinct().Count() < work.Rules.ServiceMinHouseholds ? WaitingFor.MoreHouseholds : null)
            : value < min && await TripValue(work.Db, work.Rules, work.Now, group) < min ? WaitingFor.MoreHouseholds : (WaitingFor?)null;
        if (waiting is not null)
        {
            if (group.WaitingFor != waiting)
                work.History($"waits: {Texts.Waiting(waiting.Value)}", group: group.Id);
            group.WaitingFor = waiting;
            await work.Save();
            return;
        }
        var rules = work.Rules;
        group.State = GroupState.Auction;
        group.WaitingFor = null;
        group.Rules = rules;
        group.Ceiling = ceiling;
        group.CeilingFromShop = shop is not null && Money.ShopLimit(shop.Price, margin) is var a && (Money.Middle(a, limits, margin) is not { } middle || a <= middle);
        group.CommissionPercent = rules.CommissionOn ? await work.CategoryPercent(group.Product.Category) : 0;
        group.EndsAt = group.ClosesAt;
        work.History($"auction opened, ceiling {Texts.Price(ceiling!.Value)}", group: group.Id);
        foreach (var household in wishes.Select(w => w.HouseholdId).Distinct())
            await work.Member(household, NotificationKind.AuctionOpened, group.Day, $"Live auction: {group.Product.Name}", n => $"{n} live auctions",
                $"Suppliers now bid for {group.Product.Name}. The auction ends {Texts.Time(group.ClosesAt)} or a little later.", $"/g/{group.Code}");
        foreach (var supplier in eligible)
            await work.Supplier(supplier, NotificationKind.AuctionsOpened, work.Today, "Auctions opened", n => "Auctions opened",
                $"{group.Product.Name}, {group.Area.Name}, {Texts.Amount(q, group.Product.Unit)} for {Texts.Households(wishes.Select(w => w.HouseholdId).Distinct().Count())}, delivery {Texts.Day(group.Day)}: ceiling {Texts.PricePer(ceiling.Value, group.Product.Unit)}, ends {Texts.Time(group.ClosesAt)}.",
                $"/supplier/auctions/{group.Id}", sameDay: true);
        await work.Save();
        await PriceListFlow.Settle(work, group);
    }

    /// <summary>T at C: Open → Stopped.</summary>
    public static async Task StopOpen(Work work, Group group)
    {
        if (group.State != GroupState.Open || work.Now < group.ClosesAt)
            return;
        var reason = group.WaitingFor switch
        {
            WaitingFor.NoSupplier => StopReason.NoSupplier,
            WaitingFor.NoPriceLimit => StopReason.NoPriceLimit,
            WaitingFor.MoreHouseholds => StopReason.TooSmall,
            _ => await work.Db.Wishes.AnyAsync(w => w.GroupId == group.Id && w.State == WishState.InGroup) ? StopReason.TooLate : StopReason.NoWishes,
        };
        await Stop(work, group, reason);
    }

    /// <summary>T at E: Auction → Answering or Stopped.</summary>
    public static async Task EndAuction(Work work, Group group)
    {
        if (group.State != GroupState.Auction || work.Now < group.EndsAt)
            return;
        var wishes = await work.Wishes(group, WishState.InGroup);
        if (wishes.Count == 0)
        {
            await Stop(work, group, StopReason.NoWishes);
            return;
        }
        var bids = await work.Db.Bids.Include(b => b.Supplier).Include(b => b.PickupPoint).Where(b => b.GroupId == group.Id && b.State == BidState.Active).ToListAsync();
        // P-7 Q1 counts a business only while it is "sure"; each business wish keeps whether it counted (8.13).
        var maybe = await BusinessFlow.Maybe(work.Db, work.RulesOf(group), work.Now, [group.Id]);
        foreach (var wish in wishes.Where(w => w.Household.Kind == HouseholdKind.Business))
            wish.CountedAtEnd = !maybe.Contains(wish.Id);
        var q = wishes.Where(w => !maybe.Contains(w.Id)).Sum(w => w.Amount!.Value);
        var leader = Auction.Leader(bids.Select(b => b.Terms), q);
        if (leader is null)
        {
            await Stop(work, group, StopReason.NoValidBid);
            return;
        }
        var winner = bids.Single(b => b.Id == leader.BidId);
        var rules = work.RulesOf(group);
        var answerUntil = Calendar.In(work.Now, rules.AnswerHours);
        if (Calendar.TooLate(answerUntil.AddHours(rules.AcceptHours), winner.DeliveryDay))
        {
            await Stop(work, group, StopReason.TooLate);
            return;
        }
        group.QuantityAtEnd = q;
        group.Price = winner.At(q);
        group.WinningBid = winner;
        group.WinningBidId = winner.Id;
        group.AnswerUntil = answerUntil;
        group.State = GroupState.Answering;
        var shop = await RecentShopPrice(work, group.ProductId);
        (group.ShopPrice, group.ShopSource, group.ShopSeenOn) = (shop?.Price, shop?.Source, shop?.SeenOn);
        foreach (var bid in bids)
        {
            bid.State = bid.Id == winner.Id ? BidState.Won : BidState.Lost;
            if (bid.Id == winner.Id)
                bid.WonAt = group.EndsAt; // the auction's real end: P-15 counts wins by it
            if (bid.Id == winner.Id)
                await work.Supplier(bid.SupplierId, NotificationKind.AuctionWon, null, $"You won: {group.Product.Name}", n => $"You won {n} auctions",
                    $"{group.Product.Name}, {group.Area.Name}: you won at {Texts.PricePer(group.Price.Value, group.Product.Unit)} for {Texts.Amount(q, group.Product.Unit)}. Households pay until {Texts.Time(answerUntil)}; then you get the order to accept.",
                    $"/supplier/auctions/{group.Id}");
            else
                await work.Supplier(bid.SupplierId, NotificationKind.AuctionLost, null, $"Auction ended: {group.Product.Name}", n => $"{n} auctions ended",
                    $"{group.Product.Name}, {group.Area.Name}: another bid won at {Texts.PricePer(group.Price.Value, group.Product.Unit)}. Your bid may still be offered the order if the winner does not take it.",
                    $"/supplier/auctions/{group.Id}");
        }
        work.History($"auction ended at {Texts.Price(group.Price.Value)} for {Texts.Amount(q, group.Product.Unit)}", group: group.Id, supplier: winner.SupplierId);
        await work.Save();
        // 8.11: the rows that buy automatically book the windows first, in join order; an asked row books only when it pays, so it never takes a visit here
        foreach (var wish in winner.Windows is null ? wishes : [.. wishes.OrderBy(w => !w.AutoBuy)])
            await WishFlow.AtEnd(work, wish, group, winner, winner.Supplier);
        await ServiceFlow.CloseFull(work, group, winner); // S-9.1: every window full → the asked rows wait for the next group
        await work.Save();
    }

    /// <summary>T at the answer deadline: Answering → Ordered or Stopped.</summary>
    public static async Task EndAnswers(Work work, Group group)
    {
        if (group.State != GroupState.Answering || work.Now < group.AnswerUntil)
            return;
        var winner = group.WinningBid!;
        if (Calendar.TooLate(Calendar.In(work.Now, work.RulesOf(group).AcceptHours), winner.DeliveryDay))
        {
            await Stop(work, group, StopReason.TooLate);
            return;
        }
        await WishFlow.FinishAnswers(work, group);
        var held = await work.Db.Orders.Include(o => o.Wish).Include(o => o.Household).Where(o => o.GroupId == group.Id && o.State == OrderState.Held).ToListAsync();
        // P-8: added up from the holds before anything is taken; below the minimum the holds are released, nothing is taken and refunded.
        var heldQuantity = held.Sum(o => o.Amount);
        if (heldQuantity == 0)
        {
            await Stop(work, group, StopReason.NobodyPaid);
            return;
        }
        if (winner.Minimum is { } least && heldQuantity < least)
        {
            await Stop(work, group, StopReason.BelowMinimum);
            return;
        }
        foreach (var order in held)
            if (!await OrderFlow.Take(work, order, order.Household))
                await WishFlow.TakeFailed(work, order.Wish, group);
        var ordered = await work.Db.Orders.Include(o => o.Wish).Include(o => o.Group).ThenInclude(g => g.Product)
            .Where(o => o.GroupId == group.Id && o.State == OrderState.Ordered).ToListAsync();
        var q2 = ordered.Sum(o => o.Amount);
        if (q2 == 0)
        {
            await Stop(work, group, StopReason.NobodyPaid);
            return;
        }
        if (winner.Minimum is { } minimum && q2 < minimum)
        {
            foreach (var order in ordered)
                await OrderFlow.RefundAll(work, order, RefundReason.BelowMinimum);
            await Stop(work, group, StopReason.BelowMinimum);
            return;
        }
        foreach (var order in ordered)
            WishFlow.SetOrdered(order.Wish);
        group.State = GroupState.Ordered;
        group.OrderedAt = work.Now;
        work.History($"ordered: {Texts.Amount(q2, group.Product.Unit)} paid", group: group.Id);
        await work.Save();
        var so = await SupplierOrderFlow.Place(work, group, winner, q2, ordered);
        // Accepted at once: "ordered" was sent by the accept. Passed on at once: "supplierGaveUp" was sent by the pass-on.
        if (so.State != SupplierOrderState.WaitingToAccept || await SupplierOrderFlow.PassedOn(work.Db, so.Id))
            return;
        foreach (var order in ordered)
            await work.Member(order.HouseholdId, NotificationKind.Paid, group.Day, $"{group.Product.Name}: paid", n => $"{n} products paid",
                $"{group.Product.Name}: {Texts.Money(order.Total)} paid. Waiting for {so.Supplier.Name} to confirm by {Texts.Time(so.AcceptUntil!.Value)}.", $"/orders/{order.Id}");
        await work.Save();
    }

    /// <summary>Open, Auction, Answering, Ordered → Stopped. Holds are released, wishes look for the next group or end.</summary>
    public static async Task Stop(Work work, Group group, StopReason reason)
    {
        if (group.State is GroupState.Done or GroupState.Stopped)
            return;
        if (group.State == GroupState.Auction || reason is StopReason.TooLate or StopReason.NoValidBid)
            foreach (var bid in await work.Db.Bids.Where(b => b.GroupId == group.Id && b.State == BidState.Active).ToListAsync())
                bid.State = BidState.Lost;
        group.State = GroupState.Stopped;
        group.StopReason = reason;
        group.EndedAt = work.Now;
        work.History($"stopped: {Texts.Stopped(reason)}", group: group.Id);
        await work.Save();
        foreach (var wish in await work.Wishes(group, WishFlow.BeforeOrder))
            await WishFlow.GroupStopped(work, wish, group, reason);
        // Held orders whose wish was handled already (e.g. ended by a subscription change) are let go too.
        foreach (var order in await work.Db.Orders.Where(o => o.GroupId == group.Id && o.State == OrderState.Held).ToListAsync())
            await OrderFlow.Release(work, order);
        await work.Save();
    }

    /// <summary>Ordered → Done when its supplier order is Done.</summary>
    public static async Task FinishIfDone(Work work, Group group)
    {
        if (group.State != GroupState.Ordered || !await work.Db.SupplierOrders.AnyAsync(s => s.GroupId == group.Id && s.State == SupplierOrderState.Done))
            return;
        group.State = GroupState.Done;
        group.EndedAt = work.Now;
        work.History("done", group: group.Id);
        await work.Save();
    }
}
