using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Seed;

/// <summary>Version 5.1, services with visit windows (TECHNICAL.md 8.11, product 13): Warm Home Service (Free, Home services, Green Hill) won the boiler group of
/// 14 Vine Street at 58.00 with one window, 10:00–14:00 the day before its day, and visited all 6 homes on time by their codes (rated 4.6 by 5 of them).
/// At S the next boiler group of the building, for S + 12, is Open with the same 6 households; Warm Home Service's price-list row (window D − 1, 10:00–14:00,
/// 6 visits, limit 52.20) is on and bids its last win there, 58.00, when the auction opens at S + 4, 20:00.
/// Version 5.2: the window cleaning group of the building for S + 5 is Answering at S: Warm Home Service won at 34.00 with one window of 5 visits; the 5 households
/// that buy automatically booked them, and Eka, who pays herself, has no visit left: her row is No, "This supplier can visit 5 homes. Your wish waits for the next group." All made up.</summary>
public sealed partial class Demo
{
    private const string Boiler = "Boiler service", WarmHome = "Warm Home Service";
    /// <summary>The past boiler group's day: its visits on the day before, its supplier order Done after the report time.</summary>
    private const int PastBoilerDay = -42;
    private static readonly TimeOnly BoilerFrom = new(10, 0), BoilerTo = new(14, 0);
    private readonly List<Home> _service = [];

    private async Task ServicePeopleAsync()
    {
        // The sixth household of 14 Vine Street: not one of Eka's captain neighbours (it buys only services).
        _service.Add(await HouseholdAsync("Nodar Japaridze", "nodar.v15@example.com", _greenHill, 3, false, false, Way.Door, new AddressInput("Vine Street", "14", "15"), true, DemoAnswer.Pay));
        await SupplierAsync(WarmHome, "Giorgi Tsintsadze", "000100010", [Categories.HomeServices], [_greenHill], false, false, [5, 5, 4, 5, 4], visitsOnly: true);
    }

    private IEnumerable<Home> Building => _vine.Prepend(_eka).Concat(_service);

    private string BuildingKey => Addresses.BuildingKey(_greenHill.Id, "Vine Street", "14");

    private const string Windows = "Window cleaning";
    private const int WindowsDay = 5, WindowsVisits = 5;

    private void PlanService()
    {
        PlanWindowCleaning();
        var day = _s.AddDays(PastBoilerDay);
        var closes = Calendar.ClosesAt(day, false, Rules.Default);
        var opens = Calendar.OpensAt(closes, Rules.Default);
        var visit = day.AddDays(-1);
        Plan(closes.AddDays(-7), "past boiler group", async () =>
        {
            var group = await Do(Actor.Time, async work => (await Placement.OpenGroup(work, await work.Db.Products.SingleAsync(p => p.Id == _products[Boiler].Id),
                await work.Db.Areas.SingleAsync(a => a.Id == _greenHill.Id), day, BuildingKey)).Id);
            foreach (var home in Building)
                await Do(home.Actor, async work => await WishFlow.Join(work, await work.Household(home.Id), await work.Group(group), 1, ShopPrices[Boiler], true, false));
            Plan(opens.AddHours(1), "Warm Home bids", () => Do(_suppliers[WarmHome].Actor, async work =>
                await BidFlow.Place(work, await work.Group(group), await work.SupplierRow(_suppliers[WarmHome].Id),
                    new BidInput(58.00m, [], null, visit, null, null, Confirmed: true, [new ServiceWindow(visit, BoilerFrom, BoilerTo, 6)]))));
        });
        // The worker arrives by each household's code an hour after the window starts (D-3), so every visit is on time.
        Plan(Calendar.At(visit, BoilerFrom.AddHours(1)), "boiler visits", async () =>
        {
            foreach (var o in (await DueAsync(visit, OrderState.Ordered)).Where(o => o.Way == Way.Visit))
                await Do(SupplierOf(o.Supplier).Actor, async work =>
                {
                    var order = await OrderFlow.Load(work, o.Order);
                    await OrderFlow.Handover(work, order, await OrderFlow.CodeOf(work, order), order.Amount);
                });
        });
        // 5 of the 6 households rate the next day: 5, 5, 4, 5, 4 is 4.6.
        Plan(Calendar.At(visit.AddDays(1), new TimeOnly(12, 0)), "boiler ratings", async () =>
        {
            var orders = await VisitOrders(visit);
            int[] stars = [5, 5, 4, 5, 4];
            foreach (var (o, i) in orders.Take(stars.Length).Select((o, i) => (o, i)))
            {
                var home = Building.Single(h => h.Id == o.Household);
                await Do(home.Actor, async work => await OrderFlow.Rate(work, await OrderFlow.Load(work, o.Order), stars[i], i == 0 ? "On time and explained every step." : null));
            }
        });
        // S + 12: the next boiler group of the building, joined at S 09:00 (after the S + 5 groups stopped taking wishes).
        Plan(At(0, 9, 10), "Vine Street boiler", async () =>
        {
            foreach (var home in Building)
                await OneTime(home, Boiler, 1, ShopPrices[Boiler], true);
        });
    }

