using Ertad.Config;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Worker;

public sealed record NextEvent(DateTimeOffset At, string Text);

/// <summary>Everything that happens by time (TECHNICAL.md chapter 9). Each unit is a writer run of its own that checks again after the lock,
/// so each step can run twice without a second effect, and one broken unit does not stop the others.</summary>
public sealed class Ticker(IServiceScopeFactory scopes, Writer writer, AppClock clock, ILogger<Ticker> log)
{
    private const int ReminderHours = 4, DemoAnswerHours = 1;
    /// <summary>A supplier deadline that passed more than this before the run passed while the app was off.</summary>
    private static readonly TimeSpan OffMargin = TimeSpan.FromMinutes(2);
    private static readonly TimeOnly DayBeforeAt = new(10, 0), DemoHandoverAt = new(18, 0), DemoCollectAt = new(12, 0), LastDayAt = new(10, 0),
        DemoByHandUntil = new(20, 0);
    private static readonly WishState[] OneTimeActive = [WishState.Waiting, WishState.InGroup];
    private static readonly OrderState[] Coming = [OrderState.Ordered, OrderState.ReadyForPickup, OrderState.NobodyHome];
    private static readonly SupplierOrderState[] Delivers = [SupplierOrderState.Accepted, SupplierOrderState.Delivering];

    /// <summary>Taken by those who call <see cref="RunAsync"/>, so that only one run goes on at a time.</summary>
    public SemaphoreSlim Gate { get; } = new(1);

