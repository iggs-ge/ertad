using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>The pay page (M-6, TECHNICAL.md 14.2).</summary>
public static class PayViews
{
    private static readonly WishState[] Answers = [WishState.Asked, WishState.Yes, WishState.No];

    public static async Task<C.PayPage> Page(View v, string? checkoutId)
    {
        var home = await v.Db.Households.AsNoTracking().SingleAsync(h => h.Id == v.Home!.Id);
        var wishes = await v.Db.Wishes.AsNoTracking().Include(w => w.Product).Include(w => w.Group!.WinningBid!.PickupPoint).Include(w => w.Group!.Area).Include(w => w.Group!.Product)
            .Where(w => w.HouseholdId == home.Id && Answers.Contains(w.State) && w.Group!.State == GroupState.Answering).ToListAsync();
        var ids = wishes.Select(w => w.Id).ToList();
        var orders = (await v.Db.Orders.AsNoTracking().Where(o => ids.Contains(o.WishId)).ToListAsync()).Where(o => wishes.Any(w => w.Id == o.WishId && w.GroupId == o.GroupId))
            .ToDictionary(o => o.WishId);
        var briefs = await SupplierViews.Briefs(v, [.. wishes.Select(w => w.Group!.WinningBid!.SupplierId).Distinct()]);
        var checkout = checkoutId is null ? null : await v.Db.Checkouts.AsNoTracking().SingleOrDefaultAsync(c => c.Id == checkoutId && c.UserId == v.User!.Id);
        var results = checkout?.Items?.Where(i => i.Result is not null).ToDictionary(i => i.WishId, i => i.Result) ?? [];

        var items = wishes.Select(w =>
        {
            var g = w.Group!;
            var bid = g.WinningBid!;
            var price = g.Price!.Value;
            var order = orders.GetValueOrDefault(w.Id);
            var total = order is { State: OrderState.Held } held ? held.Total : Money.Line(price, w.Amount!.Value);
            var ways = WishFlow.Ways(bid);
            var can = WishFlow.Can(w, g, v.Now);
            var shop = Map.ShopPrice(g.ShopPrice, g.ShopSource, g.ShopSeenOn);
            var answer = w.State switch { WishState.Yes => C.PayAnswer.Yes, WishState.No => C.PayAnswer.No, _ => C.PayAnswer.Asked };
            var automatic = Texts.SaidYesForYou(w, order) && results.Count == 0 && checkout is null;
            var status = w.State == WishState.Yes && automatic && w.MaxPrice is { } max
                ? new C.Status(Tone.Good, $"Yes, because {Texts.Price(price)} is at or below your {Texts.Price(max)}. {Texts.Price(total)} is held.")
                : Texts.WishStatus(w, g, order, v.Now);
            return new C.PayItem(w.Id, g.Code, Map.Product(w.Product!), w.Amount!.Value, price, total, Map.Compare(shop, price, w.Amount), w.MaxPrice,
                w.MaxPrice is { } m && price > m ? price - m : null, briefs[bid.SupplierId], bid.DeliveryDay, ways, Map.Window(bid.DoorFrom, bid.DoorTo), Map.Point(bid.PickupPoint),
                w.Way ?? (ways.Contains(home.Prefers) ? home.Prefers : ways.Count == 1 ? ways[0] : null), g.AnswerUntil!.Value, answer, automatic, status,
                can.Pay, can.SayNo, can.Lower, w.SubscriptionId is null && can.SayNo, w.KeepWish, results.GetValueOrDefault(w.Id));
        }).OrderBy(i => i.Answer == C.PayAnswer.Asked ? 0 : i.Answer == C.PayAnswer.Yes ? 1 : 2).ThenBy(i => i.PayUntil).ThenBy(i => i.Product.Name).ToList();

        // Auctions end one by one (anti-sniping), so the items can have their own pay deadlines: name each one.
        var deadlines = items.GroupBy(i => i.PayUntil).OrderBy(g => g.Key).ToList();
        var take = deadlines.Count == 1 ? $"take it on {Texts.Time(deadlines[0].Key)} when we order"
            : $"take it when we order: {string.Join("; ", deadlines.Select(g => $"{Texts.List(g.Select(i => i.Product.Name))} on {Texts.Time(g.Key)}"))}";
        var terms = items.Count == 0 ? [] : new List<string>
        {
            $"We hold this amount now and {take}. You can say no until then; the hold is let go. After the order you cannot cancel.",
            $"{string.Join(". ", items.Select(i => BeThere(i, wishes.Single(w => w.Id == i.WishId).Group!.Rules ?? v.Rules)).Distinct())}. If you are not at home twice or do not collect, the money is not returned.",
            "If the goods do not come, are missing or bad, you get the money back by the rules in How it works.",
        };
        C.CheckoutInfo? info = checkout is null ? null : new C.CheckoutInfo(checkout.State, checkout.State switch
        {
            CheckoutState.Approved when results.Count == 0 => "Approved. The amounts are held on your test card.",
            CheckoutState.Approved => $"Approved. {Texts.List(results.Values.OfType<string>())}",
            CheckoutState.Declined => "The test payment was declined. Nothing is held.",
            CheckoutState.Expired => "The payment page expired. Nothing is held.",
            _ => "The payment is not finished yet.",
        });
        return new C.PayPage(items, items.Where(i => i.CanPay && i.Answer == C.PayAnswer.Asked).Sum(i => i.Total), orders.Values.Where(o => o.State == OrderState.Held).Sum(o => o.Total), terms, info,
            items.Any(i => i.Way == Way.Door) && (home.Address is null || home.Phone is null));
    }

    /// <summary>M-6.5: "Be at home on Sat 26 Dec, 17–20 (door), or collect by Mon 28 Dec at Kartli Fields shop, 5 Market Street (pickup)".</summary>
    private static string BeThere(C.PayItem i, Rules rules)
    {
        var door = i.Window is { } w ? $"be at home on {Texts.Day(i.DeliveryDay)}, {Texts.Window(w.From, w.To)} (door)" : null;
        var pickup = i.Point is { } p ? $"collect by {Texts.CollectBy(Calendar.CollectUntil(i.DeliveryDay, rules))} at {p.Name}, {p.Address} (pickup)" : null;
        var text = string.Join(", or ", new[] { door, pickup }.OfType<string>());
        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}
