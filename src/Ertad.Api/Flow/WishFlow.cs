using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using Group = Ertad.Data.Group;
using Household = Ertad.Data.Household;
using Product = Ertad.Data.Product;
using Wish = Ertad.Data.Wish;

namespace Ertad.Flow;

/// <summary>The states of a wish (TECHNICAL.md 8.1, product 7.1).</summary>
public static class WishFlow
{
    public const int TellEndingDays = 7;
    private static readonly WishState[] OneTimeActive = [WishState.Waiting, WishState.InGroup];
    public static readonly WishState[] BeforeOrder = [WishState.InGroup, WishState.Asked, WishState.Yes, WishState.No];

    /// <summary>What a member can do with a wish now. The pages show it and the methods below check it.</summary>
    public static WishCan Can(Wish wish, Group? group, DateTimeOffset now)
    {
        var joinable = group is { State: GroupState.Open or GroupState.Auction } && now < group.JoinUntil;
        var answering = Answering(group, now);
        var change = wish.ProductId is not null && (wish.State == WishState.Waiting || (wish.State == WishState.InGroup && joinable));
        return new WishCan(
            Change: change,
            Limits: change,
            Lower: wish.State is WishState.Asked or WishState.Yes && answering && wish.Amount > wish.Product?.Smallest && !wish.Bound,
            Leave: wish.State == WishState.Waiting || (wish.State == WishState.InGroup && joinable),
            Keep: wish.State is WishState.Waiting or WishState.InGroup && wish.LastsUntil is { } until && now >= until.AddDays(-TellEndingDays),
            Pay: wish.State is WishState.Asked or WishState.No && answering,
            SayNo: wish.State is WishState.Asked or WishState.Yes && answering && !wish.Bound, // P-10: a bound business row stays
            WishAgain: wish.State == WishState.Ended,
            ChangeWindow: wish.State == WishState.Yes && answering && group!.WinningBid?.Windows is { Count: > 1 }, // 8.11: another window of the winner
            NextSeason: wish is { State: WishState.Ended, EndReason: WishEnd.SeasonOver, SubscriptionId: null } && now < wish.EndedAt!.Value.AddDays(NextSeasonDays)); // 8.12
    }

    // ---- Seasons (8.12) ----

    /// <summary>How long "Keep your wish for next year?" can be answered after the season ended a wish.</summary>
    public const int NextSeasonDays = 60;

    /// <summary>A wish without "needed by" lasts wishDays; a seasonal product outside its event: wishDays from the event's next start.</summary>
    public static async Task<DateTimeOffset> LastsUntil(Work work, Product product) =>
        await Placement.SeasonOf(work.Db, product) is { } season && !Calendar.InSeason(season, work.Today)
            ? Calendar.StartOf(Calendar.NextSeasonStart(season, work.Today)).AddDays(work.Rules.WishDays)
            : work.Now.AddDays(work.Rules.WishDays);

    /// <summary>Worker step 11: a waiting wish of a seasonal product whose event ended (the occurrence it waits for) ends; the household is asked "Keep your wish for next year?".</summary>
    public static async Task SeasonOver(Work work, Wish wish)
    {
        if (wish.State != WishState.Waiting || wish.SubscriptionId is not null || wish.Product is not { } product || await Placement.SeasonOf(work.Db, product) is not { } season
            || work.Today <= Calendar.SeasonEndFor(season, Calendar.Day(wish.CreatedAt)))
            return;
        await End(work, wish, WishEnd.SeasonOver, Texts.SeasonOverText);
        work.History($"{product.Name}: the season {season.Name} is over", household: wish.HouseholdId);
        await work.Member(wish.HouseholdId, NotificationKind.SeasonOver, null, $"{product.Name}: the season is over", n => $"{n} seasons are over",
            $"{season.Name} is over and no group took your {Texts.Amount(wish.Amount!.Value, product.Unit)} of {product.Name}. {Texts.SeasonOverText}", "/list");
    }

    /// <summary>"Yes" to "Keep your wish for next year?": a new waiting wish with the same product, amount and limits, from the event's next start.</summary>
    public static async Task<Wish> NextSeason(Work work, Wish ended)
    {
        if (!Can(ended, null, work.Now).NextSeason)
            throw DomainException.NotNow("This wish cannot be kept for next year any more. You can wish for it again.");
        var product = ended.Product!;
        if (!product.Active)
            throw DomainException.NotNow($"We do not offer {product.Name} any more.");
        if (await FindOneTime(work, ended.HouseholdId, product.Id) is { } existing)
            throw AlreadyWanted(ErrorCode.AlreadyWanted, existing, product);
        var household = ended.Household ?? await work.Household(ended.HouseholdId);
        var wish = New(work, household, product, Math.Min(ended.Amount!.Value, await work.MostFor(product, household.Id)), ended.MaxPrice, ended.AutoBuy);
        wish.LimitFrom = ended.LimitFrom;
        wish.LastsUntil = await LastsUntil(work, product);
        work.Db.Add(wish);
        work.History($"keeps {product.Name} for next season", household: household.Id);
        await work.Save();
        await Placement.Place(work, wish);
        return wish;
    }

