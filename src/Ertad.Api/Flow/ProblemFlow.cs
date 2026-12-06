using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>Problems with an order (TECHNICAL.md 8.6, product 7.6, R-4 to R-7).</summary>
public static class ProblemFlow
{
    public static readonly ProblemKind[] Delivered = [ProblemKind.Missing, ProblemKind.Damaged, ProblemKind.Wrong, ProblemKind.BadQuality];

    public static async Task<Problem> Load(Work work, int id) =>
        await work.Db.Problems.Include(p => p.Order.Group.Product).Include(p => p.Order.Group.Area).Include(p => p.Order.Wish).Include(p => p.Order.SupplierOrder!.Supplier)
            .SingleOrDefaultAsync(p => p.Id == id) ?? throw DomainException.NotFound();

    /// <summary>The kinds a household may report for an order in this state.</summary>
    public static List<ProblemKind> Kinds(Order order) => order.State switch
    {
        OrderState.Confirmed => [.. Delivered],
        OrderState.NotCollected => [ProblemKind.WasAtHome, ProblemKind.GoodsNotThere],
        OrderState.HandedOver => [ProblemKind.DidNotGet],
        _ => [],
    };

    /// <summary>What problems of an order may still concern (product 5.5).</summary>
    public static decimal Most(Order order, decimal shortHandover, IEnumerable<Problem> problems) =>
        Math.Max(0, order.Amount - shortHandover - problems.Where(p => !(p.State == ProblemState.Decided && p.DecidedQuantity is null))
            .Sum(p => p.State == ProblemState.Decided ? p.DecidedQuantity!.Value : p.Quantity));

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
        var most = await Most(work.Db, order);
        if (kind is ProblemKind.DidNotGet or ProblemKind.WasAtHome or ProblemKind.GoodsNotThere)
            quantity = most;
        Validation.Run(v =>
        {
            v.Check(Kinds(order).Contains(kind), "kind", "Choose one of the problems offered.");
            v.Check(quantity > 0 && quantity <= most && decimal.Round(quantity, 3) == quantity, "quantity", $"At most {Texts.Amount(most, order.Group.Product.Unit)} can still be reported.");
            v.Text(text, "text", Validation.MaxText);
        });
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

    /// <summary>S accepts (or T at the deadline): Open → Accepted with a refund.</summary>
    public static async Task Accept(Work work, Problem problem, bool byTime = false)
    {
        if (problem.State != ProblemState.Open)
            throw DomainException.NotNow("This problem was answered already.");
        if (byTime ? work.Now < problem.AnswerUntil : work.Now >= problem.AnswerUntil)
            throw DomainException.NotNow("The time to answer has passed.");
        problem.State = ProblemState.Accepted;
        problem.AnsweredAt = work.Now;
        problem.Refund = await OrderFlow.Refund(work, problem.Order, RefundReason.Problem, problem.Quantity, problem);
        work.History(byTime ? "problem accepted by time" : "problem accepted", group: problem.Order.GroupId, household: problem.HouseholdId, order: problem.OrderId);
        await Answered(work, problem, $"{problem.Order.Group.Product.Name}: the supplier accepted your problem. {Texts.Money(problem.Refund.Value)} refunded.");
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
        await Answered(work, problem, $"{problem.Order.Group.Product.Name}: the supplier disputes your problem: \"{problem.SupplierReason}\". Ertad decides by {Texts.Time(problem.DecideUntil.Value)}.");
    }

    /// <summary>A decides (quantity null = refuse), or T at decide_until with the claimed quantity.</summary>
    public static async Task Decide(Work work, Problem problem, decimal? quantity, string reason, bool byTime = false)
    {
        if (problem.State != ProblemState.Disputed)
            throw DomainException.NotNow("This problem is not waiting for a decision.");
        if (byTime && work.Now < problem.DecideUntil)
            return;
        if (!byTime)
            Validation.Run(v =>
            {
                v.Text(reason, "reason", Validation.MaxText);
                v.Check(quantity is null || (quantity > 0 && quantity <= problem.Quantity && decimal.Round(quantity.Value, 3) == quantity), "quantity", $"At most {Texts.Amount(problem.Quantity, problem.Order.Group.Product.Unit)}.");
            });
        if (quantity is not null && problem.Order.State is OrderState.PaidOut)
            throw DomainException.NotNow("After the payout no refund is possible in the app.");
        problem.State = ProblemState.Decided;
        problem.DecidedQuantity = quantity;
        problem.AdminReason = reason.Trim();
        problem.DecidedAt = work.Now;
        if (quantity is { } q)
            problem.Refund = await OrderFlow.Refund(work, problem.Order, RefundReason.Problem, q, problem);
        work.History(quantity is null ? "problem refused" : $"problem decided: {Texts.Amount(quantity.Value, problem.Order.Group.Product.Unit)}", group: problem.Order.GroupId,
            household: problem.HouseholdId, order: problem.OrderId);
        var text = quantity is null ? $"Ertad refused the problem: {problem.AdminReason}" : $"Ertad decided: {Texts.Money(problem.Refund!.Value)} refunded. {problem.AdminReason}";
        await Answered(work, problem, $"{problem.Order.Group.Product.Name}: {text}");
        await work.Supplier(problem.Order.SupplierOrder!.SupplierId, NotificationKind.ProblemDecided, null, $"Problem decided: {problem.Order.Group.Product.Name}", n => $"{n} problems decided",
            $"{problem.Order.Group.Product.Name}: {text}", "/supplier/problems");
        await work.Save();
    }

    private static async Task Answered(Work work, Problem problem, string line)
    {
        await work.Member(problem.HouseholdId, NotificationKind.ProblemAnswered, null, $"{problem.Order.Group.Product.Name}: your problem was answered", n => $"{n} problems answered", line, $"/orders/{problem.OrderId}");
        await work.Save();
    }
}
