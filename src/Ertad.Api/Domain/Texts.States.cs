using Ertad.Contract;
using Ertad.Data;
using Group = Ertad.Data.Group;
using Wish = Ertad.Data.Wish;

namespace Ertad.Domain;

/// <summary>The sentences of the states (product 7) and of money back (product 5.5).</summary>
public static partial class Texts
{
    public static string Stopped(StopReason reason) => reason switch
    {
        StopReason.NoSupplier => "No supplier for this yet.",
        StopReason.NoPriceLimit => "Nobody gave a highest price, so no auction could start.",
        StopReason.NoWishes => "Nobody wanted it any more.",
        StopReason.NoValidBid => "No supplier made a bid.",
        StopReason.NobodyPaid => "Nobody paid.",
        StopReason.BelowMinimum => "Too little was paid for the supplier's minimum.",
        StopReason.SupplierFailed => "The supplier could not deliver and nobody took over.",
        StopReason.TooSmall => "Too few households joined for a supplier to make the trip.",
        _ => "It became too late to deliver on time.",
    };

    /// <param name="more">For more households: the amount still needed ("10 kg"), when known.</param>
    public static string Waiting(WaitingFor reason, string? more = null) => reason switch
    {
        WaitingFor.NoSupplier => "No supplier for this yet.",
        WaitingFor.MoreHouseholds => $"Waiting for more households. Suppliers bid once the group is big enough for a trip{(more is null ? "" : $", about {more} more")}. Share it?",
        _ => "Suppliers can bid once someone gives a highest price. Add yours?",
    };

    public static string RefundName(RefundReason reason) => reason switch
    {
        RefundReason.ShortHandover => "less was handed over",
        RefundReason.Problem => "problem",
        RefundReason.NotDelivered => "not delivered",
        RefundReason.WayNotKept => "the new supplier's delivery way was not kept",
        RefundReason.NoSupplier => "no supplier took the order",
        RefundReason.CancelledAfterTakeover => "you cancelled after the supplier changed",
        RefundReason.BelowMinimum => "too little was paid for the supplier's minimum",
        RefundReason.CaptainMiss => "your captain was not at home twice, refunded by Ertad",
        _ => "it became too late to deliver on time",
    };

    public static string OrderStateName(OrderState state) => state switch
    {
        OrderState.Held => "held",
        OrderState.Released => "let go",
        OrderState.Ordered => "ordered",
        OrderState.ReadyForPickup => "ready for pickup",
        OrderState.HandedOver => "handed over",
        OrderState.NobodyHome => "marked nobody at home",
        OrderState.Confirmed => "confirmed",
        OrderState.NotCollected => "not collected",
        OrderState.PaidOut => "paid out",
        _ => "refunded",
    };

    public static string WayText(Way way, DateOnly day, TimeOnly? from, TimeOnly? to, string? point) => way switch
    {
        Way.Door => $"{Day(day)}, {(from is { } f && to is { } t ? Window(f, t) + " " : "")}at your door",
        Way.Captain => $"{Day(day)}, {(from is { } f2 && to is { } t2 ? Window(f2, t2) + " " : "")}with your building's captain",
        Way.Visit when from is { } f3 && to is { } t3 => $"{Visit(day, f3, t3)} at your home",
        _ => $"{Day(day)} at {point ?? "the pickup point"}",
    };

    public static string PayNeeded(Group group, decimal amount) =>
        $"{group.Product.Name}: {PricePer(group.Price!.Value, group.Product.Unit)}, {Price(Domain.Money.Line(group.Price.Value, amount))} in total. Pay until {Time(group.AnswerUntil!.Value)} to say yes. No answer means no.";

    public static string YesForYou(Group group, Wish wish, decimal total, Bid bid, Supplier supplier, Rules rules) =>
        $"{group.Product.Name}: yes, because {Price(group.Price!.Value)} is at or below your {Price(wish.MaxPrice!.Value)}. {Price(total)} is held on your test card, not taken. {supplier.Name} delivers on {Day(bid.DeliveryDay)}. You can change to no until {Time(group.AnswerUntil!.Value)}.";

    public static string NobodyHome(string supplier, Order order, string phone) =>
        $"{supplier} came and nobody was at home. They try again on {Day(order.SecondTryDay!.Value)}. Call {phone} to agree a time. If nobody is at home again, the money is not refunded.";