    // ---- Making ----

    public static async Task<Wish> Add(Work work, Household household, Product product, decimal amount, decimal? maxPrice, bool autoBuy, DateOnly? neededBy,
        LimitFrom limitFrom = LimitFrom.Typed, string path = "")
    {
        if (!product.Active)
            throw DomainException.Invalid("productId", $"We do not offer {product.Name} any more.");
        if (await FindOneTime(work, household.Id, product.Id) is { } existing)
            throw AlreadyWanted(ErrorCode.AlreadyWanted, existing, product);
        ServiceFlow.NeedPlace(product, household); // 8.11: a service needs the building or street first
        var from = await CheckLimitFrom(work, product.Id, LimitFrom.Typed, null, maxPrice, limitFrom, autoBuy, path);
        var wish = New(work, household, product, amount, maxPrice, autoBuy);
        wish.LimitFrom = from;
        wish.NeededBy = neededBy;
        wish.LastsUntil = neededBy is null ? await LastsUntil(work, product) : null;
        work.Db.Add(wish);
        work.History($"wished for {Texts.Amount(amount, product.Unit)} of {product.Name}", household: household.Id);
        await work.Save();
        await Placement.Place(work, wish);
        return wish;
    }

    public static async Task<Wish> AddFreeText(Work work, Household household, string text, string? amount, decimal? maxPrice, DateOnly? neededBy)
    {
        var wish = new Wish
        {
            Household = household, MadeBy = work.Actor.UserId, FreeText = text, FreeAmount = amount, MaxPrice = maxPrice, NeededBy = neededBy,
            LastsUntil = neededBy is null ? work.Now.AddDays(work.Rules.WishDays) : null, State = WishState.Waiting, AddedByPayerId = work.ActingPayer,
        };
        work.Db.Add(wish);
        work.History($"wished for \"{text}\"", household: household.Id);
        await work.Save();
        return wish;
    }

    /// <summary>M-3.9: a highest price "taken from the shop price" must be the product's newest shop price within shopPriceDays, and needs automatic buying.
    /// Checked only when the flag is new or the number changes; the number is then fixed on the wish.</summary>
    public static async Task CheckShopPrice(Work work, int productId, decimal? maxPrice, bool autoBuy, string path = "")
    {
        Validation.Run(v => v.Check(autoBuy, path + "autoBuy", "The shop-price offer is for buying automatically."));
        var shop = await GroupFlow.RecentShopPrice(work, productId);
        if (shop?.Price != maxPrice)
            throw DomainException.Invalid(path + "maxPrice", shop is null
                ? "There is no recent shop price now. Type your highest price."
                : $"The shop price is now {Texts.Money(shop.Price)}. Tick the offer again.");
    }

    /// <summary>8.1: a change that sends the stored number with the stored origin keeps it without a check. shopPrice is checked when new or its number changes;
    /// lastPrice is only set by NextTime, so another number (or no automatic buy) stores typed.</summary>
    public static async Task<LimitFrom> CheckLimitFrom(Work work, int productId, LimitFrom stored, decimal? storedMax, decimal? maxPrice, LimitFrom limitFrom, bool autoBuy, string path = "")
    {
        if (limitFrom == LimitFrom.Typed)
            return LimitFrom.Typed;
        if (stored == limitFrom && storedMax == maxPrice && autoBuy)
            return limitFrom;
        if (limitFrom == LimitFrom.LastPrice)
            return LimitFrom.Typed;
        await CheckShopPrice(work, productId, maxPrice, autoBuy, path);
        return LimitFrom.ShopPrice;
    }

    /// <summary>A new wish that is not saved and not in a group yet.</summary>
    public static Wish New(Work work, Household household, Product product, decimal amount, decimal? maxPrice, bool autoBuy) => new()
    {
        Household = household, HouseholdId = household.Id, MadeBy = work.Actor.UserId, Product = product, ProductId = product.Id, Amount = amount, MaxPrice = maxPrice,
        AutoBuy = autoBuy, State = WishState.Waiting, AddedByPayerId = work.ActingPayer,
    };

