using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Endpoints;
using Ertad.Flow;
using Ertad.Worker;
using Microsoft.EntityFrameworkCore;
using static Ertad.Data.Categories;
using Area = Ertad.Data.Area;
using Group = Ertad.Data.Group;
using Household = Ertad.Data.Household;
using Product = Ertad.Data.Product;
using Settings = Ertad.Data.Settings;
using Supplier = Ertad.Data.Supplier;

namespace Ertad.Seed;

/// <summary>The demo of product 13 and TECHNICAL.md 18. Everything is made up. The time of the app is moved from S − 120 to S 10:00, and every
/// row is made by the flow methods and the worker at its own time, so that all numbers come from the normal rules.</summary>
public sealed partial class Demo
{
    private const string ShopSource = "Demo price check";
    public static readonly TimeOnly SeedTime = new(10, 0);

    private readonly IServiceProvider _services;
    private readonly AppClock _clock;
    private readonly Writer _writer;
    private readonly Ticker _ticker;
    /// <summary>S, the day of the demo.</summary>
    private readonly DateOnly _s;

    private readonly PriorityQueue<(string Name, Func<Task> Action), (DateTimeOffset At, int Order)> _plan = new();
    private int _order;

    private Dictionary<string, Product> _products = [];
    private readonly Dictionary<string, SupplierInfo> _suppliers = [];
    private readonly List<Home> _green = [], _river = [], _vine = [];
    private Home _eka = null!;
    private IEnumerable<Home> Homes => _green.Concat(_river).Concat(_vine).Concat(_service).Concat(_cafe is null ? [] : [_cafe]);
    private Home _nino = null!;
    private Area _greenHill = null!, _riverSide = null!;
    private int _adminUser;

    /// <summary>Groups whose orders are handed over on the next morning (late), short by one step, or not collected by a household.</summary>
    private readonly HashSet<int> _late = [], _short = [];
    private readonly HashSet<(int Group, int Household)> _notCollected = [];
    /// <summary>Groups that get no bid by the seed's own rule.</summary>
    private readonly HashSet<string> _noBid = [];
    private readonly HashSet<int> _problemFor = [];

    private sealed record Home(int Id, int User, string Name, int People)
    {
        public Actor Actor => new(ActorKind.Member, User);
    }

    private sealed record SupplierInfo(int Id, int User, string Name, int[] Stars)
    {
        public Actor Actor => new(ActorKind.Supplier, User, Id);
    }

    private Demo(IServiceProvider services, DateOnly s)
    {
        _services = services;
        _clock = services.GetRequiredService<AppClock>();
        _writer = services.GetRequiredService<Writer>();
        _ticker = services.GetRequiredService<Ticker>();
        _s = s;
    }

    public static string EmailOf(DemoPerson person) => person switch
    {
        DemoPerson.Nino => "nino@example.com",
        DemoPerson.Keti => "keti@example.com",
        DemoPerson.Eka => "eka@example.com",
        DemoPerson.Dato => "dato@example.com",
        DemoPerson.Tamar => "tamar@example.com",
        DemoPerson.Cafe => "corner-cafe@example.com",
        DemoPerson.Office => "hill-office@example.com",
        DemoPerson.WhiteCow => "white-cow-dairy@example.invalid",
        DemoPerson.Kartli => "kartli-fields@example.invalid",
        DemoPerson.WarmHome => "warm-home-service@example.invalid",
        DemoPerson.MountainRoot => "mountain-root@example.invalid",
        _ => "admin@example.com",
    };

    // ---- Days ----

    /// <summary>Green Hill: S − 2, S + 5, S + 12 (number 28: all rhythms meet). River Side: S, S + 7.</summary>
    private DateOnly GreenFirst => _s.AddDays(12 - 7 * 28);
    private DateOnly RiverFirst => _s.AddDays(-7 * 28);
    private DateTimeOffset At(int day, int hour, int minute = 0) => Calendar.At(_s.AddDays(day), new TimeOnly(hour, minute));
    private DateTimeOffset End => Calendar.At(_s, SeedTime);

    // ---- Fill ----