    /// <summary>The start of the asked reasons of WishFlow.AtEnd about a missing address or phone.</summary>
    public const string AddressReason = "Add your address and phone for door delivery";

    /// <summary>The status of a wish for its household (product 7.1).</summary>
    /// <param name="addressGiven">The household has an address and phone now: an asked reason about adding them, saved at the end of bidding, is stale and not shown (version 5.2).</param>
    public static Status WishStatus(Wish wish, Group? group, Order? order, DateTimeOffset now, bool addressGiven = false)
    {
        var price = group?.Price;
        switch (wish.State)
        {
            case WishState.Waiting:
                if (wish.ProductId is null)
                    return new(Tone.Neutral, "We are looking for this. You are not bound.");
                return new(Tone.Neutral, "Waiting for a group. You are not bound.");
            case WishState.InGroup when group is not null:
                if (group.State == GroupState.Open && group.WaitingFor is { } waiting)
                    return new(Tone.Warn, Waiting(waiting));
                var end = Time(group.JoinUntil);
                if (wish.AutoBuy && wish.MaxPrice is { } max)
                    return new(Tone.Neutral, $"You are not bound yet. When the auction ends on {end} or a little later, we hold the price on your saved test card if it is at or below {Price(max)}. You then have 24 hours to change it. Otherwise we ask you."
                        + (group.PlaceKey is null ? "" : " When bidding ends we also book the first visit time with room; you can change it."));
                return new(Tone.Neutral, $"You are not bound. The auction ends {end} (a little later if bids come at the end). Then you have 24 hours to pay. Without paying we buy nothing for you.");
            case WishState.Asked when group is not null && price is not null:
                return new(Tone.Warn, $"{PricePer(price.Value, group.Product.Unit)}, {Price(Domain.Money.Line(price.Value, wish.Amount!.Value))} in total. Pay until {Time(group.AnswerUntil!.Value, now)} to say yes. No answer means no."
                    + (wish.AskedReason is { } why && !(addressGiven && why.StartsWith(AddressReason, StringComparison.Ordinal)) ? $" {why}." : ""));
            case WishState.Yes when group is not null:
                var held = Price(order?.Total ?? Domain.Money.Line(price ?? 0, wish.Amount ?? 0));
                if (wish.Bound)
                    return new(Tone.Good, Bound(wish.Amount ?? 0, group.Product.Unit, held, group.AnswerUntil!.Value, now));
                var change = $"You can change to no until {Time(group.AnswerUntil!.Value, now)}; the hold is then let go."
                    + (order is { Way: Way.Visit, DeliveryDay: { } visitDay, DoorFrom: { } from, DoorTo: { } to } ? $" Visit on {Visit(visitDay, from, to)}." : "");
                return SaidYesForYou(wish, order) && price is { } p && wish.MaxPrice is { } highest
                    ? new(Tone.Good, $"We said yes for you at {Price(p)} (your highest {Price(highest)}). {held} is held on your test card, not taken. {change}")
                    : new(Tone.Good, $"You said yes. {held} is held on your test card, not taken. {change}");
            case WishState.No when group?.WinningBid?.Windows is not null && wish.AskedReason == Flow.ServiceFlow.FullText(group.WinningBid):
                return new(Tone.Warn, wish.AskedReason!); // S-9.1: every visit time was booked before this wish's turn
            case WishState.No:
                return new(Tone.Neutral, "You said no. Nothing is held. " + (wish.KeepWish && wish.SubscriptionId is null ? "Your wish waits for the next group." : "Your wish ends."));
            case WishState.Ordered:
                // The order's own sentence (My list, Home and the order page say the same) is used where the order is loaded: WishViews.
                return new(Tone.Good, order is null ? "Ordered." : $"Ordered. {Price(order.Total)} paid.");
            case WishState.Received:
                return new(Tone.Good, "Received");
            case WishState.Ended:
                return new(Tone.Neutral, wish.EndText ?? EndName(wish.EndReason));
        }
        return new(Tone.Neutral, "Waiting for a group. You are not bound.");
    }

    /// <summary>P-10: a bound business row (no No, no lower), also the answer to a No or a lower amount.</summary>
    public static string Bound(decimal amount, Unit unit, string held, DateTimeOffset takenAt, DateTimeOffset? now = null) =>
        $"Bound: your {Amount(amount, unit)} counted for the price. {held} is held and taken on {(now is { } n ? Time(takenAt, n) : Time(takenAt))}.";

