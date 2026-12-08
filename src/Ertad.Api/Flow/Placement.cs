using System.Security.Cryptography;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

public sealed record OpenGroup(int Id, string Code, int ProductId, int AreaId, DateOnly Day, DateTimeOffset JoinUntil);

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
    public static Place Find(Product product, bool longLead, Area area, IEnumerable<OpenGroup> open, DateOnly? neededBy, DateTimeOffset now, Rules rules, DateOnly? notDay = null)
    {
        var groups = open.Where(g => g.ProductId == product.Id && g.AreaId == area.Id && g.JoinUntil > now && g.Day != notDay).OrderBy(g => g.Day).ToList();
        IEnumerable<DateOnly> Days(TimeSpan before) => Calendar.DeliveryDays(area.FirstDeliveryDay, Calendar.Day(now))
            .Where(d => d != notDay && Calendar.ClosesAt(d, longLead, rules) >= now + before);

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
        var open = await Open(work.Db, product.Id, area.Id);
        var place = Find(product, (await work.CategoryOf(product.Category)).LongLead, area, open, wish.NeededBy, work.Now, work.Rules, notDay);
        if (place.Day is not { } day || (place.Group is null && !product.Active))
            return;
        Put(work, wish, await OpenGroup(work, product, area, day));
        await work.Save();
    }

    public static async Task<List<OpenGroup>> Open(AppDb db, int productId, int areaId)
    {
        var rows = await db.Groups.Where(g => Taking.Contains(g.State) && g.ProductId == productId && g.AreaId == areaId)
            .Select(g => new { g.Id, g.Code, g.ProductId, g.AreaId, g.Day, g.EndsAt, g.ClosesAt }).ToListAsync();
        return [.. rows.Select(g => new OpenGroup(g.Id, g.Code, g.ProductId, g.AreaId, g.Day, g.EndsAt ?? g.ClosesAt))];
    }

    /// <summary>The group for product, area and day that takes wishes, made if there is none (W-1, W-5).</summary>
    public static async Task<Group> OpenGroup(Work work, Product product, Area area, DateOnly day)
    {
        var group = await work.Db.Groups.Include(g => g.Product).Include(g => g.Area)
            .SingleOrDefaultAsync(g => Taking.Contains(g.State) && g.ProductId == product.Id && g.AreaId == area.Id && g.Day == day);
        if (group is not null)
            return group;
        var closes = Calendar.ClosesAt(day, (await work.CategoryOf(product.Category)).LongLead, work.Rules);
        group = new Group
        {
            Code = RandomNumberGenerator.GetString(CodeLetters, 10), Product = product, ProductId = product.Id, Area = area, AreaId = area.Id, Day = day, State = GroupState.Open,
            ClosesAt = closes, OpensAt = Calendar.OpensAt(closes, work.Rules),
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