    /// <summary>Version 5.2 (S-9.1): every window of the winner full, an asked household's row ends as No and waits for the next group.</summary>
    private void PlanWindowCleaning()
    {
        var day = _s.AddDays(WindowsDay);
        var closes = Calendar.ClosesAt(day, false, Rules.Default);
        var opens = Calendar.OpensAt(closes, Rules.Default);
        var visit = day.AddDays(-1);
        Plan(closes.AddDays(-7), "window cleaning group", async () =>
        {
            var group = await Do(Actor.Time, async work => (await Placement.OpenGroup(work, await work.Db.Products.SingleAsync(p => p.Id == _products[Windows].Id),
                await work.Db.Areas.SingleAsync(a => a.Id == _greenHill.Id), day, BuildingKey)).Id);
            foreach (var home in Building)
                await Do(home.Actor, async work => await WishFlow.Join(work, await work.Household(home.Id), await work.Group(group), 1, ShopPrices[Windows], home.Id != _eka.Id, false));
            Plan(opens.AddHours(1), "Warm Home bids for window cleaning", () => Do(_suppliers[WarmHome].Actor, async work =>
                await BidFlow.Place(work, await work.Group(group), await work.SupplierRow(_suppliers[WarmHome].Id),
                    new BidInput(34.00m, [], null, visit, null, null, Confirmed: true, [new ServiceWindow(visit, BoilerFrom, BoilerTo, WindowsVisits)]))));
        });
    }

    private async Task<List<(int Order, int Household)>> VisitOrders(DateOnly day)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        return [.. (await db.Orders.Where(o => o.Way == Way.Visit && o.DeliveryDay == day && o.State == OrderState.Confirmed).OrderBy(o => o.Id)
            .Select(o => new { o.Id, o.HouseholdId }).ToListAsync()).Select(o => (o.Id, o.HouseholdId))];
    }

    /// <summary>D-3: Warm Home Service's boiler row, on from S.</summary>
    private void ServiceRow(Work work) => work.Db.Add(new PriceRow
    {
        SupplierId = _suppliers[WarmHome].Id, ProductId = _products[Boiler].Id, AreaIds = [_greenHill.Id], LimitPrice = 52.20m, DayOffset = 1,
        Windows = [new RowWindow(1, BoilerFrom, BoilerTo, 6)], On = true, SavedAt = work.Now,
    });

    /// <summary>Seed check, version 5.1: the past boiler group, Warm Home Service's record and the boiler group at S.</summary>
    private async Task CheckServiceAsync(AppDb db, Action<bool, string> expect)
    {
        var boiler = _products[Boiler].Id;
        var past = await db.Groups.AsNoTracking().Include(g => g.WinningBid).SingleOrDefaultAsync(g => g.ProductId == boiler && g.Day == _s.AddDays(PastBoilerDay));
        expect(past is { State: GroupState.Done, Price: 58.00m, WinningBid.Windows.Count: 1 } && past.PlaceKey == BuildingKey, "boiler S − 42: Done at 58.00 for 14 Vine Street");
        var warm = _suppliers[WarmHome].Id;
        var visits = await db.Orders.AsNoTracking().Where(o => o.SupplierOrder!.SupplierId == warm).ToListAsync();
        expect(visits.Count == 6 && visits.All(o => o.Way == Way.Visit && o.ConfirmedBy == ConfirmedBy.Code && !o.Late) && !await db.RecordEvents.AnyAsync(r => r.SupplierId == warm),
            "Warm Home Service: 6 visits, all on time by code");
        var rated = visits.Where(o => o.Stars is not null).ToList();
        expect(rated.Count == 5 && rated.Average(o => o.Stars!.Value) == 4.6, "Warm Home Service: rated 4.6 by 5 households");
        var now = await db.Groups.AsNoTracking().SingleOrDefaultAsync(g => g.ProductId == boiler && g.Day == _s.AddDays(12));
        expect(now is { State: GroupState.Open } && now.PlaceKey == BuildingKey
            && await db.Wishes.Where(w => w.GroupId == now.Id && w.State == WishState.InGroup).Select(w => w.HouseholdId).Distinct().CountAsync() == 6,
            "boiler S + 12: Open with 6 households of 14 Vine Street");
        expect(await db.PriceRows.AnyAsync(r => r.SupplierId == warm && r.On && r.Windows != null), "Warm Home Service: boiler row on");
        var windows = _products[Windows].Id;
        var cleaning = await db.Groups.AsNoTracking().SingleOrDefaultAsync(g => g.ProductId == windows && g.Day == _s.AddDays(WindowsDay));
        var answers = cleaning is null ? [] : await db.Wishes.AsNoTracking().Where(w => w.GroupId == cleaning.Id).Select(w => new { w.HouseholdId, w.State, w.AskedReason }).ToListAsync();
        expect(cleaning is { State: GroupState.Answering, Price: 34.00m } && answers.Count(a => a.State == WishState.Yes) == WindowsVisits
            && answers.Any(a => a.HouseholdId == _eka.Id && a.State == WishState.No && a.AskedReason == $"This supplier can visit {WindowsVisits} homes. Your wish waits for the next group."),
            "window cleaning S + 5: Answering, 5 visits booked, Eka waits for the next group");
    }
}
