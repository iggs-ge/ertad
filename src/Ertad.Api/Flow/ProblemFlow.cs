using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>Problems with an order (TECHNICAL.md 8.6, product 7.6, R-4 to R-7).</summary>
public static class ProblemFlow
{
    public static readonly ProblemKind[] Delivered = [ProblemKind.Missing, ProblemKind.Damaged, ProblemKind.Wrong, ProblemKind.BadQuality];
    /// <summary>The kinds on which the supplier may offer a part (R-4).</summary>
    public static readonly ProblemKind[] PartKinds = [.. Delivered, ProblemKind.NotFinished];
    /// <summary>A visit (8.11, S-9.3): the work was not finished (a part may be offered) or done badly.</summary>
    public static readonly ProblemKind[] VisitDone = [ProblemKind.NotFinished, ProblemKind.DoneBadly];

    /// <summary>R-6: the different households a supplier lost disputes to in the last recordDays: problems of its orders decided by the admin or the claim record
    /// with the claimed quantity refunded.</summary>
    public static async Task<int> LostTo(AppDb db, int supplierId, DateTimeOffset now, Rules r)
    {
        var since = now.AddDays(-r.RecordDays);
        var rows = await db.Problems.Where(p => p.State == ProblemState.Decided && p.DecidedAt >= since && p.Order.SupplierOrder!.SupplierId == supplierId
                && (p.DecidedBy == DecidedBy.Admin || p.DecidedBy == DecidedBy.ClaimRecord) && p.Refund > 0)
            .Select(p => new { p.HouseholdId, p.Refund, p.Quantity, p.Order.Price }).ToListAsync();
        return rows.Where(p => p.Refund >= Money.Line(p.Price, p.Quantity)).Select(p => p.HouseholdId).Distinct().Count();
    }

    /// <summary>8.6 AutoDecide: what the rule gives a disputed problem now. The supplier's record first (lost to supplierLostHouseholds or more): the claimed quantity;
    /// else the household's claim record, never below a declined part.</summary>
    public static async Task<(decimal Refund, DecidedBy By)> ByRule(AppDb db, Problem p, DateTimeOffset now, Rules r)
    {
        var supplierId = await db.SupplierOrders.Where(s => s.Id == p.Order.SupplierOrderId).Select(s => s.SupplierId).SingleAsync();
        return ByRule(p, await LostTo(db, supplierId, now, r) >= r.SupplierLostHouseholds, await ClaimRecord(db, p.HouseholdId, now, r, p.Id), r);
    }

    private static (decimal Refund, DecidedBy By) ByRule(Problem p, bool bySupplierRecord, int n, Rules r) => bySupplierRecord
        ? (Math.Min(Money.Line(p.Order.Price, p.Quantity), p.Order.Kept), DecidedBy.SupplierRecord)
        : (Math.Min(Money.ClaimRefund(p.Order.Price, p.Quantity, n, r, p.PartQuantity), p.Order.Kept), DecidedBy.ClaimRecord);

    /// <summary>R-6 for a disputed problem, leading with the rule and what it gives now (as the admin case says it; no person promised):
    /// "If nobody decides sooner, your claim record decides on Wed 23 Dec, 12:02: 2.88 ₾ is refunded." For the supplier "the household's claim record" or "your record".</summary>
    public static async Task<string> RuleDecides(AppDb db, Problem p, DateTimeOffset now, Rules r, bool household)
    {
        var (refund, by) = await ByRule(db, p, now, r);
        var who = by == DecidedBy.SupplierRecord ? (household ? "the supplier's record" : "your record") : household ? "your claim record" : "the household's claim record";
        return $"If nobody decides sooner, {who} decides on {Texts.Time(p.DecideUntil!.Value, now)}: {(refund == 0 ? "nothing is refunded" : $"{Texts.Price(refund)} is refunded")}.";
    }

