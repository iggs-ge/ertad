using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

public static class SubscriptionViews
{
    private static IQueryable<Subscription> Full(View v) => v.Db.Subscriptions.AsNoTracking().Include(s => s.Items).ThenInclude(i => i.Product).Include(s => s.Days)
        .Where(s => s.HouseholdId == v.Home!.Id).AsSplitQuery();

    /// <summary>What is known about the wishes of the coming days.</summary>
    private sealed record DayWish(int? SubscriptionId, DateOnly Day, WishState State, GroupState? Group, DateTimeOffset? AnswerUntil, string Product);

    private static Task<List<DayWish>> DayWishes(View v) => v.Db.Wishes.Where(w => w.HouseholdId == v.Home!.Id && w.Day >= v.Today && w.State != WishState.Ended && w.State != WishState.Received).OrderBy(w => w.Id)
        .Select(w => new DayWish(w.SubscriptionId, w.Day!.Value, w.State, w.Group!.State, w.Group.AnswerUntil, w.Product!.Name)).ToListAsync();

    private static bool IsSkipped(Subscription s, DateOnly day) => s.Days.Any(d => d.Day == day && d.SkippedAt is not null);

    /// <summary>Days of the subscription that are still coming: with wishes, or still open for a change.</summary>
    private static IEnumerable<DateOnly> Days(View v, Subscription s, List<DayWish> wishes) =>
        wishes.Where(w => w.SubscriptionId == s.Id).Select(w => w.Day)
            .Concat(s.Days.Where(d => d.SkippedAt is not null && d.Day >= v.Today && s.State == SubscriptionState.Active).Select(d => d.Day))
            .Concat(SubscriptionFlow.NextDays(s, v.Home!.Area, v.Now).Take(3)).Distinct().Order().Take(3);

    private static DateOnly? NextDay(View v, Subscription s) =>
        SubscriptionFlow.NextDays(s, v.Home!.Area, v.Now).Take(52).Where(d => !IsSkipped(s, d)).Select(d => (DateOnly?)d).FirstOrDefault();

    private static C.SubscriptionCard Card(View v, Subscription s, List<DayWish> wishes)
    {
        var mine = wishes.Where(w => w.SubscriptionId == s.Id).ToList();
        var asked = mine.Where(w => w is { State: WishState.Asked, Group: GroupState.Answering } && w.AnswerUntil > v.Now).ToList();
        var next = NextDay(v, s);
        var onTheWay = mine.Where(w => w.State is WishState.Asked or WishState.Yes or WishState.Ordered).Select(w => (DateOnly?)w.Day).Min();
        var day = onTheWay < next || next is null ? onTheWay ?? next : next;
        var nextText = day is null ? "" : next is { } n && day == n ? $"Next delivery {Texts.Day(n)}. Change it until {Texts.Time(SubscriptionFlow.Closes(n))}." : $"Next delivery {Texts.Day(day.Value)}.";
        C.Status status = s.State switch
        {
            SubscriptionState.Cancelled => new(Tone.Neutral, $"Cancelled on {Texts.Day(Calendar.DayOf(s.EndedAt!.Value))}. It makes no more wishes."),
            SubscriptionState.Paused => new(Tone.Warn, s.PausedUntil is { } until ? $"Paused until {Texts.Day(until)}. {nextText}".TrimEnd() : "Paused. Nothing comes until you resume it."),
            _ when asked.Count > 0 => new(Tone.Warn, $"Delivery {Texts.Day(asked[0].Day)}: {(asked.Count == 1 ? "1 price needs" : $"{asked.Count} prices need")} your answer by {Texts.Time(asked.Min(a => a.AnswerUntil)!.Value)}."),
            _ => new(Tone.Neutral, nextText),
        };
        return new C.SubscriptionCard(s.Id, s.Name, s.Rhythm, s.State, s.PausedUntil, s.Items.Count, next, next is { } d ? SubscriptionFlow.Closes(d) : null, status);
    }

    public static async Task<List<C.SubscriptionCard>> List(View v)
    {
        var wishes = await DayWishes(v);
        return [.. (await Full(v).ToListAsync()).OrderBy(s => s.State == SubscriptionState.Cancelled).ThenByDescending(s => s.State == SubscriptionState.Cancelled ? s.EndedAt : null).ThenBy(s => s.Id).Select(s => Card(v, s, wishes))];
    }

