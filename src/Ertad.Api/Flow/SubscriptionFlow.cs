using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using Household = Ertad.Data.Household;
using Product = Ertad.Data.Product;
using SubscriptionDay = Ertad.Data.SubscriptionDay;
using Wish = Ertad.Data.Wish;

namespace Ertad.Flow;

/// <summary>Subscriptions and the wishes they make (TECHNICAL.md 7.5).</summary>
public static class SubscriptionFlow
{
    /// <summary>States of a wish that a skip, a pause and a cancel take back.</summary>
    public static readonly WishState[] NotOrdered = [WishState.InGroup, WishState.Asked, WishState.Yes, WishState.No];
    private static readonly SubscriptionState[] Alive = [SubscriptionState.Active, SubscriptionState.Paused];

    /// <summary>8.1 NextTime (M-6, decision 8a): the subscription item of a wish paid by hand or not bought buys automatically next time, up to this round's price.
    /// Changes only the item, so only later wishes.</summary>
    public static async Task NextTime(Work work, Wish wish)
    {
        if (wish.Subscription is null || wish.Group?.Price is not { } price || wish.State is not (WishState.Yes or WishState.No))
            throw DomainException.NotNow("This is not a subscription item with a price now.");
        if (wish.Household.CardRef is null)
            throw new DomainException(ErrorCode.NoSavedCard, "Buying automatically needs a saved test card. Save one first.");
        var item = wish.Subscription.Items.SingleOrDefault(i => i.ProductId == wish.ProductId)
            ?? throw DomainException.NotNow("This item is no longer in the subscription.");
        if (item.AutoBuy && item.MaxPrice >= price)
            return; // already automatic at or above this price
        (item.MaxPrice, item.AutoBuy, item.LimitFrom) = (price, true, LimitFrom.LastPrice);
        work.History($"{wish.Product!.Name}: next time buy automatically up to {Texts.Money(price)}", household: wish.HouseholdId);
        await work.Save();
    }

    // ---- Days ----

    /// <summary>C of a subscription day. Subscription days use the normal closing day of the rules in code.</summary>
    public static DateTimeOffset Closes(DateOnly day) => Calendar.ClosesAt(day, false, Rules.Default);


    public static bool HasDay(Rhythm rhythm, Data.Area area, DateOnly day) =>
        Calendar.IsDeliveryDay(area.FirstDeliveryDay, day) && Calendar.Fits(rhythm, Calendar.DayNumber(area.FirstDeliveryDay, day));

    /// <summary>The delivery days of a rhythm that can still be changed.</summary>
    public static IEnumerable<DateOnly> NextDays(Rhythm rhythm, Data.Area area, DateTimeOffset now) =>
        Calendar.DeliveryDays(area.FirstDeliveryDay, Calendar.DayOf(now)).Where(d => HasDay(rhythm, area, d) && now < Closes(d));

    /// <summary>The next days on which a subscription brings something. None while it is paused without an end or cancelled.</summary>
    public static IEnumerable<DateOnly> NextDays(Subscription subscription, Data.Area area, DateTimeOffset now)
    {
        if (subscription.State == SubscriptionState.Cancelled || subscription is { State: SubscriptionState.Paused, PausedUntil: null })
            return [];
        var from = subscription is { State: SubscriptionState.Paused, PausedUntil: { } until } && Calendar.StartOf(until) > now ? Calendar.StartOf(until) : now;
        return NextDays(subscription.Rhythm, area, from);
    }

    private static SubscriptionDay DayRow(Subscription subscription, DateOnly day)
    {
        var row = subscription.Days.SingleOrDefault(d => d.Day == day);
        if (row is null)
            subscription.Days.Add(row = new SubscriptionDay { SubscriptionId = subscription.Id, Day = day });
        return row;
    }

    // ---- Making wishes ----

    /// <summary>The day whose wishes are made now: between D - 13 and its closing. At most one for each rhythm.</summary>
    public static IEnumerable<DateOnly> OpenDays(Rhythm rhythm, DateOnly firstDeliveryDay, DateTimeOffset now) =>
        Calendar.DeliveryDays(firstDeliveryDay, Calendar.DayOf(now)).Where(d => now < Closes(d)).TakeWhile(d => Calendar.MakeWishesAt(d, false, Rules.Default) <= now)
            .Where(d => Calendar.Fits(rhythm, Calendar.DayNumber(firstDeliveryDay, d)));

    private static List<DateOnly> OpenDays(Subscription subscription, DateTimeOffset now) => [.. OpenDays(subscription.Rhythm, subscription.Household.Area.FirstDeliveryDay, now)];