    /// <summary>R-6: the claim record n of a household: refunded disputed problems (decided by the admin or the claim record; with a declined part only above it)
    /// and card disputes won with counts_household, in the last recordDays; the problem being decided not counted.</summary>
    public static async Task<int> ClaimRecord(AppDb db, int householdId, DateTimeOffset now, Rules r, int? without = null)
    {
        var since = now.AddDays(-r.RecordDays);
        // A captain's "I was at home" has one row per flat of its drop; the drop counts once, and the drop being decided not at all (version 5.2).
        var withoutDrop = without is null ? null : await db.Problems.Where(p => p.Id == without && p.CaptainId != null && p.Kind == ProblemKind.WasAtHome && p.HouseholdId != p.Order.HouseholdId)
            .Select(p => p.Order.DropId).FirstOrDefaultAsync();
        var problems = await db.Problems.Where(p => p.HouseholdId == householdId && p.Id != without && p.State == ProblemState.Decided && p.DecidedAt >= since
                && (p.DecidedBy == DecidedBy.Admin || p.DecidedBy == DecidedBy.ClaimRecord) && p.Refund > 0)
            .Select(p => new { p.Id, p.Refund, p.PartQuantity, p.Order.Price,
                Drop = p.CaptainId != null && p.Kind == ProblemKind.WasAtHome && p.HouseholdId != p.Order.HouseholdId ? p.Order.DropId : null }).ToListAsync();
        var disputes = await db.CardDisputes.CountAsync(d => d.HouseholdId == householdId && d.State == DisputeState.ForHousehold && d.CountsHousehold && d.DecidedAt >= since);
        return problems.Where(p => (withoutDrop is null || p.Drop != withoutDrop) && (p.PartQuantity is not { } part || p.Refund > Money.Line(p.Price, part)))
            .Select(p => p.Drop is { } drop ? -drop : p.Id).Distinct().Count() + disputes;
    }

    public static async Task<Problem> Load(Work work, int id) =>
        await work.Db.Problems.Include(p => p.Order.Group.Product).Include(p => p.Order.Group.Area).Include(p => p.Order.Wish).Include(p => p.Order.SupplierOrder!.Supplier)
            .SingleOrDefaultAsync(p => p.Id == id) ?? throw DomainException.NotFound();

    /// <summary>The kinds a household may report for an order in this state.</summary>
    public static List<ProblemKind> Kinds(Order order) => order.State switch
    {
        // R-10: the neighbours report nothing on a captain miss (its captain may, WasHome); after a captain code "I did not get it" is a captain claim,
        // never after the neighbour gave its own code.
        OrderState.NotCollected when order.CaptainMiss => [],
        // A visit (S-9.3): after "Arrived by your code" no "nobody came" (Y-9 l); without the code "nobody came" is all or nothing.
        OrderState.Confirmed when order.Way == Way.Visit => [.. VisitDone],
        OrderState.HandedOver when order.Way == Way.Visit => [ProblemKind.NoOneCame],
        OrderState.NotCollected when order.Way == Way.Visit => [ProblemKind.WasAtHome],
        OrderState.Confirmed when order.ConfirmedBy == ConfirmedBy.Captain => order.HandedOnAt is null ? [] : order.HandOn == HandOn.Code ? [.. Delivered] : [.. Delivered, ProblemKind.DidNotGet],
        OrderState.Confirmed => [.. Delivered],
        OrderState.NotCollected => [ProblemKind.WasAtHome, ProblemKind.GoodsNotThere],
        OrderState.HandedOver => [ProblemKind.DidNotGet],
        _ => [],
    };

    /// <summary>What problems of an order may still concern (product 5.5).
    /// A captain claim (decided at once, nothing refunded, R-10) uses up its quantity too, so it cannot be sent again (version 5.2).</summary>
    public static decimal Most(Order order, decimal shortHandover, IEnumerable<Problem> problems) =>
        Math.Max(0, order.Amount - shortHandover - problems.Where(p => p.CaptainClaimOn(order) || !(p.State == ProblemState.Decided && p.DecidedQuantity is null))
            .Sum(p => p.CaptainClaimOn(order) ? p.Quantity : p.State == ProblemState.Decided ? p.DecidedQuantity!.Value : p.Quantity));