    public static async Task<C.SubscriptionPage> Page(View v, int id, string? effect = null)
    {
        var s = await Full(v).SingleOrDefaultAsync(x => x.Id == id) ?? throw DomainException.NotFound();
        var dayWishes = await DayWishes(v);
        var card = Card(v, s, dayWishes);
        var shop = await Map.RecentShopPrices(v, [.. s.Items.Select(i => i.ProductId)]);
        var items = s.Items.OrderBy(i => i.Product.Category).ThenBy(i => i.Product.Name).Select(i => new C.SubscriptionLine(Map.Product(v, i.Product), i.Amount, i.MaxPrice, i.AutoBuy, i.LimitFrom, shop.GetValueOrDefault(i.ProductId))).ToList();
        var days = Days(v, s, dayWishes).ToList();
        var wishes = (await WishViews.Load(v, v.Db.Wishes.Where(w => w.SubscriptionId == id && days.Contains(w.Day!.Value)).OrderBy(w => w.Product!.Name).ThenBy(w => w.Id))).ToLookup(w => w.Group?.Day);
        // The day of a wish, also when its group was moved after the order.
        var dayOf = await v.Db.Wishes.Where(w => w.SubscriptionId == id && days.Contains(w.Day!.Value)).ToDictionaryAsync(w => w.Id, w => w.Day!.Value);
        var all = wishes.SelectMany(w => w).ToList();
        return new C.SubscriptionPage(card.Id, card.Name, card.Rhythm, card.State, card.PausedUntil, card.Products, card.NextDay, card.ChangeBy, card.Status, s.IsOwnList,
            s.Items.Sum(i => shop.TryGetValue(i.ProductId, out var price) ? Money.Line(price.Price, i.Amount) : 0), items, [.. days.Select(day =>
            {
                var skipped = IsSkipped(s, day);
                // Wishes that were made again after a skip or a pause are there twice: the last one is the one that counts.
                var mine = all.Where(w => dayOf[w.Id] == day).GroupBy(w => w.Product!.Id).Select(same => same.MaxBy(w => w.Id)!).ToList();
                var open = dayWishes.Where(w => w.SubscriptionId == id && w.Day == day).ToList();
                var answering = open.Where(w => w.Group == GroupState.Answering).Max(w => w.AnswerUntil);
                var closes = SubscriptionFlow.Closes(day);
                return new C.SubscriptionDay(day, closes, skipped ? null : v.Now < closes ? closes.AddHours(24) : answering, skipped,
                    SubscriptionFlow.CanSkip(s, v.Home!.Area, day, open.Any(w => SubscriptionFlow.NotOrdered.Contains(w.State)), v.Now), SubscriptionFlow.CanUnskip(s, day, v.Now), mine,
                    skipped ? [] : [.. s.Items.Where(i => mine.All(w => w.Product!.Id != i.ProductId) && !i.Product.Active)
                        .Select(i => $"{i.Product.Name}: we do not offer this any more")]);
            })], effect);
    }

    public static Dictionary<Rhythm, DateOnly> FirstDays(View v) => Enum.GetValues<Rhythm>().ToDictionary(r => r, r => SubscriptionFlow.NextDays(r, v.Home!.Area, v.Now).First());

    // ---- What a change does, in words (M-7.8) ----

    /// <summary>After the step was done, also when it is only a preview.</summary>
    public static async Task<C.Effect> Effect(View v, int id, C.EffectAction action, DateOnly? day)
    {
        var all = await Full(v).OrderBy(s => s.Id).ToListAsync();
        var s = all.Single(x => x.Id == id);
        var wishes = await DayWishes(v);
        var mine = wishes.Where(w => w.SubscriptionId == id && (day is null || w.Day == day)).ToList();
        List<string> stays = [.. mine.Where(w => w.State == WishState.Ordered).Select(w => $"{w.Product} is ordered for {Texts.Day(w.Day)}")];
        if (action == C.EffectAction.Change)
            stays.AddRange(mine.Where(w => SubscriptionFlow.NotOrdered.Contains(w.State) && v.Now >= SubscriptionFlow.Closes(w.Day))
                .Select(w => $"{w.Product} for {Texts.Day(w.Day)} is not changed any more.{(w is { Group: GroupState.Answering } ? $" You can say no until {Texts.Time(w.AnswerUntil!.Value)}." : "")}"));
        var still = day is { } that ? Still(v, all, wishes, that, id) : [];
        var next = NextDay(v, s);
        var nextText = next is { } n ? $" Next {s.Name}: {Texts.Day(n)}." : "";
        var text = action switch
        {
            C.EffectAction.Skip => $"{s.Name} is skipped on {Texts.Day(day!.Value)}. {(still.Count == 0 && stays.Count == 0 ? $"No delivery on {Texts.Day(day.Value)}." : still.Count > 0 ? $"Still coming that day: {Texts.List(still)}." : "")}".TrimEnd() + nextText,
            C.EffectAction.Pause => $"{s.Name} is paused{(s.PausedUntil is { } until ? $" until {Texts.Day(until)}" : "")}. Its wishes that are not ordered have ended.{(next is null ? " Nothing comes from it until you resume it." : nextText)}",
            C.EffectAction.Cancel => $"{s.Name} is cancelled. It makes no more wishes, and those that are not ordered have ended.",
            _ => $"{s.Name} has {Texts.Products(s.Items.Count)} now.{nextText}{(next is { } d ? $" You can change it until {Texts.Time(SubscriptionFlow.Closes(d))}." : "")}",
        };
        var canSkipDay = action == C.EffectAction.Skip && (wishes.Any(w => w.Day == day && w.SubscriptionId is null && SubscriptionFlow.NotOrdered.Contains(w.State))
            || all.Any(o => o.Id != id && SubscriptionFlow.CanSkip(o, v.Home!.Area, day!.Value, wishes.Any(w => w.SubscriptionId == o.Id && w.Day == day && SubscriptionFlow.NotOrdered.Contains(w.State)), v.Now)));
        return new C.Effect(text, stays, still, canSkipDay);
    }

