using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Seed;

/// <summary>Version 5, building captain (TECHNICAL.md 18, 8.10): Eka Beridze of flat 3, 14 Vine Street, Green Hill, is captain since S − 52. Her four neighbours
/// (flats 5, 7, 9 and 12, each with its own made-up test card) bought eggs and yoghurt at their own doors before, then four dairy rounds through her,
/// each handed on with its own code at 19:00: the review at S − 22 earned her one free Plus period. Version 5.2: Lela Japaridze lives on flat 15 with Nodar (two
/// accounts, one flat) and Ana Japaridze on flat 17 pays with Lela's test card (one card, two flats); both collect their S + 5 milk from Eka, so her page shows that
/// they do not count toward free Plus (M-13.4). All made up.</summary>
public sealed partial class Demo
{
    public const int CaptainStartDay = -52;

    private async Task CaptainPeopleAsync()
    {
        var vine = new AddressInput("Vine Street", "14", "3");
        _eka = await HouseholdAsync("Eka Beridze", EmailOf(DemoPerson.Eka), _greenHill, 2, false, false, Way.Door, vine, true, null);
        (string Name, string Flat)[] neighbours = [("Lasha Kobalia", "5"), ("Tako Gamkrelidze", "7"), ("Rati Sulaberidze", "9"), ("Mzia Tabidze", "12")];
        foreach (var (name, flat) in neighbours)
            _vine.Add(await HouseholdAsync(name, $"{name.Split(' ')[0].ToLowerInvariant()}.v{flat}@example.com", _greenHill, 1 + flat.Length, false, false, Way.Door,
                vine with { Flat = flat }, true, DemoAnswer.Pay));
        const string familyCard = "Japaridze family test card";
        _vineShared.Add(await HouseholdAsync("Lela Japaridze", "lela.v15@example.com", _greenHill, 2, false, false, Way.Door, vine with { Flat = "15" }, true, DemoAnswer.Pay, familyCard));
        _vineShared.Add(await HouseholdAsync("Ana Japaridze", "ana.v17@example.com", _greenHill, 1, false, false, Way.Door, vine with { Flat = "17" }, true, DemoAnswer.Pay, familyCard));
    }

    /// <summary>Version 5.2: neighbours of Eka who collect from her but cannot count toward her free Plus (one flat, one card).</summary>
    private readonly List<Home> _vineShared = [];

    private void PlanCaptain()
    {
        // Before the role: eggs (k = 7) and yoghurt (k = 8) of White Cow Dairy at their own doors, confirmed by their own codes, in two weeks.
        // Through Eka: yoghurt (k = 2), cheese (k = 3), butter (k = 4) and oats (k = 5), whose auctions end after she started: her first period, reviewed at S − 22.
        // Then eggs (k = 1) and milk (k = 0) in larger amounts, so her present period is reached at S and its review at S + 8 earns a second free period in the walk.
        foreach (var (product, k, amount) in new[] { ("Eggs", 7, 1m), ("Yoghurt", 8, 2m), ("Yoghurt", 2, 2m), ("Cheese", 3, 2m), ("Butter", 4, 2m), ("Oats", 5, 2m),
                     ("Eggs", 1, 10m), ("Milk", 0, 13m) })
        {
            var day = _s.AddDays(-9 - 7 * k);
            Plan(Calendar.ClosesAt(day, false, Rules.Default).AddDays(-7).AddMinutes(30), $"Vine Street joins {product}", async () =>
            {
                var group = await GroupOf(product, _greenHill, day);
                foreach (var home in _vine)
                    await Do(home.Actor, async work => await WishFlow.Join(work, await work.Household(home.Id), await work.Group(group), amount, ShopPrices[product], true, false));
            });
        }
        Plan(At(CaptainStartDay, 9), "Eka becomes captain", async () =>
        {
            await Do(_eka.Actor, async work => await CaptainFlow.Start(work, await work.Household(_eka.Id)));
            foreach (var home in _vine.Concat(_vineShared))
                await Do(home.Actor, async work => await HouseholdFlow.SetDelivery(work, await work.Household(home.Id), new DeliveryChoice(Way.Captain, null, null)));
        });
        // S + 5: milk through Eka, so a captain drop is coming after S.
        Plan(At(-6, 10, 30), "Vine Street milk", async () =>
        {
            foreach (var home in _vine.Concat(_vineShared))
                await OneTime(home, "Milk", 2, 3.40m, true);
        });
        // S + 12: yoghurt through Eka (a new group; White Cow Dairy bids by plan), ordered at S + 7, 20:00: a captain drop still Ordered after S + 7, so a stop
        // by hand shows the page kept for it (M-13.1). Every drop is handed on by plan (D-3, version 5.2), so the role never ends by itself in the walk.
        Plan(At(0, 9), "Vine Street yoghurt", async () =>
        {
            foreach (var home in _vine)
                await OneTime(home, "Yoghurt", 1, 4.60m, true);
        });
    }

    /// <summary>Seed check, version 5: Eka's captain row and her free period.</summary>
    private async Task CheckCaptainAsync(AppDb db, Action<bool, string> expect)
    {
        var captain = await db.Captains.AsNoTracking().SingleOrDefaultAsync(c => c.HouseholdId == _eka.Id);
        expect(captain is { EndedAt: null, FreePeriods: 1 } && captain.PeriodFrom == At(CaptainStartDay, 9).AddDays(CaptainFlow.PeriodDays),
            "Eka: captain of 14 Vine Street with one free Plus period");
        expect(!await db.Orders.AnyAsync(o => o.CaptainId != null && o.State == OrderState.Confirmed && o.HandedOnAt == null), "Eka: every captain order handed on");
        expect(!await db.Problems.AnyAsync(p => p.CaptainClaim), "Eka: no captain claim");
        expect(await db.History.AnyAsync(h => h.HouseholdId == _eka.Id && h.Text.Contains("free Plus period as captain: 4 neighbours, 339.28")), "Eka: earned with 4 neighbours and 339.28");
        var (neighbours, sum) = captain is null ? (0, 0m) : await CaptainFlow.Progress(db, captain, captain.PeriodFrom);
        expect(neighbours == 4 && sum >= Rules.Default.CaptainMinOrders, $"Eka: present period reached at S (4 of 4 neighbours, {sum})");
        expect(captain is not null && await CaptainFlow.NotCounted(db, captain) is { } not && not.StartsWith("Flats 15 and 17 do not count"),
            "Eka: flats 15 (Lela and Nodar) and 17 (Lela's card) do not count toward free Plus");
        var vine = _vine.Select(h => h.Id).ToList();
        expect(await db.Wishes.CountAsync(w => vine.Contains(w.HouseholdId) && w.ProductId == _products["Yoghurt"].Id && w.Group!.Day == _s.AddDays(12)) == 4,
            "Vine Street: yoghurt of S + 12 through Eka");
    }
}