    /// <summary>A neighbour's own captain claim on this order ("I did not get it" or "missing" after the captain code), not the captain-miss row.</summary>
    private static bool CaptainClaimOn(this Problem p, Order order) => p.DecidedBy == DecidedBy.Captain && p.HouseholdId == order.HouseholdId && p.Kind != ProblemKind.WasAtHome;

    public static async Task<decimal> Most(AppDb db, Order order)
    {
        var shortHandover = await db.Payments.Where(p => p.OrderId == order.Id && p.Kind == PaymentKind.Refund && p.Reason == RefundReason.ShortHandover && p.RetryOf == null)
            .SumAsync(p => p.Quantity ?? 0);
        return Most(order, shortHandover, await db.Problems.Where(p => p.OrderId == order.Id).ToListAsync());
    }

    public static bool CanReport(Order order, DateTimeOffset now) =>
        Kinds(order).Count > 0 && (order.State == OrderState.HandedOver || now < order.ReportUntil);

    /// <summary>M reports. Open, the supplier answers within its hours.</summary>
    public static async Task<Problem> Report(Work work, Order order, ProblemKind kind, decimal quantity, string text)
    {
        if (!CanReport(order, work.Now))
            throw DomainException.NotNow("Problems with this order can no longer be reported here. Please use Help.");
        // A card dispute already asks for money back; a problem next to it could claim the same money twice (6.6).
        if (await work.Db.CardDisputes.AnyAsync(d => d.OrderId == order.Id && d.State == DisputeState.Open))
            throw DomainException.NotNow("Your bank is looking at a card dispute for this order. You can report a problem once it is decided.");
        var most = await Most(work.Db, order);
        if (kind is ProblemKind.DidNotGet or ProblemKind.WasAtHome or ProblemKind.GoodsNotThere or ProblemKind.NoOneCame)
            quantity = most;
        Validation.Run(v =>
        {
            v.Check(Kinds(order).Contains(kind), "kind", "Choose one of the problems offered.");
            v.Check(quantity > 0 && quantity <= most && decimal.Round(quantity, 3) == quantity, "quantity", $"At most {Texts.Amount(most, order.Group.Product.Unit)} can still be reported.");
            v.Text(text, "text", Validation.MaxText);
        });
        if (order.ConfirmedBy == ConfirmedBy.Captain && kind is ProblemKind.DidNotGet or ProblemKind.Missing)
            return await CaptainFlow.Claim(work, order, kind, quantity, text);
        var rules = work.RulesOf(order.Group);
        var problem = new Problem
        {
            Order = order, OrderId = order.Id, HouseholdId = order.HouseholdId, Kind = kind, Quantity = quantity, Text = text.Trim(), State = ProblemState.Open,
            AnswerUntil = Calendar.In(work.Now, rules.SupplierAnswerHours),
        };
        work.Db.Add(problem);
        await work.Save();
        work.History($"reported a problem: {Texts.Amount(quantity, order.Group.Product.Unit)}", group: order.GroupId, household: order.HouseholdId, order: order.Id);
        var so = order.SupplierOrder!;
        await work.Supplier(so.SupplierId, NotificationKind.ProblemReported, null, $"Problem: {order.Group.Product.Name}", n => $"{n} problems reported",
            $"A household reports {Texts.Amount(quantity, order.Group.Product.Unit)} of {order.Group.Product.Name}: \"{problem.Text}\". Answer by {Texts.Time(problem.AnswerUntil)}, else it is accepted.",
            "/supplier/problems");
        await work.Save();
        return problem;
    }

    /// <summary>R-5: accepted by time, because the supplier did not answer (a supplier's own accept is only possible before AnswerUntil).</summary>
    public static bool AcceptedByTime(Problem p) => p.State == ProblemState.Accepted && p.AnsweredAt >= p.AnswerUntil;