    /// <summary>What else the household gets on a day.</summary>
    private static List<string> Still(View v, List<Subscription> all, List<DayWish> wishes, DateOnly day, int? without) =>
    [
        .. all.Where(s => s.Id != without && !IsSkipped(s, day) && (wishes.Any(w => w.SubscriptionId == s.Id && w.Day == day && w.State != WishState.No)
            || (s.State == SubscriptionState.Active && s.Days.All(d => d.Day != day || d.WishesMadeAt is null) && v.Now < SubscriptionFlow.Closes(day) && SubscriptionFlow.HasDay(s.Rhythm, v.Home!.Area, day)))).Select(s => s.Name),
        .. wishes.Where(w => w.SubscriptionId is null && w.Day == day && w.State != WishState.No).Select(w => w.Product),
    ];

    public static async Task<string> DayText(View v, DateOnly day, bool skipped)
    {
        var wishes = await DayWishes(v);
        if (!skipped)
            return $"Your subscriptions come again on {Texts.Day(day)}. You can change them until {Texts.Time(SubscriptionFlow.Closes(day))}.";
        var ordered = wishes.Where(w => w.Day == day && w.State == WishState.Ordered).Select(w => w.Product).ToList();
        return ordered.Count == 0 ? $"No delivery on {Texts.Day(day)}." : $"Everything that is not ordered is skipped on {Texts.Day(day)}. Already ordered and still coming: {Texts.List(ordered)}.";
    }

    // ---- Baskets (M-7.3) ----

    public static async Task<List<C.Basket>> Baskets(View v, int? id = null)
    {
        var home = v.Home!;
        var baskets = await v.Db.Baskets.AsNoTracking().Include(b => b.Items).ThenInclude(i => i.Product).Where(b => id == null || b.Id == id).OrderBy(b => b.Sort).ToListAsync();
        List<int> products = [.. baskets.SelectMany(b => b.Items).Select(i => i.ProductId).Distinct()];
        var shop = await Map.RecentShopPrices(v, products);
        var existing = (await WishViews.Existing(v, products)).Where(e => e.SubscriptionId is not null).ToList();
        return [.. baskets.Select(b =>
        {
            var lines = b.Items.Where(i => i.Product.Active).OrderBy(i => i.Id).Select(i => new C.BasketLine(Map.Product(v, i.Product),
                Math.Min(i.Product.MostFor(home.Kind, v.Rules), i.PerPerson ? Money.RoundUpTo(i.Amount * home.People, i.Product.Smallest) : i.Amount), shop.GetValueOrDefault(i.ProductId),
                shop.GetValueOrDefault(i.ProductId)?.Price)).ToList();
            return new C.Basket(b.Id, b.Name, b.Rhythm, IsSuggested(b.SuggestFor, home), b.Items.Any(i => i.PerPerson) ? $"for {(home.People == 1 ? "1 person" : $"{home.People} people")}" : "for your home", lines,
                lines.Sum(l => l.ShopPrice is { } price ? Money.Line(price.Price, l.Amount) : 0), lines.Count(l => l.ShopPrice is null), [.. existing.Where(e => lines.Any(l => l.Product.Id == e.ProductId))]);
        })];
    }

    private static bool IsSuggested(BasketFor who, Household home) => who switch
    {
        BasketFor.Everyone => true,
        BasketFor.Baby => home.HasBaby,
        BasketFor.Pets => home.HasPets,
        BasketFor.Cleaning => home.SaveOn.Contains(Categories.Cleaning),
        BasketFor.DairyBreakfast => home.SaveOn.Contains(Categories.DairyBreakfast),
        _ => home.SaveOn.Contains(Categories.FreshProduce),
    };
}