    /// <summary>The admin says which product a free text wish means (A-2).</summary>
    public static async Task Match(Work work, Wish wish, Product product, decimal amount)
    {
        if (wish.State != WishState.Waiting || wish.ProductId is not null)
            throw DomainException.NotNow("This wish was answered already.");
        var most = await work.MostFor(product, wish.HouseholdId);
        Validation.Run(v => v.AmountOf(product, amount, "amount", most));
        if (await FindOneTime(work, wish.HouseholdId, product.Id) is { } other)
        {
            await End(work, wish, WishEnd.Cancelled, $"\"{wish.FreeText}\" is {product.Name}, which you want already.");
            await work.Member(wish.HouseholdId, NotificationKind.FreeTextAnswered, null, "We found what you wrote",
                $"\"{wish.FreeText}\" is {product.Name}. You want {Texts.Amount(other.Amount!.Value, product.Unit)} already.", "/list");
            return;
        }
        (wish.Product, wish.ProductId, wish.Amount) = (product, product.Id, amount);
        await work.Save();
        await Placement.Place(work, wish);
        work.History($"matched \"{wish.FreeText}\" to {product.Name}", household: wish.HouseholdId);
        await work.Member(wish.HouseholdId, NotificationKind.FreeTextAnswered, null, "We found what you wrote",
            $"\"{wish.FreeText}\" is now {product.Name}, {Texts.Amount(amount, product.Unit)}{(wish.Day is { } day ? $", in the group for {Texts.Day(day)}" : "")}. You are not bound.", "/list");
    }

    public static async Task CannotGet(Work work, Wish wish, string reason)
    {
        if (wish.State != WishState.Waiting || wish.ProductId is not null)
            throw DomainException.NotNow("This wish was answered already.");
        Validation.Run(v => v.Text(reason, "text", Validation.MaxText));
        await End(work, wish, WishEnd.CannotGet, $"We cannot get this: {reason.Trim()}");
        work.History($"cannot get \"{wish.FreeText}\"", household: wish.HouseholdId);
        await work.Member(wish.HouseholdId, NotificationKind.FreeTextAnswered, null, "We cannot get something you wrote", $"\"{wish.FreeText}\": {reason.Trim()}", "/list");
    }

    /// <summary>A free text wish nobody matched in this many days is answered by itself (fixed in code), so it is no lasting work for the admin.</summary>
    public const int FreeTextDays = 7;
    public const string FreeTextByTimeText = "It is not in our catalogue yet. Please wish for it again later, or choose something from the list.";

    /// <summary>T: a free text wish still Waiting FreeTextDays after it was made → CannotGet with the fixed answer.</summary>
    public static async Task FreeTextByTime(Work work, Wish wish)
    {
        if (wish.State != WishState.Waiting || wish.ProductId is not null || work.Now < wish.CreatedAt.AddDays(FreeTextDays))
            return;
        await CannotGet(work, wish, FreeTextByTimeText);
    }

    // ---- Joining, changing, leaving ----

    /// <summary>Puts the one-time wish of a household in exactly this group (W-2). Open and Auction until E (Y-4).</summary>
    public static async Task<Wish> Join(Work work, Household household, Group group, decimal amount, decimal? maxPrice, bool autoBuy, bool move, LimitFrom limitFrom = LimitFrom.Typed)
    {
        if (group.AreaId != household.AreaId)
            throw new DomainException(ErrorCode.OtherArea, $"This group is in {group.Area.Name}, you are in {household.Area.Name}.");
        if (group.State is not (GroupState.Open or GroupState.Auction) || work.Now >= group.JoinUntil)
            throw new DomainException(ErrorCode.GroupClosed, "Joining has ended for this group. You can wish for the next one.");
        ServiceFlow.NeedPlace(group.Product, household);
        if (group.PlaceKey is not null && ServiceFlow.PlaceKey(group.Product, household) != group.PlaceKey) // 8.11: a service group is one building's or street's
            throw new DomainException(ErrorCode.OtherArea, $"This group is for the households of {await ServiceFlow.PlaceName(work.Db, group) ?? "another building"}. Wish for it and we find the group of your own building or street.");
        Validation.Run(v =>
        {
            v.AmountOf(group.Product, amount, "amount", group.Product.MostFor(household.Kind, work.Rules));
            v.HighestPrice(maxPrice, autoBuy);
        });

        var wish = await FindOneTime(work, household.Id, group.ProductId);
        if (wish?.GroupId == group.Id && wish.State == WishState.InGroup)
            throw AlreadyWanted(ErrorCode.AlreadyWanted, wish, group.Product);
        if (wish?.State == WishState.InGroup && !move)
            throw AlreadyWanted(ErrorCode.InOtherGroup, wish, group.Product);
        var from = await CheckLimitFrom(work, group.ProductId, wish?.LimitFrom ?? LimitFrom.Typed, wish?.MaxPrice, maxPrice, limitFrom, autoBuy);
        if (wish is null)
        {
            wish = New(work, household, group.Product, amount, maxPrice, autoBuy);
            wish.LastsUntil = work.Now.AddDays(work.Rules.WishDays);
            work.Db.Add(wish);
        }
        (wish.Amount, wish.MaxPrice, wish.AutoBuy, wish.LimitFrom) = (amount, maxPrice, autoBuy, from);
        if (wish.NeededBy < group.Day) // the household chose a later day itself
            (wish.NeededBy, wish.LastsUntil) = (null, work.Now.AddDays(work.Rules.WishDays));
        Placement.Put(work, wish, group);
        await work.Save();
        await PriceListFlow.Settle(work, group); // Q changed in a live auction (8.8)
        return wish;
    }

