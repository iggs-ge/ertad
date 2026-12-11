using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <param name="Saved">Null: there was no recent shop price to compare with, or it was not collected.</param>
/// <param name="NotCollected">P-17: paid out without being collected, never a saving.</param>
public sealed record SavedRow(C.SavingsKind Kind, int HouseholdId, int? OrderId, DateTimeOffset At, string Name, string? Category, decimal? Amount, Unit? Unit, decimal? Price, C.ShopPrice? Shop,
    decimal? Saved, bool NotCollected = false)
{
    public string Month => Savings.MonthOf(Calendar.Day(At));
}

/// <summary>Product 5.4 and TECHNICAL.md 5, the only place: orders paid out with the group's shop price, Plus returns, minus Plus fees paid.</summary>
public static class Savings
{
    public static string MonthOf(DateOnly day) => day.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

    /// <param name="household">Null: all households.</param>
    /// <param name="payerId">A payer (14.5): only the orders on its card, no Plus rows.</param>
    public static async Task<List<SavedRow>> Rows(View v, int? household, DateTimeOffset? from = null, DateTimeOffset? to = null, int? payerId = null)
    {
        var orders = await v.Db.Orders.Where(o => (o.State == OrderState.PaidOut || (o.State == OrderState.NotCollected && o.PaidOutAt != null && !o.CaptainMiss)) && (household == null || o.HouseholdId == household) && (payerId == null || o.PayerId == payerId) && (from == null || o.PaidOutAt >= from) && (to == null || o.PaidOutAt < to))
            .Select(o => new
            {
                o.HouseholdId, o.Id, At = o.PaidOutAt!.Value, o.Group.Product.Name, o.Group.Product.Category, o.Group.Product.Unit, o.Price, o.Group.ShopPrice, o.Group.ShopSource, o.Group.ShopSeenOn,
                Kept = o.Amount - o.RefundedQuantity, o.PlusReturn, NotCollected = o.State == OrderState.NotCollected,
            }).ToListAsync();
        var fees = await v.Db.Payments.Where(p => payerId == null && p.Kind == PaymentKind.Charge && p.HouseholdId != null && p.State == PaymentState.Succeeded && (household == null || p.HouseholdId == household)
                && (from == null || p.CreatedAt >= from) && (to == null || p.CreatedAt < to))
            .Select(p => new { HouseholdId = p.HouseholdId!.Value, p.CreatedAt, p.Amount }).ToListAsync();
        return [.. orders.Where(o => o.Kept > 0).Select(o => new SavedRow(C.SavingsKind.Order, o.HouseholdId, o.Id, o.At, o.Name, o.Category, o.Kept, o.Unit, o.Price,
                Map.ShopPrice(o.ShopPrice, o.ShopSource, o.ShopSeenOn), o.ShopPrice is { } shop && !o.NotCollected ? Money.Saving(shop, o.Price, o.Kept) : null, o.NotCollected))
            .Concat(orders.Where(o => o.PlusReturn > 0).Select(o => new SavedRow(C.SavingsKind.PlusReturn, o.HouseholdId, o.Id, o.At, $"{o.Name}: Plus return", null, null, null, null, null, o.PlusReturn)))
            .Concat(fees.Select(f => new SavedRow(C.SavingsKind.PlusFee, f.HouseholdId, null, f.CreatedAt, "Plus fee", null, null, null, null, null, -f.Amount)))
            .OrderByDescending(r => r.At).ThenByDescending(r => r.OrderId).ThenBy(r => r.Kind).ThenBy(r => r.Name)];
    }

    /// <summary>12 months up to this one, oldest first.</summary>
    public static List<string> Months(DateOnly today) => [.. Enumerable.Range(0, 12).Select(i => MonthOf(new DateOnly(today.Year, today.Month, 1).AddMonths(i - 11)))];

    public static Task<C.SavingsPage> Page(View v) => Page(v, null);

    public static async Task<C.SavingsPage> Page(View v, int? payerId)
    {
        var rows = await Rows(v, v.Home!.Id, payerId: payerId);
        var products = rows.Where(r => r.Kind == C.SavingsKind.Order).ToList();
        decimal Sum(IEnumerable<SavedRow> some) => some.Sum(r => r.Saved ?? 0);
        // A month counts the orders only; its Plus fees are their own row (lead's decision, P-19 on the first day), the total counts both.
        decimal OnOrders(string month) => Sum(rows.Where(r => r.Month == month && r.Kind != C.SavingsKind.PlusFee));
        decimal Fees(string month) => Sum(rows.Where(r => r.Month == month && r.Kind == C.SavingsKind.PlusFee));
        return new C.SavingsPage(OnOrders(MonthOf(v.Today)), products.Count(r => r.NotCollected), Sum(rows), [.. Months(v.Today).Select(m => new C.MonthSaved(m, OnOrders(m), Fees(m)))],
            [.. products.Where(r => r.Saved is not null).GroupBy(r => r.Category!).Select(g => new C.CategorySaved(g.Key, Sum(g))).OrderByDescending(c => c.Saved).ThenBy(c => c.Category)],
            Sum(rows.Where(r => r.Kind == C.SavingsKind.PlusReturn)), Sum(rows.Where(r => r.Kind == C.SavingsKind.PlusFee)), Sum(products.Where(r => r.Saved < 0)), products.Count(r => r.Saved is null && !r.NotCollected),
            [
                .. payerId is null
                    ? new[]
                    {
                        "For each order we compare the price you paid with the normal shop price that we noted with its source and date.",
                        "The difference times the amount you kept is what you saved. It can be below zero.",
                        "It counts in the month in which the supplier was paid.",
                        "Plus returns count as saved; Plus fees you paid are subtracted from the total and shown apart for each month.",
                    }
                    // A payer gets no Plus return and pays no Plus fee (P-18, version 5.1): its method has no Plus line, and the month is the one of its Home.
                    : [
                        "For each order on your card we compare the price paid with the normal shop price that we noted with its source and date.",
                        "The difference times the amount kept is what was saved. It can be below zero.",
                        "It counts in the month in which the supplier was paid, after the delivery, here and on your Home.",
                    ],
                $"Orders without a shop price of the last {v.Rules.ShopPriceDays} days are listed, but not compared.",
            ]);
    }

    public static async Task<List<C.SavingsLine>> Lines(View v, string? month, string? category) =>
        [.. (await Rows(v, v.Home!.Id)).Where(r => (month is null || r.Month == month) && (category is null || r.Category == category))
            .Select(r => new C.SavingsLine(r.Kind, r.OrderId, Calendar.Day(r.At), r.Name, r.Category, r.Amount, r.Unit, r.Price, r.Shop, r.Saved, r.NotCollected))];
}
