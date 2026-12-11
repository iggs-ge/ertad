using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Endpoints;

/// <summary>TECHNICAL.md 14.5: the payer abroad, below /api/payer. Every {householdId} must be an Active link of this payer, else 404.</summary>
public static class PayerEndpoints
{
    public static void MapPayer(this RouteGroupBuilder api)
    {
        var payer = api.MapGroup("/payer").RequireAuthorization(Access.Payer);
        payer.MapGet("/home", (Call call) => call.Read(PayerViews.Home));
        payer.MapPost("/invite", (Call call, PayerInviteInput input) => call.Save(async (work, look) =>
            new TextAnswer(await PayerFlow.InviteHousehold(work, await Me(work), input.Email, input.Limit)))).RequireRateLimiting(Access.Guarded);
        payer.MapPost("/accept", (Call call, TokenInput input) => call.Save(async (work, look) =>
        {
            await PayerFlow.Accept(work, await PayerFlow.FindToken(work.Db, input.Token, work.Now), await Me(work));
            return await PayerViews.Home(await look());
        })).RequireRateLimiting(Access.Guarded);
        payer.MapPost("/card", (Call call, CardInput input) => call.Save(async (work, look) =>
        {
            var me = await Me(work);
            Validation.Run(v => v.Check(input.ReturnPath is null || input.ReturnPath == "/payer" || input.ReturnPath.StartsWith("/payer/"), "returnPath", "Choose a page to come back to."));
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.PayerCard, input.ReturnPath ?? "/payer/card", payerId: me.Id);
            return new CheckoutStart(work.Payments.Test.HostedPath(checkout));
        }));
        payer.MapDelete("/card", (Call call) => call.Save(async (work, look) =>
        {
            await PayerFlow.RemoveCard(work, await Me(work));
            return await PayerViews.Home(await look());
        }));