    /// <summary>Amount and limits while Waiting or joinable (also during the auction: they change Q and the lowest price). Asked and Yes: only lower.</summary>
    public static async Task Change(Work work, Wish wish, WishChange input)
    {
        if (wish.Product is not { } product)
            throw DomainException.NotNow("We are still looking for this. You can keep it or cancel it.");
        var group = wish.Group;
        var can = Can(wish, group, work.Now);
        if (!can.Change && !can.Lower)
            throw DomainException.NotNow($"This cannot be changed any more. {Texts.WishStatus(wish, group, null, work.Now).Text}");
        if (!can.Change)
        {
            Validation.Run(v =>
            {
                v.Check(input.MaxPrice == wish.MaxPrice && input.AutoBuy == wish.AutoBuy && input.LimitFrom == wish.LimitFrom, "maxPrice",
                    "The highest price cannot be changed after the auction.");
                v.Check(input.NeededBy == wish.NeededBy, "neededBy", "The date cannot be changed after the auction.");
            });
            if (input.Amount != wish.Amount)
                await Lower(work, wish, input.Amount);
            return;
        }
        var most = await work.MostFor(product, wish.HouseholdId);
        Validation.Run(v =>
        {
            v.HighestPrice(input.MaxPrice, input.AutoBuy);
            if (input.Amount != wish.Amount)
                v.AmountOf(product, input.Amount, "amount", most);
            if (input.NeededBy != wish.NeededBy)
            {
                v.Check(wish.SubscriptionId is null, "neededBy", "The date cannot be changed for a subscription.");
                v.Check(input.NeededBy is null || input.NeededBy >= work.Today, "neededBy", "Choose today or a later day.");
            }
        });
        var fromShop = await CheckLimitFrom(work, product.Id, wish.LimitFrom, wish.MaxPrice, input.MaxPrice, input.LimitFrom, input.AutoBuy);
        if (input.Amount != wish.Amount)
            work.History($"changed {product.Name} from {Texts.Amount(wish.Amount!.Value, product.Unit)} to {Texts.Amount(input.Amount, product.Unit)}", group: wish.GroupId, household: wish.HouseholdId);
        (wish.Amount, wish.MaxPrice, wish.AutoBuy, wish.LimitFrom) = (input.Amount, input.MaxPrice, input.AutoBuy, fromShop);
        if (input.NeededBy != wish.NeededBy)
        {
            wish.NeededBy = input.NeededBy;
            wish.LastsUntil = input.NeededBy is null ? await LastsUntil(work, product) : null;
            if (wish.State == WishState.InGroup && wish.NeededBy < group!.Day)
                ToWaiting(wish);
        }
        await work.Save();
        await Placement.Place(work, wish);
    }

    public static async Task Leave(Work work, Wish wish)
    {
        if (!Can(wish, wish.Group, work.Now).Leave)
            throw DomainException.NotNow($"This cannot be cancelled now. {Texts.WishStatus(wish, wish.Group, null, work.Now).Text}");
        var group = wish.State == WishState.InGroup ? wish.GroupId : null;
        work.History($"{(group is null ? "cancelled" : "left the group of")} {wish.Product?.Name ?? $"\"{wish.FreeText}\""}", group: group, household: wish.HouseholdId);
        await End(work, wish, group is null ? WishEnd.Cancelled : WishEnd.LeftGroup);
    }

    public static async Task Keep(Work work, Wish wish)
    {
        if (!Can(wish, wish.Group, work.Now).Keep)
            throw DomainException.NotNow("This wish does not need more time now.");
        wish.LastsUntil = work.Now.AddDays(work.Rules.WishDays);
        work.History($"keeps {wish.Product?.Name ?? $"\"{wish.FreeText}\""} for {work.Rules.WishDays} more days", household: wish.HouseholdId);
        await work.Save();
    }

    // ---- At the end of the auction and while households answer ----