    /// <summary>S accepts (or T at the deadline): Open → Accepted with a refund.</summary>
    public static async Task Accept(Work work, Problem problem, bool byTime = false)
    {
        if (problem.State != ProblemState.Open)
            throw DomainException.NotNow("This problem was answered already.");
        if (byTime ? work.Now < problem.AnswerUntil : work.Now >= problem.AnswerUntil)
            throw DomainException.NotNow("The time to answer has passed.");
        problem.State = ProblemState.Accepted;
        problem.AnsweredAt = work.Now;
        problem.Refund = await RefundOf(work, problem, problem.Quantity);
        work.History(byTime ? "problem accepted by time" : "problem accepted", group: problem.Order.GroupId, household: problem.HouseholdId, order: problem.OrderId);
        await Answered(work, problem, $"{problem.Order.Group.Product.Name}: {(byTime ? "no answer from the supplier in time" : "the supplier accepted your problem")}. {await RefundLine(work, problem)}.");
        await Ended(work, problem, counts: true);
    }

    /// <summary>A claim that nothing was delivered: refunded by the supplier's acceptance or silence, or by the admin's decision, it is a missed order (7.8).
    /// An "I did not get it" that ends without a full refund confirms the order now (8.6).</summary>
    private static async Task Ended(Work work, Problem problem, bool counts)
    {
        if (!OrderFlow.NothingDelivered.Contains(problem.Kind))
            return;
        if (problem.Order.State == OrderState.HandedOver)
            await OrderFlow.ConfirmAfterClaim(work, problem.Order);
        if (counts && problem.Refund > 0 && problem.Order.SupplierOrder is { } so)
            await SupplierFlow.Record(work, so, RecordKind.Missed);
        if (problem.Refund > 0 && problem.Order.CaptainMiss)
            await CaptainFlow.WasHomeRefunded(work, problem);
    }

    /// <summary>The refund a problem ends with. On a captain miss (the captain's "I was at home", 8.10) the neighbour has its money from Ertad already:
    /// nothing goes to a card; the amount moves from the supplier's payout to Ertad's line at payout (6.5).</summary>
    private static async Task<decimal> RefundOf(Work work, Problem problem, decimal quantity, decimal? money = null)
    {
        if (!problem.Order.CaptainMiss)
            return await OrderFlow.Refund(work, problem.Order, RefundReason.Problem, quantity, problem, money);
        var amount = quantity >= problem.Order.Amount ? problem.Order.Kept : Math.Min(Money.Line(problem.Order.Price, quantity), problem.Order.Kept);
        return Math.Max(0, Math.Min(money ?? amount, amount));
    }

    /// <summary>S offers a refund for part of the claimed quantity: Open → PartOffered (R-4).</summary>
    public static async Task OfferPart(Work work, Problem problem, decimal quantity)
    {
        if (problem.State != ProblemState.Open)
            throw DomainException.NotNow("This problem was answered already.");
        if (work.Now >= problem.AnswerUntil)
            throw DomainException.NotNow("The time to answer has passed.");
        var product = problem.Order.Group.Product;
        Validation.Run(v =>
        {
            v.Check(PartKinds.Contains(problem.Kind), "answer", "A part can only be offered for missing, damaged, wrong or bad-quality goods.");
            // A visit not finished (8.11): a part of the visit, such as 0.5 for half the work
            var visit = problem.Kind == ProblemKind.NotFinished;
            v.Check(quantity > 0 && quantity < problem.Quantity && (visit ? decimal.Round(quantity, 2) == quantity : quantity % product.Smallest == 0), "quantity",
                visit ? $"Offer a part of the visit, such as 0.5 for half the work." : $"Offer less than {Texts.Amount(problem.Quantity, product.Unit)}, in steps of {Texts.Amount(product.Smallest, product.Unit)}.");
        });
        problem.State = ProblemState.PartOffered;
        problem.PartQuantity = quantity;
        problem.PartUntil = Calendar.In(work.Now, work.RulesOf(problem.Order.Group).PartAnswerHours);
        problem.AnsweredAt = work.Now;
        work.History($"part offered: {Texts.Amount(quantity, product.Unit)}", group: problem.Order.GroupId, household: problem.HouseholdId, order: problem.OrderId);
        var refund = Math.Min(Money.Line(problem.Order.Price, quantity), problem.Order.Kept);
        await work.Member(problem.HouseholdId, NotificationKind.PartOffered, null, $"{product.Name}: the supplier offers a part", n => $"{n} offers",
            Texts.PartOffer(product, quantity, refund, problem.PartUntil.Value), $"/orders/{problem.OrderId}");
        await work.Save();
    }

