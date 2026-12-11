using Ertad.Data;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Seed;

/// <summary>Version 5.1, early payout (P-22, TECHNICAL.md 8.15, product 13 "Suppliers": White Cow Dairy, Pro, early payout on). White Cow switches it on at S − 30, 09:00
/// (by then 5 or more of its supplier orders are Done), so from then on the worker pays 80 % of its orders confirmed by a code at 20:00 of that day, as far as the
/// cover rule allows, and the rest at the report time with the Pro fee of 1.0 %. The first River Side neighbour's milk of S − 14, paid early, gets 1 l refunded
/// after the early payout (damaged, reported and accepted at S − 12), so its settlement is below 0 and White Cow's Money shows "Early payout settled, Milk, …"
/// covered by the same payout. All made up.</summary>
public sealed partial class Demo
{
    private const string WhiteCow = "White Cow Dairy";

    private void PlanEarly()
    {
        var whiteCow = _suppliers[WhiteCow];
        Plan(At(-30, 9), "White Cow early payout", () => Do(whiteCow.Actor, async work => await SupplierFlow.SetEarly(work, await work.SupplierRow(whiteCow.Id), true)));
        var neighbour = _river[0];
        Plan(At(-12, 10), "milk problem after an early payout", () => Do(neighbour.Actor, async work =>
            await ProblemFlow.Report(work, await OrderFlow.Load(work, await EarlyMilkOrder(work.Db, neighbour.Id)), ProblemKind.Damaged, 1, "One bottle was leaking.")));
        Plan(At(-12, 10, 30), "milk problem answer", () => Do(whiteCow.Actor, async work =>
        {
            var order = await EarlyMilkOrder(work.Db, neighbour.Id);
            var id = await work.Db.Problems.Where(p => p.OrderId == order).Select(p => p.Id).SingleAsync();
            await ProblemFlow.Accept(work, await ProblemFlow.Load(work, id));
        }));
    }

    /// <summary>The neighbour's milk of River Side, S − 14.</summary>
    private async Task<int> EarlyMilkOrder(AppDb db, int householdId)
    {
        var (milk, day) = (_products["Milk"].Id, _s.AddDays(-14));
        return await db.Orders.Where(o => o.HouseholdId == householdId && o.Group.ProductId == milk && o.Group.AreaId == _riverSide.Id && o.Group.Day == day)
            .Select(o => o.Id).SingleAsync();
    }

    /// <summary>Seed check, early payout: White Cow on, orders paid early and settled, and the neighbour's milk settled below 0 and covered.</summary>
    private async Task CheckEarlyAsync(AppDb db, Action<bool, string> expect)
    {
        var whiteCow = _suppliers[WhiteCow].Id;
        expect(await db.Suppliers.AnyAsync(s => s.Id == whiteCow && s.EarlyPayout), "White Cow Dairy: early payout on");
        expect(await db.Orders.CountAsync(o => o.HeldBy == whiteCow && o.EarlyAmount != null && o.EarlySettledAt != null && o.State == OrderState.PaidOut) >= 3,
            "White Cow Dairy: orders paid early and settled at the report time");
        var order = await EarlyMilkOrder(db, _river[0].Id);
        expect(await db.Orders.AnyAsync(o => o.Id == order && o.EarlyAmount != null && o.EarlySettledAt != null && o.Refunded > 0)
            && await db.SupplierCharges.AnyAsync(c => c.OrderId == order && c.Kind == ChargeKind.EarlySettle && c.Covered == c.Amount),
            "Milk, River Side, S − 14: the first neighbour's order paid early, 1 l refunded after it, its settlement owed and covered");
    }
}