    /// <summary>InGroup → Yes (with a hold on the saved test card) or Asked (product 7.1).</summary>
    public static async Task AtEnd(Work work, Wish wish, Group group, Bid bid, Supplier supplier)
    {
        var household = wish.Household;
        var price = group.Price!.Value;
        var service = bid.Windows is not null; // 8.11: a visit in one of the bid's windows, at the household's own address
        var ways = await WaysFor(work.Db, bid, household);
        var source = wish.AutoBuy ? await PayerFlow.Source(work, household) : null; // an Active payer link: its card and room (8.9)
        // A household that never gave an address has not chosen the door yet (askDelivery): it chooses when it pays (DESIGN.md 1).
        wish.Way = ways.Count == 1 ? ways[0] : Views.Map.AskDelivery(household) ? null : household.Prefers;
        var reason = !wish.AutoBuy ? null
            : price > wish.MaxPrice ? $"{Texts.Price(price - wish.MaxPrice.Value)} above your highest price"
            : wish.NeededBy < bid.DeliveryDay ? $"The supplier {(service ? "visits from" : "delivers on")} {Texts.Day(bid.DeliveryDay)}, after your date"
            : !service && !ways.Contains(household.Prefers) ? $"Only {(ways[0] == Way.Pickup ? "pickup" : "door delivery")}: please choose"
            : wish.Way is null ? $"{Texts.AddressReason}, or choose pickup"
            : wish.Way == Way.Door && (household.Address is null || household.Phone is null) ? Texts.AddressReason
            : source is null ? (household.CardRef is null ? "No saved test card" : null)
            : source.Card is null || source.Stopped ? $"{source.Name} pays by hand for now"
            : source.Room < Money.Line(price, wish.Amount!.Value) ? $"Over {source.Name}'s monthly limit: pay yourself or ask {source.Name}"
            : null;
        // 8.13: the first three reasons are the winner's (its price, day or way); any other reason of a counted business row is its own.
        var winnersCause = price > wish.MaxPrice || wish.NeededBy < bid.DeliveryDay || !service && !ways.Contains(household.Prefers);
        // 8.11: the first window of the winner with room, in the order the wishes joined; none → No, kept for the next group (S-9.1),
        // also for a row that would be asked: it could not book a visit (version 5.2)
        var window = service ? await ServiceFlow.Pick(work.Db, bid, null) : null;
        if (service && window is null)
        {
            await Full(work, wish, group, bid);
            return;
        }
        if (wish.AutoBuy && reason is null)
        {
            var held = await OrderFlow.Hold(work, wish, group, bid, source?.Card ?? household.CardRef!, wish.Amount!.Value, wish.Way!.Value, source?.Payer.Id, window); // not null: a missing way is a reason above
            if (held)
            {
                wish.State = WishState.Yes;
                wish.WindowIndex = window;
                wish.Bound = wish.CountedAtEnd == true; // P-10: its amount counted for the price
                work.History($"automatic yes for {group.Product.Name} at {Texts.Price(price)}", group: group.Id, household: wish.HouseholdId);
                var total = Money.Line(price, wish.Amount!.Value);
                await work.Member(wish.HouseholdId, NotificationKind.YesForYou, group.Day, $"{group.Product.Name}: {Texts.Money(total)} held",
                    n => $"{n} automatic yeses", Texts.OnPayerCard(service ? Texts.VisitBooked(group, wish, total, bid.Windows![window!.Value]) : Texts.YesForYou(group, wish, total, bid, supplier, work.RulesOf(group)), source?.Name), "/pay");
                await work.Save();
                return;
            }
            reason = "The hold on your card failed";
        }
        wish.State = WishState.Asked;
        wish.AskedReason = reason;
        if (wish.AutoBuy && !winnersCause)
            BusinessFlow.NotBought(work, wish, household);
        await work.Member(wish.HouseholdId, NotificationKind.PayNeeded, group.Day, $"{group.Product.Name}: please pay or say no", n => $"{n} prices to pay",
            Texts.PayNeeded(group, wish.Amount!.Value) + (reason is null ? "" : $" {reason}."), "/pay"); // the reason too, as on the row (version 5.1)
        await work.Save();
    }

    /// <summary>InGroup or Asked → No, kept for the next group: no window of the winner has room (S-9.1, 8.11). The row reads <see cref="ServiceFlow.FullText"/>.</summary>
    public static async Task Full(Work work, Wish wish, Group group, Bid bid)
    {
        (wish.State, wish.KeepWish, wish.AskedReason) = (WishState.No, wish.SubscriptionId is null, ServiceFlow.FullText(bid));
        work.History($"no visit time left for {group.Product.Name}", group: group.Id, household: wish.HouseholdId);
        await work.Member(wish.HouseholdId, NotificationKind.NotOrdered, group.Day, $"{group.Product.Name}: no visit time left", n => $"{n} products not ordered for you",
            $"{group.Product.Name}: {(wish.SubscriptionId is null ? ServiceFlow.FullText(bid) : $"this supplier can visit {bid.Windows!.Sum(w => w.Visits)} homes. It is not bought this time; your subscription goes on.")} Nothing is held.", "/list");
        await work.Save();
    }

    /// <summary>The ways of a bid: door and pickup; a service bid has only its visit windows (8.11).</summary>
    public static List<Way> Ways(Bid bid) => bid.Windows is not null ? [Way.Visit]
        : [.. new[] { bid.HasDoor ? Way.Door : (Way?)null, bid.PickupPointId is null ? null : Way.Pickup }.OfType<Way>()];

