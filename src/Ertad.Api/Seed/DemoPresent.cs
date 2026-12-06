using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using Group = Ertad.Data.Group;
using Product = Ertad.Data.Product;
using Wish = Ertad.Data.Wish;

namespace Ertad.Seed;

/// <summary>The last two weeks before S and the groups at S of product 13, with the planned bids of the story.</summary>
public sealed partial class Demo
{
    private int _potatoes;

    private Task OneTime(Home home, string product, decimal amount, decimal? max, bool auto) => Do(home.Actor, async work =>
    {
        var p = await work.Db.Products.SingleAsync(x => x.Id == _products[product].Id);
        await WishFlow.Add(work, await work.Household(home.Id), p, amount, max, auto, null);
    });

    private async Task<int> GroupOf(string product, Data.Area area, DateOnly day)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var id = _products[product].Id;
        return await db.Groups.Where(g => g.ProductId == id && g.AreaId == area.Id && g.Day == day).Select(g => g.Id).SingleAsync();
    }

    private async Task<int> OrderOf(int groupId, Home home)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        return await db.Orders.Where(o => o.GroupId == groupId && o.HouseholdId == home.Id).OrderByDescending(o => o.Id).Select(o => o.Id).FirstAsync();
    }

    private void PlanPresent()
    {
        var (d1, d2, d3) = (_s.AddDays(-2), _s.AddDays(5), _s.AddDays(12));
        var green = _greenHill;
        _noBid.Add($"Sunflower oil/{green.Id}/{d2}");
        _noBid.Add($"Cat food/{_riverSide.Id}/{_s.AddDays(7)}");
        _noBid.Add($"Rice/{_riverSide.Id}/{_s.AddDays(7)}");

        // Nino: Plus since S − 60; subscriptions from S − 16.
        Plan(At(-60, 9, 30), "Nino Plus", () => Do(_nino.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(_nino.Id))));
        Plan(At(-16, 10), "Nino subscriptions", () => Do(_nino.Actor, async work =>
        {
            var home = await work.Household(_nino.Id);
            ItemInput Item(string name, decimal amount, decimal? max, bool auto) => new(_products[name].Id, amount, max, auto);
            await SubscriptionFlow.AddToOwnList(work, home, Rhythm.Every2Weeks, [Item("Potatoes", 10, 1.60m, true), Item("Onions", 2, 2.00m, true)]);
            var family = await work.Db.Baskets.Where(b => b.Name == "Family basics").Select(b => b.Id).SingleAsync();
            await SubscriptionFlow.Create(work, home, "Family basics", family, Rhythm.Weekly, false,
                [Item("Milk", 4, null, false), Item("Bread flour", 2, 1.80m, true), Item("Rice", 1, 3.50m, true), Item("Sunflower oil", 1, null, false),
                    Item("Eggs", 2, null, false), Item("Sugar", 1, 2.50m, true)]);
            var cleaning = await work.Db.Baskets.Where(b => b.Name == "Cleaning").Select(b => b.Id).SingleAsync();
            await SubscriptionFlow.Create(work, home, "Cleaning", cleaning, Rhythm.Every4Weeks, false,
                [Item("Washing powder", 1, 34.00m, true), Item("Dish soap", 1, 7.50m, true), Item("Floor cleaner", 1, 8.00m, true), Item("Toilet paper", 1, 10.50m, true)]);
        }));

        // S − 2: onions (Nino's list and neighbours) and apples (pickup) by Kartli Fields; the television for S + 5.
        Plan(At(-14, 9), "apples and onions", async () =>
        {
            foreach (var home in _green.Skip(1).Take(3))
                await OneTime(home, "Onions", 2, 1.60m, true);
            await OneTime(_nino, "Apples", 2, 2.60m, true);
            foreach (var home in _green.Skip(2).Take(4))
                await OneTime(home, "Apples", 2, 2.60m, true);
        });
        Plan(At(-23, 10), "television", () => OneTime(_nino, "Television, 55 inch", 1, 1600m, true));
        Plan(At(-8, 21), "Nino collects apples", async () =>
        {
            var apples = await GroupOf("Apples", green, d1);
            _notCollected.Add((apples, _nino.Id));
            await Do(_nino.Actor, async work =>
            {
                var wish = await work.Db.Wishes.Include(w => w.Household).Include(w => w.Product).Include(w => w.Group!.WinningBid)
                    .SingleAsync(w => w.GroupId == apples && w.HouseholdId == _nino.Id);
                await WishFlow.ChooseWay(work, wish, Way.Pickup);
            });
        });
        Plan(At(-5, 9), "Kartli stops acting by plan", () => Do(Actor.Time, async work =>
        {
            _kartliActs = false;
            (await work.SupplierRow(_suppliers["Kartli Fields"].Id)).DemoAccepts = false;
            await work.Save();
        }));
        Plan(At(-1, 11), "problem on onions", async () =>
        {
            var onions = await GroupOf("Onions", green, d1);
            var home = _green[2];
            var order = await OrderOf(onions, home);
            await Do(home.Actor, async work => await ProblemFlow.Report(work, await OrderFlow.Load(work, order), ProblemKind.Missing, 1, "One bag of onions was missing."));
            Plan(At(-1, 13), "Kartli disputes", () => Do(_suppliers["Kartli Fields"].Actor, async work =>
            {
                var id = await work.Db.Problems.Where(p => p.OrderId == order).Select(p => p.Id).SingleAsync();
                await ProblemFlow.Dispute(work, await ProblemFlow.Load(work, id), "We packed and handed over 2 kg; the household checked the bag at the door.");
            }));
        });

        // S + 5: dairy, food basics and oil from the neighbours; Nino stops answering by plan before her questions come.
        Plan(At(-6, 10), "S + 5 wishes", async () =>
        {
            foreach (var home in _green.Skip(3).Take(3))
                await OneTime(home, "Milk", 3, 3.40m, true);
            foreach (var home in _green.Skip(6).Take(2))
                await OneTime(home, "Eggs", 2, 4.90m, true);
            foreach (var home in _green.Skip(8).Take(3))
                await OneTime(home, "Rice", 2, 3.20m, true);
            foreach (var home in _green.Skip(11).Take(2))
                await OneTime(home, "Sunflower oil", 1, 5.40m, true);
        });
        Plan(At(-2, 12), "Nino answers herself", () => Do(Actor.Time, async work =>
        {
            (await work.Household(_nino.Id)).DemoAnswer = null;
            await work.Save();
        }));

        // S + 12: the potatoes of the story, and the other groups.
        (int Home, decimal Amount, decimal? Max, bool Auto)[] potatoes =
        [
            (1, 8, 1.70m, true), (2, 8, 1.65m, true), (3, 9, 1.60m, true), (4, 8, 1.60m, true), (5, 9, 1.50m, true), (6, 9, 1.45m, true), (7, 9, 1.40m, true), (8, 8, 1.35m, true),
            (9, 7, 1.60m, false), (10, 7, 1.60m, false), (11, 8, null, false), (12, 10, null, false),
        ];
        Plan(At(-3, 10), "potatoes", async () =>
        {
            _potatoes = await Do(Actor.Time, async work =>
                (await Placement.OpenGroup(work, await work.Db.Products.SingleAsync(p => p.Id == _products["Potatoes"].Id), await work.Db.Areas.SingleAsync(a => a.Id == green.Id), d3)).Id);
            var opens = At(4, 20);
            await AddBid(_potatoes, "Mountain Root", opens.AddMinutes(30), 1.45m, [new PriceStep(160, 1.35m)]);
            await AddBid(_potatoes, "Mountain Root", At(6, 19), 1.33m);
        });
        foreach (var (row, i) in potatoes.Select((r, i) => (r, i)))
            Plan(At(-3, 11).AddHours(i * 4), "potatoes join", () => Do(_green[row.Home].Actor, async work =>
                await WishFlow.Join(work, await work.Household(_green[row.Home].Id), await work.Group(_potatoes), row.Amount, row.Max, row.Auto, false)));
        Plan(At(-3, 12), "Keti", async () =>
        {
            await HouseholdAsync("Keti Maisuradze", EmailOf(DemoPerson.Keti), green, 2, false, false, Way.Pickup, null, false, null);
        });
        Plan(At(-1, 12), "S + 12 wishes", async () =>
        {
            await OneTime(_green[13], "Honey", 1, null, false);
            await OneTime(_green[14], "Tomatoes", 2, 4.00m, true);
            await OneTime(_green[15], "Washing powder", 1, 32.00m, true);
        });
        Plan(At(-2, 15), "free text", async () =>
        {
            (Home Home, string Text, string? Amount)[] texts =
                [(_green[16], "gluten free flour", "2 kg"), (_green[17], "Christmas tree, about 2 m", "1"), (_green[18], "dish soap without smell", "2 bottles")];
            foreach (var (home, text, amount) in texts)
                await Do(home.Actor, async work => await WishFlow.AddFreeText(work, await work.Household(home.Id), text, amount, null, null));
        });

        // Valley Harvest signs up at S − 1; River Side has rice and cat food in auction until S + 1, 20:00.
        Plan(At(-1, 10), "Valley Harvest", async () =>
        {
            await SupplierAsync("Valley Harvest", "Keti Abuladze", "000100003", [Category.FreshProduce, Category.FoodBasics], [_greenHill, _riverSide], false, false, [4, 5]);
            await AddBid(_potatoes, "Valley Harvest", At(5, 18), 1.36m);
        });
        Plan(At(-4, 10), "River Side wishes", async () =>
        {
            foreach (var (home, i) in _river.Take(4).Select((h, i) => (h, i)))
                await OneTime(home, "Rice", 2 + i, 3.20m, true);
            foreach (var home in _river.Skip(4))
                await OneTime(home, "Cat food", 2, 9.50m, true);
        });
        Plan(At(-1, 20, 10), "River Side bids", async () =>
        {
            var rice = await GroupOf("Rice", _riverSide, _s.AddDays(7));
            await AddBid(rice, "Valley Harvest", At(-1, 21), 2.85m);
            await AddBid(rice, "Sunny Pantry", At(-1, 22), 2.79m);
        });
    }

    // ---- At S 10:00 ----

    private async Task FinishAsync()
    {
        await Do(Actor.Time, async work =>
        {
            // Planned bids for the groups that open after S, by the suppliers that usually serve them (not Kartli Fields).
            var potatoes = _products["Potatoes"].Id;
            var groups = await work.Db.Groups.Include(g => g.Product).Where(g => g.State == GroupState.Open && g.ProductId != potatoes).ToListAsync();
            var shop = await Map(work);
            foreach (var g in groups)
            {
                if (g.Product.Name is "Honey" or "Tomatoes" || Usual(g.Product.Category, g.AreaId) is not { } name)
                    continue;
                var s = _suppliers[name];
                var maxes = await work.Db.Wishes.Where(w => w.GroupId == g.Id && w.MaxPrice != null).Select(w => w.MaxPrice!.Value).ToListAsync();
                var limit = new[] { shop.GetValueOrDefault(g.ProductId) }.Concat(maxes.Select(m => (decimal?)m)).Where(x => x is not null).Min();
                if (limit is { } l)
                    work.Db.Add(await BidPlan(work.Db, g, s, g.OpensAt.AddHours(2), Money.Down(l * 0.9m)));
            }
            var old = work.Now.AddDays(-2);
            await work.Db.Notifications.Where(n => n.UpdatedAt < old && n.ReadAt == null).ExecuteUpdateAsync(n => n.SetProperty(x => x.ReadAt, x => x.UpdatedAt));
            work.Settings.ClockOffsetSeconds = _clock.Unpin(); // the clock runs from S 10:00 on
            await work.Save();
        });
    }

    private static async Task<Dictionary<int, decimal?>> Map(Work work) =>
        (await work.Db.ShopPrices.OrderByDescending(s => s.SeenOn).ThenByDescending(s => s.Id).ToListAsync()).DistinctBy(s => s.ProductId).ToDictionary(s => s.ProductId, s => (decimal?)s.Price);

    /// <summary>Throws when a row of "Groups at S" is not as described (TECHNICAL.md 18).</summary>
    private async Task CheckAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var wrong = new List<string>();
        async Task<Group?> G(string product, Data.Area area, int day)
        {
            var id = _products[product].Id;
            var d = _s.AddDays(day);
            return await db.Groups.AsNoTracking().SingleOrDefaultAsync(g => g.ProductId == id && g.AreaId == area.Id && g.Day == d);
        }
        void Expect(bool ok, string what)
        {
            if (!ok)
                wrong.Add(what);
        }
        var potatoes = await G("Potatoes", _greenHill, 12);
        var wishes = potatoes is null ? [] : await db.Wishes.AsNoTracking().Where(w => w.GroupId == potatoes.Id && w.State == WishState.InGroup).ToListAsync();
        Expect(potatoes?.State == GroupState.Open && wishes.Count == 13 && wishes.Sum(w => w.Amount) == 110, "potatoes: Open, 13 households, 110 kg");
        Expect(Money.Ceiling(1.80m, [.. wishes.Where(w => w.MaxPrice is not null).Select(w => (w.MaxPrice!.Value, w.Amount!.Value))]) == 1.60m, "potatoes: ceiling 1.60");
        Expect((await G("Milk", _greenHill, 5))?.State == GroupState.Answering, "milk S + 5: Answering");
        Expect((await G("Rice", _greenHill, 5))?.State == GroupState.Answering, "rice S + 5: Answering");
        foreach (var product in new[] { "Rice", "Bread flour", "Sugar" })
        {
            var g = await G(product, _greenHill, 5);
            Expect(g is not null && await db.Wishes.AnyAsync(w => w.GroupId == g.Id && w.HouseholdId == _nino.Id && w.SubscriptionId != null && w.State == WishState.Yes), $"{product} S + 5: Nino automatic yes");
        }
        foreach (var product in new[] { "Milk", "Eggs" })
        {
            var g = await G(product, _greenHill, 5);
            Expect(g is not null && await db.Wishes.AnyAsync(w => w.GroupId == g.Id && w.HouseholdId == _nino.Id && w.State == WishState.Asked), $"{product} S + 5: Nino asked");
        }
        Expect((await G("Sunflower oil", _greenHill, 5))?.State == GroupState.Stopped, "oil S + 5: Stopped");
        var tv = await G("Television, 55 inch", _greenHill, 5);
        Expect(tv?.State == GroupState.Ordered && await db.SupplierOrders.AnyAsync(s => s.GroupId == tv.Id && s.State == SupplierOrderState.Accepted), "television: Ordered, accepted");
        foreach (var product in new[] { "Onions", "Apples" })
        {
            var g = await G(product, _greenHill, -2);
            Expect(g?.State == GroupState.Ordered && await db.SupplierOrders.AnyAsync(s => s.GroupId == g.Id && s.State == SupplierOrderState.Delivering), $"{product} S − 2: Delivering");
        }
        var rice = await G("Rice", _riverSide, 7);
        Expect(rice?.State == GroupState.Auction && await db.Bids.CountAsync(b => b.GroupId == rice.Id) == 2, "rice River Side: Auction with 2 bids");
        Expect(await db.Suppliers.AnyAsync(s => s.Name == "Big Barn Wholesale" && s.State == SupplierState.Suspended), "Big Barn suspended");
        Expect(await db.Problems.AnyAsync(p => p.State == ProblemState.Disputed), "a disputed problem");
        Expect(await db.Wishes.CountAsync(w => w.ProductId == null && w.State == WishState.Waiting) == 3, "three free text wishes");
        if (wrong.Count > 0)
            throw new InvalidOperationException($"The demo is not as described: {string.Join("; ", wrong)}.");
    }
}