    public static async Task MakeWishes(Work work, Subscription subscription)
    {
        foreach (var day in OpenDays(subscription, work.Now))
            await MakeWishes(work, subscription, day);
    }

    /// <param name="only">Only these products, also when the wishes of the day were made already.</param>
    private static async Task MakeWishes(Work work, Subscription subscription, DateOnly day, IReadOnlyCollection<int>? only = null)
    {
        var household = subscription.Household;
        var row = subscription.Days.SingleOrDefault(d => d.Day == day);
        if (subscription.State != SubscriptionState.Active || household.ClosedAt is not null || row?.SkippedAt is not null
            || !HasDay(subscription.Rhythm, household.Area, day) || work.Now < Calendar.MakeWishesAt(day, false, Rules.Default) || work.Now >= Closes(day))
            return;
        if (row?.WishesMadeAt is null)
            only = null; // nothing was made for this day yet
        else if (only is null)
            return;

        var have = await work.Db.Wishes.Where(w => w.SubscriptionId == subscription.Id && w.Day == day && w.State != WishState.Ended).Select(w => w.ProductId).ToListAsync();
        foreach (var item in subscription.Items.Where(i => only is null || only.Contains(i.ProductId)).OrderBy(i => i.Id)) // in a fixed order: the wishes, their new groups and so the orders get ids in it
        {
            var place = ServiceFlow.PlaceKey(item.Product, household);
            if (have.Contains(item.ProductId) || !item.Product.Active || item.Product.GroupsBy != GroupsBy.Area && place is null) // a service needs the building or street (8.11)
                continue;
            if (await Placement.SeasonOf(work.Db, item.Product) is { } season && !Calendar.InSeason(season, day))
                continue; // 8.12: a seasonal item only for days inside its event, without a notice
            var wish = WishFlow.New(work, household, item.Product, item.Amount, item.MaxPrice, item.AutoBuy);
            (wish.Subscription, wish.SubscriptionId, wish.LimitFrom) = (subscription, subscription.Id, item.LimitFrom); // copied without a check (M-3.9)
            work.Db.Add(wish);
            Placement.Put(work, wish, await Placement.OpenGroup(work, item.Product, household.Area, day, place));
        }
        DayRow(subscription, day).WishesMadeAt ??= work.Now;
        await work.Save();
    }

    /// <summary>The days that are not closed are made again: after a start, a resume, a skip that was undone, the end of a block, a change of area.</summary>
    public static async Task MakeAgain(Work work, Subscription subscription)
    {
        foreach (var day in subscription.Days.Where(d => work.Now < Closes(d.Day)))
            day.WishesMadeAt = null;
        await work.Save();
        await MakeWishes(work, subscription);
    }

    // ---- By the member ----

    public static async Task<Subscription> Create(Work work, Household household, string name, int? basketId, Rhythm rhythm, bool isOwnList, List<ItemInput> items)
    {
        var products = await CheckItems(work, household, items, null);
        Validation.Run(v =>
        {
            v.Text(name, "name");
            v.Check(items.Count > 0, "items", "Take at least one product.");
        });
        if (basketId is not null && !await work.Db.Baskets.AnyAsync(b => b.Id == basketId))
            throw DomainException.NotFound();
        var subscription = new Subscription
        {
            Household = household, HouseholdId = household.Id, Name = name.Trim(), Rhythm = rhythm, BasketId = basketId, IsOwnList = isOwnList, State = SubscriptionState.Active, AddedByPayerId = work.ActingPayer,
            Items = [.. items.Select(i => new Data.SubscriptionItem
            {
                Product = products[i.ProductId], ProductId = i.ProductId, Amount = i.Amount, MaxPrice = i.MaxPrice, AutoBuy = i.AutoBuy, LimitFrom = i.LimitFrom,
            })],
        };
        work.Db.Add(subscription);
        work.History($"started \"{subscription.Name}\", {Texts.RhythmName(rhythm)}", household: household.Id);
        await work.Save();
        await MakeWishes(work, subscription);
        return subscription;
    }