    /// <summary>The ways of a bid for a household; with a captain of its building, also "Collect from your building's captain" when the bid delivers to the door (M-13.2).</summary>
    public static List<Way> Ways(Bid bid, bool captain) => captain && bid.HasDoor ? [.. Ways(bid), Way.Captain] : Ways(bid);

    public static async Task<List<Way>> WaysFor(AppDb db, Bid bid, Household household) => Ways(bid, await CaptainFlow.For(db, household) is not null);

    /// <summary>Why a second checkout of a row held nothing (double tap, two tabs): an earlier one holds it already (5.2 tester).</summary>
    public const string AlreadyPaid = "already paid by an earlier payment. Nothing more is held for it.";

    /// <summary>Asked or No → Yes, from the approval of the hosted page (M-6.3). Holds the order again for a wish that said no before.</summary>
    /// <returns>Null, or the sentence why this item was not held.</returns>
    public static async Task<string?> Pay(Work work, Wish wish, CheckoutItem item, string methodRef, int? payerId = null)
    {
        var group = wish.Group!;
        var name = wish.Product!.Name;
        if (wish.State == WishState.Yes)
            return $"{name}: {AlreadyPaid}";
        if (!Can(wish, group, work.Now).Pay)
            return $"{name}: this cannot be paid any more. Nothing is held for it.";
        if (item.Price != group.Price)
            return $"{name}: the price is {Texts.PricePer(group.Price!.Value, group.Product.Unit)} now. Nothing is held for it.";
        if (item.Amount > wish.Amount || item.Amount <= 0 || item.Amount % wish.Product.Smallest != 0)
            return $"{name}: the amount can only be lowered. Nothing is held for it.";
        var bid = group.WinningBid!;
        if (!(await WaysFor(work.Db, bid, wish.Household)).Contains(item.Way))
            return $"{name}: this delivery way is not offered. Nothing is held for it.";
        if (item.Way == Way.Door && (wish.Household.Address is null || wish.Household.Phone is null))
            return $"{name}: add your address and phone for door delivery. Nothing is held for it.";
        int? window = null;
        if (bid.Windows is not null) // 8.11: the window chosen, checked after the lock; none chosen (a payer): the first with room
        {
            try
            {
                window = await ServiceFlow.Pick(work.Db, bid, item.WindowIndex);
            }
            catch (DomainException e)
            {
                return $"{name}: {e.Message} Nothing is held for it.";
            }
            if (window is null)
                return $"{name}: no visit time has room any more. Nothing is held for it.";
        }
        if (!await OrderFlow.Hold(work, wish, group, bid, methodRef, item.Amount, item.Way, payerId, window))
            return $"{name}: the hold on your card failed. Nothing is held for it.";
        (wish.State, wish.Amount, wish.Way, wish.WindowIndex) = (WishState.Yes, item.Amount, item.Way, window); // asked_reason stays: it tells a paid yes from an automatic one
        work.History($"paid for {Texts.Amount(item.Amount, wish.Product.Unit)} of {name}", group: group.Id, household: wish.HouseholdId);
        await work.Save();
        if (window is not null)
            await ServiceFlow.CloseFull(work, group, bid); // S-9.1: this visit took the last room
        return null;
    }

    /// <summary>Asked or Yes → No until the deadline. The hold is let go (R-1).</summary>
    public static async Task SayNo(Work work, Wish wish, bool keepWish)
    {
        if (wish.State == WishState.No && Answering(wish.Group, work.Now))
        {
            wish.KeepWish = keepWish && wish.SubscriptionId is null; // no twice (a second window, a repeated request): nothing more happens
            await work.Save();
            return;
        }
        await RefuseBound(work, wish);
        if (!Can(wish, wish.Group, work.Now).SayNo)
            throw TooLateToAnswer(work, wish);
        if (wish.State == WishState.Yes && await OrderOf(work, wish) is { State: OrderState.Held } order)
            await OrderFlow.Release(work, order);
        wish.State = WishState.No;
        wish.KeepWish = keepWish && wish.SubscriptionId is null;
        work.History($"said no to {wish.Product!.Name}", group: wish.GroupId, household: wish.HouseholdId);
        await work.Save();
    }

    /// <summary>Asked or Yes: the amount only lower (P-10). A Yes lowers its hold at once.</summary>
    public static async Task Lower(Work work, Wish wish, decimal amount)
    {
        await RefuseBound(work, wish);
        if (!Can(wish, wish.Group, work.Now).Lower)
            throw TooLateToAnswer(work, wish);
        var most = await work.MostFor(wish.Product!, wish.HouseholdId);
        Validation.Run(v =>
        {
            v.AmountOf(wish.Product!, amount, "amount", most);
            v.Check(amount < wish.Amount, "amount", "The amount can only be lowered, because the price was won for this quantity.");
        });
        if (wish.State == WishState.Yes && await OrderOf(work, wish) is { State: OrderState.Held } order)
            await OrderFlow.Lower(work, order, amount);
        work.History($"lowered {wish.Product!.Name} to {Texts.Amount(amount, wish.Product.Unit)}", group: wish.GroupId, household: wish.HouseholdId);
        wish.Amount = amount;
        await work.Save();
    }