    public async Task RunAsync(CancellationToken ct = default)
    {
        var failed = new Dictionary<string, string>();
        var (lastTick, isDemo, seededOn) = await ReadAsync(async (db, _) => await db.Settings.Select(s => new ValueTuple<DateTimeOffset?, bool, DateOnly?>(s.LastTickAt, s.IsDemo, s.SeededOn)).SingleAsync());
        bool PassedWhileOff(DateTimeOffset deadline, DateTimeOffset now) => lastTick is { } l && l < deadline && deadline < now - OffMargin;

        async Task Each(string name, Func<AppDb, DateTimeOffset, Task<List<int>>> due, Func<Work, int, Task> step, Func<int, Actor>? actor = null)
        {
            foreach (var id in await ReadAsync(due))
                await Try(name, id, actor?.Invoke(id) ?? Actor.Time, work => step(work, id));
        }

        async Task Try(string name, int id, Actor actor, Func<Work, Task> step)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await writer.RunAsync(actor, step);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "The step for {Name} {Id} failed.", name, id);
                failed[$"{name}:{id}"] = $"{e.GetType().Name}: {e.Message}";
            }
        }

        // 0 demo plans
        if (isDemo)
        {
            foreach (var plan in await ReadAsync((db, now) => db.DemoBids.Where(d => d.DoneAt == null && d.At <= now).OrderBy(d => d.At).ThenBy(d => d.Id)
                         .Select(d => new { d.Id, UserId = db.Suppliers.Where(x => x.Id == d.SupplierId).Select(x => x.UserId).First(), d.SupplierId }).ToListAsync()))
                await Try("demoBid", plan.Id, new Actor(ActorKind.Supplier, plan.UserId, plan.SupplierId), work => DemoBid(work, plan.Id));
            foreach (var plan in await ReadAsync(DemoAnswers))
                await Try("demoAnswer", plan.WishId, new Actor(ActorKind.Member, plan.UserId), work => DemoAnswer(work, plan.WishId));
            foreach (var plan in await ReadAsync(DemoAccepts))
                await Try("demoAccept", plan.Id, new Actor(ActorKind.Supplier, plan.UserId, plan.SupplierId), async work =>
                {
                    var so = await SupplierOrderFlow.Load(work, plan.Id);
                    if (so.State == SupplierOrderState.WaitingToAccept)
                        await SupplierOrderFlow.Accept(work, so, await work.SupplierRow(plan.SupplierId));
                });
            // Handovers by plan from S on (D-3, 18) for every supplier, Kartli Fields included, so the demo goes on after S and nothing planned ends Not delivered:
            // orders at 18:00 of the delivery day, pickup orders still to collect at 12:00 of a later day (Nino's apples at S). Not the drop of a household
            // that hands over by hand on that day (Nino, S + 12: story step 6).
            if (seededOn is { } from)
                foreach (var plan in await ReadAsync((db, now) => ByPlan(db, now, from).Select(o => new { o.Id, o.SupplierOrder!.Supplier.UserId, o.SupplierOrder.SupplierId }).ToListAsync()))
                    await Try("demoHandover", plan.Id, new Actor(ActorKind.Supplier, plan.UserId, plan.SupplierId), async work =>
                    {
                        var order = await OrderFlow.Load(work, plan.Id);
                        if (order.State is OrderState.Ordered or OrderState.ReadyForPickup && order.NewWay is null)
                            await OrderFlow.Handover(work, order, await OrderFlow.CodeOf(work, order), order.Amount);
                    });
        }

        // 1 open and stop open groups
        await Each("group", (db, now) => db.Groups.Where(g => g.State == GroupState.Open && g.OpensAt <= now && g.ClosesAt > now).OrderBy(g => g.OpensAt).ThenBy(g => g.Id).Select(g => g.Id).ToListAsync(),
            async (w, id) => await GroupFlow.OpenAuction(w, await w.Group(id)));
        await Each("group", (db, now) => db.Groups.Where(g => g.State == GroupState.Open && g.ClosesAt <= now).OrderBy(g => g.ClosesAt).ThenBy(g => g.Id).Select(g => g.Id).ToListAsync(),
            async (w, id) => await GroupFlow.StopOpen(w, await w.Group(id)));
        // The demo after the story (D-3, 18): the seeded suppliers that act by plan switch their price lists on at S + 7, 00:00, so the marketplace goes on for weeks
        // by the normal rules. Rows switched on bid at once in live auctions (8.8).
        if (isDemo && seededOn is { } seeded && clock.GetUtcNow() >= DemoPriceListsOn(seeded))
            await Each("demoPriceList", (db, _) => db.PriceRows.Where(r => !r.On && db.Suppliers.Any(s => s.Id == r.SupplierId && s.DemoAccepts)).OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(),
                async (work, id) =>
                {
                    var row = await work.Db.PriceRows.SingleAsync(r => r.Id == id);
                    if (!row.On)
                        await PriceListFlow.SwitchRow(work, await work.SupplierRow(row.SupplierId), row, true);
                });
        // 2 end auctions
        await Each("group", (db, now) => db.Groups.Where(g => g.State == GroupState.Auction && g.EndsAt <= now).OrderBy(g => g.EndsAt).ThenBy(g => g.Id).Select(g => g.Id).ToListAsync(),
            async (w, id) => await GroupFlow.EndAuction(w, await w.Group(id)));
        // 3 end answers
        await Each("group", (db, now) => db.Groups.Where(g => g.State == GroupState.Answering && g.AnswerUntil <= now).OrderBy(g => g.AnswerUntil).ThenBy(g => g.Id).Select(g => g.Id).ToListAsync(),
            async (w, id) => await GroupFlow.EndAnswers(w, await w.Group(id)));
        // 4 accept and offer deadlines, start delivering
        await Each("supplierOrder", (db, now) => db.SupplierOrders.Where(s => s.State == SupplierOrderState.WaitingToAccept && s.AcceptUntil <= now).Select(s => s.Id).ToListAsync(),
            (w, id) => AcceptDeadline(w, id, PassedWhileOff));
        await Each("bid", (db, now) => db.Bids.Where(b => b.State == BidState.Offered && b.OfferUntil <= now).Select(b => b.Id).ToListAsync(), (w, id) => OfferDeadline(w, id, PassedWhileOff));
        await Each("supplierOrder", async (db, now) =>
        {
            var rows = await db.SupplierOrders.Where(s => s.State == SupplierOrderState.Accepted).Select(s => new { s.Id, s.Bid.DeliveryDay }).ToListAsync();
            return [.. rows.Where(r => Calendar.StartOf(r.DeliveryDay) <= now).Select(r => r.Id)];
        }, async (w, id) => await SupplierOrderFlow.StartDelivering(w, await SupplierOrderFlow.Load(w, id)));
        // 5 a new way not kept, not delivered, not collected, confirmed by time
        await Each("order", (db, now) => db.Orders.Where(o => o.State == OrderState.Ordered && o.NewWay != null && o.CancelUntil <= now).OrderBy(o => o.Id).Select(o => o.Id).ToListAsync(),
            async (w, id) => await OrderFlow.WayNotKept(w, await OrderFlow.Load(w, id)));
        await Each("order", async (db, now) =>
        {
            var today = Calendar.Day(now);
            var rows = await db.Orders.Where(o => (o.State == OrderState.Ordered || o.State == OrderState.NobodyHome) && Delivers.Contains(o.SupplierOrder!.State) && o.DeliveryDay < today)
                .Select(o => new { o.Id, o.DeliveryDay, o.SecondTryDay }).ToListAsync();
            return [.. rows.Where(o => OrderFlow.HandoverLimit(new Order { DeliveryDay = o.DeliveryDay, SecondTryDay = o.SecondTryDay }) <= now).Select(o => o.Id)];
        }, async (w, id) =>
        {
            var order = await OrderFlow.Load(w, id);
            await OrderFlow.NotDelivered(w, order, PassedWhileOff(OrderFlow.HandoverLimit(order), w.Now));
        });
        await Each("order", (db, now) => db.Orders.Where(o => o.State == OrderState.ReadyForPickup).Select(o => o.Id).ToListAsync(),
            async (w, id) => await OrderFlow.NotCollected(w, await OrderFlow.Load(w, id)));
        await Each("order", (db, now) => db.Orders.Where(o => o.State == OrderState.HandedOver).Select(o => o.Id).ToListAsync(),
            async (w, id) => await OrderFlow.AutoConfirm(w, await OrderFlow.Load(w, id)));
        // 6 problems by time
        await Each("problem", (db, now) => db.Problems.Where(p => p.State == ProblemState.Open && p.AnswerUntil <= now).Select(p => p.Id).ToListAsync(), async (w, id) =>
        {
            var problem = await ProblemFlow.Load(w, id);
            if (problem.State != ProblemState.Open || w.Now < problem.AnswerUntil)
                return;
            if (PassedWhileOff(problem.AnswerUntil, w.Now))
            {
                problem.AnswerUntil = Calendar.In(w.Now, w.RulesOf(problem.Order.Group).SupplierAnswerHours);
                await w.Supplier(problem.Order.SupplierOrder!.SupplierId, NotificationKind.ProblemReported, null, $"Problem: {problem.Order.Group.Product.Name}", n => $"{n} problems reported",
                    $"{problem.Order.Group.Product.Name}: Ertad was off for a while. Please answer by {Texts.Time(problem.AnswerUntil)}.", "/supplier/problems");
                return;
            }
            await ProblemFlow.Accept(w, problem, byTime: true);
        });
        await Each("problem", (db, now) => db.Problems.Where(p => p.State == ProblemState.Disputed && p.DecideUntil <= now).Select(p => p.Id).ToListAsync(), async (w, id) =>
        {
            var problem = await ProblemFlow.Load(w, id);
            if (problem.State == ProblemState.Disputed && problem.Order.PaidOutAt is null)
                await ProblemFlow.AutoDecide(w, problem);
        });
        await Each("problem", (db, now) => db.Problems.Where(p => p.State == ProblemState.PartOffered && p.PartUntil <= now).Select(p => p.Id).ToListAsync(), async (w, id) =>
        {
            var problem = await ProblemFlow.Load(w, id);
            if (problem.State == ProblemState.PartOffered && w.Now >= problem.PartUntil)
                await ProblemFlow.AcceptPart(w, problem, byTime: true);
        });
        // 7 payment chains due for a try (6.3), each with the payout of its order; then payouts
        await Each("payment", (db, now) => Payments.Payments.Unpaid(db).Where(p => p.NextTryAt <= now).OrderBy(p => p.NextTryAt).ThenBy(p => p.Id).Select(p => p.Id).ToListAsync(),
            (w, id) => OrderFlow.RetryPayment(w, id, byTime: true));
        // 7b one payout per supplier at 20:00 (6.5)
        await Each("supplier", (db, now) => PayoutFlow.SuppliersDue(db, now), (w, id) => PayoutFlow.Make(w, id));
        // 8 periods
        await Each("period", (db, now) => db.Periods.Where(p => p.State == PeriodState.Active && p.EndsAt <= now).OrderBy(p => p.EndsAt).Select(p => p.Id).ToListAsync(),
            async (w, id) => await PeriodFlow.RenewOrEnd(w, await w.Db.Periods.SingleAsync(p => p.Id == id)));
        await Each("period", (db, now) => db.Periods.Where(p => p.Kind == PeriodKind.Plus && p.ReviewedAt == null && p.EndsAt <= now).OrderBy(p => p.EndsAt).Select(p => p.Id).ToListAsync(),
            async (w, id) => await PeriodFlow.ReviewPlus(w, await w.Db.Periods.SingleAsync(p => p.Id == id)));
        // 9 lift suspensions
        await Each("supplier", (db, now) => db.Suppliers.Where(s => s.State == SupplierState.Suspended && s.SuspendedUntil <= now).Select(s => s.Id).ToListAsync(),
            async (w, id) => await SupplierFlow.Lift(w, await w.SupplierRow(id), byAdmin: false));
        // 10 subscriptions
        await Each("subscription", (db, now) =>
        {
            var today = Calendar.Day(now);
            return db.Subscriptions.Where(s => s.State == SubscriptionState.Paused && s.PausedUntil <= today).Select(s => s.Id).ToListAsync();
        }, async (w, id) =>
        {
            if (await w.FindSubscription(id) is { State: SubscriptionState.Paused } subscription && subscription.PausedUntil <= w.Today)
                await SubscriptionFlow.Resume(w, subscription);
        });
        await Each("subscription", SubscriptionsToMake, async (w, id) => await SubscriptionFlow.MakeWishes(w, (await w.FindSubscription(id))!));
        // 11 wishes
        await Each("wish", (db, now) =>
        {
            var today = Calendar.Day(now);
            return db.Wishes.Where(w => OneTimeActive.Contains(w.State) && w.SubscriptionId == null && (w.NeededBy < today || w.LastsUntil <= now)).OrderBy(w => w.Id).Select(w => w.Id).ToListAsync();
        }, EndWish);
        await Each("wish", (db, _) => db.Wishes.Where(w => w.State == WishState.Waiting && w.ProductId != null && w.SubscriptionId == null && w.Household.ClosedAt == null).OrderBy(w => w.Id)
            .Select(w => w.Id).ToListAsync(), async (w, id) => await Placement.Place(w, await Wish(w, id)));
        await Each("freeText", (db, now) =>
        {
            var made = now.AddDays(-WishFlow.FreeTextDays);
            return db.Wishes.Where(w => w.State == WishState.Waiting && w.ProductId == null && w.CreatedAt <= made).OrderBy(w => w.Id).Select(w => w.Id).ToListAsync();
        }, async (w, id) => await WishFlow.FreeTextByTime(w, await w.Db.Wishes.SingleAsync(x => x.Id == id)));
        // 12 reminders
        await Each("payReminder", (db, now) => db.Groups.Where(g => g.State == GroupState.Answering && g.RemindedAt == null && g.AnswerUntil > now && g.AnswerUntil <= now.AddHours(ReminderHours))
            .Select(g => g.Id).ToListAsync(), RemindPay);
        await Each("subscriptionSoon", SubscriptionsToTell, TellSubscription);
        await Each("lastDayToCollect", (db, _) => db.Orders.Where(o => o.State == OrderState.ReadyForPickup && !o.LastDayTold).OrderBy(o => o.Id).Select(o => o.Id).ToListAsync(),
            async (w, id) => await OrderFlow.LastDayToCollect(w, await OrderFlow.Load(w, id)));
        await Each("orderTomorrow", async (db, now) =>
        {
            var tomorrow = Calendar.Day(now).AddDays(1);
            return now < Calendar.At(tomorrow.AddDays(-1), DayBeforeAt) ? []
                : await db.Orders.Where(o => !o.ToldDayBefore && o.State == OrderState.Ordered && o.NewWay == null && o.DeliveryDay == tomorrow && Delivers.Contains(o.SupplierOrder!.State)).Select(o => o.Id).ToListAsync();
        }, TellTomorrow);
        await Each("supplierTomorrow", async (db, now) =>
        {
            var tomorrow = Calendar.Day(now).AddDays(1);
            return now < Calendar.At(tomorrow.AddDays(-1), DayBeforeAt) ? []
                : await db.SupplierOrders.Where(s => !s.ToldDayBefore && s.State == SupplierOrderState.Accepted && s.Bid.DeliveryDay == tomorrow).Select(s => s.Id).ToListAsync();
        }, TellSupplierTomorrow);
        await Each("wishEnding", (db, now) =>
        {
            var soon = now.AddDays(WishFlow.TellEndingDays);
            return db.Wishes.Where(w => OneTimeActive.Contains(w.State) && w.LastsUntil > now && w.LastsUntil <= soon && w.EndingToldFor != w.LastsUntil).OrderBy(w => w.Id).Select(w => w.Id).ToListAsync();
        }, TellEnding);
        // 14 reconciliation once a night (6.7); before 13, which writes the time of this run
        await Try("reconcile", 0, Actor.Time, Reconcile.IfDue);
        // 13 checkouts, request log, errors, last tick
        await Try("checkouts", 0, Actor.Time, CheckoutFlow.Expire);
        await CleanAsync(failed);
    }

    // ---- Deadlines of suppliers (days off, chapter 9) ----

    private static async Task AcceptDeadline(Work work, int id, Func<DateTimeOffset, DateTimeOffset, bool> passedWhileOff)
    {
        var so = await SupplierOrderFlow.Load(work, id);
        if (so.State != SupplierOrderState.WaitingToAccept || so.AcceptUntil is not { } until || work.Now < until)
            return;
        if (passedWhileOff(until, work.Now))
        {
            var moved = Calendar.In(work.Now, work.RulesOf(so.Group).AcceptHours);
            if (Calendar.TooLate(moved, so.Bid.DeliveryDay))
            {
                await SupplierOrderFlow.Cancel(work, so, RefundReason.TooLate);
                return;
            }
            so.AcceptUntil = moved;
            await work.Supplier(so.SupplierId, NotificationKind.OrderToAccept, null, $"Accept: {so.Group.Product.Name}", n => $"{n} orders to accept",
                $"Ertad was off for a while. You can accept {so.Group.Product.Name} until {Texts.Time(moved)}.", $"/supplier/orders/{so.Id}");
            return;
        }
        await SupplierOrderFlow.Decline(work, so, so.Supplier, byTime: true);
    }

    private static async Task OfferDeadline(Work work, int id, Func<DateTimeOffset, DateTimeOffset, bool> passedWhileOff)
    {
        var bid = await work.Db.Bids.Include(b => b.Supplier).SingleAsync(b => b.Id == id);
        if (bid.State != BidState.Offered || work.Now < bid.OfferUntil)
            return;
        var so = await SupplierOrderFlow.Load(work, await work.Db.SupplierOrders.Where(s => s.GroupId == bid.GroupId).Select(s => s.Id).SingleAsync());
        if (passedWhileOff(bid.OfferUntil!.Value, work.Now))
        {
            var moved = Calendar.In(work.Now, work.RulesOf(so.Group).TakeoverHours);
            if (!Calendar.TooLate(moved, bid.DeliveryDay))
            {
                bid.OfferUntil = moved;
                await work.Supplier(bid.SupplierId, NotificationKind.TakeoverOffered, null, $"Take over: {so.Group.Product.Name}", n => $"{n} orders to take over",
                    $"Ertad was off for a while. You can take over {so.Group.Product.Name} until {Texts.Time(moved)}.", $"/supplier/orders/{so.Id}");
                return;
            }
        }
        await SupplierOrderFlow.Decline(work, so, bid.Supplier, byTime: true);
    }

    // ---- Wishes and subscriptions ----

    private static Task<Data.Wish> Wish(Work work, int id) =>
        work.Db.Wishes.Include(w => w.Product).Include(w => w.Household).Include(w => w.Group).Include(w => w.Subscription).SingleAsync(w => w.Id == id);

    private static async Task EndWish(Work work, int id)
    {
        var wish = await Wish(work, id);
        if (!OneTimeActive.Contains(wish.State) || !(wish.NeededBy < work.Today || wish.LastsUntil <= work.Now))
            return;
        await WishFlow.End(work, wish, WishEnd.DatePassed, wish.NeededBy is null ? $"{work.Rules.WishDays} days passed without a delivery. You can wish for it again." : null);
    }

    private static async Task<List<int>> SubscriptionsToMake(AppDb db, DateTimeOffset now)
    {
        var today = Calendar.Day(now);
        var rows = await db.Subscriptions.Where(s => s.State == SubscriptionState.Active && s.Household.ClosedAt == null).OrderBy(s => s.Id)
            .Select(s => new { s.Id, s.Rhythm, s.Household.Area.FirstDeliveryDay, Done = s.Days.Where(d => d.Day >= today && (d.WishesMadeAt != null || d.SkippedAt != null)).Select(d => d.Day).ToList() })
            .ToListAsync();
        return [.. rows.Where(s => SubscriptionFlow.OpenDays(s.Rhythm, s.FirstDeliveryDay, now).Any(d => !s.Done.Contains(d))).Select(s => s.Id)];
    }

    // ---- Reminders ----

    private static async Task RemindPay(Work work, int id)
    {
        var group = await work.Group(id);
        if (group.State != GroupState.Answering || group.RemindedAt is not null || work.Now >= group.AnswerUntil)
            return;
        group.RemindedAt = work.Now;
        foreach (var wish in await work.Wishes(group, WishState.Asked))
            await work.Member(wish.HouseholdId, NotificationKind.PayReminder, group.Day, $"{group.Product.Name}: pay soon", n => $"{n} prices to pay soon",
                $"{group.Product.Name}: {Texts.PricePer(group.Price!.Value, group.Product.Unit)}. Pay until {Texts.Time(group.AnswerUntil!.Value)}. No answer means no.", "/pay");
    }

    private static Task<List<int>> SubscriptionsToTell(AppDb db, DateTimeOffset now) =>
        db.Subscriptions.Where(s => s.State == SubscriptionState.Active && s.Days.Any(d => d.ToldAt == null && d.SkippedAt == null && d.WishesMadeAt != null && d.Day > DateOnly.FromDateTime(now.UtcDateTime)))
            .OrderBy(s => s.Id).Select(s => s.Id).ToListAsync();

    private static async Task TellSubscription(Work work, int id)
    {
        var subscription = (await work.FindSubscription(id))!;
        foreach (var day in subscription.Days.Where(d => d.ToldAt is null && d.SkippedAt is null && d.WishesMadeAt is not null
            && SubscriptionFlow.Closes(d.Day).AddDays(-2) <= work.Now && work.Now < SubscriptionFlow.Closes(d.Day)).ToList())
        {
            day.ToldAt = work.Now;
            var products = (await SubscriptionFlow.Wishes(work, subscription, day.Day)).Count;
            if (products > 0)
                await work.Member(subscription.HouseholdId, NotificationKind.SubscriptionSoon, day.Day, $"Next delivery {Texts.Day(day.Day)}", _ => $"Next delivery {Texts.Day(day.Day)}",
                    $"{subscription.Name}: {Texts.Products(products)}. Change it until {Texts.Time(SubscriptionFlow.Closes(day.Day))}.", $"/subscriptions/{subscription.Id}");
        }
    }

    private static async Task TellTomorrow(Work work, int id)
    {
        var order = await OrderFlow.Load(work, id);
        if (order.ToldDayBefore || order.State != OrderState.Ordered || order.NewWay is not null) // a new way is told once kept
            return;
        order.ToldDayBefore = true;
        var point = order.PickupPointId is { } p ? await work.Db.PickupPoints.SingleAsync(x => x.Id == p) : null;
        await work.Member(order.HouseholdId, NotificationKind.Tomorrow, order.DeliveryDay, $"Tomorrow: {order.Group.Product.Name}", n => $"{n} deliveries tomorrow",
            $"{order.Group.Product.Name}, {order.SupplierOrder!.Supplier.Name}: {(order.Way == Way.Door ? Texts.WayText(order.Way, order.DeliveryDay!.Value, order.DoorFrom, order.DoorTo, null) : Texts.CollectFrom(order.DeliveryDay!.Value, point))}. Your code: {Texts.Code(await OrderFlow.CodeOf(work, order))}.", $"/orders/{order.Id}");
    }

    private static async Task TellSupplierTomorrow(Work work, int id)
    {
        var so = await SupplierOrderFlow.Load(work, id);
        if (so.ToldDayBefore || so.State != SupplierOrderState.Accepted)
            return;
        so.ToldDayBefore = true;
        var orders = await work.Db.Orders.Where(o => o.SupplierOrderId == so.Id).ToListAsync();
        var (quantity, households) = SupplierOrderFlow.ToDeliver(so, orders);
        var waiting = orders.Where(o => o.State == OrderState.Ordered && o.NewWay is not null).ToList();
        var mayDrop = waiting.Count == 0 ? ""
            : $" Of these, {Texts.Households(waiting.Count)} ({Texts.Amount(waiting.Sum(o => o.Amount), so.Group.Product.Unit)}) can still drop out until {Texts.Time(waiting.Max(o => o.CancelUntil!.Value))}.";
        await work.Supplier(so.SupplierId, NotificationKind.DeliveryTomorrow, so.Bid.DeliveryDay, "Deliveries tomorrow", n => "Deliveries tomorrow",
            $"{so.Group.Product.Name}, {so.Group.Area.Name}: {Texts.Amount(quantity, so.Group.Product.Unit)} for {Texts.Households(households)} on {Texts.Day(so.Bid.DeliveryDay)}.{mayDrop}", $"/supplier/orders/{so.Id}");
    }

    private static async Task TellEnding(Work work, int id)
    {
        var wish = await Wish(work, id);
        if (!OneTimeActive.Contains(wish.State) || wish.LastsUntil is not { } until || wish.EndingToldFor == until)
            return;
        wish.EndingToldFor = until;
        var name = wish.Product?.Name ?? $"\"{wish.FreeText}\"";
        await work.Member(wish.HouseholdId, NotificationKind.WishEnding, null, $"Do you still want {name}?", n => $"Do you still want these {n} things?",
            $"{name}: the wish ends on {Texts.Time(until)}. You can keep it for {work.Rules.WishDays} more days.", "/list");
    }

    // ---- Planned actions of the demo (chapter 18) ----

    private static async Task DemoBid(Work work, int id)
    {
        var plan = await work.Db.DemoBids.SingleAsync(d => d.Id == id);
        if (plan.DoneAt is not null)
            return;
        plan.DoneAt = work.Now;
        await work.Save();
        var group = await work.Group(plan.GroupId);
        var supplier = await work.SupplierRow(plan.SupplierId);
        var door = plan.Door && supplier.DoorFrom is { } from && supplier.DoorTo is { } to ? new Contract.Window(from, to) : null;
        try
        {
            await BidFlow.Place(work, group, supplier, new Contract.BidInput(plan.Price, plan.Steps, plan.Minimum, plan.DeliveryDay, door, plan.PickupPointId, Confirmed: true));
        }
        catch (DomainException e)
        {
            work.History($"planned bid of {Texts.Price(plan.Price)} refused: {e.Message}", group: group.Id, supplier: supplier.Id); // done, as chapter 18 says
        }
    }

    /// <summary>When the seeded price lists of suppliers that act by plan are switched on: S + 7, 00:00, after the story's auctions ended (D-3).</summary>
    public static DateTimeOffset DemoPriceListsOn(DateOnly seededOn) => Calendar.StartOf(seededOn.AddDays(7));

    private sealed record AnswerPlan(int WishId, int UserId);

    private static async Task<List<AnswerPlan>> DemoAnswers(AppDb db, DateTimeOffset now)
    {
        var rows = await db.Wishes.Where(w => w.State == WishState.Asked && (w.DemoAnswer ?? w.Household.DemoAnswer) != null && (w.DemoAnswer ?? w.Household.DemoAnswer) != Data.DemoAnswer.None
                && w.Group!.State == GroupState.Answering && w.Group.AnswerUntil > now)
            .Select(w => new { w.Id, w.Group!.AnswerUntil, w.Group.Rules, UserId = w.Household.Members.OrderBy(m => m.Id).Select(m => m.Id).First() }).ToListAsync();
        return [.. rows.Where(r => r.AnswerUntil!.Value.AddHours(-(r.Rules ?? Rules.Default).AnswerHours + DemoAnswerHours) <= now).Select(r => new AnswerPlan(r.Id, r.UserId))];
    }

    private static async Task DemoAnswer(Work work, int wishId)
    {
        var wish = await work.Db.Wishes.Include(w => w.Household).Include(w => w.Product).Include(w => w.Group!.WinningBid).Include(w => w.Group!.Product)
            .SingleAsync(w => w.Id == wishId);
        if (wish.State != WishState.Asked)
            return;
        if ((wish.DemoAnswer ?? wish.Household.DemoAnswer) == Data.DemoAnswer.No)
        {
            await WishFlow.SayNo(work, wish, keepWish: true);
            return;
        }
        var card = wish.Household.CardRef ?? await work.Payments.Test.AddMethod(MethodKind.Card, $"household:{wish.HouseholdId}");
        var ways = WishFlow.Ways(wish.Group!.WinningBid!);
        var way = ways.Contains(wish.Household.Prefers) && (wish.Household.Prefers == Way.Pickup || wish.Household.Address is not null) ? wish.Household.Prefers : ways.Contains(Way.Pickup) ? Way.Pickup : ways[0];
        if (await WishFlow.Pay(work, wish, new CheckoutItem(wish.Id, wish.Group.Price!.Value, wish.Amount!.Value, way), card) is not null)
            await WishFlow.SayNo(work, wish, keepWish: true); // as a No: keeps the demo moving
    }

    /// <summary>Orders handed over by plan at this time (D-3): Ordered from 18:00 of a delivery day from S on, Ready for pickup from 12:00 of a day from S on.
    /// Only suppliers of the seed (created before S 10:00): a supplier a visitor signs up in the demo acts by hand. The presenter's drop (story step 6) waits
    /// for the hand until 20:00 of its day (the end of its 17–20 window) and is then handed over by plan, so a skipped step gives Kartli no missed mark.</summary>
    public static IQueryable<Order> ByPlan(AppDb db, DateTimeOffset now, DateOnly seededOn)
    {
        var handoverDay = Calendar.Day(now.Add(-DemoHandoverAt.ToTimeSpan()));
        var byHandDay = Calendar.Day(now.Add(-DemoByHandUntil.ToTimeSpan()));
        var collectDay = Calendar.Day(now.Add(-DemoCollectAt.ToTimeSpan()));
        var seededAt = Calendar.At(seededOn, Seed.Demo.SeedTime);
        return db.Orders.Where(o => o.SupplierOrder!.State == SupplierOrderState.Delivering && o.NewWay == null && o.SupplierOrder.Supplier.CreatedAt < seededAt
                && (o.Household.DemoByHandDay == null || o.Household.DemoByHandDay != o.DeliveryDay || o.SupplierOrder.Supplier.DemoAccepts || o.DeliveryDay <= byHandDay)
                && (o.State == OrderState.Ordered && o.DeliveryDay >= seededOn && o.DeliveryDay <= handoverDay
                    || o.State == OrderState.ReadyForPickup && collectDay >= seededOn && o.DeliveryDay <= collectDay))
            .OrderBy(o => o.Id);
    }

    private sealed record AcceptPlan(int Id, int UserId, int SupplierId);

    private static async Task<List<AcceptPlan>> DemoAccepts(AppDb db, DateTimeOffset now)
    {
        var due = now.AddHours(-DemoAnswerHours);
        var winners = await db.SupplierOrders.Where(s => s.State == SupplierOrderState.WaitingToAccept && s.Supplier.DemoAccepts && !s.Supplier.AutoAccept && s.Supplier.State == SupplierState.Active
                && s.PlacedAt <= due && !db.PassOns.Any(p => p.SupplierOrderId == s.Id))
            .Select(s => new AcceptPlan(s.Id, s.Supplier.UserId, s.SupplierId)).ToListAsync();
        var offered = await db.Bids.Where(b => b.State == BidState.Offered && b.Supplier.DemoAccepts && b.OfferedAt <= due)
            .Select(b => new AcceptPlan(db.SupplierOrders.Where(s => s.GroupId == b.GroupId).Select(s => s.Id).First(), b.Supplier.UserId, b.SupplierId)).ToListAsync();
        return [.. winners, .. offered];
    }

    // ---- Errors and old rows ----

    /// <summary>Keeps the errors of this run, forgets those that are over, deletes old request log rows and writes the time of this run.</summary>
    private async Task CleanAsync(Dictionary<string, string> failed) =>
        await writer.RunAsync(Actor.Time, async work =>
        {
            await work.Db.RequestLog.Where(r => r.CreatedAt < work.Now.AddDays(-1)).ExecuteDeleteAsync();
            var errors = await work.Db.JobErrors.ToListAsync();
            work.Db.RemoveRange(errors.Where(e => !failed.ContainsKey(e.Key)));
            foreach (var (key, text) in failed)
                if (errors.SingleOrDefault(e => e.Key == key) is { } row)
                    row.Text = text;
                else
                    work.Db.Add(new JobError { Key = key, Text = text, At = work.Now });
            work.Settings.LastTickAt = work.Now;
        });

    private async Task<T> ReadAsync<T>(Func<AppDb, DateTimeOffset, Task<T>> query)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        db.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        return await query(db, clock.GetUtcNow());
    }

    // ---- The next event ----

    public Task<NextEvent?> NextEventAsync(DateTimeOffset after) => ReadAsync((db, _) => NextEventAsync(db, after));

    /// <summary>The earliest time strictly after this one at which a step has something to do.</summary>
    public static async Task<NextEvent?> NextEventAsync(AppDb db, DateTimeOffset after)
    {
        NextEvent? next = null;
        void Add(DateTimeOffset? at, Func<string> text)
        {
            if (at > after && (next is null || at < next.At))
                next = new NextEvent(at.Value, text());
        }
        var settings = await db.Settings.AsNoTracking().SingleAsync();
        var rules = settings.Rules;

        var groups = await db.Groups.Where(g => g.State == GroupState.Open || g.State == GroupState.Auction || g.State == GroupState.Answering)
            .Select(g => new { g.State, g.OpensAt, g.ClosesAt, g.EndsAt, g.AnswerUntil, g.RemindedAt, g.WaitingFor, g.Product.Name }).ToListAsync();
        foreach (var g in groups)
        {
            if (g.State == GroupState.Open)
            {
                if (g.WaitingFor is null)
                    Add(g.OpensAt, () => $"The auction for {g.Name} opens");
                Add(g.ClosesAt, () => $"Joining {g.Name} ends");
            }
            if (g.State == GroupState.Auction)
            {
                if (settings.IsDemo)
                    Add(g.EndsAt!.Value.AddMinutes(-3), () => $"The auction for {g.Name} ends in 3 minutes");
                Add(g.EndsAt, () => $"The auction for {g.Name} ends");
            }
            if (g.State == GroupState.Answering)
            {
                Add(g.AnswerUntil, () => $"Paying for {g.Name} ends");
                if (g.RemindedAt is null)
                    Add(g.AnswerUntil!.Value.AddHours(-ReminderHours), () => $"Members are reminded to pay for {g.Name}");
                if (settings.IsDemo)
                    Add(g.AnswerUntil!.Value.AddHours(-rules.AnswerHours + DemoAnswerHours), () => $"Neighbours answer for {g.Name}");
            }
        }
        if (settings.IsDemo)
        {
            Add(await db.DemoBids.Where(d => d.DoneAt == null && d.At > after).MinAsync(d => (DateTimeOffset?)d.At), () => "A supplier bids");
            if (settings.SeededOn is { } seeded && await db.PriceRows.AnyAsync(r => !r.On && db.Suppliers.Any(s => s.Id == r.SupplierId && s.DemoAccepts)))
                Add(DemoPriceListsOn(seeded), () => "Suppliers switch their price lists on");
            var placedAfter = after.AddHours(-DemoAnswerHours); // as DemoAccepts: only orders whose hour is still to come
            Add((await db.SupplierOrders.Where(s => s.State == SupplierOrderState.WaitingToAccept && s.Supplier.DemoAccepts && !s.Supplier.AutoAccept && s.Supplier.State == SupplierState.Active
                    && s.PlacedAt > placedAfter && !db.PassOns.Any(p => p.SupplierOrderId == s.Id)).MinAsync(s => (DateTimeOffset?)s.PlacedAt))?.AddHours(DemoAnswerHours),
                () => "A supplier accepts");
            Add((await db.Bids.Where(b => b.State == BidState.Offered && b.Supplier.DemoAccepts && b.OfferedAt > placedAfter).MinAsync(b => b.OfferedAt))?.AddHours(DemoAnswerHours),
                () => "A supplier takes over");
            if (settings.SeededOn is { } s)
            {
                var seededAt = Calendar.At(s, Seed.Demo.SeedTime);
                var all = db.Orders.Where(o => (o.SupplierOrder!.State == SupplierOrderState.Accepted || o.SupplierOrder.State == SupplierOrderState.Delivering) && o.NewWay == null
                    && o.SupplierOrder.Supplier.CreatedAt < seededAt);
                var byHand = all.Where(o => o.Household.DemoByHandDay == o.DeliveryDay && !o.SupplierOrder!.Supplier.DemoAccepts);
                var planned = all.Where(o => o.Household.DemoByHandDay == null || o.Household.DemoByHandDay != o.DeliveryDay || o.SupplierOrder!.Supplier.DemoAccepts);
                foreach (var day in await planned.Where(o => o.State == OrderState.Ordered && o.DeliveryDay >= s).Select(o => o.DeliveryDay!.Value).Distinct().ToListAsync())
                    Add(Calendar.At(day, DemoHandoverAt), () => "Suppliers hand over");
                foreach (var day in await byHand.Where(o => o.State == OrderState.Ordered && o.DeliveryDay >= s).Select(o => o.DeliveryDay!.Value).Distinct().ToListAsync())
                    Add(Calendar.At(day, DemoByHandUntil), () => "The drop left for you to hand over is handed over by plan");
                foreach (var day in await planned.Where(o => o.State == OrderState.ReadyForPickup).Select(o => o.DeliveryDay!.Value).Distinct().ToListAsync())
                {
                    var today = Calendar.At(Calendar.Day(after), DemoCollectAt);
                    var soonest = today > after ? today : Calendar.At(Calendar.Day(after).AddDays(1), DemoCollectAt);
                    var first = Calendar.At(day < s ? s : day, DemoCollectAt);
                    Add(first > soonest ? first : soonest, () => "Neighbours collect");
                }
            }
        }
        Add(await db.SupplierOrders.Where(s => s.State == SupplierOrderState.WaitingToAccept && s.AcceptUntil > after).MinAsync(s => s.AcceptUntil), () => "The time to accept an order ends");
        Add(await db.Bids.Where(b => b.State == BidState.Offered && b.OfferUntil > after).MinAsync(b => b.OfferUntil), () => "The time to take over an order ends");
        foreach (var day in await db.SupplierOrders.Where(s => s.State == SupplierOrderState.Accepted).Select(s => s.Bid.DeliveryDay).Distinct().ToListAsync())
        {
            Add(Calendar.StartOf(day), () => $"Delivery day {Texts.Day(day)} starts");
            Add(Calendar.At(day.AddDays(-1), DayBeforeAt), () => $"Reminders for {Texts.Day(day)}");
        }
        foreach (var o in await db.Orders.Where(o => Coming.Contains(o.State) || o.State == OrderState.HandedOver).Select(o => new { o.State, o.DeliveryDay, o.SecondTryDay, o.HandedOverAt, Open = o.PickupPoint == null ? null : o.PickupPoint.OpenDays }).Distinct().ToListAsync())
        {
            if (o.State is OrderState.Ordered or OrderState.NobodyHome)
                Add(OrderFlow.HandoverLimit(new Order { DeliveryDay = o.DeliveryDay, SecondTryDay = o.SecondTryDay }), () => "Orders not handed over count as not delivered");
            if (o.State == OrderState.ReadyForPickup)
            {
                Add(Calendar.CollectUntil(o.DeliveryDay!.Value, rules, o.Open), () => "The pickup time ends");
                Add(Calendar.At(Calendar.LastCollectDay(o.DeliveryDay.Value, rules, o.Open), LastDayAt), () => "Members are reminded of the last day to collect");
            }
            if (o.State == OrderState.HandedOver)
                Add(o.HandedOverAt!.Value.AddHours(rules.ConfirmWithoutCodeHours), () => "An order handed over without code is confirmed");
        }
        if (await db.Orders.Where(o => (o.State == OrderState.Confirmed || o.State == OrderState.NotCollected) && o.PaidOutAt == null && o.PayoutId == null).MinAsync(o => o.ReportUntil) is { } report)
            Add(Calendar.PayoutAt(report > after ? report : after.AddTicks(1)), () => "Payouts are made");
        Add(await db.Orders.Where(o => o.State == OrderState.Ordered && o.NewWay != null && o.CancelUntil > after).MinAsync(o => o.CancelUntil), () => "The time to keep a new delivery way ends");
        Add(await Payments.Payments.Unpaid(db).Where(p => p.NextTryAt > after).MinAsync(p => p.NextTryAt), () => "A failed payment is tried again");
        Add(await db.Problems.Where(p => p.State == ProblemState.Open && p.AnswerUntil > after).MinAsync(p => (DateTimeOffset?)p.AnswerUntil), () => "The time to answer a problem ends");
        Add(await db.Problems.Where(p => p.State == ProblemState.PartOffered && p.PartUntil > after).MinAsync(p => p.PartUntil), () => "The time to answer a part offered ends");
        Add(await db.Problems.Where(p => p.State == ProblemState.Disputed && p.DecideUntil > after).MinAsync(p => p.DecideUntil), () => "The time to decide a problem ends");
        Add(await db.Periods.Where(p => p.State == PeriodState.Active && p.EndsAt > after).MinAsync(p => (DateTimeOffset?)p.EndsAt), () => "A plan period ends");
        Add(await db.Suppliers.Where(s => s.State == SupplierState.Suspended && s.SuspendedUntil > after).MinAsync(s => s.SuspendedUntil), () => "A suspension ends");

        foreach (var day in await db.Subscriptions.Where(s => s.State == SubscriptionState.Paused && s.PausedUntil != null).Select(s => s.PausedUntil!.Value).Distinct().ToListAsync())
            Add(Calendar.StartOf(day), () => "A paused subscription goes on");
        foreach (var s in await db.Subscriptions.Where(s => s.State == SubscriptionState.Active).Select(s => new { s.Rhythm, s.Household.Area.FirstDeliveryDay }).Distinct().ToListAsync())
        {
            var day = Calendar.DeliveryDays(s.FirstDeliveryDay, Calendar.Day(after))
                .First(d => Calendar.MakeWishesAt(d, false, Rules.Default) > after && Calendar.Fits(s.Rhythm, Calendar.DayNumber(s.FirstDeliveryDay, d)));
            Add(Calendar.MakeWishesAt(day, false, Rules.Default), () => $"Subscriptions make their wishes for {Texts.Day(day)}");
        }
        foreach (var day in await db.Subscriptions.Where(s => s.State == SubscriptionState.Active).SelectMany(s => s.Days)
                     .Where(d => d.ToldAt == null && d.SkippedAt == null && d.WishesMadeAt != null).Select(d => d.Day).Distinct().ToListAsync())
            Add(SubscriptionFlow.Closes(day).AddDays(-2), () => $"Members are told about their next delivery {Texts.Day(day)}");

        var oneTime = db.Wishes.Where(w => OneTimeActive.Contains(w.State) && w.SubscriptionId == null);
        foreach (var day in await oneTime.Where(w => w.NeededBy != null).Select(w => w.NeededBy!.Value).Distinct().ToListAsync())
            Add(Calendar.StartOf(day.AddDays(1)), () => "The date of a wish has passed");
        Add(await oneTime.Where(w => w.LastsUntil > after).MinAsync(w => w.LastsUntil), () => "A wish ends");
        Add((await db.Wishes.Where(w => w.State == WishState.Waiting && w.ProductId == null).MinAsync(w => (DateTimeOffset?)w.CreatedAt))?.AddDays(WishFlow.FreeTextDays), () => "A free text wish is answered by itself");
        var telling = after.AddDays(WishFlow.TellEndingDays);
        Add((await oneTime.Where(w => w.LastsUntil > telling && w.EndingToldFor != w.LastsUntil).MinAsync(w => w.LastsUntil))?.AddDays(-WishFlow.TellEndingDays),
            () => "A member is asked if a wish is still wanted");
        return next;
    }
}
