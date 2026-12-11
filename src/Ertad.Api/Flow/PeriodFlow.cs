using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>Pro periods of suppliers and Plus periods of households (TECHNICAL.md 8.7, P-11, P-15).</summary>
public static class PeriodFlow
{
    public const int Days = 30;

    /// <summary>P-11: the Plus fee of a household of this kind; a business pays businessPlusFee (its cap is then fee × plusCapFees).</summary>
    public static decimal PlusFee(HouseholdKind kind, Rules rules) => kind == HouseholdKind.Business ? rules.BusinessPlusFee : rules.PlusFee;

    public static Task<bool> HasPlus(AppDb db, int householdId, DateTimeOffset now) =>
        db.Periods.AnyAsync(p => p.Kind == PeriodKind.Plus && p.HouseholdId == householdId && p.State == PeriodState.Active && p.StartsAt <= now && p.EndsAt > now);

    public static Task<Period?> ActiveOf(AppDb db, PeriodKind kind, int? supplierId, int? householdId) =>
        db.Periods.SingleOrDefaultAsync(p => p.Kind == kind && p.State == PeriodState.Active && (kind == PeriodKind.Pro ? p.SupplierId == supplierId : p.HouseholdId == householdId));

    /// <summary>A new period, charged at once. Failed: the period is Failed.</summary>
    private static async Task<Period> Start(Work work, PeriodKind kind, int? supplierId, int? householdId, string methodRef, DateTimeOffset from)
    {
        var fee = kind == PeriodKind.Pro ? work.Rules.ProFee
            : PlusFee(await work.Db.Households.Where(h => h.Id == householdId).Select(h => h.Kind).SingleAsync(), work.Rules);
        var period = new Period { Kind = kind, SupplierId = supplierId, HouseholdId = householdId, StartsAt = from, EndsAt = from.AddDays(Days), Fee = fee, Renew = true, State = PeriodState.Active };
        work.Db.Add(period);
        // M-13.4: a captain's earned free period waives this Plus fee; nothing is charged.
        if (kind == PeriodKind.Plus && await work.Db.Captains.Where(c => c.HouseholdId == householdId && c.FreePeriods > 0).OrderBy(c => c.Id).FirstOrDefaultAsync() is { } captain)
        {
            captain.FreePeriods--;
            (period.Fee, period.Waived) = (0, true);
            work.History("a free Plus period as captain", household: householdId);
            await work.Save();
            return period;
        }
        await work.Save();
        var key = $"charge:{period.Id}";
        var payment = await work.Payments.Run(PaymentKind.Charge, key, fee, p => p.Charge(key, methodRef, fee),
            row => (row.PeriodId, row.SupplierId, row.HouseholdId) = (period.Id, supplierId, householdId));
        if (payment.State != PaymentState.Succeeded)
            period.State = PeriodState.Failed;
        await work.Save();
        return period;
    }

    /// <summary>From the approved checkout `pro`.</summary>
    public static async Task StartPro(Work work, Supplier supplier)
    {
        if (!work.Rules.PlansOn)
            throw DomainException.NotNow("Plans are off.");
        if (await ActiveOf(work.Db, PeriodKind.Pro, supplier.Id, null) is { } active)
        {
            active.Renew = true;
            await work.Save();
            return;
        }
        var period = await Start(work, PeriodKind.Pro, supplier.Id, null, supplier.CardRef!, work.Now);
        if (period.State == PeriodState.Failed)
            await work.Supplier(supplier.Id, NotificationKind.PlanFailed, null, "Pro could not be charged", "The test card was refused. You stay on Free.", "/supplier/money");
        else
        {
            work.History($"Pro started, {Texts.Money(period.Fee)} charged", supplier: supplier.Id);
            await work.Supplier(supplier.Id, NotificationKind.PlanCharged, null, "Pro started",
                $"{Texts.Money(period.Fee)} charged to your test card. Pro until {Texts.Time(period.EndsAt)}, then renewed.", "/supplier/money");
        }
        await work.Save();
    }

    /// <summary>Back to Free at the end of the paid period.</summary>
    public static async Task ToFree(Work work, Supplier supplier)
    {
        if (await ActiveOf(work.Db, PeriodKind.Pro, supplier.Id, null) is { } period)
        {
            period.Renew = false;
            work.History("Pro ends at the end of the period", supplier: supplier.Id);
        }
        await work.Save();
    }