    /// <summary>M accepts the part, or T at part_until: PartOffered → Accepted with the refund of the part.</summary>
    public static async Task AcceptPart(Work work, Problem problem, bool byTime = false)
    {
        if (problem.State != ProblemState.PartOffered)
            throw DomainException.NotNow("This offer was answered already.");
        if (byTime ? work.Now < problem.PartUntil : work.Now >= problem.PartUntil)
            throw DomainException.NotNow("The time to answer has passed.");
        problem.State = ProblemState.Accepted;
        problem.Refund = await RefundOf(work, problem, problem.PartQuantity!.Value);
        work.History(byTime ? "part accepted by time" : "part accepted", group: problem.Order.GroupId, household: problem.HouseholdId, order: problem.OrderId);
        await work.Supplier(problem.Order.SupplierOrder!.SupplierId, NotificationKind.ProblemDecided, null, $"Part accepted: {problem.Order.Group.Product.Name}", n => $"{n} problems decided",
            $"{problem.Order.Group.Product.Name}: the household accepted your part: {Texts.Money(problem.Refund.Value)} of this order goes back.", "/supplier/problems");
        await work.Save();
    }

    /// <summary>M declines the part: PartOffered → Disputed.</summary>
    public static async Task DeclinePart(Work work, Problem problem)
    {
        if (problem.State != ProblemState.PartOffered)
            throw DomainException.NotNow("This offer was answered already.");
        if (work.Now >= problem.PartUntil)
            throw DomainException.NotNow("The time to answer has passed.");
        problem.State = ProblemState.Disputed;
        problem.DecideUntil = work.Now.AddDays(work.RulesOf(problem.Order.Group).DecideDays);
        work.History("part declined", group: problem.Order.GroupId, household: problem.HouseholdId, order: problem.OrderId);
        await work.Supplier(problem.Order.SupplierOrder!.SupplierId, NotificationKind.ProblemReported, null, $"Part declined: {problem.Order.Group.Product.Name}", n => $"{n} problems",
            $"{problem.Order.Group.Product.Name}: the household declined your part. It is decided by {Texts.Time(problem.DecideUntil.Value)}.", "/supplier/problems");
        await work.Save();
    }

    /// <summary>S disputes: Open → Disputed, a case for the admin.</summary>
    public static async Task Dispute(Work work, Problem problem, string? reason)
    {
        if (problem.State != ProblemState.Open)
            throw DomainException.NotNow("This problem was answered already.");
        if (work.Now >= problem.AnswerUntil)
            throw DomainException.NotNow("The time to answer has passed.");
        Validation.Run(v => v.Text(reason, "reason", Validation.MaxText));
        problem.State = ProblemState.Disputed;
        problem.SupplierReason = reason!.Trim();
        problem.AnsweredAt = work.Now;
        problem.DecideUntil = work.Now.AddDays(work.RulesOf(problem.Order.Group).DecideDays);
        work.History("problem disputed", group: problem.Order.GroupId, household: problem.HouseholdId, order: problem.OrderId);
        await Answered(work, problem, $"{problem.Order.Group.Product.Name}: the supplier disputes your problem: \"{problem.SupplierReason}\". {await RuleDecides(work.Db, problem, work.Now, work.RulesOf(problem.Order.Group), household: true)}");
    }