    /// <summary>Checks products, amounts and prices, and that no product is in another subscription (M-7.6).</summary>
    private static async Task<Dictionary<int, Product>> CheckItems(Work work, Household household, List<ItemInput> items, Subscription? own)
    {
        var ids = items.Select(i => i.ProductId).ToList();
        var products = await work.Db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        var categories = await work.CategoryRows();
        Validation.Run(v =>
        {
            for (var n = 0; n < items.Count; n++)
            {
                var (item, path) = (items[n], $"items[{n}].");
                var known = own?.Items.SingleOrDefault(i => i.ProductId == item.ProductId);
                if (!v.Check(products.TryGetValue(item.ProductId, out var product) && (product.Active || known is not null), path + "productId", "We do not offer this product."))
                    continue;
                v.Check(ids.Take(n).All(id => id != item.ProductId), path + "productId", "This product is there twice.");
                v.Repeats(product!, categories, path + "productId");
                if (item.Amount != known?.Amount) // the steps of the product can have changed since
                    v.AmountOf(product!, item.Amount, path + "amount", product!.MostFor(household.Kind, work.Rules));
                v.HighestPrice(item.MaxPrice, item.AutoBuy, path);
            }
        });
        foreach (var product in products.Values)
            ServiceFlow.NeedPlace(product, household); // 8.11: a service needs the household's building or street
        for (var n = 0; n < items.Count; n++)
        {
            var known = own?.Items.SingleOrDefault(i => i.ProductId == items[n].ProductId);
            items[n] = items[n] with
            {
                LimitFrom = await WishFlow.CheckLimitFrom(work, items[n].ProductId, known?.LimitFrom ?? LimitFrom.Typed, known?.MaxPrice, items[n].MaxPrice, items[n].LimitFrom, items[n].AutoBuy, $"items[{n}]."),
            };
        }
        var ownId = own?.Id ?? 0;
        var other = await work.Db.Subscriptions.Where(s => s.HouseholdId == household.Id && s.Id != ownId && Alive.Contains(s.State))
            .SelectMany(s => s.Items, (s, i) => new { s.Id, s.Name, i.ProductId, i.Amount }).Where(i => ids.Contains(i.ProductId)).OrderBy(i => i.Id).FirstOrDefaultAsync();
        if (other is not null)
        {
            var product = products[other.ProductId];
            throw new DomainException(ErrorCode.InSubscription, $"{product.Name} is already in \"{other.Name}\": {Texts.Amount(other.Amount, product.Unit)}. You can change it there.")
            {
                Wish = new ExistingWish(product.Id, product.Name, other.Amount, product.Unit, null, null, other.Id, other.Name),
            };
        }
        return products;
    }

    /// <summary>Things that repeat, from "I want": into the household's own list for that rhythm (M-3.6).</summary>
    public static async Task<Subscription> AddToOwnList(Work work, Household household, Rhythm rhythm, List<ItemInput> items)
    {
        var id = await work.Db.Subscriptions.Where(s => s.HouseholdId == household.Id && s.Rhythm == rhythm && s.IsOwnList && Alive.Contains(s.State)).Select(s => (int?)s.Id).SingleOrDefaultAsync();
        if (id is null)
            return await Create(work, household, Texts.OwnListName(rhythm), null, rhythm, true, items);
        var list = (await work.FindSubscription(id.Value))!;
        if (list.Items.FirstOrDefault(i => items.Any(n => n.ProductId == i.ProductId)) is { } there)
            throw new DomainException(ErrorCode.InSubscription, $"{there.Product.Name} is already in \"{list.Name}\": {Texts.Amount(there.Amount, there.Product.Unit)}. You can change it there.")
            {
                Wish = new ExistingWish(there.ProductId, there.Product.Name, there.Amount, there.Product.Unit, null, null, list.Id, list.Name),
            };
        await ChangeItems(work, list, list.Name, [.. list.Items.OrderBy(i => i.Id).Select(i => new ItemInput(i.ProductId, i.Amount, i.MaxPrice, i.AutoBuy, i.LimitFrom)), .. items]);
        return list;
    }

