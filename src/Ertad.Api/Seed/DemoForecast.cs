using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Seed;

/// <summary>Version 5.1, demand forecast (TECHNICAL.md 15.2, 18, PRODUCT 13): three Green Hill neighbours start potatoes every 2 weeks at S − 1, 19:00 (no
/// 2-week day is open then, so no wish is made) and pause them until S + 13, after the story's potatoes of S + 12 close. Mountain Root (Pro, one-tap
/// `mountainRoot`) sees potatoes in Green Hill: the past rounds in every week, Nino's 10 kg in the weeks of S + 12 and S + 26, and from the week of S + 26 the
/// three resumed subscriptions. Kartli Fields (Free) sees next week's high only. All made up.</summary>
public sealed partial class Demo
{
    private static readonly (int Home, decimal Kg)[] ForecastNeighbours = [(4, 8), (5, 6), (6, 12)];

    private void PlanForecast()
    {
        foreach (var (index, kg) in ForecastNeighbours)
            Plan(At(-1, 19), "forecast subscriptions", () => Do(_green[index].Actor, async work =>
            {
                var home = await work.Household(_green[index].Id);
                var list = await SubscriptionFlow.AddToOwnList(work, home, Rhythm.Every2Weeks, [new ItemInput(_products["Potatoes"].Id, kg, 1.60m, true, LimitFrom.Typed)]);
                await SubscriptionFlow.Pause(work, list, _s.AddDays(13));
            }));
    }

    /// <summary>Seed check: Mountain Root's forecast at S has potatoes in Green Hill with numbers in all 4 weeks, 4 subscriptions in the week of S + 26.</summary>
    private async Task CheckForecastAsync(AppDb db, Action<bool, string> expect)
    {
        var user = _suppliers["Mountain Root"].User;
        var forecast = await ForecastViews.Page(await View.LoadAsync(db, End, false, user));
        var potatoes = forecast.Rows.SingleOrDefault(r => r.Product.Name == "Potatoes" && r.AreaName == _greenHill.Name);
        var s26 = potatoes?.Weeks.SingleOrDefault(w => w.Week <= _s.AddDays(26) && _s.AddDays(26) < w.Week.AddDays(7));
        expect(forecast.Pro && potatoes is not null && potatoes.Weeks.Count == ForecastViews.Weeks && potatoes.Weeks.All(w => w.High > 0) && s26?.Subscriptions == 4,
            "Mountain Root's forecast: potatoes in Green Hill, 4 weeks with numbers, 4 subscriptions in the week of S + 26");
    }
}