    /// <summary>T at decide_until (R-6): by the supplier's record, else by the household's claim record.</summary>
    public static async Task AutoDecide(Work work, Problem problem)
    {
        if (problem.State != ProblemState.Disputed || work.Now < problem.DecideUntil)
            return;
        var rules = work.RulesOf(problem.Order.Group);
        var n = await ClaimRecord(work.Db, problem.HouseholdId, work.Now, rules, problem.Id);
        var supplierId = await work.Db.SupplierOrders.Where(s => s.Id == problem.Order.SupplierOrderId).Select(s => s.SupplierId).SingleAsync();
        var bySupplier = await LostTo(work.Db, supplierId, work.Now, rules) >= rules.SupplierLostHouseholds;
        // A captain's "I was at home" is decided once for its drop (M-13.6): every flat by the same record, counted before the first is decided (version 5.2).
        foreach (var report in await CaptainFlow.DropReports(work, problem))
            await AutoDecide(work, report, rules, n, bySupplier);
    }

    private static async Task AutoDecide(Work work, Problem problem, Rules rules, int n, bool bySupplier)
    {
        var (refund, by) = ByRule(problem, bySupplier, n, rules);
        var reason = by == DecidedBy.SupplierRecord
            ? $"Decided by the rule: the supplier lost disputes to {rules.SupplierLostHouseholds} or more households, so what you claimed is refunded: {Texts.Money(refund)}."
            : $"Decided by the rule: you had {n} refunded dispute{(n == 1 ? "" : "s")} in {rules.RecordDays} days, so "
              + (refund == 0 ? "nothing is refunded." : refund >= Math.Min(Money.Line(problem.Order.Price, problem.Quantity), problem.Order.Kept) ? $"what you claimed is refunded: {Texts.Money(refund)}." : $"{(problem.PartQuantity is not null && refund == Money.Line(problem.Order.Price, problem.PartQuantity.Value) ? "the part is" : "half is")} refunded: {Texts.Money(refund)}.");
        await Decide(work, problem, refund == 0 ? null : refund, reason, by);
    }

    /// <summary>A decides a case (16): one problem, or a captain's "I was at home" once for its whole drop (M-13.6, version 5.2): any quantity decides for the
    /// captain, every flat in full; none refuses every flat.</summary>
    public static async Task DecideCase(Work work, int id, decimal? quantity, string reason)
    {
        var problem = await Load(work, id);
        if (!CaptainFlow.IsDropReport(problem))
        {
            await Decide(work, problem, quantity, reason);
            return;
        }
        foreach (var report in await CaptainFlow.DropReports(work, problem))
            await Decide(work, report, quantity is null ? null : report.Quantity, reason);
    }

    /// <summary>A decides (quantity null = refuse); part ≤ quantity ≤ claimed when a part was declined.</summary>
    public static Task Decide(Work work, Problem problem, decimal? quantity, string reason)
    {
        if (problem.State != ProblemState.Disputed)
            throw DomainException.NotNow("This problem is not waiting for a decision.");
        Validation.Run(v =>
        {
            v.Text(reason, "reason", Validation.MaxText);
            v.Check(quantity is null || (quantity > 0 && quantity <= problem.Quantity && quantity >= (problem.PartQuantity ?? 0) && decimal.Round(quantity.Value, 3) == quantity), "quantity",
                problem.PartQuantity is { } part ? $"From {Texts.Amount(part, problem.Order.Group.Product.Unit)} to {Texts.Amount(problem.Quantity, problem.Order.Group.Product.Unit)}."
                : $"At most {Texts.Amount(problem.Quantity, problem.Order.Group.Product.Unit)}.");
        });
        return Decide(work, problem, quantity is null ? null : Math.Min(Money.Line(problem.Order.Price, quantity.Value), problem.Order.Kept), reason, DecidedBy.Admin, quantity);
    }

