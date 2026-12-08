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
        var orderIds = orders.Values.Select(o => o.Id).ToList();
        var pending = (await v.Db.Payments.Where(p => orderIds.Contains(p.OrderId!.Value) && p.Kind == PaymentKind.Hold && p.State == PaymentState.Pending).Select(p => p.OrderId!.Value).ToListAsync()).ToHashSet();
        var demo = v.Settings.IsDemo ? " Ertad (made-up demo data)." : "";
        var subscriptionIds = wishes.Where(w => w.SubscriptionId != null).Select(w => w.SubscriptionId!.Value).Distinct().ToList();
        var subscriptionItems = await v.Db.Set<SubscriptionItem>().AsNoTracking().Where(i => subscriptionIds.Contains(i.SubscriptionId)).ToListAsync();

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
            return new C.PayItem(w.Id, g.Code, Map.Product(v, w.Product!), w.Amount!.Value, price, total, Map.Compare(shop, price, w.Amount), w.MaxPrice,
                w.MaxPrice is { } m && price > m ? price - m : null, briefs[bid.SupplierId], bid.DeliveryDay, ways, Map.Window(bid.DoorFrom, bid.DoorTo), Map.Point(bid.PickupPoint),
                // A household that never gave an address has not chosen the door yet (askDelivery): nothing is chosen in advance (DESIGN.md 1).
                w.Way ?? (ways.Contains(home.Prefers) && !Map.AskDelivery(home) ? home.Prefers : ways.Count == 1 ? ways[0] : null), g.AnswerUntil!.Value, answer, automatic, status,
                can.Pay, can.SayNo, can.Lower, w.SubscriptionId is null && can.SayNo, w.KeepWish, results.GetValueOrDefault(w.Id),
                order is not null && pending.Contains(order.Id),
                // A subscription item, paid or not bought for no payment, whose item (next time) is not already automatic at or above this price.
                // A No is "not bought" only once the answer time is over: a row said No just now can still be paid and offers nothing (review of cycle 5).
                w.SubscriptionId is not null && (w.State == WishState.Yes || w.State == WishState.No && v.Now >= g.AnswerUntil!.Value)
                    && subscriptionItems.FirstOrDefault(i => i.SubscriptionId == w.SubscriptionId && i.ProductId == w.ProductId) is { } item && !(item.AutoBuy && item.MaxPrice >= price)
                    ? new C.NextTime($"Next time buy automatically up to {Texts.Plain(price)} (this price)") : null,
                answer == C.PayAnswer.Asked ? new C.CalendarEvent($"Ertad: pay for {w.Product!.Name}", g.AnswerUntil!.Value.AddMinutes(-30), g.AnswerUntil!.Value, null,
                    $"{w.Product!.Name}, {Texts.Money(total)}. Pay by {Texts.Time(g.AnswerUntil!.Value)}.{demo}") : null);
        }).OrderBy(i => i.Answer == C.PayAnswer.Asked ? 0 : i.Answer == C.PayAnswer.Yes ? 1 : 2).ThenBy(i => i.PayUntil).ThenBy(i => i.Product.Name).ToList();

        // Auctions end one by one (anti-sniping), so the items can have their own pay deadlines: name each one.
        // A row said no binds the household to nothing: the take and the duty name only the rest (the take all rows when every one is a no).
        var open = items.Where(i => i.Answer != C.PayAnswer.No).ToList();
        var deadlines = (open.Count > 0 ? open : items).GroupBy(i => i.PayUntil).OrderBy(g => g.Key).ToList();
        var take = deadlines.Count == 1 ? $"on {Texts.Time(deadlines[0].Key, v.Now)}, when we order"
            : $"when we order: {string.Join("; ", deadlines.Select(g => $"{Texts.List(g.Select(i => i.Product.Name))} on {Texts.Time(g.Key, v.Now)}"))}";
        // One sentence per day, way and place, naming its products: the way of a paid item; before paying both ways of the bid, as the way can still change here.
        var there = open.Select(i => (i, w: wishes.Single(w => w.Id == i.WishId)))
            .GroupBy(x => BeThere(x.i, x.w.State == WishState.Yes ? x.w.Way : null, x.w.Group!.Rules ?? v.Rules, x.w.Group!.WinningBid?.PickupPoint?.OpenDays))
            .Select(g => g.Key.Replace(Products, Texts.List(g.Select(x => x.i.Product.Name.ToLowerInvariant()).Distinct())));
        var terms = items.Count == 0 ? [] : new List<string?>
        {
            // The owner's question (DECISIONS cycle 5): say where the money waits until delivery, so "we take it" never reads as Ertad taking it.
            // Nothing about who gets which part at payout: the commission reaches Ertad then, and members do not see Ertad's earnings (BRIEF).
            $"Your card is only held now, not charged. The payment provider takes the amount {take}; until then you can say no, and the hold is let go. "
                + "From then until delivery the money waits in the supplier's held account at the payment provider, not with Ertad. After the order you cannot cancel.",
            open.Count == 0 ? null : $"{string.Join(". ", there)}. If you are not at home twice or do not collect, the money is not returned.",
            "If the goods do not come, are missing or bad, you get the money back by the rules in How it works.",
        }.OfType<string>().ToList();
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

    private const string Products = "{products}";

    /// <summary>M-6.5: "Be at home for potatoes on Sat 26 Dec, 17–20", "Collect potatoes by Mon 28 Dec at Kartli Fields shop, 5 Market Street", or both
    /// joined by ", or" while no way is chosen. <see cref="Products"/> stands for the products of the sentence.</summary>
    private static string BeThere(C.PayItem i, Way? chosen, Rules rules, OpenDays? open)
    {
        var door = i.Window is { } w && chosen != Way.Pickup ? $"be at home for {Products} on {Texts.Day(i.DeliveryDay)}, {Texts.Window(w.From, w.To)}" : null;
        var pickup = i.Point is { } p && chosen != Way.Door
            ? $"collect {(door is null ? Products + " " : "")}by {Texts.CollectBy(Calendar.CollectUntil(i.DeliveryDay, rules, open))} at {p.Name}, {p.Address}" : null;
        var text = string.Join(", or ", new[] { door, pickup }.OfType<string>());
        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}
