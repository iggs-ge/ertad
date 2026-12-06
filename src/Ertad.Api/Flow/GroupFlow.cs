using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>The states of a group (TECHNICAL.md 8.2, product 7.2).</summary>
public static class GroupFlow
{
    /// <summary>Suppliers that may bid: active, serving the category and the area. The payout account is checked at the bid (S-1.2), so one connected after the opening can still bid.</summary>
    /// <returns>Each with whether its payout account is connected: the auction opens only when one of them has it.</returns>
    public static async Task<List<(int Id, bool Payout)>> Eligible(AppDb db, Category category, int areaId) =>
        [.. (await db.Suppliers.AsNoTracking().Where(s => s.State == SupplierState.Active).OrderBy(s => s.Id).ToListAsync())
            .Where(s => s.Categories.Contains(category) && s.AreaIds.Contains(areaId)).Select(s => (s.Id, s.PayoutRef != null))]; // lists in columns: checked here

    /// <summary>The newest shop price, if it is not older than the rules allow.</summary>
    public static async Task<ShopPrice?> RecentShopPrice(Work work, int productId) =>
        await work.Db.ShopPrices.Where(p => p.ProductId == productId && p.SeenOn >= work.Today.AddDays(-work.Rules.ShopPriceDays))
            .OrderByDescending(p => p.SeenOn).ThenByDescending(p => p.Id).FirstOrDefaultAsync();

    /// <summary>T at opens_at: Open → Auction, or it stays Open with the reason (late start, product 4).</summary>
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
        var ceiling = Money.Ceiling(shop?.Price, [.. wishes.Where(w => w.MaxPrice is not null).Select(w => (w.MaxPrice!.Value, w.Amount!.Value))]);
        var waiting = !eligible.Any(e => e.Payout) ? WaitingFor.NoSupplier : ceiling is null ? WaitingFor.NoPriceLimit : (WaitingFor?)null;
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
        group.CommissionPercent = rules.CommissionOn ? await work.CategoryPercent(group.Product.Category) : 0;
        group.Eligible = [.. eligible.Select(e => e.Id)];
        group.EndsAt = group.ClosesAt;
        work.History($"auction opened, ceiling {Texts.Price(ceiling!.Value)}", group: group.Id);
        foreach (var household in wishes.Select(w => w.HouseholdId).Distinct())
            await work.Member(household, NotificationKind.AuctionOpened, group.Day, $"Live auction: {group.Product.Name}", n => $"{n} live auctions",
                $"Suppliers now bid for {group.Product.Name}. The auction ends {Texts.Time(group.ClosesAt)} or a little later.", $"/g/{group.Code}");
        foreach (var (supplier, _) in eligible)
            await work.Supplier(supplier, NotificationKind.AuctionsOpened, work.Today, "Auctions opened", n => "Auctions opened",
                $"{group.Product.Name}, {group.Area.Name}, delivery {Texts.Day(group.Day)}: ceiling {Texts.PricePer(ceiling.Value, group.Product.Unit)}, ends {Texts.Time(group.ClosesAt)}.",
                $"/supplier/auctions/{group.Id}", sameDay: true);
        await work.Save();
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
        var q = wishes.Sum(w => w.Amount!.Value);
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
        foreach (var wish in wishes)
            await WishFlow.AtEnd(work, wish, group, winner, winner.Supplier);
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
        {
            WishFlow.SetOrdered(order.Wish);
            await work.Member(order.HouseholdId, NotificationKind.Paid, group.Day, $"{group.Product.Name}: paid", n => $"{n} products paid",
                $"{group.Product.Name}: {Texts.Money(order.Total)} taken from your test card. We wait for the supplier to confirm.", $"/orders/{order.Id}");
        }
        group.State = GroupState.Ordered;
        group.OrderedAt = work.Now;
        work.History($"ordered: {Texts.Amount(q2, group.Product.Unit)} paid", group: group.Id);
        await work.Save();
        await SupplierOrderFlow.Place(work, group, winner, q2, ordered);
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