    /// <summary>Disputed → Decided with a refund of money (null = nothing).</summary>
    private static async Task Decide(Work work, Problem problem, decimal? money, string reason, DecidedBy by, decimal? quantity = null)
    {
        var byTime = by != DecidedBy.Admin;
        if (by == DecidedBy.Admin && work.Now >= problem.DecideUntil)
            throw DomainException.NotNow("The time to decide has passed: the rule decides it.");
        if (quantity is not null && (problem.Order.State is OrderState.PaidOut || problem.Order.PaidOutAt is not null))
            throw DomainException.NotNow("After the payout no refund is possible in the app.");
        problem.State = ProblemState.Decided;
        problem.DecidedBy = by;
        problem.AdminReason = reason.Trim();
        problem.DecidedAt = work.Now;
        var p = problem.Order.Price;
        if (money is { } m)
        {
            var q = quantity ?? (m >= Money.Line(p, problem.Quantity) ? problem.Quantity : decimal.Round(Math.Min(problem.Quantity, m / p), 3, MidpointRounding.ToZero));
            problem.DecidedQuantity = q;
            problem.Refund = await RefundOf(work, problem, q, m);
        }
        quantity = problem.DecidedQuantity;
        work.History(quantity is null ? "problem refused" : $"problem decided: {Texts.Amount(quantity.Value, problem.Order.Group.Product.Unit)}", group: problem.Order.GroupId,
            household: problem.HouseholdId, order: problem.OrderId);
        var name = problem.Order.Group.Product.Name;
        var refused = $"{name}: Ertad refused the problem: {problem.AdminReason}";
        // By time nobody decided: the notices say so, not "Ertad decided".
        var ruled = by == DecidedBy.SupplierRecord ? "the supplier's record" : "the household's claim record";
        await Answered(work, problem, byTime ? $"{name}: {problem.AdminReason}"
            : quantity is null ? refused : $"{name}: Ertad decided: {await RefundLine(work, problem)}. {problem.AdminReason}");
        await work.Supplier(problem.Order.SupplierOrder!.SupplierId, NotificationKind.ProblemDecided, null, $"Problem decided: {name}", n => $"{n} problems decided",
            byTime ? $"{name}: decided by {ruled}: {Texts.Money(problem.Refund ?? 0)} of this order goes back to the household."
            : quantity is null ? refused
            : $"{name}: Ertad decided: {Texts.Money(problem.Refund!.Value)} of this order goes back to the household. {problem.AdminReason}", "/supplier/problems");
        await work.Save();
        await Ended(work, problem, counts: by != DecidedBy.SupplierRecord);
    }

    /// <summary>"refunded to your card" only once the provider succeeded, else "on its way" (decision 10).</summary>
    private static async Task<string> RefundLine(Work work, Problem problem)
    {
        var amount = problem.Refund ?? 0;
        if (problem.Order.CaptainMiss)
            return amount == 0 ? "the drop still counts on your record" : $"the drop no longer counts on your record; {Texts.Money(amount)} of the supplier's payout goes to Ertad, which refunded your neighbours";
        var done = amount == 0 || await work.Db.Payments.AnyAsync(p => p.ProblemId == problem.Id && p.Kind == PaymentKind.Refund && p.RetryOf == null && p.State == PaymentState.Succeeded);
        return await PayerFlow.OnCard(work, problem.Order, done ? Texts.RefundDone(amount) : Texts.RefundOnItsWay(amount)); // 8.9: back to the payer's card
    }

    private static async Task Answered(Work work, Problem problem, string line)
    {
        await work.Member(problem.HouseholdId, NotificationKind.ProblemAnswered, null, $"{problem.Order.Group.Product.Name}: your problem was answered", n => $"{n} problems answered", line, $"/orders/{problem.OrderId}");
        await work.Save();
    }
}
