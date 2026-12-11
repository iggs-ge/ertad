using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Seed;

/// <summary>Version 5.1, seasonal events (TECHNICAL.md 8.12, product 13): Firewood and gas and New Year feast are open at S. Forest Edge Wood (Free, Fuel and water,
/// Green Hill, door) signs up at S − 20; at S 09:20 seven Green Hill households wish for 2 m³ of firewood each and four for churchkhela (6 kg together), so the
/// groups of S + 12 carry the events' marks. Forest Edge Wood's firewood row and Sunny Pantry's churchkhela row are on from S and bid when the auctions open at
/// S + 4, 20:00. All made up.</summary>
public sealed partial class Demo
{
    private const string Firewood = "Firewood", Churchkhela = "Churchkhela", ForestEdge = "Forest Edge Wood";
    private const string FirewoodSeason = "Firewood and gas", NewYearSeason = "New Year feast";
    /// <summary>Days before and after S a demo event is moved to when its own dates do not have it open from S to S + 12.</summary>
    private const int DemoSeasonBefore = 20, DemoSeasonAfter = 19;

    /// <summary>The demo runs on any day of the year: an event of the story that is not open from S to S + 12 by its own dates gets the made-up dates S − 20 to S + 19
    /// in the demo database (only there; the admin sees them on /admin/seasons).</summary>
    private async Task DemoSeasonsAsync(AppDb db)
    {
        foreach (var season in await db.Seasons.Where(s => s.Name == FirewoodSeason || s.Name == NewYearSeason).ToListAsync())
        {
            if (Calendar.InSeason(season, _s) && Calendar.InSeason(season, _s.AddDays(12)))
                continue;
            var (from, to) = (_s.AddDays(-DemoSeasonBefore), _s.AddDays(DemoSeasonAfter));
            (season.Rule, season.FromMonth, season.FromDay, season.ToMonth, season.ToDay, season.FromOffset, season.ToOffset) =
                (SeasonRule.Fixed, from.Month, from.Day, to.Month, to.Day, null, null);
        }
        await db.SaveChangesAsync();
    }

    private void PlanSeasons()
    {
        Plan(At(-20, 9), ForestEdge, async () =>
            await SupplierAsync(ForestEdge, "Vakhtang Tsereteli", "000100011", [Categories.FuelWater], [_greenHill], true, false, [5, 4, 5]));
        // S 09:20: after the S + 5 groups stopped taking wishes, so the wishes come to the groups of S + 12 (inside both events).
        Plan(At(0, 9, 20), "seasonal wishes", async () =>
        {
            foreach (var home in _green.Skip(1).Take(7))
                await OneTime(home, Firewood, 2, null, false);
            decimal[] kg = [2, 1.5m, 1.5m, 1];
            foreach (var (home, amount) in _green.Skip(8).Take(4).Zip(kg))
                await OneTime(home, Churchkhela, amount, null, false);
        });
    }

    /// <summary>D-3: Forest Edge Wood's firewood row and Sunny Pantry's churchkhela row (Green Hill, door, day D), on from S; limits 10 % under the shop price.</summary>
    private void SeasonRows(Work work)
    {
        work.Db.Add(new PriceRow { SupplierId = _suppliers[ForestEdge].Id, ProductId = _products[Firewood].Id, AreaIds = [_greenHill.Id], LimitPrice = 162.00m, Door = true, On = true, SavedAt = work.Now });
        work.Db.Add(new PriceRow { SupplierId = _suppliers["Sunny Pantry"].Id, ProductId = _products[Churchkhela].Id, AreaIds = [_greenHill.Id], LimitPrice = 28.80m, Door = true, On = true, SavedAt = work.Now });
    }

    /// <summary>Seed check, version 5.1: both events open at S, the two seasonal groups of S + 12 with their marks and households, the rows on.</summary>
    private async Task CheckSeasonsAsync(AppDb db, Action<bool, string> expect)
    {
        var seasons = await db.Seasons.AsNoTracking().Where(s => s.Name == FirewoodSeason || s.Name == NewYearSeason).ToListAsync();
        expect(seasons.Count == 2 && seasons.All(s => Calendar.InSeason(s, _s)), "Firewood and gas and New Year feast open at S");
        foreach (var (product, households, amount) in new[] { (Firewood, 7, 14m), (Churchkhela, 4, 6m) })
        {
            var id = _products[product].Id;
            var day = _s.AddDays(12);
            var group = await db.Groups.AsNoTracking().SingleOrDefaultAsync(g => g.ProductId == id && g.AreaId == _greenHill.Id && g.Day == day);
            var wishes = group is null ? [] : await db.Wishes.AsNoTracking().Where(w => w.GroupId == group.Id && w.State == WishState.InGroup).ToListAsync();
            expect(group is { State: GroupState.Open, SeasonId: not null } && wishes.Count == households && wishes.Sum(w => w.Amount) == amount,
                $"{product} S + 12: Open with the event's mark, {households} households, {amount}");
        }
        expect(await db.PriceRows.CountAsync(r => r.On && (r.ProductId == _products[Firewood].Id || r.ProductId == _products[Churchkhela].Id)) == 2, "firewood and churchkhela rows on");
    }
}