    /// <summary>The household did not answer itself: Ertad held the price automatically at the end of the auction (product 7.1), and nothing changed since.</summary>
    public static bool SaidYesForYou(Wish wish, Order? order) =>
        wish is { State: WishState.Yes, AutoBuy: true, AskedReason: null } && order is { HoldNumber: 1 };

    public static string EndName(WishEnd? reason) => reason switch
    {
        WishEnd.Cancelled => "Cancelled.",
        WishEnd.LeftGroup => "You left the group.",
        WishEnd.SaidNo => "You said no.",
        WishEnd.NoAnswer => "There was no payment.",
        WishEnd.GroupStopped => "The group stopped. You owe nothing.",
        WishEnd.DatePassed => "The time for this wish passed.",
        WishEnd.CannotGet => "We cannot get this.",
        WishEnd.Refunded => "Refunded in full.",
        WishEnd.NotCollected => "Not collected.",
        WishEnd.Skipped => "Skipped.",
        WishEnd.MovedArea => "You moved to another area.",
        _ => "Ended.",
    };

    /// <summary>The state of a group on the auction page of a supplier, who bids and cannot join. After the auction as for members.</summary>
    /// <param name="more">For a group waiting for more households: the amount still needed ("10 kg"), when known.</param>
    public static string SupplierGroupText(Group group, decimal? live, int bids, Rules rules, string afterAuction, string? more = null) => group.State switch
    {
        Data.GroupState.Open => SupplierWaiting(group.WaitingFor, more) ?? $"Bidding opens {Time(group.OpensAt)}.",
        Data.GroupState.Auction => $"{(bids == 0 || live is null ? "No bids yet" : $"Lowest price {PricePer(live.Value, group.Product.Unit)}")}. Ends {Time(group.EndsAt!.Value)}, later if bids come in the last {rules.AntiSnipingMinutes} minutes.",
        Data.GroupState.Answering => $"Ended at {PricePer(group.Price!.Value, group.Product.Unit)}. Households pay until {Time(group.AnswerUntil!.Value)}.",
        _ => afterAuction,
    };

    /// <summary>Why an open group has not opened its auction, for suppliers, in place of an opening time that may have passed. Null: it opens on time.</summary>
    public static string? SupplierWaiting(WaitingFor? reason, string? more) => reason switch
    {
        WaitingFor.NoPriceLimit => "Bidding opens once a household gives a highest price.",
        WaitingFor.MoreHouseholds => $"Waiting for more households. Bidding opens once the group is big enough for a trip{(more is null ? "" : $", about {more} more")}.",
        _ => null,
    };

    /// <summary>The state of a group for members (product 7.2). The supplier's name only for viewers that may see it.</summary>
    public static string GroupText(Group group, decimal? live, int bids, string? supplierName, DateTimeOffset? acceptUntil, string? more = null)
    {
        switch (group.State)
        {
            case Data.GroupState.Open:
                return group.WaitingFor is { } waiting ? Waiting(waiting, more) : $"No price yet. You can join until {Time(group.ClosesAt)}.";
            case Data.GroupState.Auction:
                return bids == 0 || live is null
                    ? $"Waiting for the first bid. You can join until {Time(group.JoinUntil)} (a little later if bids come at the end)."
                    : $"Live price {PricePer(live.Value, group.Product.Unit)}. You can join until {Time(group.JoinUntil)} (a little later if bids come at the end).";
            case Data.GroupState.Answering:
                return $"Final price {PricePer(group.Price!.Value, group.Product.Unit)}. "
                    + (group.WinningBid?.Windows is { } windows ? $"{Flow.ServiceFlow.VisitText(windows)}. " : "") + $"Pay until {Time(group.AnswerUntil!.Value)}.";
            case Data.GroupState.Ordered:
                if (acceptUntil is { } until)
                    return $"Paid. Waiting for the supplier to confirm by {Time(until)}.";
                if (group.WinningBid?.Windows is { } visits)
                    return $"Ordered. {(supplierName is null ? "" : $"{supplierName}. ")}{Flow.ServiceFlow.VisitText(visits)}";
                return supplierName is null ? $"Ordered. Delivery on {Day(group.Day)}" : $"Ordered. {supplierName} delivers on {Day(group.WinningBid?.DeliveryDay ?? group.Day)}";
            case Data.GroupState.Done:
                return "Delivered.";
            default:
                return $"Stopped. {Stopped(group.StopReason ?? StopReason.NoWishes)}";
        }
    }
}