    public static async Task JoinPlus(Work work, Household household)
    {
        if (!work.Rules.PlusOn)
            throw DomainException.NotFound();
        if (household.CardRef is null)
            throw new DomainException(ErrorCode.NoSavedCard, "Plus needs a saved test card. Save one first.");
        if ((await PayerOrders(work.Db, household.Id, work.Now)).All)
            throw DomainException.NotNow("Every order of your last " + Days + " days was paid by your payer. Orders your payer pays get no Plus return.");
        if (await ActiveOf(work.Db, PeriodKind.Plus, null, household.Id) is { } active)
        {
            if (active.Renew)
                throw DomainException.NotNow("You have Plus already.");
            active.Renew = true;
            await work.Save();
            return;
        }
        var period = await Start(work, PeriodKind.Plus, null, household.Id, household.CardRef, work.Now);
        if (period.State == PeriodState.Failed)
            throw DomainException.NotNow("The test card was refused. Nothing was charged.");
        work.History($"joined Plus, {Texts.Money(period.Fee)} charged", household: household.Id);
        await work.Member(household.Id, NotificationKind.PlusCharged, null, "Plus started", period.Waived ? $"Free for this period: you earned it as your building's captain. Plus until {Texts.Time(period.EndsAt)}." : $"{Texts.Money(period.Fee)} charged to your test card. Plus until {Texts.Time(period.EndsAt)}.", "/plus");
        await work.Save();
    }

    /// <summary>M-10.3 (version 5.2): the name of the household's Active payer, and whether every order taken in the last 30 days was paid by a payer
    /// (then Plus is not offered: what a payer pays gets no return, P-18).</summary>
    public static async Task<(string? Payer, bool All)> PayerOrders(AppDb db, int householdId, DateTimeOffset now)
    {
        var payer = await db.PayerLinks.Where(l => l.HouseholdId == householdId && l.State == PayerLinkState.Active).Select(l => l.Payer!.User.Name).FirstOrDefaultAsync();
        if (payer is null)
            return (null, false);
        var from = now.AddDays(-Days);
        var taken = db.Orders.Where(o => o.HouseholdId == householdId && o.TakenAt >= from);
        return (payer, await taken.AnyAsync() && !await taken.AnyAsync(o => o.PayerId == null));
    }

    public static async Task CancelPlus(Work work, Household household)
    {
        if (await ActiveOf(work.Db, PeriodKind.Plus, null, household.Id) is not { Renew: true } period)
            throw DomainException.NotNow("Plus does not renew now.");
        period.Renew = false;
        work.History("Plus cancelled, ends at the end of the period", household: household.Id);
        await work.Save();
    }

    /// <summary>T at ends_at: renew with the fee now, or end.</summary>
    public static async Task RenewOrEnd(Work work, Period period)
    {
        if (period.State != PeriodState.Active || work.Now < period.EndsAt)
            return;
        period.State = PeriodState.Ended;
        await work.Save();
        var on = period.Kind == PeriodKind.Pro ? work.Rules.PlansOn : work.Rules.PlusOn;
        string? method = period.Kind == PeriodKind.Pro
            ? await work.Db.Suppliers.Where(s => s.Id == period.SupplierId).Select(s => s.CardRef).SingleAsync()
            : await work.Db.Households.Where(h => h.Id == period.HouseholdId).Select(h => h.CardRef).SingleAsync();
        if (!period.Renew || !on)
            return;
        var next = await Start(work, period.Kind, period.SupplierId, period.HouseholdId, method ?? "", period.EndsAt);
        var ok = next.State == PeriodState.Active;
        if (period.Kind == PeriodKind.Pro)
            await work.Supplier(period.SupplierId!.Value, ok ? NotificationKind.PlanCharged : NotificationKind.PlanFailed, null, ok ? "Pro renewed" : "Pro ended",
                ok ? $"{Texts.Money(next.Fee)} charged. Pro until {Texts.Time(next.EndsAt)}." : "The charge failed, so you are on Free now.", "/supplier/money");
        else
            await work.Member(period.HouseholdId!.Value, ok ? NotificationKind.PlusCharged : NotificationKind.PlusFailed, null, ok ? "Plus renewed" : "Plus ended",
                ok && next.Waived ? $"Free for this period: you earned it as your building's captain. Plus until {Texts.Time(next.EndsAt)}." : ok ? $"{Texts.Money(next.Fee)} charged. Plus until {Texts.Time(next.EndsAt)}." : "The charge failed, so Plus ended. Nothing is owed.", "/plus");
        await work.Save();
    }

