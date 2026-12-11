using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Endpoints;

/// <summary>TECHNICAL.md chapter 14. Everything starts from the household of the signed-in person, so an id of another household is a 404.</summary>
public static class MemberEndpoints
{
    public static void MapMember(this RouteGroupBuilder api)
    {
        var member = api.MapGroup("/member").RequireAuthorization(Access.Member);
        MapHomeAndWishes(member);
        MapPay(member);
        MapSubscriptions(member);
        MapOrders(member);
        MapHousehold(member);
        MapPerson(api.MapGroup("/member").RequireAuthorization(Access.SignedInMember));
        MapNotifications(api.MapGroup("").RequireAuthorization(Access.SignedIn));
    }

    // ---- 13.1, 13.2 ----

    private static void MapHomeAndWishes(RouteGroupBuilder member)
    {
        member.MapGet("/home", (Call call) => call.Read(HouseholdViews.Home));
        member.MapGet("/groups", (Call call, string? category, string? q, Pick<GroupSort>? sort) => call.Read(v => GroupViews.Open(v, category, q, sort?.Value ?? GroupSort.Closing)));
        member.MapPost("/groups/{code}/join", (Call call, string code, JoinGroup input) => call.SaveOwn(async (work, home, look) =>
        {
            var id = await work.Db.Groups.Where(g => g.Code == code).Select(g => (int?)g.Id).SingleOrDefaultAsync() ?? throw DomainException.NotFound();
            var wish = await WishFlow.Join(work, home, await work.Group(id), input.Amount, input.MaxPrice, input.AutoBuy, input.Move, input.LimitFrom);
            var saved = await WishViews.One(await look(), wish.Id);
            return new Saved([new SavedThing(saved.Status.Text, saved, null, null)], NotByEmail);
        }));

        member.MapGet("/wishes", (Call call) => call.Read(WishViews.Lists));
        member.MapPost("/wishes/parse", (Call call, ParseInput input) =>
        {
            Validation.Run(v => v.Text(input.Text, "text", Validation.MaxList));
            return call.Read(v => WishViews.Rows(v, input.Text));
        });
        member.MapGet("/wishes/day", (Call call, int productId, DateOnly? neededBy) => call.Read(v => WishViews.Possible(v, productId, neededBy)));
        member.MapPost("/wishes", (Call call, WishRows input) => call.SaveOwn((work, home, look) => WishList.Save(work, home, look, input.Rows)));
        member.MapPut("/wishes/{id:int}", (Call call, int id, WishChange input) => OnWish(call, id, (work, wish) => WishFlow.Change(work, wish, input)));
        member.MapPost("/wishes/{id:int}/leave", (Call call, int id) => OnWish(call, id, WishFlow.Leave));
        member.MapPost("/wishes/{id:int}/keep", (Call call, int id) => OnWish(call, id, WishFlow.Keep));
        member.MapPost("/wishes/{id:int}/remove", (Call call, int id) => OnWish(call, id, (work, wish) => PayerFlow.Remove(work, wish, null)));
        member.MapPost("/wishes/{id:int}/window", (Call call, int id, WindowIndexInput input) => OnWish(call, id, (work, wish) => ServiceFlow.ChangeWindow(work, wish, input.Index)));
        member.MapPost("/wishes/{id:int}/next-season", (Call call, int id) => call.SaveOwn(async (work, home, look) => // 8.12: the new waiting wish
        {
            var wish = await WishFlow.NextSeason(work, await LoadWish(work, home, id));
            return await WishViews.One(await look(), wish.Id);
        }));
    }

    public const string NotByEmail = "We tell you in the app when something happens. Members get no email.";

    private static Task<IResult> OnWish(Call call, int id, Func<Work, Data.Wish, Task> action) => call.SaveOwn(async (work, home, look) =>
    {
        await action(work, await LoadWish(work, home, id));
        return await WishViews.One(await look(), id);
    });

    private static async Task<Data.Wish> LoadWish(Work work, Data.Household home, int id)
    {
        var wish = await work.Db.Wishes.Include(w => w.Product).Include(w => w.Household).Include(w => w.Subscription!.Items).Include(w => w.Subscription!.Days)
            .SingleOrDefaultAsync(w => w.Id == id && w.HouseholdId == home.Id) ?? throw DomainException.NotFound();
        if (wish.GroupId is { } group)
            wish.Group = await work.Group(group);
        return wish;
    }

