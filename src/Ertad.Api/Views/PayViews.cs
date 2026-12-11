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

        var captainRow = await CaptainFlow.For(v.Db, home);
        var captain = captainRow is not null;
        var captainName = captainRow is null ? null : await CaptainFlow.NameOf(v.Db, captainRow.Id);
        // 8.11: the visits booked per window of each service group
        var booked = new Dictionary<int, Dictionary<int, int>>();
        foreach (var id in wishes.Where(w => w.Group!.WinningBid!.Windows is not null).Select(w => w.GroupId!.Value).Distinct())
            booked[id] = await ServiceFlow.Booked(v.Db, id);
        var items = wishes.Select(w =>
        {
            var g = w.Group!;
            var bid = g.WinningBid!;
            var price = g.Price!.Value;
            var order = orders.GetValueOrDefault(w.Id);
            var total = order is { State: OrderState.Held } held ? held.Total : Money.Line(price, w.Amount!.Value);
            var ways = WishFlow.Ways(bid, captain);
            var can = WishFlow.Can(w, g, v.Now);
            var windows = Windows(bid, booked.GetValueOrDefault(g.Id), order);
            // S-9.1: a visit needs a window with room; a row whose every window is full has nothing to pay for (it ended as No, CloseFull)
            var canPay = can.Pay && (windows is null || windows.Any(c => c.Left > 0));
            var shop = Map.ShopPrice(g.ShopPrice, g.ShopSource, g.ShopSeenOn);
            var answer = w.State switch { WishState.Yes => C.PayAnswer.Yes, WishState.No => C.PayAnswer.No, _ => C.PayAnswer.Asked };
            var automatic = Texts.SaidYesForYou(w, order) && results.Count == 0 && checkout is null;
            var status = w.State == WishState.Yes && automatic && !w.Bound && w.MaxPrice is { } max // a bound row says it is bound (P-10)
                ? new C.Status(Tone.Good, $"Yes, because {Texts.Price(price)} is at or below your {Texts.Price(max)}. {Texts.Price(total)} is held.")
                : Texts.WishStatus(w, g, order, v.Now, home.Address is not null && home.Phone is not null);
            var paidBy = v.PayerName(order is { State: OrderState.Held } ? order.PayerId : null);
            if (paidBy is not null)
                status = status with { Text = Texts.OnPayerCard(status.Text, paidBy) }; // 8.9
            return new C.PayItem(w.Id, g.Code, Map.Product(v, w.Product!), w.Amount!.Value, price, total, Map.Compare(shop, price, w.Amount), w.MaxPrice,
                w.MaxPrice is { } m && price > m ? price - m : null, briefs[bid.SupplierId], VisitDay(bid, booked.GetValueOrDefault(g.Id), order) ?? bid.DeliveryDay, ways, Map.Window(bid.DoorFrom, bid.DoorTo), Map.Point(bid.PickupPoint),
                // A household that never gave an address has not chosen the door yet (askDelivery): nothing is chosen in advance (DESIGN.md 1).
                w.Way ?? (ways.Contains(home.Prefers) && !Map.AskDelivery(home) ? home.Prefers : ways.Count == 1 ? ways[0] : null), g.AnswerUntil!.Value, answer, automatic, status,
                canPay, can.SayNo, can.Lower, w.SubscriptionId is null && can.SayNo, w.KeepWish, results.GetValueOrDefault(w.Id),
                order is not null && pending.Contains(order.Id),
                // A subscription item, paid or not bought for no payment, whose item (next time) is not already automatic at or above this price.
                // A No is "not bought" only once the answer time is over: a row said No just now can still be paid and offers nothing (review of cycle 5).
                w.SubscriptionId is not null && (w.State == WishState.Yes || w.State == WishState.No && v.Now >= g.AnswerUntil!.Value)
                    && subscriptionItems.FirstOrDefault(i => i.SubscriptionId == w.SubscriptionId && i.ProductId == w.ProductId) is { } item && !(item.AutoBuy && item.MaxPrice >= price)
                    ? new C.NextTime($"Next time buy automatically up to {Texts.Money(price)} (this price)") : null,
                answer == C.PayAnswer.Asked ? new C.CalendarEvent($"Ertad: pay for {w.Product!.Name}", g.AnswerUntil!.Value.AddMinutes(-30), g.AnswerUntil!.Value, null,
                    $"{w.Product!.Name}, {Texts.Money(total)}. Pay by {Texts.Time(g.AnswerUntil!.Value)}.{demo}") : null,
                paidBy is null ? null : $"{paidBy} pays: {Texts.Money(total)} is held on {paidBy}'s card, not taken. You pay nothing.", w.Bound,
                windows, Chosen(bid, booked.GetValueOrDefault(g.Id), order));
        }).OrderBy(i => i.Answer == C.PayAnswer.Asked ? 0 : i.Answer == C.PayAnswer.Yes ? 1 : 2).ThenBy(i => i.PayUntil).ThenBy(i => i.Product.Name).ToList();

        // Auctions end one by one (anti-sniping), so the items can have their own pay deadlines: name each one.
        // A row said no binds the household to nothing: the take and the duty name only the rest (the take all rows when every one is a no).
        var open = items.Where(i => i.Answer != C.PayAnswer.No).ToList();
        var deadlines = (open.Count > 0 ? open : items).GroupBy(i => i.PayUntil).OrderBy(g => g.Key).ToList();
        var take = deadlines.Count == 1 ? $"on {Texts.Time(deadlines[0].Key, v.Now)}, when we order"
            : $"when we order: {string.Join("; ", deadlines.Select(g => $"{Texts.List(g.Select(i => i.Product.Name))} on {Texts.Time(g.Key, v.Now)}"))}";
        // One sentence per day, way and place, naming its products: the way of a paid item; before paying both ways of the bid, as the way can still change here.
        var chosen = open.Select(i => (i, w: wishes.Single(w => w.Id == i.WishId))).Select(x => (x.i, x.w, way: x.w.State == WishState.Yes ? x.w.Way : null)).ToList();
        var there = chosen
            .GroupBy(x => BeThere(x.i, x.way, x.w.Group!.Rules ?? v.Rules, x.w.Group!.WinningBid?.PickupPoint?.OpenDays, captainName))
            .Select(g => g.Key.Replace(Products, Texts.List(g.Select(x => x.i.Product.Name.ToLowerInvariant()).Distinct())));
        // The money sentence per way that is still possible (R-7; a captain drop: M-13.6 and R-10).
        var byCaptain = chosen.Any(x => x.way == Way.Captain || x.way is null && x.i.Ways.Contains(Way.Captain));
        // A visit (8.11) is neither door nor pickup: its own sentence (version 5.2).
        var visit = chosen.Any(x => x.i.Windows is not null);
        var notByCaptain = chosen.Any(x => x.i.Windows is null && (x.way is not null and not Way.Captain || x.way is null && x.i.Ways.Any(w => w != Way.Captain)));
        var lost = notByCaptain ? $"{(byCaptain ? "At your door or a pickup point: if" : "If")} you are not at home twice or do not collect, the money is not returned." : null;
        var away = visit ? $"{(notByCaptain || byCaptain ? "For a visit: if" : "If")} nobody is at home for both visits, the work is not done and the money is not returned." : null;
        var throughCaptain = byCaptain ? $"{(notByCaptain ? "Through your captain: if" : "If")} your captain is not at home twice, Ertad refunds you in full. {CaptainFlow.JoinRule}" : null;
        // PRODUCT 7.1 (version 5.1): every card sentence names the card that holds the money: the household's own, its payer's, or both.
        var holds = orders.Values.Where(o => o.State == OrderState.Held).GroupBy(o => v.PayerName(o.PayerId)).Select(g => (Payer: g.Key, Sum: g.Sum(o => o.Total))).ToList();
        var payers = holds.Select(h => h.Payer).OfType<string>().ToList();
        var own = holds.Any(h => h.Payer is null) || items.Any(i => i.Answer == C.PayAnswer.Asked && i.CanPay) || payers.Count == 0;
        var cards = Texts.Cards(payers, own);
        var (goods, visits) = (items.Any(i => i.Windows is null), items.Any(i => i.Windows is not null));
        var wrong = !visits ? "the goods do not come, are missing or bad" : !goods ? "no one comes, or the work is not finished or done badly"
            : "the goods or the worker do not come, or something is missing, unfinished or bad";
        var terms = items.Count == 0 ? [] : new List<string?>
        {
            // The owner's question (DECISIONS cycle 5): say where the money waits until delivery, so "we take it" never reads as Ertad taking it.
            // Nothing about who gets which part at payout: the commission reaches Ertad then, and members do not see Ertad's earnings (BRIEF).
            $"{Texts.Cap(cards)} {(payers.Count + (own ? 1 : 0) > 1 ? "are" : "is")} only held now, not charged. {Taken(take)}",
            open.Count == 0 ? null : $"{string.Join(". ", there)}. {string.Join(" ", new[] { lost, away, throughCaptain }.OfType<string>())}",
            payers.Count == 0 ? $"If {wrong}, you get the money back by the rules in How it works."
                : $"If {wrong}, the money goes back to {(own ? $"the card that paid it ({cards})" : cards)} by the rules in How it works.",
        }.OfType<string>().ToList();
        string Where(string? payer) => payer is null ? "your test card" : $"{payer}'s card";
        var heldText = holds.Count == 0 ? null : holds.Count == 1 ? $"Held on {Where(holds[0].Payer)} now, not taken"
            : $"Held now, not taken: {string.Join(", ", holds.OrderBy(h => h.Payer is not null).Select(h => $"{Texts.Money(h.Sum)} on {Where(h.Payer)}"))}";
        C.CheckoutInfo? info = checkout is null ? null : new C.CheckoutInfo(checkout.State, checkout.State switch
        {
            CheckoutState.Approved when results.Count == 0 => "Approved. The amounts are held on your test card.",
            CheckoutState.Approved when checkout.Items?.All(i => i.Result is not null) == true => $"Nothing was held for this payment. {Texts.List(results.Values.OfType<string>())}",
            CheckoutState.Approved => $"Approved. {Texts.List(results.Values.OfType<string>())}",
            CheckoutState.Declined => "The test payment was declined. Nothing is held.",
            CheckoutState.Expired => "The payment page expired. Nothing is held.",
            _ => "The payment is not finished yet.",
        }, checkout.State == CheckoutState.Approved && checkout.Items?.All(i => i.Result is not null) != true);
        return new C.PayPage(items, items.Where(i => i.CanPay && i.Answer == C.PayAnswer.Asked).Sum(i => i.Total), orders.Values.Where(o => o.State == OrderState.Held).Sum(o => o.Total), terms, info,
            items.Any(i => i.Way == Way.Door) && (home.Address is null || home.Phone is null), heldText);
    }

    /// <summary>The booked window of a held service order (8.11), with the visits still free in it for this household (its own counted as free).</summary>
    private static C.WindowChoice? Chosen(Bid bid, Dictionary<int, int>? booked, Order? order) =>
        bid.Windows is { } windows && order is { State: OrderState.Held, WindowIndex: { } i } && i < windows.Count
            ? ServiceFlow.Choices(windows, booked, i)[i] : null;

    /// <summary>A service item's day (PayItem.deliveryDay): its booked window, else the first window with room (the one a payment without a choice books); null for goods.</summary>
    private static DateOnly? VisitDay(Bid bid, Dictionary<int, int>? booked, Order? order) =>
        (Chosen(bid, booked, order) ?? Windows(bid, booked, order)?.FirstOrDefault(c => c.Left > 0))?.Day;

    /// <summary>All the winner's windows (8.11): a full one with left 0 (shown, not choosable); the booked one counts its own visit as free.</summary>
    private static List<C.WindowChoice>? Windows(Bid bid, Dictionary<int, int>? booked, Order? order) =>
        bid.Windows is { } windows ? ServiceFlow.Choices(windows, booked, Chosen(bid, booked, order)?.Index) : null;

    /// <summary>The first term after its card sentence: when the money is taken and where it waits.</summary>
    public static string Taken(string take) => $"The payment provider takes the amount {take}; until then you can say no, and the hold is let go. "
        + "From then until delivery the money waits in the supplier's held account at the payment provider, not with Ertad. After the order you cannot cancel.";

    private const string Products = "{products}";

    /// <summary>M-6.5: "Be at home for potatoes on Sat 26 Dec, 17–20", "Collect potatoes by Mon 28 Dec at Kartli Fields shop, 5 Market Street", or both
    /// joined by ", or" while no way is chosen. <see cref="Products"/> stands for the products of the sentence.</summary>
    private static string BeThere(C.PayItem i, Way? chosen, Rules rules, OpenDays? open, string? captain)
    {
        if (i.Windows is { } visits) // 8.11: at home in the booked window, or in one of the windows with room
            return $"Be at home for {Products} {(i.ChosenWindow is { } c ? $"on {c.Text}" : $"in the window you choose: {Texts.List(visits.Where(x => x.Left > 0).Select(x => x.Text), "or")}")}; the worker asks for your code before starting";
        var door = i.Window is { } w && chosen is null or Way.Door ? $"be at home for {Products} on {Texts.Day(i.DeliveryDay)}, {Texts.Window(w.From, w.To)}" : null;
        var pickup = i.Point is { } p && chosen is null or Way.Pickup
            ? $"collect {(door is null ? Products + " " : "")}by {Texts.CollectBy(Calendar.CollectUntil(i.DeliveryDay, rules, open))} at {p.Name}, {p.Address}" : null;
        // A captain drop (M-13.2): the captain receives it in the window; the household collects it from the captain with its own code.
        var fromCaptain = captain is not null && i.Ways.Contains(Way.Captain) && chosen is null or Way.Captain
            ? $"collect {(door is null && pickup is null ? Products + " " : "")}from your captain {captain} with your own code, from {Texts.Day(i.DeliveryDay)}" : null;
        var text = string.Join(", or ", new[] { door, pickup, fromCaptain }.OfType<string>());
        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}
