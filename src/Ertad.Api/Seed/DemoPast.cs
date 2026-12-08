using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Seed;

/// <summary>About 50 groups of the last four months (product 13): records, ratings, savings, Plus returns, one short handover, one accepted problem,
/// late orders, and Big Barn's two missed orders, each passed on to the next bid.</summary>
public sealed partial class Demo
{
    private int _rotation;

    private void PlanPast()
    {
        // k: the Green Hill delivery day S − 9 − 7k.
        string[] kartli = ["Potatoes", "Onions", "Carrots", "Cabbage", "Apples", "Cucumbers", "Tomatoes", "Bananas", "Lemons", "Potatoes"];
        foreach (var (product, k) in kartli.Select((p, k) => (p, k)))
            PastGroup(product, k, "Kartli Fields", shortOne: k == 2, problem: k == 4);
        string[] mountain = ["Tomatoes", "Cucumbers", "Apples", "Onions", "Lemons", "Carrots", "Cabbage", "Potatoes"];
        foreach (var (product, k) in mountain.Select((p, k) => (p, k)))
            PastGroup(product, k, "Mountain Root", late: k == 3);
        string[] dairy = ["Milk", "Eggs", "Yoghurt", "Cheese", "Butter", "Oats", "Milk", "Eggs", "Yoghurt"];
        foreach (var (product, k) in dairy.Select((p, k) => (p, k)))
            PastGroup(product, k, "White Cow Dairy");
        string[] pantry = ["Pasta", "Buckwheat", "Red beans", "Salt", "Rice", "Sugar"];
        foreach (var (product, k) in pantry.Select((p, k) => (p, k))) // from 3 weeks before S: with the 3 story wins it stays below 5 wins in the month of S − 1 (P-15)
            PastGroup(product, k + 2, "Sunny Pantry", late: k is 1 or 3);
        PastGroup("Bread flour", 6, "Big Barn Wholesale", second: "Sunny Pantry");
        PastGroup("Bread flour", 0, "Big Barn Wholesale", second: "Sunny Pantry");
        string[] clean = ["Washing powder", "Dish soap", "Floor cleaner", "Toilet paper", "Kitchen paper", "Bin bags", "Nappies", "Wet wipes", "Baby soap"];
        foreach (var (product, k) in clean.Select((p, k) => (p, k)))
            PastGroup(product, k, "Clean Corner Supply", shortOne: k == 2);
        PastGroup("Cat food", 1, "Little Steps Trade");
        PastGroup("Dog food", 3, "Little Steps Trade");
        PastGroup("Kettle", 1, "Bright Screen House");
        PastGroup("Microwave", 4, "Bright Screen House");
        PastGroup("Vacuum cleaner", 7, "Bright Screen House");
        PastGroup("Kettle", 10, "Bright Screen House");
    }

    /// <summary>A group of Green Hill: opened a week before it closes, 4 to 6 households join with a highest price and "buy automatically",
    /// the winner bids 15 % below the shop price an hour after the auction opens (a second supplier first, 12 % below).</summary>
    private void PastGroup(string name, int k, string winner, string? second = null, bool late = false, bool shortOne = false, bool problem = false)
    {
        var product = _products[name];
        var day = _s.AddDays(-9 - 7 * k);
        var closes = Calendar.ClosesAt(day, product.Category == Categories.HomeElectronics, Rules.Default);
        var opens = Calendar.OpensAt(closes, Rules.Default);
        var shop = ShopPrices[name];
        Plan(closes.AddDays(-7), $"past group {name}", async () =>
        {
            var groupId = await Do(Actor.Time, async work =>
                (await Placement.OpenGroup(work, await work.Db.Products.SingleAsync(p => p.Id == product.Id), await work.Db.Areas.SingleAsync(a => a.Id == _greenHill.Id), day)).Id);
            var count = 4 + _rotation % 3;
            for (var i = 0; i < count; i++)
            {
                var home = i == 0 && _rotation % 2 == 0 ? _nino : _green[1 + (_rotation * 5 + i) % (_green.Count - 1)];
                var amount = Math.Min(product.Smallest * (1 + (_rotation + i) % 3) * (product.Unit == Unit.Kg && product.Smallest < 1 ? 2 : 1), product.Most);
                if (product.Category == Categories.HomeElectronics)
                    amount = 1;
                try
                {
                    await Do(home.Actor, async work => await WishFlow.Join(work, await work.Household(home.Id), await work.Group(groupId), amount, shop, true, false));
                }
                catch (DomainException)
                {
                    // already wanted from another group: this household is not in this one
                }
            }
            _rotation++;
            if (late)
                _late.Add(groupId);
            if (shortOne)
                _short.Add(groupId);
            if (problem)
                _problemFor.Add(groupId);
            if (second is not null)
            {
                await AddBid(groupId, second, opens.AddHours(1), Money.Down(shop * 0.88m));
                await AddBid(groupId, winner, opens.AddHours(2), Money.Down(shop * 0.85m));
                await Do(Actor.Time, async work =>
                {
                    var supplier = await work.SupplierRow(_suppliers[winner].Id);
                    supplier.DemoAccepts = false; // Big Barn does not answer: missed, passed on to the next bid
                    await work.Save();
                });
            }
            else
                await AddBid(groupId, winner, opens.AddHours(1), Money.Down(shop * 0.85m));
        });
    }
}
