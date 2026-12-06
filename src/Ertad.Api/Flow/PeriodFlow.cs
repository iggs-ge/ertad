using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>Pro periods of suppliers and Plus periods of households (TECHNICAL.md 8.7, P-11, P-15).</summary>
public static class PeriodFlow
{
    public const int Days = 30;

    public static Task<bool> HasPlus(AppDb db, int householdId, DateTimeOffset now) =>
        db.Periods.AnyAsync(p => p.Kind == PeriodKind.Plus && p.HouseholdId == householdId && p.State == PeriodState.Active && p.StartsAt <= now && p.EndsAt > now);

    public static Task<Period?> ActiveOf(AppDb db, PeriodKind kind, int? supplierId, int? householdId) =>
        db.Periods.SingleOrDefaultAsync(p => p.Kind == kind && p.State == PeriodState.Active && (kind == PeriodKind.Pro ? p.SupplierId == supplierId : p.HouseholdId == householdId));

    /// <summary>A new period, charged at once. Failed: the period is Failed.</summary>
    private static async Task<Period> Start(Work work, PeriodKind kind, int? supplierId, int? householdId, string methodRef, DateTimeOffset from)
    {
        var fee = kind == PeriodKind.Pro ? work.Rules.ProFee : work.Rules.PlusFee;
        var period = new Period { Kind = kind, SupplierId = supplierId, HouseholdId = householdId, StartsAt = from, EndsAt = from.AddDays(Days), Fee = fee, Renew = true, State = PeriodState.Active };
        work.Db.Add(period);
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
            throw new DomainException(ErrorCode.PaymentFailed, "The test card was refused. Nothing was charged.");
        work.History($"joined Plus, {Texts.Money(period.Fee)} charged", household: household.Id);
        await work.Member(household.Id, NotificationKind.PlusCharged, null, "Plus started", $"{Texts.Money(period.Fee)} charged to your test card. Plus until {Texts.Time(period.EndsAt)}.", "/plus");
        await work.Save();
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
                ok ? $"{Texts.Money(next.Fee)} charged. Plus until {Texts.Time(next.EndsAt)}." : "The charge failed, so Plus ended. Nothing is owed.", "/plus");
        await work.Save();
    }
}
