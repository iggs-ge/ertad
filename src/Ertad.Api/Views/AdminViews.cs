using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>What the admin sees (TECHNICAL.md 16): all, read. Household address and phone only on supplier order pages and problems.</summary>
public static class AdminViews
{
    private const int Newest = 50;

    // ---- Overview ----

    public static async Task<C.Overview> Overview(View v, DateOnly? fromDay, DateOnly? toDay)
    {
        var to = toDay ?? v.Today;
        var from = fromDay ?? to.AddDays(-29);
        var (start, end) = (Calendar.StartOf(from), Calendar.EndOf(to));
        var payments = await v.Db.Payments.Where(p => p.State == PaymentState.Succeeded && p.CreatedAt >= start && p.CreatedAt < end).Select(p => new { p.Kind, p.Amount, p.SupplierId, p.HouseholdId })
            .ToListAsync();
        decimal Sum(PaymentKind kind) => payments.Where(p => p.Kind == kind).Sum(p => p.Amount);
        var ended = await v.Db.Groups.Where(g => g.EndedAt >= start && g.EndedAt < end || g.OrderedAt >= start && g.OrderedAt < end).Select(g => new { g.State, g.StopReason, g.OrderedAt }).ToListAsync();
        var auctions = await v.Db.Groups.Where(g => g.EndsAt >= start && g.EndsAt < end && g.Rules != null).Select(g => g.Id).ToListAsync();
        var bids = await v.Db.Bids.CountAsync(b => auctions.Contains(b.GroupId));
        var commission = await v.Db.Orders.Where(o => o.PaidOutAt >= start && o.PaidOutAt < end).SumAsync(o => o.Commission ?? 0);
        var saved = (await Savings.Rows(v, null, start, end)).Where(r => r.Kind == C.SavingsKind.Order).Sum(r => r.Saved ?? 0);
        var plans = payments.Where(p => p.Kind == PaymentKind.Charge && p.SupplierId != null).Sum(p => p.Amount);
        var plusFees = payments.Where(p => p.Kind == PaymentKind.Charge && p.HouseholdId != null).Sum(p => p.Amount);
        var returns = Sum(PaymentKind.PlusReturn) + await v.Db.Orders.Where(o => o.PaidOutAt >= start && o.PaidOutAt < end).SumAsync(o => o.PlusReturn ?? 0)
            - await v.Db.Payments.Where(p => p.Kind == PaymentKind.PlusReturn && p.State == PaymentState.Succeeded && p.CreatedAt >= start && p.CreatedAt < end)
                .Join(v.Db.Orders.Where(o => o.PaidOutAt >= start && o.PaidOutAt < end), p => p.OrderId, o => o.Id, (p, o) => p.Amount).SumAsync();
        var listBids = await v.Db.Bids.CountAsync(b => auctions.Contains(b.GroupId) && b.PriceRowId != null);
        var stillHeld = await v.Db.Orders.Where(o => o.HeldBy != null && o.PaidOutAt == null && o.State != OrderState.Refunded && o.State != OrderState.Released)
            .SumAsync(o => o.Total - o.Refunded - o.Disputed);
        var disputes = await v.Db.CardDisputes.Where(d => d.CreatedAt >= start && d.CreatedAt < end).Select(d => new { d.AfterPayout, d.State, d.Commission }).ToListAsync();
        var debts = await v.Db.SupplierCharges.Where(c => (c.Kind == ChargeKind.CardDispute || c.Kind == ChargeKind.EarlySettle) && c.EndedAt == null && c.Covered < c.Amount).SumAsync(c => c.Amount - c.Covered);
        var fees = await v.Db.SupplierCharges.Where(c => c.Kind == ChargeKind.ExtraWinFee && c.CreatedAt >= start && c.CreatedAt < end).SumAsync(c => c.Amount);
        var reversed = disputes.Where(d => d.AfterPayout && d.State != DisputeState.ForSupplier).Sum(d => d.Commission);
        var taken = await v.Db.Orders.CountAsync(o => o.TakenAt >= start && o.TakenAt < end);
        var operations = await v.Db.Payments.CountAsync(p => p.CreatedAt >= start && p.CreatedAt < end && p.CalledAt != null
            && p.Kind != PaymentKind.Charge && p.Kind != PaymentKind.Answer);
        var stoppedEnded = await v.Db.Groups.Where(g => g.State == GroupState.Stopped && g.StopReason != null && g.EndedAt >= start && g.EndedAt < end)
            .Select(g => new { g.EndedAt, g.StopReason }).ToListAsync();
        // Captains (M-13.4, M-13.6, R-9): what Ertad paid for captain misses and captain-drop disputes, what a captain's "I was at home" moved to it, and Plus waived.
        var captainMisses = await v.Db.Payments.Where(p => p.Kind == PaymentKind.Refund && p.Reason == RefundReason.CaptainMiss && p.State == PaymentState.Succeeded
            && p.CreatedAt >= start && p.CreatedAt < end).SumAsync(p => p.Amount);
        var captainDisputes = await v.Db.CardDisputes.Where(d => d.FromErtad && d.State == DisputeState.ForHousehold && d.DecidedAt >= start && d.DecidedAt < end).SumAsync(d => d.Amount);
        var wasHome = (await v.Db.Problems.Where(p => p.CaptainId != null && p.Kind == ProblemKind.WasAtHome && p.DecidedBy != DecidedBy.Captain && p.Refund > 0
                && p.Order.CaptainMiss && p.Order.PaidOutAt >= start && p.Order.PaidOutAt < end)
            .Select(p => new { p.OrderId, Refund = p.Refund!.Value, Kept = p.Order.Total - p.Order.Refunded - p.Order.Disputed }).ToListAsync())
            .GroupBy(p => p.OrderId).Sum(g => Math.Min(g.Sum(p => p.Refund), g.First().Kept));
        var captainRefunds = wasHome - captainMisses - captainDisputes;
        var captainPlus = await v.Db.Periods.CountAsync(p => p.Kind == PeriodKind.Plus && p.Waived && p.StartsAt >= start && p.StartsAt < end) * v.Rules.PlusFee;
        var captains = await v.Db.Orders.Where(o => o.CaptainId != null && o.TakenAt >= start && o.TakenAt < end).Select(o => o.CaptainId).Distinct().CountAsync();
        var payers = await v.Db.Orders.Where(o => o.PayerId != null && o.TakenAt >= start && o.TakenAt < end).Select(o => o.PayerId).Distinct().CountAsync();
        var businesses = await v.Db.Orders.Where(o => o.Household.Kind == HouseholdKind.Business && o.TakenAt >= start && o.TakenAt < end)
            .Select(o => o.HouseholdId).Distinct().CountAsync();
        // P-22: early-payout fees of orders settled in this time, and the early lines paid in this time.
        var earlyFees = await v.Db.Orders.Where(o => o.EarlySettledAt >= start && o.EarlySettledAt < end).SumAsync(o => o.EarlyFee ?? 0);
        var earlyPaid = await v.Db.Orders.CountAsync(o => o.EarlyPayoutId != null && v.Db.Payouts.Any(p => p.Id == o.EarlyPayoutId && p.At >= start && p.At < end));
        var ertadBalance = await new Ertad.Payments.TestProvider(v.Db).ErtadBalance();
        // P-21: guessed fees. Per order paid out in this time: the take percent (more for a foreign card) and each operation of the order; apart from orders, each payout and charge called in this time.
        var paidOrders = await v.Db.Orders.Where(o => o.PaidOutAt >= start && o.PaidOutAt < end).Select(o => new { o.Group.Product.Category, Commission = o.Commission ?? 0, Return = o.PlusReturn ?? 0, o.Foreign,
                Taken = v.Db.Payments.Where(p => p.OrderId == o.Id && p.Kind == PaymentKind.Take && p.State == PaymentState.Succeeded).Sum(p => p.Amount),
                Operations = v.Db.Payments.Count(p => p.OrderId == o.Id && p.CalledAt != null && p.Kind != PaymentKind.Answer && p.Kind != PaymentKind.Payout)
                    + (o.PlusReturn > 0 ? 1 : 0) }) // a Plus return is a refund to the card inside the payout
            .ToListAsync();
        var orderFees = paidOrders.Select(o => new { o.Category, o.Commission, Guess = Money.ProviderFee(o.Taken, o.Foreign, o.Operations, v.Rules), o.Return }).ToList();
        var otherOperations = await v.Db.Payments.CountAsync(p => p.CalledAt >= start && p.CalledAt < end && (p.Kind == PaymentKind.Payout || p.Kind == PaymentKind.Charge && p.OrderId == null));
        var guess = orderFees.Sum(o => o.Guess) + otherOperations * v.Rules.FeeOperation;
        static DateOnly Monday(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
        return new C.Overview(from, to,
        [
            new(C.NumberKey.HouseholdsWithOrder, "Households with an order", await v.Db.Orders.Where(o => o.TakenAt >= start && o.TakenAt < end).Select(o => o.HouseholdId).Distinct().CountAsync(), C.NumberUnit.Number, "Households whose money was taken in this time."),
            new(C.NumberKey.GroupsOrdered, "Groups ordered", ended.Count(g => g.OrderedAt >= start && g.OrderedAt < end), C.NumberUnit.Number, "Groups whose orders were placed in this time."),
            new(C.NumberKey.GroupsStopped, "Groups stopped", ended.Count(g => g.State == GroupState.Stopped), C.NumberUnit.Number, "Groups that stopped in this time, for any reason."),
            new(C.NumberKey.BidsPerAuction, "Bids per auction", auctions.Count == 0 ? 0 : Math.Round((decimal)bids / auctions.Count, 1), C.NumberUnit.Number, "Suppliers that bid, per auction that ended in this time."),
            new(C.NumberKey.PriceListBidsPerAuction, "Price-list bids per auction", auctions.Count == 0 ? 0 : Math.Round((decimal)listBids / auctions.Count, 1), C.NumberUnit.Number, "Bids placed by a price-list row, per auction that ended in this time."),
            new(C.NumberKey.SuppliersActive, "Suppliers active", await v.Db.Suppliers.CountAsync(s => s.State == SupplierState.Active), C.NumberUnit.Number, "Now."),
            new(C.NumberKey.SuppliersSuspended, "Suppliers suspended", await v.Db.Suppliers.CountAsync(s => s.State == SupplierState.Suspended), C.NumberUnit.Number, "Now."),
            new(C.NumberKey.Taken, "Taken", Sum(PaymentKind.Take), C.NumberUnit.Money, "Money taken from households at the pay deadlines, into the winners' held accounts."),
            new(C.NumberKey.StillHeld, "Still held", stillHeld, C.NumberUnit.Money, "Now: money in suppliers' held accounts at the provider that is not paid out yet. Not on Ertad's account with the test provider; a real provider must support split settlement (see Decisions, Needs the owner)."),
            new(C.NumberKey.Refunded, "Refunded", Sum(PaymentKind.Refund), C.NumberUnit.Money, "Refunds to households, without Plus returns."),
            new(C.NumberKey.PaidOut, "Paid out", Sum(PaymentKind.Payout), C.NumberUnit.Money, "Daily payouts from the held accounts: supplier, commission and Plus returns."),
            new(C.NumberKey.CardDisputes, "Card disputes", disputes.Count, C.NumberUnit.Number, "Card disputes the provider reported in this time."),
            new(C.NumberKey.DebtsOwed, "Debts owed", debts, C.NumberUnit.Money, "Now: card-dispute shares and early-payout settlements suppliers still owe."),
            new(C.NumberKey.OperationsPerOrder, "Provider operations per order", taken == 0 ? 0 : Math.Round((decimal)operations / taken, 1), C.NumberUnit.Number,
                "Holds, releases, takes, moves, refunds and payouts called in this time, per order taken. With a fee per operation this is its cost driver."),
            new(C.NumberKey.Saved, "Saved by households", saved, C.NumberUnit.Money, "Shop price minus price, times the amount kept, of orders paid out in this time."),
            new(C.NumberKey.Payers, "Payers with orders", payers, C.NumberUnit.Number, "Payers abroad whose card paid an order taken in this time."),
            new(C.NumberKey.Captains, "Captains with orders", captains, C.NumberUnit.Number, "Building captains whose neighbours' orders through them were taken in this time."),
            new(C.NumberKey.Businesses, "Businesses with orders", businesses, C.NumberUnit.Number, "Business households (cafes, small restaurants, offices) whose money was taken in this time."),
            new(C.NumberKey.ReceiptsCounted, "Receipt lines saved", await v.Db.PriceReports.CountAsync(r => r.CreatedAt >= start && r.CreatedAt < end), C.NumberUnit.Number,
                $"Shop prices households typed from their receipts in this time. A product's receipts median counts from {v.Rules.ReceiptMinHouseholds} households."),
            new(C.NumberKey.EarlyPayouts, "Orders paid early", earlyPaid, C.NumberUnit.Number, "Orders whose supplier got 80 % of the payout at 20:00 of the code day, in this time."),
        ],
            [.. ended.Where(g => g.StopReason is not null).GroupBy(g => g.StopReason!.Value).Select(g => new C.StopCount(g.Key, g.Count())).OrderByDescending(s => s.Count)],
            [.. stoppedEnded.GroupBy(g => (Week: Monday(Calendar.Day(g.EndedAt!.Value)), Reason: g.StopReason!.Value)).OrderBy(g => g.Key.Week).ThenBy(g => g.Key.Reason)
                .Select(g => new C.WeekStop(g.Key.Week, g.Key.Reason, g.Count()))],
            new C.Revenue(commission, fees, earlyFees, plans, plusFees + captainPlus, -returns, -reversed, captainRefunds, -captainPlus,
                commission + fees + earlyFees + plans + plusFees - returns - reversed + captainRefunds,
                "Commission of orders paid out, extra-win fees and early-payout fees, plus plan and Plus fees (with the Plus fees waived for captains, taken off again as free captain Plus), "
                + "minus Plus returns, commission reversed by card disputes, and what Ertad paid for captain misses and captain-drop card disputes decided for the household "
                + "(less what a captain's \"I was at home\" moved from a supplier's payout to Ertad). All through the test provider."),
            Math.Max(0, -ertadBalance),
            new C.ProviderFees(guess, commission + fees + earlyFees + plans + plusFees - returns - reversed + captainRefunds - guess,
                orderFees.Count == 0 ? 0 : Money.Half(orderFees.Sum(o => o.Commission - o.Return - o.Guess) / orderFees.Count),
                [.. orderFees.GroupBy(o => o.Category).Select(g => new C.CategoryFees(g.Key, v.Categories.GetValueOrDefault(g.Key)?.Name ?? g.Key, g.Count(), g.Sum(o => o.Commission), g.Sum(o => o.Guess),
                    g.Sum(o => o.Commission - o.Return - o.Guess))).OrderByDescending(c => c.Commission)],
                $"A guess at {Texts.Number(v.Rules.FeeTakePercent)} % of each take ({Texts.Number(v.Rules.FeeTakePercent + v.Rules.FeeForeignPercent)} % on a foreign card) and {Texts.Money(v.Rules.FeeOperation)} per operation (hold, take, refund, Plus return, payout, charge), not a provider's price; the test provider charges nothing."));
    }

    // ---- Cases ----

    /// <summary>Version 5.2: what AutoDecide gives for the whole drop (every flat by the same record), not the first flat's share.</summary>
    private static string DropByRule(Problem p, decimal sum, DecidedBy by) =>
        $"On {Texts.Time(p.DecideUntil!.Value)} {(by == DecidedBy.SupplierRecord ? "the supplier's record" : "the captain household's claim record")} decides the drop: {Texts.Money(sum)} to Ertad";

    public static async Task<List<C.Case>> Cases(View v)
    {
        var cases = new List<C.Case>();
        var problems = await v.Db.Problems.AsNoTracking().Include(p => p.Order.Group.Product).Include(p => p.Order.Household).Include(p => p.Order.SupplierOrder!.Supplier)
            .Where(p => p.State == ProblemState.Disputed).ToListAsync();
        var byRule = new Dictionary<int, string>();
        var ruleRefund = new Dictionary<int, (decimal Refund, DecidedBy By)>();
        foreach (var p in problems)
        {
            var (refund, by) = await ProblemFlow.ByRule(v.Db, p, v.Now, p.Order.Group.Rules ?? v.Rules);
            ruleRefund[p.Id] = (refund, by);
            byRule[p.Id] = $"On {Texts.Time(p.DecideUntil!.Value)} {(by == DecidedBy.SupplierRecord ? "the supplier's record refunds all" : "the claim record refunds")}: {Texts.Money(refund)}";
        }
        // M-13.6 (version 5.2): a captain's "I was at home" is one case for the whole drop, as the supplier answered it once; deciding it decides every flat.
        var dropReports = problems.Where(CaptainFlow.IsDropReport).GroupBy(p => (p.CaptainId, p.Order.DropId)).Select(g => g.OrderBy(p => p.Id).ToList()).ToList();
        var captainNames = await v.Db.Households.AsNoTracking().Where(h => dropReports.Select(g => g[0].HouseholdId).Contains(h.Id)).ToDictionaryAsync(h => h.Id, h => h.Name);
        cases.AddRange(dropReports.Select(g =>
        {
            var p = g[0];
            var flats = g.Select(x => x.Order.Household.Flat ?? "").Distinct().OrderBy(Addresses.FlatOrder).ToList();
            var sum = g.Sum(x => Math.Min(Money.Line(x.Order.Price, x.Quantity), x.Order.Kept));
            var products = string.Join(", ", g.Select(x => x.Order.Group.Product.Name).Distinct());
            return new C.Case(CaseKind.DisputedProblem, p.Id, p.AnsweredAt ?? p.CreatedAt, $"Disputed captain drop: {products}",
                $"The captain, {captainNames.GetValueOrDefault(p.HouseholdId, "")}, reports being at home for both tries of {Texts.Day(p.Order.DeliveryDay ?? Calendar.Day(p.CreatedAt))} "
                + $"(flats {Texts.List(flats)}); {p.Order.SupplierOrder!.Supplier.Name} disputes it. Deciding for the captain moves {Texts.Money(sum)} of the supplier's payout to Ertad, "
                + "which refunded the neighbours already; deciding for the supplier keeps the drop on the captain's record.", p.DecideUntil, "/admin/cases",
                new C.CaseProblem(p.OrderId, products, $"The building's captain ({Texts.Count(flats.Count, "flat")})", p.Order.SupplierOrder.Supplier.Name, g.Sum(x => x.Quantity), sum,
                    p.Text, p.SupplierReason ?? "", null, DropByRule(p, g.Sum(x => ruleRefund[x.Id].Refund), ruleRefund[p.Id].By), CaptainDrop: true), null);
        }));
        problems = [.. problems.Where(p => !CaptainFlow.IsDropReport(p))];
        cases.AddRange(problems.Select(p => new C.Case(CaseKind.DisputedProblem, p.Id, p.AnsweredAt ?? p.CreatedAt, $"Disputed problem: {p.Order.Group.Product.Name}",
            $"{p.Order.Household.Name} reports {Texts.Amount(p.Quantity, p.Order.Group.Product.Unit)}; {p.Order.SupplierOrder!.Supplier.Name} disputes it.", p.DecideUntil, $"/admin/cases",
            new C.CaseProblem(p.OrderId, p.Order.Group.Product.Name, p.Order.Household.Name, p.Order.SupplierOrder.Supplier.Name, p.Quantity,
                Math.Min(Money.Line(p.Order.Price, p.Quantity), p.Order.Kept), p.Text, p.SupplierReason ?? "", p.PartQuantity,
                byRule[p.Id], Unit: p.Order.Group.Product.Unit), null)));
        cases.AddRange((await v.Db.PasswordRequests.AsNoTracking().Where(r => r.DoneAt == null).ToListAsync()).Select(r => new C.Case(CaseKind.PasswordRequest, r.Id, r.CreatedAt,
            "Password request", $"{r.Email} asks for a new password. Make a password link and give it to the person.", null, null, null, null, r.Email)));
        var free = await v.Db.Wishes.AsNoTracking().Include(w => w.Household.Area).Where(w => w.State == WishState.Waiting && w.ProductId == null).ToListAsync();
        cases.AddRange(free.Select(w => new C.Case(CaseKind.FreeText, w.Id, w.CreatedAt, $"Wish: \"{w.FreeText}\"",
            $"Match it to a product, or say that we cannot get it. Otherwise on {Texts.Time(w.CreatedAt.AddDays(WishFlow.FreeTextDays))} it is answered by itself: \"{WishFlow.FreeTextByTimeText}\"", w.CreatedAt.AddDays(WishFlow.FreeTextDays), "/admin/catalogue",
            null, new C.CaseWish(w.FreeText!, w.FreeAmount, w.Household.Name, w.Household.Area.Name))));
        var waiting = await v.Db.Groups.AsNoTracking().Include(g => g.Product).Include(g => g.Area).Where(g => g.State == GroupState.Open && g.WaitingFor != null && g.WaitingFor != WaitingFor.MoreHouseholds).ToListAsync(); // waiting for households is no admin work
        // The admin's own titles: the members' sentences ("Add yours?") speak to a household.
        // A service without a highest price is the case noReferencePrice below (8.11).
        waiting = [.. waiting.Where(g => !(g.WaitingFor == WaitingFor.NoPriceLimit && v.Categories.GetValueOrDefault(g.Product.Category)?.Kind == CategoryKind.Service))];
        cases.AddRange(waiting.Select(g => new C.Case(g.WaitingFor == WaitingFor.NoSupplier ? CaseKind.NoSupplier : CaseKind.NoPriceLimit, g.Id, g.OpensAt,
            g.WaitingFor == WaitingFor.NoSupplier ? $"{g.Product.Name}, {g.Area.Name}: no supplier serves it" : $"{g.Product.Name}, {g.Area.Name}: no highest price and no shop price",
            g.WaitingFor == WaitingFor.NoSupplier ? $"Delivery {Texts.Day(g.Day)}. The group stops at {Texts.Time(g.ClosesAt)} without an auction."
                : $"Delivery {Texts.Day(g.Day)}. Add a shop price of the last {v.Rules.ShopPriceDays} days in the catalogue, or the group stops at {Texts.Time(g.ClosesAt)} without an auction.",
            null, $"/g/{g.Code}", null, null)));
        // 8.11: an Open service group with wishes and no reference price of the last referenceDays (no last win stands in for it).
        var services = v.Categories.Values.Where(c => c.Kind == CategoryKind.Service).Select(c => c.Key).ToList();
        var reference = v.Today.AddDays(-v.Rules.ReferenceDays);
        var noReference = await v.Db.Groups.AsNoTracking().Include(g => g.Product).Include(g => g.Area)
            .Where(g => g.State == GroupState.Open && services.Contains(g.Product.Category) && v.Db.Wishes.Any(w => w.GroupId == g.Id && w.State == WishState.InGroup)
                && !v.Db.ShopPrices.Any(s => s.ProductId == g.ProductId && s.SeenOn >= reference)).ToListAsync();
        cases.AddRange(noReference.Select(g => new C.Case(CaseKind.NoReferencePrice, g.Id, g.CreatedAt, $"{g.Product.Name}, {g.Area.Name}: no reference price",
            $"Visit {Texts.Day(g.Day)}. Add a reference price of the last {v.Rules.ReferenceDays} days in the catalogue; until then every household needs its own highest price.",
            null, $"/g/{g.Code}", null, null)));
        var old = v.Today.AddDays(-v.Rules.ShopPriceDays);
        // Only where no recent winning price of the area stands in for it either (GroupFlow.LastWin): otherwise the groups run without the admin.
        // A product whose groups are all cases above already (no highest price) is not a second case.
        var won = v.Now.AddDays(-GroupFlow.LastWinDays);
        var products = await v.Db.Products.AsNoTracking().Where(p => !services.Contains(p.Category) && v.Db.Groups.Any(g => g.ProductId == p.Id && (g.State == GroupState.Open || g.State == GroupState.Auction)
                && !(g.State == GroupState.Open && g.WaitingFor == WaitingFor.NoPriceLimit)
                && !v.Db.Groups.Any(w => w.ProductId == g.ProductId && w.AreaId == g.AreaId && w.Price != null && w.EndsAt >= won && (w.State == GroupState.Ordered || w.State == GroupState.Done)))
            && !v.Db.ShopPrices.Any(s => s.ProductId == p.Id && s.SeenOn >= old))
            .Select(p => new
            {
                p.Id, p.Name,
                FirstGroup = v.Db.Groups.Where(g => g.ProductId == p.Id && (g.State == GroupState.Open || g.State == GroupState.Auction)).Min(g => g.CreatedAt),
                LastSeen = v.Db.ShopPrices.Where(s => s.ProductId == p.Id).Max(s => (DateOnly?)s.SeenOn),
            }).ToListAsync();
        var recent = await Map.RecentShopPrices(v, [.. products.Select(p => p.Id)]);
        products = [.. products.Where(p => !recent.ContainsKey(p.Id))]; // a counting receipts median is a recent shop price too (P-16)
        // Since: the shop price ran out, or the first group that needs it was made, whichever is later. Stable from tick to tick.
        cases.AddRange(products.Select(p => new C.Case(CaseKind.OldShopPrice, p.Id,
            p.LastSeen is { } seen && Calendar.StartOf(seen.AddDays(v.Rules.ShopPriceDays + 1)) is var ranOut && ranOut > p.FirstGroup ? ranOut : p.FirstGroup,
            $"{p.Name}: no recent shop price", $"Add a shop price of the last {v.Rules.ShopPriceDays} days, so that the ceiling and the savings can use it. No winning price of the last {GroupFlow.LastWinDays} days stands in for it.",
            null, "/admin/catalogue", null, null)));
        // 8.14: a good in an Open or Auction group whose receipts median has enough households but does not count (no admin entry, or out of the band).
        var live = await v.Db.Groups.Where(g => (g.State == GroupState.Open || g.State == GroupState.Auction) && !services.Contains(g.Product.Category))
            .Select(g => g.ProductId).Distinct().ToListAsync();
        var names = await v.Db.Products.Where(p => live.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name);
        cases.AddRange((await Views.ShopPrices.Of(v.Db, v.Rules, v.Today, live)).Where(r => r.Value is { Median: not null, Counts: false }).OrderBy(r => r.Key)
            .Select(r => new C.Case(CaseKind.ReceiptsOff, r.Key, Calendar.StartOf(r.Value.Newest), $"{names[r.Key]}: receipt prices far from the shop price",
                $"Households' receipts give {Texts.Money(r.Value.Median!.Value)} ({r.Value.Households} households, newest {Texts.Day(r.Value.Newest)}). "
                + (r.Value.Admin is { } admin ? $"The latest shop price you entered is {Texts.Money(admin)}, more than {Texts.Number(v.Rules.ReceiptBandPercent)} % away" : "No shop price was ever entered")
                + ", so the receipts do not count. Check the price in the shop and enter it in the catalogue.", null, "/admin/catalogue", null, null)));
        var failed =await Ertad.Payments.Payments.Open(v.Db).AsNoTracking().ToListAsync();
        cases.AddRange(failed.Select(p => new C.Case(CaseKind.FailedPayment, p.Id, p.CreatedAt, $"Failed {p.Kind}: {Texts.Money(p.Amount)}", p.Error ?? "The test provider refused it.", null, "/admin/payments", null, null)));
        var mismatches = await v.Db.ReconcileMismatches.AsNoTracking().Where(m => m.DoneAt == null).ToListAsync();
        cases.AddRange(mismatches.Select(m => new C.Case(CaseKind.Mismatch, m.Id, m.CreatedAt, "Provider mismatch", $"{m.Text} Key {m.Key}{(m.ProviderRef is { } r ? $", provider ref {r}" : "")}.",
            null, "/admin/payments", null, null)));
        var mails = await v.Db.Messages.Where(m => m.State == MessageState.Failed)
            .Select(m => new { m.Id, m.CreatedAt, m.SupplierId, m.Subject, m.Error, Name = v.Db.Suppliers.Where(s => s.Id == m.SupplierId).Select(s => s.Name).First() }).ToListAsync();
        cases.AddRange(mails.Select(m => new C.Case(CaseKind.FailedEmail, m.Id, m.CreatedAt, $"Email to {m.Name} failed", $"{m.Subject}: {m.Error}", null, $"/admin/suppliers/{m.SupplierId}", null, null)));
        var errors = await v.Db.JobErrors.AsNoTracking().OrderBy(e => e.Key).ToListAsync();
        cases.AddRange(errors.Select((e, i) => new C.Case(CaseKind.SystemError, i + 1, e.At, $"A step of the worker failed: {e.Key}", e.Text, null, null, null, null)));
        return [.. cases.OrderBy(c => c.At).ThenBy(c => c.Kind).ThenBy(c => c.Id)];
    }

    // ---- Suppliers ----

    public static async Task<List<C.AdminSupplierRow>> Suppliers(View v)
    {
        var suppliers = await v.Db.Suppliers.AsNoTracking().OrderBy(s => s.Name).ToListAsync();
        var rows = new List<C.AdminSupplierRow>();
        foreach (var s in suppliers)
            rows.Add(new C.AdminSupplierRow(s.Id, s.Name, s.CompanyCode, await BidFlow.PlanOf(v.Db, s.Id, v.Now), s.State, await SupplierViews.Record(v, s), Calendar.Day(s.TermsAt)));
        return rows;
    }

    public static async Task<C.AdminSupplier> Supplier(View v, int id)
    {
        var s = await v.Db.Suppliers.AsNoTracking().Include(x => x.User).SingleOrDefaultAsync(x => x.Id == id) ?? throw DomainException.NotFound();
        var bids = await v.Db.Bids.Where(b => b.SupplierId == id).OrderByDescending(b => b.PlacedAt).Take(Newest)
            .Select(b => new C.AdminBid(b.GroupId, b.Group.Product.Name, b.Group.Area.Name, b.Group.Day, b.State, b.Price, b.PlacedAt)).ToListAsync();
        var orders = await v.Db.SupplierOrders.AsNoTracking().Include(so => so.Group.Product).Include(so => so.Group.Area).Include(so => so.Bid)
            .Where(so => so.SupplierId == id).OrderByDescending(so => so.Id).Take(Newest).ToListAsync();
        var ids = orders.Select(o => o.Id).ToList();
        var memberOrders = (await v.Db.Orders.AsNoTracking().Where(o => ids.Contains(o.SupplierOrderId!.Value)).ToListAsync()).ToLookup(o => o.SupplierOrderId!.Value);
        var history = await v.Db.History.Where(h => h.SupplierId == id).OrderByDescending(h => h.Id).Take(Newest).Select(h => new C.AdminHistory(h.CreatedAt, h.Text)).ToListAsync();
        return new C.AdminSupplier(s.Id, s.Name, s.CompanyCode, await BidFlow.PlanOf(v.Db, s.Id, v.Now), s.State, await SupplierViews.Record(v, s), Calendar.Day(s.TermsAt),
            s.Contact, s.User.Email ?? "", s.Phone, await SupplierViews.Profile(v, s.Id), s.PayoutRef is not null, bids,
            [.. orders.Select(so =>
            {
                var counted = memberOrders[so.Id].Where(o => o.State != OrderState.Released).ToList();
                var kept = counted.Sum(o => o.Kept);
                var commission = counted.Sum(o => o.Commission ?? Money.Commission(o.Kept, so.Bid.CommissionPercent, so.Group.MinCommission()));
                var (quantity, households) = SupplierOrderFlow.ToDeliver(so, memberOrders[so.Id]);
                return new C.SupplierOrderRow(so.Id, so.GroupId, Map.Product(v, so.Group.Product), so.Group.Area.Name, so.State, so.BidId != so.Group.WinningBidId, quantity, households,
                    so.Price, kept, commission, kept - commission, so.Bid.DeliveryDay, WishFlow.Ways(so.Bid), so.AcceptUntil, new C.Status(Tone.Neutral, so.State.ToString()));
            })], history);
    }

    // ---- Catalogue, areas, payments, settings ----

    public static async Task<List<C.CategoryRow>> Categories(View v)
    {
        // The lowest rate the Plus rule allows while Plus is on (P-18, v5 decision 17: with the take fee).
        decimal? lowest = v.Rules.PlusOn ? v.Rules.PlusReturnPercent + v.Rules.ProReduction + v.Rules.FeeTakePercent : null;
        var counts = await v.Db.Products.GroupBy(p => p.Category).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count);
        return [.. HouseholdViews.Categories(v).Select(c => v.Categories[c.Key]).Select(c => new C.CategoryRow(c.Key, c.Name, c.Kind, c.Drawing, c.CommissionPercent, c.NewSupplierLimit,
            v.Rules.MinCommission, c.LongLead, c.Kind == CategoryKind.Service ? GroupsBy.Building : GroupsBy.Area, counts.GetValueOrDefault(c.Key), lowest))];
    }