    // ---- 14.2 Pay ----

    private static void MapPay(RouteGroupBuilder member)
    {
        member.MapGet("/pay", (Call call, string? checkout) => call.Read(v => PayViews.Page(v, checkout)));
        member.MapPost("/pay", (Call call, PayInput input) => call.SaveOwn(async (work, home, look) =>
        {
            Validation.Run(v => v.Check(input.Items.Count is > 0 and <= Validation.MaxRows && input.Items.DistinctBy(i => i.WishId).Count() == input.Items.Count, "items", "Choose what you pay for, each once."));
            var items = new List<CheckoutItem>();
            var captain = await CaptainFlow.For(work.Db, home) is not null;
            foreach (var (i, line) in input.Items.Index())
            {
                var wish = await LoadWish(work, home, line.WishId);
                var group = wish.Group;
                if (group is null || !WishFlow.Can(wish, group, work.Now).Pay)
                    throw DomainException.NotNow($"{wish.Product?.Name ?? "This"} cannot be paid any more. {Texts.WishStatus(wish, group, null, work.Now).Text}");
                if (line.Price != group.Price)
                    throw new DomainException(ErrorCode.Changed, $"The price of {wish.Product!.Name} is {Texts.PricePer(group.Price!.Value, group.Product.Unit)} now. Please look again.");
                var path = $"items[{i}].";
                Validation.Run(v =>
                {
                    v.AmountOf(wish.Product!, line.Amount, path + "amount", wish.Product!.MostFor(home.Kind, work.Rules));
                    v.Check(line.Amount <= wish.Amount, path + "amount", "The amount can only be lowered, because the price was won for this quantity.");
                    v.Check(WishFlow.Ways(group.WinningBid!, captain).Contains(line.Way), path + "way", "The supplier does not offer this way.");
                    v.Check(line.Way != Way.Door || (home.Address is not null && home.Phone is not null), path + "way", "Add your address and phone for door delivery");
                });
                // 8.11: the window is checked here and again at the approval, after the lock (windowFull)
                var window = group.WinningBid!.Windows is null ? (int?)null : await ServiceFlow.Pick(work.Db, group.WinningBid, line.WindowIndex)
                    ?? throw ServiceFlow.Full(await ServiceFlow.Room(work.Db, group.WinningBid));
                items.Add(new CheckoutItem(wish.Id, line.Price, line.Amount, line.Way, WindowIndex: window));
            }
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "/pay", home.Id, items: items, amount: items.Sum(i => Money.Line(i.Price, i.Amount)));
            checkout.ReturnPath = $"/pay?checkout={checkout.Id}";
            await work.Save();
            return new CheckoutStart(work.Payments.Test.HostedPath(checkout));
        }));
        member.MapPost("/pay/{wishId:int}/no", (Call call, int wishId, KeepWishInput input) => OnPay(call, wishId, (work, wish) => WishFlow.SayNo(work, wish, input.KeepWish)));
        member.MapPost("/pay/{wishId:int}/amount", (Call call, int wishId, AmountInput input) => OnPay(call, wishId, (work, wish) => WishFlow.Lower(work, wish, input.Amount)));
        member.MapPost("/pay/{wishId:int}/way", (Call call, int wishId, WayInput input) => OnPay(call, wishId, (work, wish) => WishFlow.ChooseWay(work, wish, input.Way)));
        member.MapPost("/pay/{wishId:int}/next-time", (Call call, int wishId) => OnPay(call, wishId, SubscriptionFlow.NextTime));
    }

    private static Task<IResult> OnPay(Call call, int id, Func<Work, Data.Wish, Task> action) => call.SaveOwn(async (work, home, look) =>
    {
        var wish = await LoadWish(work, home, id);
        if (wish.Group is null)
            throw DomainException.NotFound();
        await action(work, wish);
        return await PayViews.Page(await look(), null);
    });

    // ---- 14.1 subscriptions ----

    private static void MapSubscriptions(RouteGroupBuilder member)
    {
        member.MapGet("/baskets", (Call call) => call.Read(v => SubscriptionViews.Baskets(v)));
        member.MapGet("/baskets/{id:int}", (Call call, int id) => call.Read(async v => (await SubscriptionViews.Baskets(v, id)).SingleOrDefault() ?? throw DomainException.NotFound()));
        member.MapGet("/subscriptions", (Call call) => call.Read(SubscriptionViews.List));
        member.MapGet("/subscriptions/first-days", (Call call) => call.Read(v => Task.FromResult(SubscriptionViews.FirstDays(v))));
        member.MapGet("/subscriptions/{id:int}", (Call call, int id) => call.Read(v => SubscriptionViews.Page(v, id)));
        member.MapPost("/subscriptions", (Call call, SubscriptionInput input) => call.SaveOwn(async (work, home, look) =>
        {
            var items = input.Buy == BuyChoice.AskMe ? [.. input.Items.Select(i => i with { AutoBuy = false })] : input.Items;
            Validation.Run(v => v.Check(input.Buy == BuyChoice.AskMe || items.Any(i => i.AutoBuy), "buy", "Choose at least one product that we buy automatically, or choose \"ask me\"."));
            var made = await SubscriptionFlow.Create(work, home, input.Name, input.BasketId, input.Rhythm, false, items);
            return await SubscriptionViews.Page(await look(), made.Id);
        }));
        member.MapPut("/subscriptions/{id:int}", (Call call, int id, SubscriptionChange input) =>
            OnSubscription(call, id, (work, s) => SubscriptionFlow.ChangeItems(work, s, input.Name, input.Items), EffectAction.Change));
        member.MapPost("/subscriptions/{id:int}/effect", (Call call, int id, EffectInput input) => call.PreviewOwn(async (work, home, look) =>
        {
            var s = await LoadSubscription(work, home, id);
            switch (input.Action)
            {
                case EffectAction.Skip: await SubscriptionFlow.Skip(work, s, input.Day ?? throw DomainException.Invalid("day", "Choose the day.")); break;
                case EffectAction.Pause: await SubscriptionFlow.Pause(work, s, input.Day); break;
                case EffectAction.Cancel: await SubscriptionFlow.Cancel(work, s); break;
                default: await SubscriptionFlow.ChangeItems(work, s, s.Name, input.Items ?? throw DomainException.Invalid("items", "Choose the products.")); break;
            }
            return await SubscriptionViews.Effect(await look(), id, input.Action, input.Action == EffectAction.Skip ? input.Day : null);
        }));
        member.MapPost("/subscriptions/{id:int}/skip", (Call call, int id, DayInput input) => OnSubscription(call, id, (work, s) => SubscriptionFlow.Skip(work, s, input.Day), EffectAction.Skip, input.Day));
        member.MapPost("/subscriptions/{id:int}/unskip", (Call call, int id, DayInput input) => call.SaveOwn(async (work, home, look) =>
        {
            await SubscriptionFlow.Unskip(work, await LoadSubscription(work, home, id), input.Day);
            return await SubscriptionViews.Page(await look(), id, $"It comes again on {Texts.Day(input.Day)}. You can change it until {Texts.Time(SubscriptionFlow.Closes(input.Day))}.");
        }));
        member.MapPost("/subscriptions/{id:int}/pause", (Call call, int id, PauseInput input) => OnSubscription(call, id, (work, s) => SubscriptionFlow.Pause(work, s, input.Until), EffectAction.Pause));
        member.MapPost("/subscriptions/{id:int}/resume", (Call call, int id) => OnSubscription(call, id, SubscriptionFlow.Resume, null));
        member.MapPost("/subscriptions/{id:int}/cancel", (Call call, int id) => OnSubscription(call, id, (work, s) => SubscriptionFlow.Cancel(work, s), EffectAction.Cancel));
        member.MapPost("/subscriptions/{id:int}/start-again", (Call call, int id) => call.SaveOwn(async (work, home, look) =>
        {
            var made = await SubscriptionFlow.StartAgain(work, await LoadSubscription(work, home, id));
            return await SubscriptionViews.Page(await look(), made.Id);
        }));
        member.MapPost("/days/{day}/skip", (Call call, DateOnly day) => OnDay(call, day, skip: true));
        member.MapPost("/days/{day}/unskip", (Call call, DateOnly day) => OnDay(call, day, skip: false));
    }

    private static async Task<Subscription> LoadSubscription(Work work, Data.Household home, int id) =>
        await work.FindSubscription(id) is { } s && s.HouseholdId == home.Id ? s : throw DomainException.NotFound();

    private static Task<IResult> OnSubscription(Call call, int id, Func<Work, Subscription, Task> action, EffectAction? effect, DateOnly? day = null) => call.SaveOwn(async (work, home, look) =>
    {
        await action(work, await LoadSubscription(work, home, id));
        var v = await look();
        return await SubscriptionViews.Page(v, id, effect is { } kind ? (await SubscriptionViews.Effect(v, id, kind, day)).Text : null);
    });

    private static Task<IResult> OnDay(Call call, DateOnly day, bool skip) => call.SaveOwn(async (work, home, look) =>
    {
        await (skip ? SubscriptionFlow.SkipDay(work, home, day) : SubscriptionFlow.UnskipDay(work, home, day));
        return new TextAnswer(await SubscriptionViews.DayText(await look(), day, skip));
    });

    // ---- 14.3 orders, savings ----

    private static void MapOrders(RouteGroupBuilder member)
    {
        member.MapGet("/orders", (Call call) => call.Read(OrderViews.Lists));
        member.MapGet("/orders/{id:int}", (Call call, int id) => call.Read(v => OrderViews.Page(v, id)));
        member.MapGet("/orders/{id:int}/again", (Call call, int id) => call.Read(async v =>
        {
            await OrderViews.Page(v, id); // 404 for an order of another household
            return await WishViews.Again(v, id);
        }));
        member.MapPost("/orders/{id:int}/got-it", (Call call, int id) => OnOrder(call, id, OrderFlow.GotIt));
        member.MapPost("/orders/{id:int}/problem", (Call call, int id, ProblemInput input) => OnOrder(call, id, async (work, order) =>
        {
            Validation.Run(v => v.Text(input.Text, "text", Validation.MaxText));
            await ProblemFlow.Report(work, order, input.Kind, input.Quantity, input.Text.Trim());
        }));
        member.MapPost("/problems/{id:int}/part", (Call call, int id, PartAnswer input) => call.SaveOwn(async (work, home, look) =>
        {
            var orderId = await work.Db.Problems.Where(p => p.Id == id && p.HouseholdId == home.Id).Select(p => (int?)p.OrderId).SingleOrDefaultAsync() ?? throw DomainException.NotFound();
            var problem = await ProblemFlow.Load(work, id);
            await (input.Accept ? ProblemFlow.AcceptPart(work, problem) : ProblemFlow.DeclinePart(work, problem));
            return await OrderViews.Page(await look(), orderId);
        }));
        member.MapPost("/orders/{id:int}/rating", (Call call, int id, RatingInput input) => OnOrder(call, id, (work, order) => OrderFlow.Rate(work, order, input.Stars, input.Text)));
        member.MapPost("/orders/{id:int}/cancel", (Call call, int id) => OnOrder(call, id, OrderFlow.CancelAfterTakeover));
        member.MapPost("/orders/{id:int}/keep", (Call call, int id, KeepInput input) => OnOrder(call, id, (work, order) => OrderFlow.Keep(work, order, input.Address, input.Phone)));
        member.MapGet("/savings", (Call call) => call.Read(Savings.Page));
        member.MapGet("/savings/lines", (Call call, string? month, string? category) => call.Read(v => Savings.Lines(v, month, category)));
    }

    private static Task<IResult> OnOrder(Call call, int id, Func<Work, Order, Task> action) => call.SaveOwn(async (work, home, look) =>
    {
        var order = await work.Db.Orders.Where(o => o.Id == id && o.HouseholdId == home.Id).Select(o => (int?)o.Id).SingleOrDefaultAsync() is { } found
            ? await OrderFlow.Load(work, found) : throw DomainException.NotFound();
        await action(work, order);
        return await OrderViews.Page(await look(), id);
    });

    // ---- 14.3 household, card, Plus ----

    private static void MapHousehold(RouteGroupBuilder member)
    {
        member.MapGet("/household", (Call call) => call.Read(HouseholdViews.Page));
        // 14.5: the household's payer abroad.
        member.MapGet("/household/payer", (Call call) => call.Read(v => PayerViews.Box(v, v.Home!.Id)));
        member.MapPost("/household/payer/token", (Call call, PayerTokenInput input) => call.SaveOwn(async (work, home, look) =>
        {
            var (path, expires) = await PayerFlow.InviteFromHousehold(work, home, input.Limit);
            return new LinkAnswer(path, expires);
        }));
        member.MapPost("/household/payer/accept", (Call call, PayerAcceptInput input) => OnHousehold(call, (work, home) => PayerFlow.AcceptOffer(work, home.Id, input.Id)));
        member.MapPost("/household/payer/end", (Call call) => OnHousehold(call, async (work, home) =>
        {
            var link = await PayerViews.Shown(work.Db, home.Id, work.Now) ?? throw DomainException.NotNow("Nobody pays for you from abroad.");
            await PayerFlow.End(work, await work.Db.PayerLinks.SingleAsync(l => l.Id == link.Id), LinkSide.Household);
        }));
        member.MapPut("/household", (Call call, HouseholdInput input) => OnHousehold(call, (work, home) => HouseholdFlow.Change(work, home, input)));
        member.MapPut("/household/save-on", (Call call, SaveOnInput input) => OnHousehold(call, async (work, home) =>
        {
            var known = await work.CategoryKeys();
            Validation.Run(v => v.Categories(input.Categories, known, "categories"));
            home.SaveOn = [.. input.Categories.Distinct().Order()];
        }));
        member.MapPost("/household/invitation", (Call call) => call.SaveOwn(async (work, home, look) =>
        {
            var (path, expires) = await HouseholdFlow.Invite(work, home);
            return new LinkAnswer(path, expires);
        }));
        member.MapPost("/household/people/{userId:int}/password-link", (Call call, int userId) => call.SaveOwn(async (work, home, look) =>
        {
            var (path, expires) = await AccountFlow.HouseholdLink(work, home, call.User!.Id, userId);
            return new LinkAnswer(path, expires);
        }));
        member.MapPost("/household/people/{userId:int}/remove", (Call call, int userId) => OnHousehold(call, (work, home) => HouseholdFlow.RemoveMember(work, home, userId)));
        member.MapGet("/household/area/{areaId:int}", (Call call, int areaId) => call.Read(v => HouseholdViews.AreaChange(v, areaId)));
        member.MapPost("/household/delivery", (Call call, DeliveryChoice input) => OnHousehold(call, (work, home) => HouseholdFlow.SetDelivery(work, home, input)));
        member.MapPost("/household/area", (Call call, AreaChoice input) => OnHousehold(call, (work, home) => HouseholdFlow.ChangeArea(work, home, input.AreaId)));
        member.MapPost("/card", (Call call, CardInput input) => call.SaveOwn(async (work, home, look) =>
        {
            string[] paths = ["/household", "/plus", "/list", "/pay"];
            var group = input.ReturnPath is { } path && path.StartsWith("/g/") && await work.Db.Groups.AnyAsync(g => g.Code == path.Substring(3));
            Validation.Run(v => v.Check(input.ReturnPath is null || paths.Contains(input.ReturnPath) || group, "returnPath", "Choose a page to come back to."));
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.SaveCard, input.ReturnPath ?? "/household", home.Id);
            return new CheckoutStart(work.Payments.Test.HostedPath(checkout));
        }));
        member.MapDelete("/card", (Call call) => OnHousehold(call, HouseholdFlow.RemoveCard));
        // ---- 14.6 building captain (M-13) ----
        member.MapGet("/captain", (Call call) => call.Read(CaptainViews.Answer));
        member.MapPost("/captain/start", (Call call) => OnHousehold(call, async (work, home) => await CaptainFlow.Start(work, home)));
        member.MapPost("/captain/stop", (Call call) => OnHousehold(call, CaptainFlow.Stop));
        member.MapPost("/captain/hand-on", (Call call, HandOnInput input) => call.SaveOwn<object>(async (work, home, look) =>
        {
            switch (await CaptainFlow.HandOn(work, home, input.OrderId, input.Code ?? ""))
            {
                case HandoverResult.WrongCode:
                    return new Refused(new DomainException(ErrorCode.WrongCode, "This is not the code of this order. Ask your neighbour for the code on its order page."));
                case HandoverResult.TooManyTries:
                    return new Refused(new DomainException(ErrorCode.TooManyTries, "Too many wrong codes for this order. It is handed on without code when the hand-on time ends."));
            }
            return await CaptainViews.Answer(await look());
        }));
        member.MapPost("/captain/was-home", (Call call, WasHomeInput input) => call.SaveOwn(async (work, home, look) =>
        {
            await CaptainFlow.WasHome(work, home, input.DropId, input.Text ?? "");
            return await CaptainViews.Answer(await look());
        }));
        // ---- 14.7 receipts (M-17): only the typed lines as JSON; no endpoint takes a file (8.14) ----
        member.MapPost("/receipts/check", (Call call, ReceiptInput input) => call.Read(v => ReceiptFlow.Check(v, input)));
        member.MapPost("/receipts", (Call call, ReceiptInput input) => call.SaveOwn(async (work, home, look) =>
        {
            await ReceiptFlow.Save(work, home, input);
            return await ReceiptFlow.Check(await look(), input, saved: true);
        }));
        member.MapPost("/orders/{id:int}/own-door",(Call call, int id, KeepInput input) => OnOrder(call, id, (work, order) => CaptainFlow.OwnDoor(work, order, input.Address, input.Phone)));
        member.MapGet("/plus", (Call call) => call.Read(HouseholdViews.Plus));
        member.MapPost("/plus/join", (Call call) => OnPlus(call, PeriodFlow.JoinPlus));
        member.MapPost("/plus/cancel", (Call call) => OnPlus(call, PeriodFlow.CancelPlus));
    }

    private static Task<IResult> OnHousehold(Call call, Func<Work, Data.Household, Task> action) => call.SaveOwn(async (work, home, look) =>
    {
        await action(work, home);
        return await HouseholdViews.Page(await look());
    });

    private static Task<IResult> OnPlus(Call call, Func<Work, Data.Household, Task> action) => call.SaveOwn(async (work, home, look) =>
    {
        if (!work.Rules.PlusOn)
            throw DomainException.NotFound();
        await action(work, home);
        return await HouseholdViews.Plus(await look());
    });

    /// <summary>Also for a person without a household.</summary>
    private static void MapPerson(RouteGroupBuilder person)
    {
        person.MapPost("/household", (Call call, NewHousehold input) => call.Save(async (work, look) =>
        {
            await HouseholdFlow.Create(work, await work.Db.Users.SingleAsync(u => u.Id == call.User!.Id), input);
            return await HouseholdViews.Session(await look());
        }));
        person.MapGet("/account", (Call call) => call.Read(HouseholdViews.Account));
        person.MapPost("/account/delete", async (HttpContext http, Call call) =>
        {
            var answer = await call.Save(async (work, look) =>
            {
                await HouseholdFlow.DeleteAccount(work, await work.Db.Users.SingleAsync(u => u.Id == call.User!.Id));
                return new Nothing();
            });
            await http.SignOutAsync();
            return answer;
        });
    }

    /// <summary>Members and suppliers (12.4).</summary>
    private static void MapNotifications(RouteGroupBuilder signedIn)
    {
        signedIn.MapGet("/notifications", (Call call) => call.Read(HouseholdViews.Notifications));
        signedIn.MapPost("/notifications/read", (Call call, ReadInput input) => call.Save(async (work, look) =>
        {
            var (user, now) = (call.User!.Id, work.Now);
            await work.Db.Notifications.Where(n => n.UserId == user && n.ReadAt == null && (input.Ids == null || input.Ids.Contains(n.Id))).ExecuteUpdateAsync(n => n.SetProperty(x => x.ReadAt, now));
            return new UnreadCount(await HouseholdViews.Unread(await look()));
        }));
    }
}
