using System.Security.Cryptography;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

public sealed record OpenGroup(int Id, string Code, int ProductId, int AreaId, DateOnly Day, DateTimeOffset JoinUntil, string? PlaceKey = null);

/// <param name="Day">The day a one-time wish would come. Null: too late for "needed by" (W-4).</param>
/// <param name="Group">The group that is there already. Null with a day: a new one is made.</param>
/// <param name="FirstDay">The first possible delivery day without "needed by".</param>
public sealed record Place(DateOnly? Day, OpenGroup? Group, DateOnly FirstDay);

/// <summary>How a wish finds its group (product 7.9).</summary>
public static class Placement
{
    private const string CodeLetters = "abcdefghijkmnpqrstuvwxyz23456789";
    public static readonly GroupState[] Taking = [GroupState.Open, GroupState.Auction];

    /// <param name="notDay">A day the wish must not come to again (its group stopped or its order was refunded).</param>
    /// <param name="longLead">The product's category closes D − closeDaysBeforeLongLead and is placed 14 days ahead.</param>
    /// <param name="placeKey">A service: the household's building or street key; the group must be of that place (8.11).</param>
    /// <param name="season">A seasonal product (8.12): only delivery days of the event that runs today; none before it opens.</param>
    public static Place Find(Product product, bool longLead, Area area, IEnumerable<OpenGroup> open, DateOnly? neededBy, DateTimeOffset now, Rules rules, DateOnly? notDay = null,
        string? placeKey = null, Season? season = null)
    {
        var today = Calendar.Day(now);
        var groups = open.Where(g => g.ProductId == product.Id && g.AreaId == area.Id && g.PlaceKey == placeKey && g.JoinUntil > now && g.Day != notDay).OrderBy(g => g.Day).ToList();
        IEnumerable<DateOnly> Days(TimeSpan before) => Calendar.DeliveryDays(area.FirstDeliveryDay, today)
            .Where(d => d != notDay && Calendar.ClosesAt(d, longLead, rules) >= now + before);

        if (season is not null)
        {
            // 8.12: outside the event, or after its last delivery day in reach, the wish waits; FirstDay is then the first delivery day of the next event
            var end = Calendar.InSeason(season, today) ? Calendar.SeasonEndFor(season, today) : today.AddDays(-1);
            groups = [.. groups.Where(g => g.Day <= end)];
            var reach = Days(TimeSpan.FromDays(1)).TakeWhile(d => d <= end).Cast<DateOnly?>().FirstOrDefault();
            if (reach is null && groups.Count == 0)
                return new Place(null, null, SeasonFirstDay(season, area, end < today ? today : end.AddDays(1)));
            var first = reach is { } r && (groups.Count == 0 || r <= groups[0].Day) ? r : groups[0].Day;
            var found = groups.FirstOrDefault(g => neededBy is null || g.Day <= neededBy);
            if (found is not null)
                return new Place(found.Day, found, first);
            var made = Days(TimeSpan.FromDays(longLead ? 14 : 2)).TakeWhile(d => d <= end).Cast<DateOnly?>().FirstOrDefault();
            return made is { } m && (neededBy is null || m <= neededBy) ? new Place(m, null, first) : new Place(null, null, first);
        }

        var soonest = Days(TimeSpan.FromDays(1)).First();
        var firstDay = groups.Count > 0 && groups[0].Day < soonest ? groups[0].Day : soonest;

        var group = groups.FirstOrDefault(g => neededBy is null || g.Day <= neededBy); // W-2
        if (group is not null)
            return new Place(group.Day, group, firstDay);
        var day = Days(TimeSpan.FromDays(longLead ? 14 : 2)).First(); // W-3
        if (neededBy is null || day <= neededBy)
            return new Place(day, null, firstDay);
        return new Place(null, null, firstDay);
    }

    /// <summary>The first delivery day of the area inside the next event from this day on (8.12); an event without a delivery day of the area: its start.</summary>
    public static DateOnly SeasonFirstDay(Season season, Area area, DateOnly from)
    {
        var start = Calendar.NextSeasonStart(season, from);
        var end = Calendar.SeasonEndFor(season, start);
        return Calendar.DeliveryDays(area.FirstDeliveryDay, start).TakeWhile(d => d <= end).Cast<DateOnly?>().FirstOrDefault() ?? start;
    }