    public static async Task<List<C.ProductRow>> Products(View v, int? id = null)
    {
        var rows = await v.Db.Products.AsNoTracking().Where(p => id == null || p.Id == id).OrderBy(p => p.Category).ThenBy(p => p.Name).ThenBy(p => p.Id).Select(p => new
        {
            p, Fixed = v.Db.Wishes.Any(w => w.ProductId == p.Id), Open = v.Db.Groups.Count(g => g.ProductId == p.Id && (g.State == GroupState.Open || g.State == GroupState.Auction)),
            Shop = v.Db.ShopPrices.Where(s => s.ProductId == p.Id).OrderByDescending(s => s.SeenOn).ThenByDescending(s => s.Id).FirstOrDefault(),
        }).ToListAsync();
        var recent = await Map.RecentShopPrices(v, id is { } one ? [one] : null); // with a counting receipts median (P-16)
        return [.. rows.Select(r => new C.ProductRow(r.p.Name, r.p.SearchWords, r.p.Category, r.p.Unit, r.p.Smallest, r.p.Most, r.p.Accept, r.p.Active, r.p.Id, r.Fixed,
            recent.GetValueOrDefault(r.p.Id) ?? Map.ShopPrice(r.Shop?.Price, r.Shop?.Source, r.Shop?.SeenOn), !recent.ContainsKey(r.p.Id), r.Open, r.p.SeasonId))];
    }

