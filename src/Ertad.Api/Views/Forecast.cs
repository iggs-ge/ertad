using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>The demand forecast of a supplier (S-10, TECHNICAL.md 15.2, DECISIONS v5 #8): per product of its categories, area and, for a service, building
/// or street, the next weeks as a range from the subscriptions due and the last rounds. Read only; nothing is stored or promised, no household is named.</summary>
public static class ForecastViews
{
    public const int Weeks = 4, Rounds = 4;
    public const string Note = "From subscriptions and the last 4 rounds. Households can still change them.";
    public const string Upsell = "Pro shows 4 weeks with a range";
    /// <summary>A week below the privacy minimum (G-18): one plain line, no number.</summary>
    public const string FewText = "Too few households to show a number";

    private static readonly GroupState[] Ended = [GroupState.Ordered, GroupState.Done, GroupState.Stopped];
    private static readonly OrderState[] NotTaken = [OrderState.Held, OrderState.Released];

    /// <summary>The Monday after today (today a Monday: the next one). The first week is "next week".</summary>
    public static DateOnly FirstWeek(DateOnly today) => today.AddDays(7 - ((int)today.DayOfWeek + 6) % 7);

    private sealed record Item(int SubscriptionId, int HouseholdId, int AreaId, Rhythm Rhythm, SubscriptionState State, DateOnly? PausedUntil, int ProductId, decimal Amount,
        bool Automatic, string? PlaceKey);

    private sealed record Round(int ProductId, int AreaId, string? PlaceKey, decimal Q1, decimal Q2, decimal FromSubscriptions, HashSet<int> Households);

    public static async Task<C.Forecast> Page(View v)
    {
        var s = v.Supplier!;
        var pro = !v.Rules.PlansOn || await BidFlow.PlanOf(v.Db, s.Id, v.Now) == Plan.Pro;
        var first = FirstWeek(v.Today);
        var last = first.AddDays(7 * (pro ? Weeks : 1) - 1);
        var products = await v.Db.Products.AsNoTracking().Where(p => p.Active && s.Categories.Contains(p.Category)).ToDictionaryAsync(p => p.Id);
        var productIds = products.Keys.ToList();
        var areas = await v.Db.Areas.AsNoTracking().Where(a => s.AreaIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id);
        var areaIds = areas.Keys.ToList();

        // Subscription items of the supplier's products in its areas; "automatic" = auto_buy with a saved card, own or an Active payer's.
        var payerCards = (await v.Db.PayerLinks.AsNoTracking().Where(l => l.State == PayerLinkState.Active && l.Payer!.CardRef != null).Select(l => l.HouseholdId).ToListAsync()).ToHashSet();
        var rows = await v.Db.Subscriptions.AsNoTracking()
            .Where(x => x.State != SubscriptionState.Cancelled && x.Household.ClosedAt == null && areaIds.Contains(x.Household.AreaId))
            .SelectMany(x => x.Items.Where(i => productIds.Contains(i.ProductId)).Select(i => new
            {
                x.Id, x.HouseholdId, x.Household.AreaId, x.Rhythm, x.State, x.PausedUntil, i.ProductId, i.Amount, i.AutoBuy, Card = x.Household.CardRef != null,
                x.Household.BuildingKey, x.Household.StreetKey,
            })).ToListAsync();
        var items = rows.Select(r => new Item(r.Id, r.HouseholdId, r.AreaId, r.Rhythm, r.State, r.PausedUntil, r.ProductId, r.Amount,
                r.AutoBuy && (r.Card || payerCards.Contains(r.HouseholdId)),
                products[r.ProductId].GroupsBy switch { GroupsBy.Building => r.BuildingKey, GroupsBy.Street => r.StreetKey, _ => null }))
            .Where(i => products[i.ProductId].GroupsBy == GroupsBy.Area || i.PlaceKey is not null) // a service without the household's building or street makes no wish (8.11)
            .ToList();
        var subscriptionIds = items.Select(i => i.SubscriptionId).Distinct().ToList();
        var skipped = (await v.Db.SubscriptionDays.AsNoTracking()
            .Where(d => subscriptionIds.Contains(d.SubscriptionId) && d.SkippedAt != null && d.Day >= first && d.Day <= last)
            .Select(d => new { d.SubscriptionId, d.Day }).ToListAsync()).Select(d => (d.SubscriptionId, d.Day)).ToHashSet();

        var rounds = await LastRounds(v, productIds, areaIds);

        // A coming or live group in a shown week (5.1 findings, backend 2): what is already wished in it is the floor of that week, as the auction card shows it.
        var coming = await v.Db.Groups.AsNoTracking()
            .Where(g => productIds.Contains(g.ProductId) && areaIds.Contains(g.AreaId) && (g.State == GroupState.Open || g.State == GroupState.Auction) && g.Day >= first && g.Day <= last)
            .Select(g => new { g.Id, g.ProductId, g.AreaId, g.PlaceKey, g.Day }).ToListAsync();
        var comingIds = coming.Select(g => g.Id).ToList();
        var maybe = await BusinessFlow.Maybe(v.Db, v.Rules, v.Now, comingIds);
        var inComing = (await v.Db.Wishes.AsNoTracking().Where(w => w.GroupId != null && comingIds.Contains(w.GroupId.Value) && w.State == WishState.InGroup)
                .Select(w => new { w.Id, GroupId = w.GroupId!.Value, w.HouseholdId, w.SubscriptionId, w.Day, Amount = w.Amount ?? 0, w.AutoBuy, Card = w.Household.CardRef != null }).ToListAsync())
            .Where(w => !maybe.Contains(w.Id)).ToList();
        var groupOf = coming.ToDictionary(g => g.Id);
        // A subscription's wish already in such a group counts there, not again as due.
        var wishedDays = inComing.Where(w => w.SubscriptionId != null && w.Day != null)
            .Select(w => (w.SubscriptionId!.Value, groupOf[w.GroupId].ProductId, w.Day!.Value)).ToHashSet();

        var keys = items.Select(i => (i.ProductId, i.AreaId, i.PlaceKey)).Concat(rounds.Select(r => (r.ProductId, r.AreaId, r.PlaceKey)))
            .Concat(coming.Select(g => (g.ProductId, g.AreaId, g.PlaceKey))).Distinct();
        var result = new List<C.ForecastRow>();
        foreach (var (productId, areaId, placeKey) in keys)
        {
            var (product, area) = (products[productId], areas[areaId]);
            var season = product.SeasonId is { } seasonId ? v.Seasons.GetValueOrDefault(seasonId) : null;
            var own = items.Where(i => i.ProductId == productId && i.AreaId == areaId && i.PlaceKey == placeKey).ToList();
            var past = rounds.Where(r => r.ProductId == productId && r.AreaId == areaId && r.PlaceKey == placeKey).ToList();
            var q1 = past.Sum(r => r.Q1);
            var share = q1 > 0 ? Math.Min(1, past.Sum(r => r.Q2) / q1) : 1;
            var oneTime = past.Count > 0 ? past.Average(r => Math.Max(0, r.Q1 - r.FromSubscriptions)) : 0;
            var pastHouseholds = past.SelectMany(r => r.Households);

            var weeks = new List<C.ForecastWeek>();
            for (var monday = first; monday <= last; monday = monday.AddDays(7))
            {
                var days = Enumerable.Range(0, 7).Select(n => monday.AddDays(n)).ToList();
                var due = own.Select(i => (Item: i, Times: days.Count(d => Due(i, area, d, season, skipped)))).Where(x => x.Times > 0).ToList();
                var wishes = inComing.Where(w => groupOf[w.GroupId] is var g && g.ProductId == productId && g.AreaId == areaId && g.PlaceKey == placeKey && days.Contains(g.Day)).ToList();
                var households = due.Select(x => x.Item.HouseholdId).Concat(pastHouseholds).Concat(wishes.Select(w => w.HouseholdId)).Distinct().Count();
                var low = Money.RoundDownTo(due.Where(x => x.Item.Automatic).Sum(x => x.Item.Amount * x.Times) * share, product.Smallest);
                var high = Money.RoundDownTo(due.Sum(x => x.Item.Amount * x.Times) + oneTime, product.Smallest);
                // One-time wishes already in the group stand in for the average one-time quantity when they are more; the sure ones (automatic, a saved
                // card) add to low. Subscription wishes in it are the subscriptions due, counted once.
                var oneTimeWishes = wishes.Where(w => w.SubscriptionId == null).ToList();
                var wished = 0m;
                var plus = 0; // subscriptions due that week that are not in the group yet
                if (oneTimeWishes.Count > 0)
                {
                    var dueAll = due.Sum(x => x.Item.Amount * x.Times);
                    high = Math.Max(high, Money.RoundDownTo(dueAll + oneTimeWishes.Sum(w => w.Amount), product.Smallest));
                    low = Math.Min(high, low + Money.RoundDownTo(oneTimeWishes.Where(w => w.AutoBuy && (w.Card || payerCards.Contains(w.HouseholdId))).Sum(w => w.Amount), product.Smallest));
                    wished = Money.RoundDownTo(wishes.Sum(w => w.Amount), product.Smallest);
                    plus = own.Where(i => days.Any(d => Due(i, area, d, season, skipped) && !wishedDays.Contains((i.SubscriptionId, productId, d)))).Select(i => i.SubscriptionId).Distinct().Count();
                }
                weeks.Add(Week(v, product.Unit, monday, households, low, high, due.Select(x => x.Item.SubscriptionId).Distinct().Count(), wishes.Count > 0, pro, wished, plus));
            }
            if (weeks.All(w => w.High == 0))
                continue; // nothing due in the weeks shown
            var place = placeKey is null ? null : await ServiceFlow.PlaceName(v.Db, product.GroupsBy, placeKey);
            result.Add(new C.ForecastRow(Map.Product(v, product), area.Name, place, weeks));
        }
        return new C.Forecast([.. result.OrderBy(r => r.Product.Name).ThenBy(r => r.AreaName).ThenBy(r => r.Place)], pro, pro ? null : Upsell, Note);
    }

    /// <summary>A delivery day of the item's rhythm in its area, not skipped, inside the product's season; a paused subscription from the first day it makes
    /// wishes for again after its resume date (a pause without an end brings nothing).</summary>
    private static bool Due(Item i, Area area, DateOnly day, Season? season, HashSet<(int, DateOnly)> skipped) =>
        SubscriptionFlow.HasDay(i.Rhythm, area, day)
        && (i.State == SubscriptionState.Active || i.PausedUntil is { } until && SubscriptionFlow.Closes(day) > Calendar.StartOf(until))
        && !skipped.Contains((i.SubscriptionId, day))
        && (season is null || Calendar.InSeason(season, day));

    /// <param name="wished">Already wished in a coming or live group of that week with one-time wishes (0: none, or only subscription wishes): "110–119 kg: 110 kg already wished in the coming group, plus 1 subscription".</param>
    /// <param name="plus">With a group: the subscriptions due that week that are not in it yet.</param>
    private static C.ForecastWeek Week(View v, Unit unit, DateOnly monday, int households, decimal low, decimal high, int subscriptions, bool inGroup, bool pro, decimal wished, int plus)
    {
        // Free's one week names its Monday (5.1 findings): "next week" read as a contradiction of a coming group of the week after on Auctions.
        var free = $"for deliveries from {Texts.Day(monday)}";
        if (high == 0)
            return new(monday, pro ? 0 : null, 0, subscriptions, inGroup, pro ? "Nothing due" : $"Nothing due {free}");
        if (PublicViews.Few(households, v.Rules))
            return new(monday, null, null, subscriptions, inGroup, FewText); // G-18: no number from fewer than publicMinHouseholds households
        var already = $"{Texts.Amount(wished, unit)} already wished in the coming group";
        if (!pro)
            return new(monday, null, high, subscriptions, inGroup, $"up to {Texts.Amount(high, unit)} {free}{(wished > 0 ? $": {already}" : "")}");
        var range = low == high ? Texts.Amount(high, unit) : $"{Texts.Number(low)}–{Texts.Amount(high, unit)}";
        static string Count(int n) => n == 1 ? "1 subscription" : $"{n} subscriptions";
        if (wished > 0)
            return new(monday, low, high, subscriptions, inGroup, $"{range}: {already}{(plus > 0 ? $", plus {Count(plus)}" : "")}");
        return new(monday, low, high, subscriptions, inGroup, $"{range}, {(subscriptions == 0 ? "from past rounds" : $"from {Count(subscriptions)}")}");
    }

    /// <summary>The last 4 ended rounds (a winner at E, answers over) of each product, area and place: Q1, Q2 (orders taken), the subscription wishes in them.</summary>
    private static async Task<List<Round>> LastRounds(View v, List<int> productIds, List<int> areaIds)
    {
        var groups = (await v.Db.Groups.AsNoTracking()
                .Where(g => productIds.Contains(g.ProductId) && areaIds.Contains(g.AreaId) && g.QuantityAtEnd != null && Ended.Contains(g.State))
                .Select(g => new { g.Id, g.ProductId, g.AreaId, g.PlaceKey, g.Day, Q1 = g.QuantityAtEnd!.Value }).ToListAsync())
            .GroupBy(g => (g.ProductId, g.AreaId, g.PlaceKey)).SelectMany(k => k.OrderByDescending(g => g.Day).ThenByDescending(g => g.Id).Take(Rounds)).ToList();
        var ids = groups.Select(g => g.Id).ToList();
        var taken = await v.Db.Orders.AsNoTracking().Where(o => ids.Contains(o.GroupId) && !NotTaken.Contains(o.State))
            .GroupBy(o => o.GroupId).Select(x => new { x.Key, Amount = x.Sum(o => o.Amount) }).ToDictionaryAsync(x => x.Key, x => x.Amount);
        var wishes = await v.Db.Wishes.AsNoTracking().Where(w => w.GroupId != null && ids.Contains(w.GroupId.Value))
            .Select(w => new { GroupId = w.GroupId!.Value, w.HouseholdId, w.SubscriptionId, w.Amount }).ToListAsync();
        return [.. groups.Select(g =>
        {
            var inside = wishes.Where(w => w.GroupId == g.Id).ToList();
            return new Round(g.ProductId, g.AreaId, g.PlaceKey, g.Q1, taken.GetValueOrDefault(g.Id), inside.Where(w => w.SubscriptionId != null).Sum(w => w.Amount ?? 0),
                inside.Select(w => w.HouseholdId).ToHashSet());
        })];
    }
}
