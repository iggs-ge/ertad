using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using Group = Ertad.Data.Group;
using Supplier = Ertad.Data.Supplier;

namespace Ertad.Flow;

/// <summary>Price lists: standing bids of a supplier (TECHNICAL.md 8.8, S-8). A row bids by the same rules as a hand bid; its limit is never shown.</summary>
public static class PriceListFlow
{
    public static async Task<PriceRow> SaveRow(Work work, Supplier supplier, PriceRow? row, PriceRowInput input)
    {
        var product = await work.Db.Products.SingleOrDefaultAsync(p => p.Id == input.ProductId);
        var others = await work.Db.PriceRows.Where(r => r.SupplierId == supplier.Id && r.On && r.ProductId == input.ProductId && (row == null || r.Id != row.Id)).ToListAsync();
        var service = product is not null && await ServiceFlow.IsService(work, product);
        if (service)
        {
            // 8.8, 8.11: a service row has 1 to 3 windows with day offsets in place of door, point and day offset; checked as a bid's on an example day
            var example = new DateOnly(2000, 1, 3);
            Validation.Run(v =>
            {
                ServiceFlow.CheckWindows(v, input.Windows?.Select(w => new BidWindow(example.AddDays(-w.DayOffset), w.From, w.To, w.Visits)).ToList(),
                    [example, example.AddDays(-1), example.AddDays(-2)], input.Minimum, dayError: "Choose the day of the group, or one or two days before it.");
                v.Check(!input.Door && input.PickupPointId is null, "door", "A service has visit windows, not door delivery or a pickup point.");
            });
            input = input with { DayOffset = input.Windows!.Max(w => w.DayOffset) };
        }
        Validation.Run(v =>
        {
            v.Check(product is not null && supplier.Categories.Contains(product.Category), "productId", "Choose a product of your categories.");
            v.Check(input.AreaIds.Count > 0 && input.AreaIds.All(supplier.AreaIds.Contains), "areaIds", "Choose one or more of your areas.");
            v.Price(input.Limit, "limit");
            v.Check(service || input.Windows is null, "windows", "Visit windows are for services.");
            v.Check(service || input.Door || input.PickupPointId is not null, "door", "Offer door delivery, a pickup point, or both.");
            if (input.Door)
                v.Check(supplier.DoorFrom is not null && input.AreaIds.All(supplier.DoorAreaIds.Contains), "door", "You deliver to the door only in some of these areas. Choose a pickup point or other areas.");
            if (input.PickupPointId is { } point)
                v.Check(supplier.PickupPoints.Any(p => p.Id == point && p.Active), "pickupPointId", "Choose one of your pickup points.");
            v.Check(input.DayOffset is >= 0 and <= 2, "dayOffset", "Choose the delivery day, or one or two days before it.");
            if (input.Minimum is { } minimum)
                v.Amount(minimum, "minimum");
            v.Check(!input.On || !others.Any(o => o.AreaIds.Intersect(input.AreaIds).Any()), "areaIds", "Another row of yours that is on has this product in one of these areas.");
        });
        if (row is null)
        {
            row = new PriceRow { SupplierId = supplier.Id };
            work.Db.Add(row);
        }
        (row.ProductId, row.AreaIds, row.LimitPrice, row.Door, row.PickupPointId, row.DayOffset, row.Minimum, row.On, row.SavedAt, row.Note, row.NoteAt) =
            (input.ProductId, [.. input.AreaIds.Distinct()], input.Limit, input.Door, input.PickupPointId, (short)input.DayOffset, input.Minimum, input.On, work.Now, null, null);
        row.Windows = service ? [.. input.Windows!.Select(w => new RowWindow((short)w.DayOffset, w.From, w.To, w.Visits))] : null;
        work.History($"price list row saved: {product!.Name}", supplier: supplier.Id);
        await work.Save();
        if (row.On)
            await SettleLive(work, row);
        return row;
    }

    public static async Task SwitchRow(Work work, Supplier supplier, PriceRow row, bool on)
    {
        if (row.On == on)
            return;
        if (on && await work.Db.PriceRows.AnyAsync(r => r.SupplierId == supplier.Id && r.On && r.Id != row.Id && r.ProductId == row.ProductId && r.AreaIds.Any(a => row.AreaIds.Contains(a))))
            throw DomainException.Invalid("areaIds", "Another row of yours that is on has this product in one of these areas.");
        row.On = on;
        if (on)
            (row.SavedAt, row.Note, row.NoteAt) = (work.Now, null, null);
        work.History($"price list row {(on ? "on" : "off")}", supplier: supplier.Id);
        await work.Save();
        if (on)
            await SettleLive(work, row);
    }

    /// <summary>Its bids stay (7.3): a bid is binding.</summary>
    public static async Task DeleteRow(Work work, Supplier supplier, PriceRow row)
    {
        work.Db.Remove(row);
        work.History("price list row deleted", supplier: supplier.Id);
        await work.Save();
    }

    /// <summary>The live auctions of a row's product in its areas.</summary>
    private static async Task SettleLive(Work work, PriceRow row)
    {
        var groups = await work.Db.Groups.Where(g => g.State == GroupState.Auction && g.EndsAt > work.Now && g.ProductId == row.ProductId && row.AreaIds.Contains(g.AreaId))
            .OrderBy(g => g.Id).Select(g => g.Id).ToListAsync();
        foreach (var id in groups)
            await Settle(work, await work.Group(id));
    }