    // ---- Plus numbers (P-20, M-10.3) ----

    /// <summary>The Plus orders of a household whose money was taken in [from, to): returned = paid out returns; coming = returns still to come after delivery.</summary>
    /// <param name="cap">The cap of the period (<see cref="Cap"/>): coming never goes above what is left of it.</param>
    public static async Task<(decimal Returned, decimal Coming, bool AllDone)> PlusReturns(AppDb db, int householdId, DateTimeOffset from, DateTimeOffset to, decimal? cap = null)
    {
        var orders = await db.Orders.AsNoTracking().Include(o => o.Group).Where(o => o.HouseholdId == householdId && o.Plus && o.TakenAt >= from && o.TakenAt < to).ToListAsync();
        var returned = orders.Where(o => o.PaidOutAt is not null).Sum(o => o.PlusReturn ?? 0);
        var open = orders.Where(o => o.PaidOutAt is null && o.State != OrderState.Refunded).ToList();
        var coming = open.Sum(o => o.PlusReturn ?? Money.PlusReturn(o.Kept, (o.Group.Rules ?? Rules.Default).PlusReturnPercent));
        return (returned, cap is { } most ? Math.Min(coming, Math.Max(0, most - returned)) : coming, open.Count == 0);
    }

    /// <summary>The most a Plus period returns (P-18): its fee times the rule, so one large order cannot return many fees.</summary>
    public static decimal Cap(Period period, Rules rules) => (period.Waived ? rules.PlusFee : period.Fee) * rules.PlusCapFees;

    /// <summary>The return of a Plus order at its payout (P-18): its % of the kept amount, never above what is left of the cap of the period its money was taken in.</summary>
    public static async Task<decimal> PlusReturnOf(AppDb db, Order order, Rules rules)
    {
        var full = Money.PlusReturn(order.Kept, rules.PlusReturnPercent);
        var period = await db.Periods.AsNoTracking().Where(p => p.Kind == PeriodKind.Plus && p.HouseholdId == order.HouseholdId && p.StartsAt <= order.TakenAt && p.EndsAt > order.TakenAt)
            .OrderByDescending(p => p.Id).FirstOrDefaultAsync();
        if (period is null)
            return full;
        var given = await db.Orders.Where(o => o.HouseholdId == order.HouseholdId && o.Id != order.Id && o.Plus && o.TakenAt >= period.StartsAt && o.TakenAt < period.EndsAt)
            .SumAsync(o => o.PlusReturn ?? 0);
        return Math.Min(full, Math.Max(0, Cap(period, rules) - given));
    }

    public static string PeriodName(Period p) => $"{Texts.ShortDay(Calendar.Day(p.StartsAt))} to {Texts.ShortDay(Calendar.Day(p.EndsAt.AddMinutes(-1)))}";

    public static string ReviewText(Period p, decimal returned) =>
        $"Your Plus period {PeriodName(p)} returned {Texts.Money(returned)} for a fee of {Texts.Money(p.Fee)}. Stop Plus?";

    /// <summary>T (M-10.3): a Plus period that ended and whose orders are all paid out or refunded is reviewed once; below its fee, while Plus renews, one notice.</summary>
    public static async Task ReviewPlus(Work work, Period period)
    {
        if (period.Kind != PeriodKind.Plus || period.ReviewedAt is not null || period.EndsAt > work.Now)
            return;
        var (returned, _, done) = await PlusReturns(work.Db, period.HouseholdId!.Value, period.StartsAt, period.EndsAt);
        if (!done)
            return;
        period.ReviewedAt = work.Now;
        if (!period.Waived && returned < period.Fee && await ActiveOf(work.Db, PeriodKind.Plus, null, period.HouseholdId) is { Renew: true })
            await work.Member(period.HouseholdId.Value, NotificationKind.PlusReview, null, "Your Plus period", ReviewText(period, returned), "/plus");
        await work.Save();
    }
}