    /// <summary>Empties all tables and fills them again from S − 120 to S 10:00 (D-4). Not one transaction: each step is a writer run of its own,
    /// as in the app. The clock stands still between the steps, so that real time (a slow database) cannot change the demo. A failure empties
    /// the tables again, so that the next start seeds again instead of opening a half demo.</summary>
    public static async Task SeedAsync(IServiceProvider services)
    {
        var clock = services.GetRequiredService<AppClock>();
        var s = Calendar.Day(clock.RealNow);
        var demo = new Demo(services, s);
        try
        {
            await demo.EmptyAsync();
            await demo.RunAsync();
            await demo.CheckAsync();
        }
        catch (Exception e)
        {
            clock.Unpin();
            try
            {
                await demo.EmptyAsync(fill: false);
            }
            catch (Exception cleanup)
            {
                throw new AggregateException(e, cleanup);
            }
            throw;
        }
    }

    private async Task EmptyAsync(bool fill = true)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        await db.Database.MigrateAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"select pg_advisory_xact_lock({Writer.Lock})");
        var tables = db.Model.GetEntityTypes().Select(t => t.GetTableName()).OfType<string>().Distinct().Select(t => $"\"{t}\"");
        // Names of our own tables, not input.
#pragma warning disable EF1002
        await db.Database.ExecuteSqlRawAsync($"truncate {string.Join(", ", tables)} restart identity cascade");