    /// <summary>The seasonal event of a product, null for an all-year one (8.12).</summary>
    public static async Task<Season?> SeasonOf(AppDb db, Product product) =>
        product.SeasonId is { } id ? product.Season ?? await db.Seasons.FindAsync(id) : null;

    /// <summary>Puts a waiting one-time wish into a group if there is one or one can be made. Else it stays waiting.</summary>
    public static async Task Place(Work work, Wish wish, DateOnly? notDay = null)
    {
        if (wish.State != WishState.Waiting || wish.ProductId is null || wish.SubscriptionId is not null)
            return;
        var household = wish.Household ?? await work.Household(wish.HouseholdId);
        if (household.ClosedAt is not null)
            return;
        var product = wish.Product ?? await work.Db.Products.SingleAsync(p => p.Id == wish.ProductId);
        var area = await work.Db.Areas.SingleAsync(a => a.Id == household.AreaId);
        var key = ServiceFlow.PlaceKey(product, household);
        if (product.GroupsBy != GroupsBy.Area && key is null)
            return; // a service without the household's building or street waits until the address is given (8.11)
        var open = await Open(work.Db, product.Id, area.Id);
        var place = Find(product, (await work.CategoryOf(product.Category)).LongLead, area, open, wish.NeededBy, work.Now, work.Rules, notDay, key, await SeasonOf(work.Db, product));
        if (place.Day is not { } day || (place.Group is null && !product.Active))
            return;
        Put(work, wish, await OpenGroup(work, product, area, day, key));
        await work.Save();
    }

    public static async Task<List<OpenGroup>> Open(AppDb db, int productId, int areaId)
    {
        var rows = await db.Groups.Where(g => Taking.Contains(g.State) && g.ProductId == productId && g.AreaId == areaId)
            .Select(g => new { g.Id, g.Code, g.ProductId, g.AreaId, g.Day, g.EndsAt, g.ClosesAt, g.PlaceKey }).ToListAsync();
        return [.. rows.Select(g => new OpenGroup(g.Id, g.Code, g.ProductId, g.AreaId, g.Day, g.EndsAt ?? g.ClosesAt, g.PlaceKey))];
    }

    /// <summary>The group for product, area, day and (a service) place that takes wishes, made if there is none (W-1, W-5, 8.11).</summary>
    public static async Task<Group> OpenGroup(Work work, Product product, Area area, DateOnly day, string? placeKey = null)
    {
        var group = await work.Db.Groups.Include(g => g.Product).Include(g => g.Area)
            .SingleOrDefaultAsync(g => Taking.Contains(g.State) && g.ProductId == product.Id && g.AreaId == area.Id && g.Day == day && g.PlaceKey == placeKey);
        if (group is not null)
            return group;
        var closes = Calendar.ClosesAt(day, (await work.CategoryOf(product.Category)).LongLead, work.Rules);
        group = new Group
        {
            Code = RandomNumberGenerator.GetString(CodeLetters, 10), Product = product, ProductId = product.Id, Area = area, AreaId = area.Id, Day = day, State = GroupState.Open,
            ClosesAt = closes, OpensAt = Calendar.OpensAt(closes, work.Rules), PlaceKey = placeKey,
            SeasonId = product.SeasonId, // 8.12: the event's mark
        };
        work.Db.Add(group);
        await work.Save();
        return group;
    }

    public static void Put(Work work, Wish wish, Group group)
    {
        wish.State = WishState.InGroup;
        wish.Group = group;
        wish.GroupId = group.Id;
        wish.JoinedGroupAt = work.Now;
        wish.Day = group.Day;
        wish.AskedReason = null;
        wish.Way = null;
        wish.KeepWish = wish.SubscriptionId is null;
        work.History($"joined with {Texts.Amount(wish.Amount!.Value, group.Product.Unit)} of {group.Product.Name}, delivery {Texts.Day(group.Day)}", group: group.Id, household: wish.HouseholdId);
    }
}