    public static async Task ChangeItems(Work work, Subscription subscription, string name, List<ItemInput> items)
    {
        if (subscription.State == SubscriptionState.Cancelled)
            throw DomainException.NotNow("This subscription is cancelled. You can start it again.");
        var products = await CheckItems(work, subscription.Household, items, subscription);
        Validation.Run(v =>
        {
            v.Text(name, "name");
            v.Check(items.Count > 0, "items", "Take at least one product, or cancel the subscription.");
        });
        var wishes = await Wishes(work, subscription, null);
        bool CanChange(Wish wish) => wish.State == WishState.InGroup && wish.Group!.State is GroupState.Open or GroupState.Auction && work.Now < wish.Group.JoinUntil;

        var removed = subscription.Items.Where(i => items.All(n => n.ProductId != i.ProductId)).ToList();
        foreach (var item in removed)
        {
            subscription.Items.Remove(item);
            work.Db.Remove(item);
            foreach (var wish in wishes.Where(w => w.ProductId == item.ProductId && CanChange(w)))
                await WishFlow.End(work, wish, WishEnd.Cancelled, $"You took it out of \"{subscription.Name}\".");
        }
        var added = new List<int>();
        foreach (var input in items)
        {
            var item = subscription.Items.SingleOrDefault(i => i.ProductId == input.ProductId);
            if (item is null)
            {
                subscription.Items.Add(new Data.SubscriptionItem
                {
                    Product = products[input.ProductId], ProductId = input.ProductId, Amount = input.Amount, MaxPrice = input.MaxPrice, AutoBuy = input.AutoBuy,
                    LimitFrom = input.LimitFrom,
                });
                added.Add(input.ProductId);
                continue;
            }
            // Only what was changed here goes to the wishes, so that "only this time" stays.
            foreach (var wish in wishes.Where(w => w.ProductId == input.ProductId))
            {
                if (item.Amount != input.Amount && CanChange(wish))
                    wish.Amount = input.Amount;
                if (item.MaxPrice != input.MaxPrice || item.AutoBuy != input.AutoBuy || item.LimitFrom != input.LimitFrom)
                    (wish.MaxPrice, wish.AutoBuy, wish.LimitFrom) = (input.MaxPrice, input.AutoBuy, input.LimitFrom);
            }
            (item.Amount, item.MaxPrice, item.AutoBuy, item.LimitFrom) = (input.Amount, input.MaxPrice, input.AutoBuy, input.LimitFrom);
        }
        subscription.Name = name.Trim();
        work.History($"changed \"{subscription.Name}\"", household: subscription.HouseholdId);
        await work.Save();
        if (added.Count > 0)
            foreach (var day in OpenDays(subscription, work.Now))
                await MakeWishes(work, subscription, day, added);
    }

    /// <summary>The wishes of a subscription that are not ordered, for one day or all; a bound business row (P-10) stays and is bought.</summary>
    public static Task<List<Wish>> Wishes(Work work, Subscription subscription, DateOnly? day) =>
        work.Db.Wishes.Include(w => w.Group).Include(w => w.Product).Where(w => w.SubscriptionId == subscription.Id && (day == null || w.Day == day) && NotOrdered.Contains(w.State) && !w.Bound)
            .OrderBy(w => w.Id).ToListAsync();

    /// <summary>Ends wishes; held money is let go.</summary>
    public static async Task EndWishes(Work work, List<Wish> wishes, WishEnd reason, string? text = null)
    {
        foreach (var wish in wishes)
        {
            work.History($"took back {wish.Product!.Name}", group: wish.GroupId, household: wish.HouseholdId);
            await WishFlow.End(work, wish, reason, text);
        }
    }

    /// <summary>Until the closing also without wishes, afterwards as long as a wish of this day is not ordered.</summary>
    public static bool CanSkip(Subscription subscription, Data.Area area, DateOnly day, bool hasOpenWish, DateTimeOffset now) =>
        subscription.State == SubscriptionState.Active && HasDay(subscription.Rhythm, area, day) && subscription.Days.All(d => d.Day != day || d.SkippedAt is null)
        && (now < Closes(day) || hasOpenWish);

    public static bool CanUnskip(Subscription subscription, DateOnly day, DateTimeOffset now) =>
        subscription.State != SubscriptionState.Cancelled && now < Closes(day) && subscription.Days.Any(d => d.Day == day && d.SkippedAt is not null);

    public static async Task Skip(Work work, Subscription subscription, DateOnly day)
    {
        var wishes = await Wishes(work, subscription, day);
        if (!CanSkip(subscription, subscription.Household.Area, day, wishes.Count > 0, work.Now))
            throw DomainException.NotNow($"{Texts.Day(day)} cannot be skipped in \"{subscription.Name}\" any more.");
        DayRow(subscription, day).SkippedAt = work.Now;
        work.History($"skipped {Texts.Day(day)} in \"{subscription.Name}\"", household: subscription.HouseholdId);
        await EndWishes(work, wishes, WishEnd.Skipped);
        await work.Save();
    }

    public static async Task Unskip(Work work, Subscription subscription, DateOnly day)
    {
        if (!CanUnskip(subscription, day, work.Now))
            throw DomainException.NotNow($"This can be undone until {Texts.Time(Closes(day))}, not later.");
        var row = DayRow(subscription, day);
        (row.SkippedAt, row.WishesMadeAt) = (null, null);
        work.History($"brought back {Texts.Day(day)} in \"{subscription.Name}\"", household: subscription.HouseholdId);
        await work.Save();
        await MakeWishes(work, subscription, day);
    }