#pragma warning restore EF1002
        if (!fill)
        {
            await transaction.CommitAsync();
            return;
        }
        var start = At(-120, 8);
        db.Now = start;
        // The made-up history is from before the minimum group value (7.2); it counts from S on (FinishAsync).
        db.Add(new Settings { Id = 1, Phone = "555 000 000", Email = "help@example.com", IsDemo = true, SeededOn = _s, ClockOffsetSeconds = Offset(start), Rules = Rules.Default with { MinGroupValue = 0 } });
        await Catalogue.AddAsync(db);
        await DemoSeasonsAsync(db);
        // The made-up history has no new suppliers (P-4a): the limits count from S on (FinishAsync).
        await db.Categories.ExecuteUpdateAsync(c => c.SetProperty(x => x.NewSupplierLimit, 100000m));
        db.Add(new Area { Name = "Green Hill", FirstDeliveryDay = GreenFirst });
        db.Add(new Area { Name = "River Side", FirstDeliveryDay = RiverFirst });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        _clock.Unpin();
        _clock.Offset = TimeSpan.FromSeconds(Offset(start));
        _clock.Pin(start);
        _products = await db.Products.AsNoTracking().ToDictionaryAsync(p => p.Name);
        _greenHill = await db.Areas.AsNoTracking().SingleAsync(a => a.Name == "Green Hill");
        _riverSide = await db.Areas.AsNoTracking().SingleAsync(a => a.Name == "River Side");
    }

    /// <summary>Seconds from the real time to this time, rounded up so that an event is never a part of a second ahead.</summary>
    private long Offset(DateTimeOffset at) => (long)Math.Ceiling((at - _clock.RealNow).TotalSeconds);

    private Task MoveTo(DateTimeOffset at)
    {
        _clock.Pin(at);
        return Task.CompletedTask;
    }

    // ---- Steps ----

    private void Plan(DateTimeOffset at, string name, Func<Task> action) => _plan.Enqueue((name, action), (at, _order++));

    private async Task<T> Do<T>(Actor actor, Func<Work, Task<T>> action)
    {
        try
        {
            return await _writer.RunAsync(actor, action);
        }
        catch (DomainException e) when (e.Errors is { } errors)
        {
            throw new DomainException(e.Code, $"{e.Message} {string.Join(" ", errors.Select(x => $"{x.Key}: {string.Join(" ", x.Value)}"))}") { Errors = errors };
        }
    }

    private Task Do(Actor actor, Func<Work, Task> action) => Do(actor, async work =>
    {
        await action(work);
        return 0;
    });

    /// <summary>Planned steps and worker events in the order of their time, until S 10:00.</summary>
    private async Task RunUntil(DateTimeOffset end)
    {
        while (true)
        {
            var now = _clock.GetUtcNow();
            var nextEvent = (await _ticker.NextEventAsync(now))?.At;
            DateTimeOffset? nextPlan = _plan.TryPeek(out _, out var p) ? p.At : null;
            var next = nextPlan is { } a && (nextEvent is null || a <= nextEvent) ? a : nextEvent;
            if (next is null || next > end)
                break;
            await MoveTo(next.Value);
            while (_plan.TryPeek(out var step, out var when) && when.At <= _clock.GetUtcNow())
            {
                _plan.Dequeue();
                await step.Action();
            }
            await _ticker.RunAsync();
            await PlanBidsAsync();
        }
        await MoveTo(end);
        await _ticker.RunAsync();
    }

    private async Task RunAsync()
    {
        await PeopleAsync();
        PlanShopPrices();
        PlanDays();
        PlanPast();
        PlanPresent();
        PlanCaptain();
        PlanPayer();
        PlanBusiness();
        PlanEarly();
        PlanService();
        PlanSeasons();
        PlanForecast();
        PlanReceipts();
        await RunUntil(End);
        await FinishAsync();
    }

    // ---- People ----

    private static readonly string PasswordHash = SignInGuard.Hash(Tokens.New()); // nobody knows it: demo people sign in with one tap

    private async Task<Home> HouseholdAsync(string name, string email, Area area, int people, bool baby, bool pets, Way prefers, AddressInput? address, bool card, DemoAnswer? answer,
        string? cardName = null)
    {
        var home = await Do(Actor.Time, async work =>
        {
            var user = await HouseholdFlow.AddUser(work, name, email, PasswordHash, Role.Member);
            work.Actor = new Actor(ActorKind.Member, user.Id);
            var household = await HouseholdFlow.Create(work, user, new NewHousehold(area.Id, people, baby, pets));
            if (address is not null || prefers != Way.Door) // door without address: as a new household (Keti)
                await HouseholdFlow.Change(work, household, new HouseholdInput(household.Name, people, baby, pets, address, address is null ? null : "555 100 200", prefers));
            if (card)
                await HouseholdFlow.SaveCard(work, household, await work.Payments.Test.AddMethod(MethodKind.Card, $"household:{household.Id}", cardName));
            household.DemoAnswer = answer;
            return new Home(household.Id, user.Id, name, people);
        });
        return home;
    }

    private async Task<SupplierInfo> SupplierAsync(string name, string contact, string code, string[] categories, Area[] areas, bool door, bool pro, int[] stars,
        bool visitsOnly = false)
    {
        var info = await Do(Actor.Time, async work =>
        {
            var slug = name.ToLowerInvariant().Replace(' ', '-');
            door &= !visitsOnly; // a supplier of services only: neither door nor pickup (S-9)
            var points = door || visitsOnly ? [] : new List<PointInput> { new(null, $"{name} store", $"{12 + name.Length} Depot Road, {areas[0].Name} (made up)",
                [Weekday.Mon, Weekday.Tue, Weekday.Wed, Weekday.Thu, Weekday.Fri, Weekday.Sat], new TimeOnly(9, 0), new TimeOnly(19, 0)) };
            if (name == "Kartli Fields")
                points = [new(null, "Kartli Fields shop", "5 Market Street, Green Hill (made up)", [.. Enum.GetValues<Weekday>()], new TimeOnly(9, 0), new TimeOnly(20, 0))];
            var input = new SupplierSignUp(name, contact, "555 300 400", [.. categories], [.. areas.Select(a => a.Id)],
                door ? new DoorInput([.. areas.Select(a => a.Id)], new Contract.Window(new TimeOnly(17, 0), new TimeOnly(20, 0))) : null, points,
                false, code, $"{slug}@example.invalid", "made-up-password", true); // automatic accept is turned on at the end of the seed (18)
            var supplier = await SupplierFlow.SignUp(work, input, PasswordHash);
            SupplierFlow.ConnectPayout(work, supplier, await work.Payments.Test.AddMethod(MethodKind.PayoutAccount, $"supplier:{supplier.Id}"));
            supplier.DemoAccepts = true;
            await work.Save();
            if (pro)
            {
                supplier.CardRef = await work.Payments.Test.AddMethod(MethodKind.Card, $"supplier:{supplier.Id}");
                supplier.CardSavedAt = work.Now;
                await PeriodFlow.StartPro(work, supplier);
            }
            return new SupplierInfo(supplier.Id, supplier.UserId, name, stars);
        });
        _suppliers[name] = info;
        return info;
    }

    private async Task PeopleAsync()
    {
        _adminUser = await Do(Actor.Time, async work => (await HouseholdFlow.AddUser(work, "Admin (demo)", EmailOf(DemoPerson.Admin), PasswordHash, Role.Admin)).Id);
        _nino = await HouseholdAsync("Nino Lomidze", EmailOf(DemoPerson.Nino), _greenHill, 4, true, true, Way.Door, new AddressInput("Pear Street", "7", "3"), true, DemoAnswer.Pay);
        await Do(_nino.Actor, async work =>
        {
            var home = await work.Household(_nino.Id);
            home.Name = "The Lomidze family";
            var (path, _) = await HouseholdFlow.Invite(work, home);
            var levan = await HouseholdFlow.AddUser(work, "Levan Lomidze", "levan@example.com", PasswordHash, Role.Member);
            await HouseholdFlow.AcceptInvitation(work, levan, path.Split('/')[^1]);
        });
        _green.Add(_nino);
        string[] green = ["Ana Beridze", "Giorgi Kapanadze", "Tamar Gelashvili", "David Chikovani", "Mariam Tsereteli", "Irakli Jgenti", "Rusudan Nadiradze", "Luka Abashidze",
            "Salome Kvaratskhelia", "Nika Gogua", "Natia Japaridze", "Sandro Mchedlidze", "Lika Bakradze", "Zura Kiknadze", "Maia Dolidze", "Beka Tsiklauri", "Nana Shengelia", "Gia Lortkipanidze"];
        foreach (var (name, i) in green.Select((n, i) => (n, i)))
            _green.Add(await HouseholdAsync(name, $"{name.Split(' ')[0].ToLowerInvariant()}.{i}@example.com", _greenHill, 1 + i % 5, i % 6 == 0, i % 4 == 1,
                i % 3 == 0 ? Way.Door : Way.Pickup, new AddressInput("Hill Road", $"{20 + i}", null), true,
                i == 10 ? DemoAnswer.No : i == 11 ? DemoAnswer.None : DemoAnswer.Pay));
        string[] river = ["Teona Gabunia", "Levani Kurdadze", "Sopho Melia", "Dato Gvaramia", "Keto Lagvilava", "Vakho Chanturia"];
        foreach (var (name, i) in river.Select((n, i) => (n, i)))
            _river.Add(await HouseholdAsync(name, $"{name.Split(' ')[0].ToLowerInvariant()}.r{i}@example.com", _riverSide, 2 + i % 3, false, i % 2 == 0, Way.Pickup, new AddressInput("River Lane", $"{3 + i}", null), true, DemoAnswer.Pay));

        await CaptainPeopleAsync();
        await PayerPeopleAsync();
        await BusinessPeopleAsync();

        Area[] both = [_greenHill, _riverSide];
        await SupplierAsync("Kartli Fields", "Mamuka Kartvelishvili", "000100001", [FreshProduce], [_greenHill], false, false, [5, 5, 4, 5, 5, 4, 5, 5, 4, 5]);
        await Do(_suppliers["Kartli Fields"].Actor, async work =>
        {
            var kartli = await work.SupplierRow(_suppliers["Kartli Fields"].Id);
            (kartli.DoorAreaIds, kartli.DoorFrom, kartli.DoorTo) = ([_greenHill.Id], new TimeOnly(17, 0), new TimeOnly(20, 0));
            await work.Save();
        });
        await SupplierAsync("Mountain Root", "Eter Maglakelidze", "000100002", [FreshProduce], both, true, true, [4, 5, 4, 4, 5, 4, 4, 5, 4, 4]);
        await SupplierAsync("Big Barn Wholesale", "Rezo Tskhadadze", "000100004", [FoodBasics, FreshProduce, Pets], both, true, false, [3, 4, 3]);
        await SupplierAsync("White Cow Dairy", "Nato Kobakhidze", "000100005", [DairyBreakfast], both, true, true, [5, 5, 4, 5]);
        await SupplierAsync("Sunny Pantry", "Gela Shonia", "000100006", [FoodBasics, DairyBreakfast, FeastsSchool], both, true, false, [4, 3, 4, 4, 5]);
        await SupplierAsync("Clean Corner Supply", "Inga Rukhadze", "000100007", [Cleaning, Baby], both, true, false, [5, 4, 5, 4]);
        await SupplierAsync("Little Steps Trade", "Tea Mikadze", "000100008", [Baby, Pets], both, false, false, [5, 4]);
        await SupplierAsync("Bright Screen House", "Otar Kharaishvili", "000100009", [HomeElectronics], both, true, true, [5, 4, 5]);
        await ServicePeopleAsync();
    }

    // ---- What the seed does each day ----

    private static readonly Dictionary<string, decimal> ShopPrices = new()
    {
        ["Bread flour"] = 1.60m, ["Rice"] = 3.20m, ["Sunflower oil"] = 5.40m, ["Sugar"] = 2.30m, ["Salt"] = 0.90m, ["Pasta"] = 3.60m, ["Buckwheat"] = 4.20m, ["Red beans"] = 5.80m,
        ["Potatoes"] = 1.80m, ["Onions"] = 1.50m, ["Tomatoes"] = 4.20m, ["Cucumbers"] = 3.40m, ["Carrots"] = 1.70m, ["Cabbage"] = 1.20m, ["Apples"] = 2.60m, ["Lemons"] = 4.80m,
        ["Bananas"] = 4.40m, ["Milk"] = 3.40m, ["Eggs"] = 4.90m, ["Yoghurt"] = 4.60m, ["Cheese"] = 16.50m, ["Butter"] = 24.00m, ["Oats"] = 4.80m,
        ["Washing powder"] = 32.00m, ["Dish soap"] = 6.90m, ["Floor cleaner"] = 7.50m, ["Toilet paper"] = 9.80m, ["Kitchen paper"] = 7.20m, ["Bin bags"] = 4.90m,
        ["Nappies"] = 48.00m, ["Wet wipes"] = 4.20m, ["Baby soap"] = 3.10m, ["Baby shampoo"] = 9.90m, ["Cat food"] = 9.50m, ["Cat litter"] = 2.40m, ["Dog food"] = 7.80m,
        ["Television, 55 inch"] = 1499.00m, ["Vacuum cleaner"] = 389.00m, ["Kettle"] = 79.00m, ["Microwave"] = 289.00m,
        ["Boiler service"] = 75.00m, ["Window cleaning"] = 40.00m, // the reference prices of services (8.11)
        ["Firewood"] = 180.00m, ["Churchkhela"] = 32.00m, // seasonal (8.12): the groups of S + 12
        // Honey has no shop price: its group shows the admin case "no recent shop price".
    };

    private void PlanShopPrices()
    {
        foreach (var day in new[] { -120, -90, -60, -30, -10 })
            Plan(At(day, 9), "shop prices", () => Do(new Actor(ActorKind.Admin, _adminUser), async work =>
            {
                foreach (var (name, price) in ShopPrices)
                    await CatalogueFlow.AddShopPrice(work, _products[name].Id, new ShopPriceInput(price, ShopSource, _s.AddDays(day)));
            }));
    }

    /// <summary>Each day: pickup orders ready at 10:00, ratings at 12:00, handovers at 18:00, late handovers the next morning.</summary>
    private void PlanDays()
    {
        for (var day = -119; day <= 0; day++)
        {
            var d = day;
            Plan(At(d, 10), "late handovers", () => HandoverAsync(_s.AddDays(d - 1), late: true));
            Plan(At(d, 10, 5), "ready", () => ReadyAsync(_s.AddDays(d)));
            Plan(At(d, 12), "ratings", () => RateAsync(_s.AddDays(d - 1)));
            Plan(At(d, 18), "handovers", () => HandoverAsync(_s.AddDays(d), late: false));
        }
    }

    private async Task<List<(int Order, int Group, int Household, int Supplier, Way Way, string Code, decimal Amount, decimal Smallest)>> DueAsync(DateOnly day, params OrderState[] states)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var rows = await db.Orders.Where(o => o.DeliveryDay == day && states.Contains(o.State)
                && (o.SupplierOrder!.State == SupplierOrderState.Accepted || o.SupplierOrder.State == SupplierOrderState.Delivering))
            .Select(o => new { o.Id, o.GroupId, o.HouseholdId, o.SupplierOrder!.SupplierId, o.Way, Code = o.Drop!.Code, o.Amount, o.Group.Product.Smallest }).OrderBy(o => o.Id).ToListAsync();
        return [.. rows.Select(r => (r.Id, r.GroupId, r.HouseholdId, r.SupplierId, r.Way, r.Code!, r.Amount, r.Smallest))];
    }

    private SupplierInfo SupplierOf(int id) => _suppliers.Values.Single(s => s.Id == id);

    private async Task ReadyAsync(DateOnly day)
    {
        foreach (var o in (await DueAsync(day, OrderState.Ordered)).Where(o => o.Way == Way.Pickup))
            await Do(SupplierOf(o.Supplier).Actor, async work => await OrderFlow.Ready(work, await OrderFlow.Load(work, o.Order)));
    }

    private async Task HandoverAsync(DateOnly day, bool late)
    {
        foreach (var o in await DueAsync(day, OrderState.Ordered, OrderState.ReadyForPickup))
        {
            if (_late.Contains(o.Group) != late || _notCollected.Contains((o.Group, o.Household)) || o.Way == Way.Visit) // visits: in their window (DemoService)
                continue;
            var delivered = _short.Remove(o.Group) && o.Amount > o.Smallest ? o.Amount - o.Smallest : o.Amount;
            await Do(SupplierOf(o.Supplier).Actor, async work =>
            {
                var order = await OrderFlow.Load(work, o.Order);
                if (order.State is not (OrderState.Ordered or OrderState.ReadyForPickup))
                    return HandoverResult.Done; // handed over with the captain code of its drop already
                return await OrderFlow.Handover(work, order, await OrderFlow.CodeOf(work, order), delivered); // the drop's code now: an earlier order of the drop moved this one to a new drop
            });
            if (_problemFor.Remove(o.Group))
            {
                var supplier = SupplierOf(o.Supplier);
                var home = Homes.Single(h => h.Id == o.Household);
                Plan(At(day.DayNumber - _s.DayNumber + 1, 11), "problem", () => Do(home.Actor, async work =>
                    await ProblemFlow.Report(work, await OrderFlow.Load(work, o.Order), ProblemKind.Damaged, o.Smallest, "Some of them were bruised and soft.")));
                Plan(At(day.DayNumber - _s.DayNumber + 1, 13), "problem answer", () => Do(supplier.Actor, async work =>
                {
                    var id = await work.Db.Problems.Where(p => p.OrderId == o.Order).Select(p => p.Id).SingleAsync();
                    await ProblemFlow.Accept(work, await ProblemFlow.Load(work, id));
                }));
            }
        }
    }

    private int _rating;

    private async Task RateAsync(DateOnly confirmedOn)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var (from, to) = (Calendar.StartOf(confirmedOn), Calendar.EndOf(confirmedOn));
        var orders = await db.Orders.Where(o => o.ConfirmedAt >= from && o.ConfirmedAt < to && o.Stars == null && o.State == OrderState.Confirmed && o.RateFrom != null) // a captain order: from its hand-on
            .Select(o => new { o.Id, o.HouseholdId, o.SupplierOrder!.SupplierId }).OrderBy(o => o.Id).ToListAsync();
        string?[] texts = ["Fresh and on time.", null, "Friendly and quick.", null, null, "Good quality, will order again."];
        foreach (var o in orders)
        {
            if (o.HouseholdId == _tamar.Id || o.SupplierId == _suppliers[WarmHome].Id)
                continue; // Tamar does not rate (version 5.1), so every other rating stays as before; visits are rated by DemoService
            var stars = SupplierOf(o.SupplierId).Stars;
            var home = Homes.Single(h => h.Id == o.HouseholdId);
            var n = _rating++;
            await Do(home.Actor, async work => await OrderFlow.Rate(work, await OrderFlow.Load(work, o.Id), stars[n % stars.Length], texts[n % texts.Length]));
        }
    }

    // ---- Bids ----

    private const int PolicyWinsMost = 3;

    /// <summary>Wins in the Tbilisi month of this time, counting each auction of that month with a planned or placed Active bid as a win,
    /// and the story wins ahead: Sunny Pantry 3 (rice, bread flour, sugar of S + 5), Kartli Fields 2 (onions and apples of S − 2).</summary>
    private async Task<int> PolicyWins(AppDb db, int supplierId, DateTimeOffset at)
    {
        var from = BidFlow.MonthStart(at);
        var day = Calendar.Day(from);
        var to = Calendar.StartOf(day.AddMonths(1));
        var won = await db.Bids.CountAsync(b => b.SupplierId == supplierId && b.State == BidState.Won && b.WonAt >= from && b.WonAt < to);
        var active = await db.Bids.CountAsync(b => b.SupplierId == supplierId && b.State == BidState.Active && b.Group.EndsAt >= from && b.Group.EndsAt < to);
        var planned = await db.DemoBids.Where(d => d.SupplierId == supplierId && d.DoneAt == null && db.Groups.Any(g => g.Id == d.GroupId && g.EndsAt >= from && g.EndsAt < to)).Select(d => d.GroupId).Distinct().CountAsync();
        var (pantryEnd, kartliEnd) = (Calendar.ClosesAt(_s.AddDays(5), false, Rules.Default), Calendar.ClosesAt(_s.AddDays(-2), false, Rules.Default));
        var story = supplierId == _suppliers["Sunny Pantry"].Id && pantryEnd >= from && pantryEnd < to ? 3
            : supplierId == _suppliers["Kartli Fields"].Id && kartliEnd >= from && kartliEnd < to ? 2 : 0;
        return won + active + planned + story;
    }

    /// <summary>A planned bid in an auction that has none yet, by the seeded supplier that usually serves it (D-3).</summary>
    private async Task PlanBidsAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var now = _clock.GetUtcNow();
        var groups = await db.Groups.AsNoTracking().Include(g => g.Product).Include(g => g.Area)
            .Where(g => g.State == GroupState.Auction && g.EndsAt > now.AddMinutes(30) && !db.DemoBids.Any(d => d.GroupId == g.Id))
            .OrderBy(g => g.Id).ToListAsync(); // in a fixed order: each plan counts towards the Free limit of the next (PolicyWins)
        foreach (var g in groups.Where(g => !_noBid.Contains($"{g.Product.Name}/{g.AreaId}/{g.Day}")))
        {
            var story = g.AreaId == _greenHill.Id && (g.Day == _s.AddDays(5) && g.Product.Name is "Rice" or "Bread flour" or "Sugar" || g.Day == _s.AddDays(-2) && g.Product.Name is "Onions" or "Apples");
            var name = Usual(g.Product.Category, g.AreaId);
            // Kartli's record is the story's (D-5): a wish carried on from a stopped group never adds a win to it, whatever the day.
            if (name is null || name == "Kartli Fields" && !story || !GroupFlow.Serves(await db.Suppliers.AsNoTracking().SingleAsync(s => s.Id == _suppliers[name].Id), g.Product.Category, g.AreaId))
                continue;
            // A Free supplier wins at most 3 auctions in a month by policy bids (18), so the story's bids are never refused by the win limit, whatever the day of the month.
            var id = _suppliers[name].Id;
            if (!story && await BidFlow.PlanOf(db, id, now) == Data.Plan.Free
                && Math.Max(await PolicyWins(db, id, g.EndsAt!.Value), await PolicyWins(db, id, now.AddMinutes(30))) >= PolicyWinsMost)
                continue;
            db.Add(await BidPlan(db, g, _suppliers[name], now.AddMinutes(30), Money.Down(g.Ceiling!.Value * 0.88m)));
            await db.SaveChangesAsync(); // the next group counts this plan
        }
    }

    private bool _kartliActs = true;

    private string? Usual(string category, int areaId) => category switch
    {
        FreshProduce => areaId == _greenHill.Id && _kartliActs ? "Kartli Fields" : "Mountain Root",
        FoodBasics => "Sunny Pantry",
        DairyBreakfast => "White Cow Dairy",
        Cleaning or Baby => "Clean Corner Supply",
        Pets => "Little Steps Trade",
        HomeServices => null, // services bid by Warm Home Service's own steps and price list (DemoService)
        FuelWater or FeastsSchool => null, // seasonal products bid by the price lists of Forest Edge Wood and Sunny Pantry (DemoSeason)
        _ => "Bright Screen House",
    };

    private static async Task<DemoBid> BidPlan(AppDb db, Group g, SupplierInfo s, DateTimeOffset at, decimal price, List<PriceStep>? steps = null)
    {
        var supplier = await db.Suppliers.AsNoTracking().Include(x => x.PickupPoints).SingleAsync(x => x.Id == s.Id);
        return new DemoBid
        {
            GroupId = g.Id, SupplierId = s.Id, At = at, Price = price, Steps = steps ?? [], DeliveryDay = g.Day, Door = supplier.DoorAreaIds.Contains(g.AreaId),
            PickupPointId = supplier.PickupPoints.Where(p => p.Active).OrderBy(p => p.Id).FirstOrDefault()?.Id,
        };
    }

    private Task AddBid(int groupId, string supplier, DateTimeOffset at, decimal price, List<PriceStep>? steps = null) => Do(Actor.Time, async work =>
    {
        work.Db.Add(await BidPlan(work.Db, await work.Group(groupId), _suppliers[supplier], at, price, steps));
        await work.Save();
    });
}