    /// <summary>The way of a Yes or an asked wish, until the deadline, without a new approval.</summary>
    public static async Task ChooseWay(Work work, Wish wish, Way way)
    {
        var group = wish.Group!;
        if (!(Can(wish, group, work.Now) is { } can && (can.Pay || can.SayNo)))
            throw TooLateToAnswer(work, wish);
        if (!(await WaysFor(work.Db, group.WinningBid!, wish.Household)).Contains(way))
            throw DomainException.Invalid("way", "The supplier does not offer this way.");
        if (way == Way.Door && (wish.Household.Address is null || wish.Household.Phone is null))
            throw DomainException.Invalid("way", "Add your address and phone for door delivery");
        wish.Way = way;
        if (await OrderOf(work, wish) is { State: OrderState.Held } order)
            OrderFlow.SetWay(order, group.WinningBid!, way);
        await work.Save();
    }

    /// <summary>P-10: a bound business row cannot say no or lower its amount.</summary>
    private static async Task RefuseBound(Work work, Wish wish)
    {
        if (wish.Bound && wish.State == WishState.Yes && Answering(wish.Group, work.Now))
            throw DomainException.NotNow(BusinessFlow.BoundText(wish, wish.Group!, (await OrderOf(work, wish))?.Total ?? Money.Line(wish.Group!.Price!.Value, wish.Amount!.Value)));
    }

    /// <summary>After the deadline the answer is final; before it, only this change is not possible (G-5).</summary>
    private static DomainException TooLateToAnswer(Work work, Wish wish) => DomainException.NotNow(Answering(wish.Group, work.Now)
        ? $"This is not possible now. {Texts.WishStatus(wish, wish.Group, null, work.Now).Text}{(wish.State == WishState.No ? " Pay to say yes again." : "")}"
        : $"The answer cannot be changed any more. {Texts.WishStatus(wish, wish.Group, null, work.Now).Text}");

    private static bool Answering(Group? group, DateTimeOffset now) => group is { State: GroupState.Answering } && now < group.AnswerUntil;

    /// <summary>The newest order of the wish in its group.</summary>
    public static Task<Order?> OrderOf(Work work, Wish wish) =>
        work.Db.Orders.Where(o => o.WishId == wish.Id && o.GroupId == wish.GroupId).OrderByDescending(o => o.Id).FirstOrDefaultAsync();

    /// <summary>T at the answer deadline, before orders are placed: Asked → No; No → Waiting (one-time, kept) or Ended.</summary>
    public static async Task FinishAnswers(Work work, Group group)
    {
        foreach (var wish in await work.Wishes(group, WishState.Asked, WishState.No))
        {
            var answered = wish.State == WishState.No;
            var full = answered && group.WinningBid?.Windows is not null && wish.AskedReason == ServiceFlow.FullText(group.WinningBid); // told at E already (S-9.1)
            wish.State = WishState.No;
            if (wish.SubscriptionId is null && wish.KeepWish)
            {
                await ToNextGroup(work, wish, group);
                if (!full)
                    await work.Member(wish.HouseholdId, NotificationKind.NotOrdered, group.Day, $"{group.Product.Name}: not ordered for you", n => $"{n} products not ordered for you",
                        $"{group.Product.Name}: {(answered ? "you said no" : "there was no payment")}. Nothing was taken. Your wish waits for the next group.", "/list");
                continue;
            }
            if (full)
            {
                await End(work, wish, WishEnd.SaidNo, wish.SubscriptionId is null ? ServiceFlow.FullText(group.WinningBid!) : "No visit time was left this time. Your subscription goes on.");
                continue;
            }
            await End(work, wish, answered ? WishEnd.SaidNo : WishEnd.NoAnswer);
            await work.Member(wish.HouseholdId, NotificationKind.NotOrdered, group.Day, $"{group.Product.Name}: not ordered for you", n => $"{n} products not ordered for you",
                $"{group.Product.Name}: {(answered ? "you said no" : "there was no payment")}. Nothing was taken. Your wish ended.", "/list");
        }
    }

    /// <summary>A one-time wish whose order could not be taken: as a no at the deadline.</summary>
    public static async Task TakeFailed(Work work, Wish wish, Group group)
    {
        if (wish.Bound)
            BusinessFlow.NotBought(work, wish, wish.Household); // P-10: a bound amount that could not be taken counts as its own cause
        if (wish.SubscriptionId is null && wish.KeepWish)
            await ToNextGroup(work, wish, group);
        else
            await End(work, wish, WishEnd.SaidNo, "The payment could not be taken. Nothing was taken.");
    }