    /// <summary>A-9: the seasonal events with this year's dates, whether one runs today and its waiting wishes.</summary>
    public static async Task<List<C.SeasonRow>> Seasons(View v)
    {
        var products = await v.Db.Products.Where(p => p.SeasonId != null).OrderBy(p => p.Name).Select(p => new { p.Id, Season = p.SeasonId!.Value }).ToListAsync();
        var waiting = await v.Db.Wishes.Where(w => w.State == WishState.Waiting && w.Product!.SeasonId != null).GroupBy(w => w.Product!.SeasonId!.Value)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count);
        return [.. v.Seasons.Values.OrderBy(s => s.Id).Select(s =>
        {
            var (from, to) = Calendar.SeasonDates(s, v.Today.Year);
            var fixedDates = s.Rule == SeasonRule.Fixed;
            return new C.SeasonRow(s.Name, s.Rule, fixedDates ? $"{s.FromMonth:00}-{s.FromDay:00}" : $"{s.FromOffset}", fixedDates ? $"{s.ToMonth:00}-{s.ToDay:00}" : $"{s.ToOffset}",
                [.. products.Where(p => p.Season == s.Id).Select(p => p.Id)], s.Id, new C.SeasonDays(from, to), Calendar.InSeason(s, v.Today), waiting.GetValueOrDefault(s.Id), NextDays(s, v.Today));
        })];
    }

    /// <summary>A-9: the dates running on d, else the next ones, so a closed event never shows past dates (5.1 tester's findings, web 8).</summary>
    public static C.SeasonDays NextDays(Season s, DateOnly d)
    {
        var (from, to) = new[] { d.Year - 1, d.Year, d.Year + 1 }.Select(y => Calendar.SeasonDates(s, y)).First(x => x.To >= d);
        return new C.SeasonDays(from, to);
    }

    public static async Task<List<C.ShopPriceRow>> ShopPrices(View v, int productId)
    {
        if (!await v.Db.Products.AnyAsync(p => p.Id == productId))
            throw DomainException.NotFound();
        return await v.Db.ShopPrices.Where(s => s.ProductId == productId).OrderByDescending(s => s.SeenOn).ThenByDescending(s => s.Id)
            .Select(s => new C.ShopPriceRow(s.Price, s.Source, s.SeenOn, s.Id, true)).ToListAsync();
    }

    public static async Task<List<C.BasketRow>> Baskets(View v, int? id = null) =>
        [.. (await v.Db.Baskets.AsNoTracking().Include(b => b.Items).ThenInclude(i => i.Product).Where(b => id == null || b.Id == id).OrderBy(b => b.Sort).ToListAsync())
            .Select(b => new C.BasketRow(b.Id, b.Name, b.Rhythm, b.SuggestFor, [.. b.Items.OrderBy(i => i.Id).Select(i => new C.BasketRowItem(Map.Product(v, i.Product), i.Amount, i.PerPerson))]))];

    public static async Task<List<C.AreaRow>> Areas(View v, int? id = null)
    {
        var served = (await v.Db.Suppliers.Select(s => s.AreaIds).ToListAsync()).SelectMany(a => a).ToList();
        return [.. (await v.Db.Areas.AsNoTracking().Where(a => id == null || a.Id == id).OrderBy(a => a.Id)
            .Select(a => new { a, Fixed = v.Db.Groups.Any(g => g.AreaId == a.Id), Homes = v.Db.Households.Count(h => h.AreaId == a.Id && h.ClosedAt == null) }).ToListAsync())
            .Select(x => new C.AreaRow(x.a.Id, x.a.Name, x.a.FirstDeliveryDay, x.Fixed, x.Homes, served.Count(i => i == x.a.Id)))];
    }

    /// <param name="day">A-6, G-14: only the operations of that Tbilisi day and the ones still to be paid (failed, any day); Failed and Pending first.</param>
    public static async Task<List<C.PaymentRow>> Payments(View v, PaymentState? state, int limit, int? id = null, DateOnly? day = null)
    {
        var (start, end) = day is { } d ? (Calendar.StartOf(d), Calendar.EndOf(d)) : (DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
        var unpaid = Ertad.Payments.Payments.Unpaid(v.Db).Select(p => p.Id);
        var rows = await v.Db.Payments.AsNoTracking().Where(p => (state == null || p.State == state) && (id == null || p.Id == id)
                && (day == null || p.CreatedAt >= start && p.CreatedAt < end || unpaid.Contains(p.Id)))
            .OrderBy(p => day != null && p.State == PaymentState.Succeeded).ThenByDescending(p => p.Id).Take(Math.Clamp(limit, 1, 1000))
            .Select(p => new
            {
                p, Supplier = v.Db.Suppliers.Where(s => s.Id == p.SupplierId).Select(s => s.Name).FirstOrDefault(),
                Household = v.Db.Households.Where(h => h.Id == p.HouseholdId).Select(h => h.Name).FirstOrDefault(),
                PayoutDay = v.Db.Payouts.Where(x => x.Id == p.PayoutId).Select(x => (DateOnly?)x.Day).FirstOrDefault(),
                Dispute = v.Db.CardDisputes.Where(d => d.OrderId == p.OrderId && d.State == DisputeState.Open).Select(d => (int?)d.Id).FirstOrDefault(),
                // R-10: a captain-drop dispute is decided for the supplier at once; the bank may still decide it for the household (paid by Ertad).
                CaptainDispute = v.Db.CardDisputes.Where(d => d.OrderId == p.OrderId && d.State == DisputeState.ForSupplier && !d.FromErtad
                    && v.Db.Orders.Any(o => o.Id == d.OrderId && o.ConfirmedBy == ConfirmedBy.Captain && o.CaptainId != null)).Select(d => (int?)d.Id).FirstOrDefault(),
                OrderTaken = v.Db.Orders.Any(o => o.Id == p.OrderId && o.TakenAt != null && o.State != OrderState.Released && (o.State != OrderState.Refunded || o.Disputed > 0)
                    && !(o.ConfirmedBy == ConfirmedBy.Captain && v.Db.CardDisputes.Any(d => d.OrderId == o.Id))), // one card dispute per captain order (DisputeFlow.Open)
            }).ToListAsync();
        var open = await Ertad.Payments.Payments.Unpaid(v.Db).Select(p => p.Id).ToListAsync();
        return [.. rows.Select(r => new C.PaymentRow(r.p.Id, r.p.Kind, r.p.State, r.p.Amount, r.p.Key, r.p.ProviderRef, r.p.Error, r.p.CreatedAt, r.p.OrderId, r.p.SupplierId, r.Supplier, r.Household,
            open.Contains(r.p.Id), r.p.Tries,
            r.p.NextTryAt, Ertad.Payments.TestProvider.Label, r.PayoutDay,
            r.p.Kind == PaymentKind.Take && r.p.State == PaymentState.Succeeded && r.Dispute is null && r.CaptainDispute is null && r.OrderTaken,
            r.Dispute ?? (r.p.Kind == PaymentKind.Take ? r.CaptainDispute : null), r.Dispute is null && r.p.Kind == PaymentKind.Take && r.CaptainDispute is not null))];
    }

    /// <summary>16: the payments, each supplier's held balance in Ertad's books and in the provider's book, and Ertad's own balance at the provider.</summary>
    /// <param name="day">A-6: one day; its payouts come with the split and the early part (P-22).</param>
    public static async Task<C.PaymentsPage> PaymentsPage(View v, Ertad.Payments.TestProvider provider, PaymentState? state, int limit, DateOnly? day = null)
    {
        var rows = await Payments(v, state, limit, null, day);
        C.PaymentsDay? dayView = null;
        if (day is { } d)
        {
            var payouts = await v.Db.Payouts.AsNoTracking().Where(p => p.Day == d).OrderBy(p => p.Id)
                .Select(p => new
                {
                    p, Name = v.Db.Suppliers.Where(s => s.Id == p.SupplierId).Select(s => s.Name).Single(),
                    Early = v.Db.Orders.Where(o => o.EarlyPayoutId == p.Id).Sum(o => o.EarlyAmount ?? 0),
                }).ToListAsync();
            dayView = new C.PaymentsDay(d, [.. payouts.OrderBy(x => x.Name).Select(x => new C.DayPayout(x.Name, x.p.SupplierAmount, x.p.ErtadAmount, x.p.ReturnsAmount, x.Early))]);
        }
        var ours = await v.Db.Orders.Where(o => o.HeldBy != null && o.PaidOutAt == null && o.State != OrderState.Refunded && o.State != OrderState.Released)
            .GroupBy(o => o.HeldBy!.Value).Select(g => new { g.Key, Sum = g.Sum(o => o.Total - o.Refunded - o.Disputed) }).ToDictionaryAsync(x => x.Key, x => x.Sum);
        // P-22: an early line sent has left the held account; it is back in the books' terms once the order's own payout is done (paid out or settled).
        // What refunds took beyond K − E came from Ertad's balance (OrderFlow.FrontedByErtad), so the order's money there is max(K − E, 0): E counts up to K.
        var paidEarly = (await v.Db.Orders.Where(o => o.HeldBy != null && o.EarlyAmount != null && v.Db.Payouts.Any(p => p.Id == o.EarlyPayoutId && p.DoneAt != null)
                && !v.Db.Payouts.Any(p => p.Id == o.PayoutId && p.DoneAt != null))
            .Select(o => new { HeldBy = o.HeldBy!.Value, Early = o.EarlyAmount!.Value, Kept = o.State == OrderState.Refunded || o.State == OrderState.Released ? 0 : o.Total - o.Refunded - o.Disputed })
            .ToListAsync()).GroupBy(o => o.HeldBy).ToDictionary(g => g.Key, g => g.Sum(o => Math.Min(o.Early, Math.Max(0, o.Kept))));
        var held = new List<C.HeldRow>();
        foreach (var s in await v.Db.Suppliers.AsNoTracking().Where(s => s.PayoutRef != null).OrderBy(s => s.Name).Select(s => new { s.Id, s.Name, s.PayoutRef }).ToListAsync())
            held.Add(new C.HeldRow(s.Id, s.Name, ours.GetValueOrDefault(s.Id) - paidEarly.GetValueOrDefault(s.Id), await provider.Balance(s.PayoutRef!)));
        var ertad = await provider.ErtadBalance();
        return new C.PaymentsPage(rows, held, ertad, Math.Max(0, -ertad), dayView);
    }

    /// <summary>A household as the admin sees it (Y-9): kind, payer, captain, claim record and Records.Linked: other households sharing a card fingerprint
    /// (own card or any order not paid by a payer) or the flat's address key, and suppliers sharing the phone or a card fingerprint.</summary>
    public static async Task<C.AdminHousehold> Household(View v, int id)
    {
        var h = await v.Db.Households.AsNoTracking().Include(x => x.Area).SingleOrDefaultAsync(x => x.Id == id) ?? throw DomainException.NotFound();
        var cards = await v.Db.Orders.Where(o => o.HouseholdId == id && o.PayerId == null && o.CardFingerprint != null).Select(o => o.CardFingerprint!).Distinct().ToListAsync();
        if (h.CardFingerprint is { } own)
            cards.Add(own);
        var key = Addresses.AddressKey(h.BuildingKey, h.Flat, h.Address);
        var others = (await v.Db.Households.AsNoTracking().Where(x => x.Id != id && (x.CardFingerprint != null && cards.Contains(x.CardFingerprint)
                || x.BuildingKey == h.BuildingKey && h.BuildingKey != null || x.BuildingKey == null && x.Address != null))
            .Select(x => new { x.Name, x.CardFingerprint, x.BuildingKey, x.Flat, x.Address }).ToListAsync())
            .Where(x => x.CardFingerprint is { } f && cards.Contains(f) || key is not null && Addresses.AddressKey(x.BuildingKey, x.Flat, x.Address) == key)
            .Select(x => $"Household {x.Name}").ToList();
        var digits = h.Phone is null ? null : new string(h.Phone.Where(char.IsDigit).ToArray());
        var suppliers = (await v.Db.Suppliers.AsNoTracking().Select(s => new { s.Name, s.Phone, s.CardFingerprint }).ToListAsync())
            .Where(s => s.CardFingerprint is { } f && cards.Contains(f) || digits is { Length: > 0 } && new string(s.Phone.Where(char.IsDigit).ToArray()) == digits)
            .Select(s => $"Supplier {s.Name}");
        var payer = await v.Db.PayerLinks.Where(l => l.HouseholdId == id && l.State == PayerLinkState.Active && l.PayerId != null).Select(l => l.Payer!.User.Name).FirstOrDefaultAsync();
        return new C.AdminHousehold(h.Name, h.Kind, h.Area.Name, [.. others.Concat(suppliers).Distinct()], await ProblemFlow.ClaimRecord(v.Db, id, v.Now, v.Rules), payer,
            await CaptainFlow.Active(v.Db, id) is not null, await CaptainFlow.AdminText(v.Db, h, v.Now, v.Rules));
    }

    public static C.SettingsPage Settings(View v) => new(v.Rules, v.Settings.Phone, v.Settings.Email, v.EmailSetUp, "Counts for auctions that open and periods that start later.");
}