        var home = payer.MapGroup("/h/{householdId:int}");
        home.MapGet("", (Call call, int householdId) => call.Read(v => PayerViews.Household(v, householdId)));
        home.MapGet("/orders", (Call call, int householdId) => call.Read(v => PayerViews.Orders(v, householdId)));
        home.MapGet("/orders/{orderId:int}", (Call call, int householdId, int orderId) => call.Read(v => PayerViews.Order(v, householdId, orderId)));
        home.MapGet("/savings", (Call call, int householdId) => call.Read(v => PayerViews.Savings(v, householdId)));
        home.MapGet("/pay", (Call call, int householdId, string? checkout) => call.Read(v => PayerViews.Pay(v, householdId, checkout)));
        home.MapPost("/pay", (Call call, int householdId, PayInput input) => OnLink(call, householdId, async (work, household, link, me, look) =>
        {
            Validation.Run(v => v.Check(input.Items.Count is > 0 and <= Validation.MaxRows && input.Items.DistinctBy(i => i.WishId).Count() == input.Items.Count, "items", "Choose what you pay for, each once."));
            var captain = await CaptainFlow.For(work.Db, household) is not null;
            var items = new List<CheckoutItem>();
            foreach (var (i, line) in input.Items.Index())
            {
                var wish = await work.Db.Wishes.Include(w => w.Product).SingleOrDefaultAsync(w => w.Id == line.WishId && w.HouseholdId == household.Id) ?? throw DomainException.NotFound();
                var group = wish.GroupId is { } g ? await work.Group(g) : null;
                await PayerFlow.CheckPayable(work, wish, group, household, me);
                if (line.Price != group!.Price)
                    throw new DomainException(ErrorCode.Changed, $"The price of {wish.Product!.Name} is {Texts.PricePer(group.Price!.Value, group.Product.Unit)} now. Please look again.");
                var path = $"items[{i}].";
                var way = PayerViews.WayFor(wish.Way, WishFlow.Ways(group.WinningBid!, captain), household);
                Validation.Run(v =>
                {
                    v.AmountOf(wish.Product!, line.Amount, path + "amount", wish.Product!.MostFor(household.Kind, work.Rules));
                    v.Check(line.Amount <= wish.Amount, path + "amount", "The amount can only be lowered, because the price was won for this quantity.");
                    v.Check(way is not null && line.Way == way, path + "way", $"{household.Name} chooses the way; it is {(way is null ? "not chosen yet" : way == Way.Door ? "door delivery" : way == Way.Pickup ? "pickup" : way == Way.Visit ? "a visit" : "through the captain")}.");
                    v.Check(line.Way != Way.Door || (household.Address is not null && household.Phone is not null), path + "way", $"{household.Name} needs to add an address first.");
                });
                items.Add(new CheckoutItem(wish.Id, line.Price, line.Amount, line.Way));
            }
            var total = items.Sum(i => Money.Line(i.Price, i.Amount));
            var room = await PayerFlow.Room(work.Db, link, work.Rules, work.Now);
            if (total > room)
                throw new DomainException(ErrorCode.OverLimit, Texts.OverLimit(household.Name, room, link.MonthlyLimit));
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "", household.Id, items: items, amount: total, payerId: me.Id);
            checkout.ReturnPath = $"/payer/h/{household.Id}/pay?checkout={checkout.Id}";
            await work.Save();
            return new CheckoutStart(work.Payments.Test.HostedPath(checkout));
        }));
        home.MapPost("/wishes", (Call call, int householdId, WishRows input) => OnLink(call, householdId, async (work, household, link, me, look) =>
        {
            work.ActingPayer = me.Id;
            var rows = new List<WishInput>();
            foreach (var row in input.Rows)
                rows.Add(row.ProductId is { } id && await PayerFlow.Defaults(work, id, row.MaxPrice, row.AutoBuy, row.LimitFrom) is var (max, auto, from)
                    ? row with { MaxPrice = max, AutoBuy = auto, LimitFrom = from } : row);
            var saved = await WishList.Save(work, household, look, rows);
            await PayerFlow.TellAdded(work, household.Id, me.Id, await Names(work, rows.Select(r => r.ProductId), rows.Select(r => r.FreeText)));
            return saved;
        }));
        home.MapPost("/wishes/{id:int}/remove", (Call call, int householdId, int id) => OnLink(call, householdId, async (work, household, link, me, look) =>
        {
            var wish = await work.Db.Wishes.Include(w => w.Product).SingleOrDefaultAsync(w => w.Id == id && w.HouseholdId == household.Id) ?? throw DomainException.NotFound();
            if (wish.GroupId is { } group)
                wish.Group = await work.Group(group);
            await PayerFlow.Remove(work, wish, me);
            return await PayerViews.Household(await look(), householdId);
        }));
        home.MapPost("/subscriptions", (Call call, int householdId, SubscriptionInput input) => OnLink(call, householdId, async (work, household, link, me, look) =>
        {
            work.ActingPayer = me.Id;
            var askMe = input.Buy == BuyChoice.AskMe;
            var items = new List<ItemInput>();
            foreach (var item in input.Items)
            {
                var (max, auto, from) = await PayerFlow.Defaults(work, item.ProductId, item.MaxPrice, item.AutoBuy && !askMe, item.LimitFrom, askMe);
                items.Add(item with { MaxPrice = max, AutoBuy = auto && !askMe, LimitFrom = from });
            }
            Validation.Run(v => v.Check(askMe || items.Any(i => i.AutoBuy), "buy", "Choose at least one product that we buy automatically, or choose \"ask me\"."));
            await SubscriptionFlow.Create(work, household, input.Name, input.BasketId, input.Rhythm, false, items);
            var names = await Names(work, items.Select(i => (int?)i.ProductId), []);
            await PayerFlow.TellAdded(work, household.Id, me.Id, [$"the subscription \"{input.Name.Trim()}\" ({Texts.List(names)})"]);
            return await PayerViews.Household(await look(), householdId);
        }));
        home.MapPut("/limit", (Call call, int householdId, LimitInput input) => OnLink(call, householdId, async (work, household, link, me, look) =>
        {
            await PayerFlow.SetLimit(work, link, input.Limit);
            return await PayerViews.Household(await look(), householdId);
        }));
        home.MapPost("/end", (Call call, int householdId) => call.Save(async (work, look) =>
        {
            var me = await Me(work);
            var link = await work.Db.PayerLinks.SingleOrDefaultAsync(l => l.PayerId == me.Id && l.HouseholdId == householdId && l.State == PayerLinkState.Active)
                ?? throw DomainException.NotFound();
            await PayerFlow.End(work, link, LinkSide.Payer);
            return await PayerViews.Home(await look());
        }));
    }

    /// <summary>Product names in lower case and free texts in quotes, in the order sent.</summary>
    private static async Task<List<string>> Names(Work work, IEnumerable<int?> products, IEnumerable<string?> texts)
    {
        var ids = products.OfType<int>().ToList();
        var names = await work.Db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name.ToLowerInvariant());
        return [.. ids.Select(id => names.GetValueOrDefault(id)).OfType<string>().Distinct(), .. texts.OfType<string>().Select(t => $"\"{t.Trim()}\"")];
    }

    private static Task<Payer> Me(Work work) => work.Db.Payers.Include(p => p.User).SingleAsync(p => p.UserId == work.Actor.UserId);

    /// <summary>A step of the payer for a household of an Active link (else 404). The look shows that household as the payer reads it.</summary>
    private static Task<IResult> OnLink<T>(Call call, int householdId, Func<Work, Data.Household, PayerLink, Payer, Call.Look, Task<T>> action) => call.Save(async (work, look) =>
    {
        var me = await Me(work);
        var link = await work.Db.PayerLinks.SingleOrDefaultAsync(l => l.PayerId == me.Id && l.HouseholdId == householdId && l.State == PayerLinkState.Active)
            ?? throw DomainException.NotFound();
        var household = await work.Household(householdId);
        return await action(work, household, link, me, async () => (await PayerViews.For(await look(), householdId)).View);
    });
}