    /// <summary>The alive subscriptions of a household, with what the methods here need.</summary>
    public static async Task<List<Subscription>> OfHousehold(Work work, int householdId)
    {
        var result = new List<Subscription>();
        foreach (var id in await work.Db.Subscriptions.Where(s => s.HouseholdId == householdId && Alive.Contains(s.State)).OrderBy(s => s.Id).Select(s => s.Id).ToListAsync())
            result.Add((await work.FindSubscription(id))!);
        return result;
    }

    /// <summary>"Skip everything for this day": all subscriptions, and the one-time wishes that are not ordered.</summary>
    public static async Task SkipDay(Work work, Household household, DateOnly day)
    {
        var skipped = 0;
        foreach (var subscription in await OfHousehold(work, household.Id))
            if (CanSkip(subscription, household.Area, day, (await Wishes(work, subscription, day)).Count > 0, work.Now))
            {
                await Skip(work, subscription, day);
                skipped++;
            }
        var wishes = await work.Db.Wishes.Include(w => w.Group).Include(w => w.Product)
            .Where(w => w.HouseholdId == household.Id && w.SubscriptionId == null && w.Day == day && NotOrdered.Contains(w.State)).ToListAsync();
        if (skipped == 0 && wishes.Count == 0)
            throw DomainException.NotNow($"There is nothing to skip on {Texts.Day(day)}.");
        await EndWishes(work, wishes, WishEnd.Skipped);
        await work.Save();
    }

    public static async Task UnskipDay(Work work, Household household, DateOnly day)
    {
        var subscriptions = (await OfHousehold(work, household.Id)).Where(s => CanUnskip(s, day, work.Now)).ToList();
        if (subscriptions.Count == 0)
            throw DomainException.NotNow($"Nothing is skipped on {Texts.Day(day)} that can be brought back.");
        foreach (var subscription in subscriptions)
            await Unskip(work, subscription, day);
    }

    public static async Task Pause(Work work, Subscription subscription, DateOnly? until)
    {
        if (subscription.State == SubscriptionState.Cancelled)
            throw DomainException.NotNow("This subscription is cancelled.");
        Validation.Run(v => v.Check(until is null || (until > work.Today && until <= work.Today.AddYears(1)), "until", "Choose a day from tomorrow on, within one year."));
        (subscription.State, subscription.PausedUntil) = (SubscriptionState.Paused, until);
        work.History($"paused \"{subscription.Name}\"{(until is { } day ? $" until {Texts.Day(day)}" : "")}", household: subscription.HouseholdId);
        await EndWishes(work, await Wishes(work, subscription, null), WishEnd.Skipped, $"You paused \"{subscription.Name}\".");
        await work.Save();
    }

    public static async Task Resume(Work work, Subscription subscription)
    {
        if (subscription.State != SubscriptionState.Paused)
            throw DomainException.NotNow("This subscription is not paused.");
        (subscription.State, subscription.PausedUntil) = (SubscriptionState.Active, null);
        work.History($"\"{subscription.Name}\" goes on", household: subscription.HouseholdId);
        await MakeAgain(work, subscription);
    }

    public static async Task Cancel(Work work, Subscription subscription, string? text = null)
    {
        if (subscription.State == SubscriptionState.Cancelled)
            throw DomainException.NotNow("This subscription is cancelled already.");
        (subscription.State, subscription.PausedUntil, subscription.EndedAt) = (SubscriptionState.Cancelled, null, work.Now);
        work.History($"cancelled \"{subscription.Name}\"", household: subscription.HouseholdId);
        await EndWishes(work, await Wishes(work, subscription, null), WishEnd.Cancelled, text ?? $"You cancelled \"{subscription.Name}\".");
        await work.Save();
    }

    /// <summary>A new subscription with the same list.</summary>
    public static async Task<Subscription> StartAgain(Work work, Subscription old)
    {
        if (old.State != SubscriptionState.Cancelled)
            throw DomainException.NotNow("This subscription is not cancelled.");
        var items = old.Items.Where(i => i.Product.Active).OrderBy(i => i.Id).Select(i => new ItemInput(i.ProductId, Math.Min(Money.RoundUpTo(i.Amount, i.Product.Smallest), i.Product.MostFor(old.Household.Kind, work.Rules)), i.MaxPrice, i.AutoBuy, LimitFrom.Typed)).ToList();
        return old.IsOwnList ? await AddToOwnList(work, old.Household, old.Rhythm, items) : await Create(work, old.Household, old.Name, old.BasketId, old.Rhythm, false, items);
    }
}