    /// <summary>S-8.2, one pass: the row with the lowest limit (L) bids just under the lowest other bid and just under the second-lowest limit (H),
    /// never under its own limit. Other rows place nothing, so their limits are never shown.</summary>
    public static async Task Settle(Work work, Group group)
    {
        if (group.State != GroupState.Auction || work.Now >= group.EndsAt)
            return;
        var rows = await work.Db.PriceRows.Where(r => r.On && r.ProductId == group.ProductId && r.AreaIds.Contains(group.AreaId)).OrderBy(r => r.LimitPrice).ThenBy(r => r.SavedAt).ThenBy(r => r.Id).ToListAsync();
        if (rows.Count == 0)
            return;
        var rules = work.RulesOf(group);
        var ceiling = group.Ceiling!.Value;
        var active = await BidFlow.Active(work, group);
        var limits = await BidFlow.Limits(work.Db, group, active, work.Now);
        var days = Calendar.BidDays(group.Day, group.ClosesAt, rules);
        var bids = await work.Db.Bids.Where(b => b.GroupId == group.Id).ToListAsync();
        var candidates = new List<(PriceRow Row, Supplier Supplier, Bid? Bid)>();
        foreach (var row in rows)
        {
            var bid = bids.SingleOrDefault(b => b.SupplierId == row.SupplierId);
            if (bid is not null && (bid.PriceRowId != row.Id || bid.State != BidState.Active))
                continue; // a hand bid took the bid from its row for good
            var supplier = await work.SupplierRow(row.SupplierId);
            // A service row (8.8): its windows on D − dayOffset; a window whose day is not in BidDays is left out
            var visits = row.Windows?.Select(w => ServiceFlow.FromRow(w, group.Day)).Where(w => days.Contains(w.Day)).ToList();
            var why = (await BidFlow.MayNotBid(work.Db, group, supplier, work.Rules, work.Now, bid is null))?.Text
                ?? (visits is { Count: 0 } ? $"{group.Product.Name}, {group.Area.Name}: none of your visit days is possible in this auction."
                : visits is null && !days.Contains(group.Day.AddDays(-row.DayOffset)) ? $"{group.Product.Name}, {group.Area.Name}: the delivery day you chose is not possible in this auction."
                : row.Minimum > limits.MinimumMost ? $"{group.Product.Name}, {group.Area.Name}: your minimum is above what this group buys for sure." : null);
            if (why is not null)
            {
                Note(work, row, why);
                continue;
            }
            candidates.Add((row, supplier, bid));
        }
        if (candidates.Count == 0)
            return;
        var (l, h) = (candidates[0], candidates.Count > 1 ? candidates[1].Row : null);
        var x = Auction.Leader(active.Where(b => b.Id != l.Bid?.Id).Select(b => b.Terms), limits.Quantity)?.At(limits.Quantity);
        var target = Math.Min(Money.MaxAllowed(x, x is { } lowest ? Money.MinStep(lowest, rules.MinStepPercent) : 0, ceiling),
            h is null ? ceiling : Math.Max(l.Row.LimitPrice, Money.MaxAllowed(h.LimitPrice, Money.MinStep(h.LimitPrice, rules.MinStepPercent), ceiling)));
        // No bid to go under: open at the last winning price of the product in the area (90 days) when that is lower, never under the row's limit,
        // so a row alone does not raise what households paid last time.
        if (x is null && await GroupFlow.LastWin(work.Db, work.Now, group.ProductId, group.AreaId, group.Id) is { } lastWin)
            target = Math.Min(target, Math.Max(l.Row.LimitPrice, lastWin));
        if (target < l.Row.LimitPrice)
        {
            Note(work, l.Row, $"{group.Product.Name}, {group.Area.Name}: the lowest price is at your limit or below.");
            await work.Save();
            return;
        }
        if (limits.Leader?.BidId == l.Bid?.Id && l.Bid is not null && l.Bid.Price <= target)
            return; // it leads already
        if (target < Money.BidFloor(ceiling, rules.BidFloorPercent))
        {
            Note(work, l.Row, $"{group.Product.Name}, {group.Area.Name}: the price would be below the bid floor.");
            await work.Save();
            return;
        }
        var visitWindows = l.Row.Windows?.Select(w => ServiceFlow.FromRow(w, group.Day)).Where(w => days.Contains(w.Day)).Select(w => new ServiceWindow(w.Day, w.From, w.To, w.Visits)).ToList();
        var input = new BidInput(target, [], l.Row.Minimum, visitWindows?.Min(w => w.Day) ?? group.Day.AddDays(-l.Row.DayOffset),
            l.Row.Door && l.Supplier.DoorFrom is { } from && l.Supplier.DoorTo is { } to ? new Window(from, to) : null, l.Row.PickupPointId, Confirmed: true, visitWindows);
        try
        {
            await BidFlow.Place(work, group, l.Supplier, input, l.Row);
        }
        catch (DomainException refused)
        {
            Note(work, l.Row, $"{group.Product.Name}, {group.Area.Name}: {refused.Message}");
            await work.Save();
            return;
        }
        (l.Row.Note, l.Row.NoteAt) = (null, null);
        var lowestNow = Auction.Leader((await BidFlow.Active(work, group)).Select(b => b.Terms), limits.Quantity)?.At(limits.Quantity);
        await work.Supplier(l.Supplier.Id, NotificationKind.PriceListBid, work.Today, "Price list bids", n => "Price list bids",
            $"Price list: {group.Product.Name}, {group.Area.Name}, bid {Texts.Money(target)}; lowest now {Texts.Money(lowestNow ?? target)}{(target == l.Row.LimitPrice ? ", your limit is reached" : "")}.",
            "/supplier/price-list", sameDay: true);
        await work.Save();
    }

    private static void Note(Work work, PriceRow row, string text) => (row.Note, row.NoteAt) = (text, work.Now);
}