    public static void SetOrdered(Wish wish)
    {
        if (wish.State == WishState.Yes)
            wish.State = WishState.Ordered;
    }

    public static void SetReceived(Work work, Wish wish)
    {
        if (wish.State != WishState.Ordered)
            return;
        wish.State = WishState.Received;
        wish.EndedAt = work.Now;
    }

    /// <summary>The order was refunded in full (R-2) or not collected.</summary>
    public static async Task OrderEnded(Work work, Wish wish, Group group, WishEnd reason)
    {
        if (wish.State != WishState.Ordered)
            return;
        if (reason == WishEnd.Refunded && wish.SubscriptionId is null)
        {
            await ToNextGroup(work, wish, group);
            return;
        }
        await End(work, wish, reason);
    }

    /// <summary>The group stopped: holds released, one-time wishes look for the next group (never the same day), subscription wishes end (7.2).</summary>
    /// <returns>Told the household (not again for the same reason of no supplier or no price limit).</returns>
    public static async Task GroupStopped(Work work, Wish wish, Group group, StopReason reason)
    {
        if (!BeforeOrder.Contains(wish.State))
            return;
        var order = await OrderOf(work, wish);
        if (order is { State: OrderState.Held })
            await OrderFlow.Release(work, order);
        var money = order is { State: OrderState.Refunded } ? await PayerFlow.OnCard(work, order, "Your payment comes back to your card in full.") : "Nothing was taken."; // below the minimum: taken, then refunded
        var oneTime = wish.SubscriptionId is null;
        var tellOnce = reason is StopReason.NoSupplier or StopReason.NoPriceLimit or StopReason.TooSmall;
        var told = tellOnce && (wish.StopToldFor == reason
            || (!oneTime && await work.Db.Wishes.AnyAsync(w => w.SubscriptionId == wish.SubscriptionId && w.ProductId == wish.ProductId && w.StopToldFor == reason && w.Id != wish.Id)));
        if (tellOnce)
            wish.StopToldFor = reason;
        if (oneTime)
            await ToNextGroup(work, wish, group);
        else
            await End(work, wish, WishEnd.GroupStopped, $"The group stopped. {Texts.Stopped(reason)} You owe nothing.");
        if (!told)
            await work.Member(wish.HouseholdId, NotificationKind.NotOrdered, group.Day, $"{group.Product.Name}: not ordered for you", n => $"{n} products not ordered for you",
                $"{group.Product.Name}: {Texts.Stopped(reason)} {money} {(oneTime ? "Your wish waits for the next group." : "Your wish ended.")}", "/list");
    }

    /// <summary>A one-time wish waits again and looks for a group, never on the day of this one.</summary>
    private static async Task ToNextGroup(Work work, Wish wish, Group group)
    {
        ToWaiting(wish);
        if (wish.NeededBy is null && wish.LastsUntil < work.Now.AddDays(1))
            wish.LastsUntil = work.Now.AddDays(TellEndingDays); // the days passed while the group ran
        await work.Save();
        await Placement.Place(work, wish, group.Day);
    }

    public static void ToWaiting(Wish wish)
    {
        wish.State = WishState.Waiting;
        wish.Group = null;
        wish.GroupId = null;
        wish.JoinedGroupAt = null;
        wish.Day = null;
        wish.AskedReason = null;
        wish.Way = null;
    }

    // ---- Ending ----

    public static async Task End(Work work, Wish wish, WishEnd reason, string? text = null)
    {
        if (wish.State == WishState.Yes && await OrderOf(work, wish) is { State: OrderState.Held } order)
            await OrderFlow.Release(work, order);
        wish.State = WishState.Ended;
        wish.EndReason = reason;
        wish.EndText = text;
        wish.EndedAt = work.Now;
        await work.Save();
    }

    // ---- Shared ----

    /// <summary>The one-time wish of a household for a product that is Waiting or InGroup. There is at most one.</summary>
    public static Task<Wish?> FindOneTime(Work work, int householdId, int productId) =>
        work.Db.Wishes.Include(w => w.Product).Include(w => w.Household).Include(w => w.Group)
            .SingleOrDefaultAsync(w => w.HouseholdId == householdId && w.ProductId == productId && w.SubscriptionId == null && OneTimeActive.Contains(w.State));

    private static DomainException AlreadyWanted(ErrorCode code, Wish wish, Product product) =>
        new(code, $"You already want {Texts.Amount(wish.Amount!.Value, product.Unit)} of {product.Name}{(wish.Day is { } day ? $" for {Texts.Day(day)}" : "")}.")
        {
            Wish = new ExistingWish(product.Id, product.Name, wish.Amount.Value, product.Unit, wish.Id, wish.Day, null, null),
        };
}
