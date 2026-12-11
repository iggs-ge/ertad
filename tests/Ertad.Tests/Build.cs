using System.Diagnostics;
using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Payments;
using Ertad.Views;
using Ertad.Worker;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ertad.Tests;

/// <summary>What the fake provider of a test does wrong (19 Payments): refunds and payouts that fail, and one answer that gets lost after the provider did it.</summary>
public sealed class Failures
{
    public int Refunds { get; set; }
    public int Payouts { get; set; }
    public bool LoseNextAnswer { get; set; }
    public int Charges { get; set; }
    public int Releases { get; set; }
    /// <summary>The next take is done, but its answer is lost.</summary>
    public bool LoseNextTake { get; set; }
}

/// <summary>The test provider with failures on demand; never a real provider.</summary>
public sealed class FlakyProvider(TestProvider inner, Failures fail) : IPaymentProvider
{
    public string Name => inner.Name;
    public string HostedPath(Checkout checkout) => inner.HostedPath(checkout);
    public Task<ProviderResult> Hold(string key, string methodRef, decimal amount) => inner.Hold(key, methodRef, amount);
    public Task<ProviderResult> Release(string key, string holdRef, decimal amount)
    {
        if (fail.Releases <= 0)
            return inner.Release(key, holdRef, amount);
        fail.Releases--;
        return Task.FromResult(new ProviderResult(false, null, "The test provider failed on purpose."));
    }
    public async Task<ProviderResult> Take(string key, string holdRef, decimal amount, string heldAccountRef)
    {
        var result = await inner.Take(key, holdRef, amount, heldAccountRef);
        if (!fail.LoseNextTake)
            return result;
        fail.LoseNextTake = false;
        return new ProviderResult(false, null, "No answer from the test provider.");
    }
    public Task<ProviderResult> Move(string key, string takeRef, decimal amount, string toHeldAccountRef) => inner.Move(key, takeRef, amount, toHeldAccountRef);
    public Task<ProviderResult> Answer(string key, string disputeRef, string record) => inner.Answer(key, disputeRef, record);
    public Task<IReadOnlyList<ProviderOp>> Operations(DateTimeOffset since) => inner.Operations(since);
    public Task<ProviderResult> Charge(string key, string methodRef, decimal amount)
    {
        if (fail.Charges <= 0)
            return inner.Charge(key, methodRef, amount);
        fail.Charges--;
        return Task.FromResult(new ProviderResult(false, null, "The test card was refused on purpose."));
    }
    public Task<ProviderResult?> Find(string key) => inner.Find(key);

    public async Task<ProviderResult> Refund(string key, string takeRef, decimal amount, bool fromErtad = false)
    {
        if (fail.Refunds > 0)
        {
            fail.Refunds--;
            return new ProviderResult(false, null, "The test provider failed on purpose.");
        }
        return await Lose(inner.Refund(key, takeRef, amount, fromErtad));
    }

    public async Task<ProviderResult> Payout(string key, string accountRef, PayoutSplit split)
    {
        if (fail.Payouts > 0)
        {
            fail.Payouts--;
            return new ProviderResult(false, null, "The test provider failed on purpose.");
        }
        return await Lose(inner.Payout(key, accountRef, split));
    }

    /// <summary>The provider did it, but the answer did not come back.</summary>
    private async Task<ProviderResult> Lose(Task<ProviderResult> call)
    {
        var result = await call;
        if (!fail.LoseNextAnswer)
            return result;
        fail.LoseNextAnswer = false;
        return new ProviderResult(false, null, "No answer from the test provider.");
    }
}

/// <summary>A clock that only moves when a test moves it, unless it is given a speed: then it also runs, that many times as fast as real time.</summary>
public sealed class TestClock(DateTimeOffset now) : TimeProvider
{
    private readonly Lock _lock = new();
    private DateTimeOffset _now = now;
    private long _since;
    private double _speed;

    public DateTimeOffset Now
    {
        get
        {
            lock (_lock)
                return _speed == 0 ? _now : _now + Stopwatch.GetElapsedTime(_since) * _speed;
        }
        set
        {
            lock (_lock)
                (_now, _since) = (value, Stopwatch.GetTimestamp());
        }
    }

    /// <summary>0: stands still (the default). More: real time runs that many times faster, as a slow database would make it look.</summary>
    public double Speed
    {
        get => _speed;
        set
        {
            lock (_lock)
                (_now, _since, _speed) = (_speed == 0 ? _now : _now + Stopwatch.GetElapsedTime(_since) * _speed, Stopwatch.GetTimestamp(), value);
        }
    }

    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>The rules on a real database, without the web. The calendar is that of product chapter 6:
/// D is Saturday 26 December 2026, the auction opens Friday 18, 20:00 and closes Sunday 20, 20:00.</summary>
public abstract class FlowTest(TestDatabase database) : IClassFixture<TestDatabase>, IAsyncLifetime
{
    public static readonly DateOnly D = new(2026, 12, 26);
    public static readonly DateTimeOffset C = Calendar.ClosesAt(D, false, Rules.Default);

    private ServiceProvider _services = null!;
    private int _number;

    protected TestClock Clock { get; } = new(At(13, 10));
    /// <summary>Failures of the fake provider; none unless a test asks.</summary>
    protected Failures Fail { get; } = new();
    protected Writer Writer => _services.GetRequiredService<Writer>();
    protected Ticker Ticker => _services.GetRequiredService<Ticker>();
    protected AppClock AppClock => _services.GetRequiredService<AppClock>();
    protected Area GreenHill { get; private set; } = null!;
    protected Area RiverSide { get; private set; } = null!;
    protected Actor Admin { get; private set; } = null!;

    /// <summary>December 2026 in Tbilisi.</summary>
    protected static DateTimeOffset At(int day, int hour, int minute = 0) => Calendar.At(Dec(day), new TimeOnly(hour, minute));
    protected static DateOnly Dec(int day) => new DateOnly(2026, 12, 1).AddDays(day - 1);

    public virtual async Task InitializeAsync()
    {
        await database.EmptyAsync();
        var services = new ServiceCollection();
        services.AddDbContext<AppDb>(o => AppDb.Configure(o, database.ConnectionString));
        services.AddScoped<IPaymentProvider>(sp => new FlakyProvider(new TestProvider(sp.GetRequiredService<AppDb>()), Fail));
        services.AddSingleton<TimeProvider>(Clock).AddSingleton(new AppClock(Clock)).AddSingleton<Writer>().AddSingleton<Ticker>();
        services.AddSingleton<ILogger<Ticker>>(NullLogger<Ticker>.Instance).AddOptions<EmailOptions>().Configure(SetEmail);
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        _services = services.BuildServiceProvider();

        GreenHill = new Area { Name = "Green Hill", FirstDeliveryDay = D.AddDays(-140) };
        RiverSide = new Area { Name = "River Side", FirstDeliveryDay = D.AddDays(-140) };
        var admin = new User { Name = "Ada Admin", Email = "admin@example.com", Role = Role.Admin };
        // Most flows sell to one or two households of 10 kg; the minimum group value (7.2) has tests of its own.
        await Save([new Settings { Id = 1, Phone = "555 000 000", Email = "help@example.com", Rules = Rules.Default with { MinGroupValue = 0 } }, GreenHill, RiverSide, admin,
            .. Ertad.Seed.Catalogue.CategoryRows()]);
        Admin = new Actor(ActorKind.Admin, admin.Id);
    }

    /// <summary>Email is not set up unless a test class sets it up.</summary>
    protected virtual void SetEmail(EmailOptions email) { }

    protected IServiceProvider Services => _services;

    public virtual async Task DisposeAsync() => await _services.DisposeAsync();

    protected AppDb Db() => database.NewContext();

    /// <summary>A page as this user sees it now (Views/), without the web.</summary>
    protected async Task<T> Look<T>(int? userId, Func<View, Task<T>> page)
    {
        await using var db = Db();
        db.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTrackingWithIdentityResolution;
        return await page(await View.LoadAsync(db, Clock.Now, false, userId));
    }

    protected async Task Save(params object[] rows)
    {
        await using var db = Db();
        db.Now = Clock.Now;
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }

    protected Task<T> Run<T>(Actor actor, Func<Work, Task<T>> action) => Writer.RunAsync(actor, action);
    protected Task Run(Actor actor, Func<Work, Task> action) => Writer.RunAsync(actor, action);

    protected async Task<DomainException> Refused(ErrorCode code, Actor actor, Func<Work, Task> action)
    {
        var refused = await Assert.ThrowsAsync<DomainException>(() => Run(actor, action));
        Assert.True(refused.Code == code, $"{refused.Code}: {refused.Message}");
        return refused;
    }

    protected Task Tick() => Ticker.RunAsync();

    /// <summary>The clock goes on and stops at each event on the way, as the app does.</summary>
    protected async Task GoTo(DateTimeOffset time)
    {
        await Tick();
        while (await Ticker.NextEventAsync(Clock.Now) is { } next && next.At <= time)
        {
            Clock.Now = next.At > Clock.Now ? next.At : Clock.Now.AddSeconds(1);
            await Tick();
        }
        Clock.Now = time;
        await Tick();
    }

    // ---- People and things ----

    protected async Task<Product> Product(string name = "Potatoes", Unit unit = Unit.Kg, decimal smallest = 1, decimal most = 100, string category = Categories.FreshProduce)
    {
        var product = new Product { Name = name, Unit = unit, Smallest = smallest, Most = most, Category = category, Accept = "Washed, any kind" };
        await Save(product);
        return product;
    }

    protected Task ShopPrice(Product product, decimal price, DateOnly? seen = null) =>
        Save(new Data.ShopPrice { ProductId = product.Id, Price = price, Source = "Demo price check", SeenOn = seen ?? Dec(10) });

    public sealed record Home(int Id, int UserId, string Name)
    {
        public Actor Actor => new(ActorKind.Member, UserId);
    }

    /// <summary>A household with one member, an address and (unless told) a saved test card.</summary>
    protected Task<Home> Household(string? name = null, Area? area = null, bool card = true, Way prefers = Way.Door)
    {
        name ??= $"Person {++_number}";
        return Run(Actor.Time, async work =>
        {
            var user = await HouseholdFlow.AddUser(work, name, $"{name.Replace(' ', '.').ToLowerInvariant()}@example.com", "x", Role.Member);
            work.Actor = new Actor(ActorKind.Member, user.Id);
            var household = await HouseholdFlow.Create(work, user, new NewHousehold((area ?? GreenHill).Id, 2, false, false));
            (household.Address, household.Phone, household.Prefers) = ($"{_number} Test Street", "555 100 200", prefers);
            if (card)
                await HouseholdFlow.SaveCard(work, household, await work.Payments.Test.AddMethod(MethodKind.Card, $"household:{household.Id}"));
            await work.Save();
            return new Home(household.Id, user.Id, name);
        });
    }

    public sealed record Seller(int Id, int UserId, string Name, int? PointId)
    {
        public Actor Actor => new(ActorKind.Supplier, UserId, Id);
    }

    /// <summary>A supplier with door delivery 17–20 and a pickup point in both areas, payout connected. Automatic accept off unless asked, so a test accepts by hand.</summary>
    protected Task<Seller> Supplier(string name, bool pro = false, string[]? categories = null, bool door = true, bool point = true, Area[]? areas = null, bool autoAccept = false)
    {
        return Run(Actor.Time, async work =>
        {
            var areaIds = (areas ?? [GreenHill, RiverSide]).Select(a => a.Id).ToList();
            var input = new SupplierSignUp(name, "Contact Person", "555 300 400", [.. categories ?? [Categories.FreshProduce, Categories.FoodBasics]], areaIds,
                door ? new DoorInput(areaIds, new Window(new TimeOnly(17, 0), new TimeOnly(20, 0))) : null,
                point ? [new PointInput(null, $"{name} shop", "5 Market Street", [.. Enum.GetValues<Weekday>()], new TimeOnly(9, 0), new TimeOnly(20, 0))] : [], autoAccept,
                $"{++_number:D9}", $"{name.Replace(" ", "").ToLowerInvariant()}@example.invalid", "a long password", true);
            var supplier = await SupplierFlow.SignUp(work, input, "x");
            SupplierFlow.ConnectPayout(work, supplier, await work.Payments.Test.AddMethod(MethodKind.PayoutAccount, $"supplier:{supplier.Id}"));
            await work.Save();
            if (pro)
            {
                supplier.CardRef = await work.Payments.Test.AddMethod(MethodKind.Card, $"supplier:{supplier.Id}");
                supplier.CardSavedAt = work.Now;
                await PeriodFlow.StartPro(work, supplier);
            }
            var pointId = await work.Db.PickupPoints.Where(p => p.SupplierId == supplier.Id).Select(p => (int?)p.Id).FirstOrDefaultAsync();
            return new Seller(supplier.Id, supplier.UserId, name, pointId);
        });
    }

    // ---- Wishes ----

    protected Task<Wish> Wish(Home home, Product product, decimal amount, decimal? max = null, bool auto = false, DateOnly? neededBy = null) =>
        Run(home.Actor, async work => await WishFlow.Add(work, await work.Household(home.Id), await work.Db.Products.SingleAsync(p => p.Id == product.Id), amount, max, auto, neededBy));

    protected Task<Wish> Join(Home home, Group group, decimal amount, decimal? max = null, bool auto = false) =>
        Run(home.Actor, async work => await WishFlow.Join(work, await work.Household(home.Id), await work.Group(group.Id), amount, max, auto, false));

    protected async Task<Wish> Now(Wish wish)
    {
        await using var db = Db();
        return await db.Wishes.AsNoTracking().Include(w => w.Product).Include(w => w.Group).SingleAsync(w => w.Id == wish.Id);
    }

    protected static IQueryable<Wish> Full(AppDb db) =>
        db.Wishes.Include(w => w.Household).Include(w => w.Product).Include(w => w.Group!.WinningBid).Include(w => w.Group!.Product).Include(w => w.Group!.Area);

    /// <summary>"Approve (test)" on the hosted page for these wishes, at the price and way given.</summary>
    protected Task<List<string?>> Pay(Home home, params (Wish Wish, decimal Amount, Way Way)[] items) => Run(home.Actor, async work =>
    {
        var lines = new List<CheckoutItem>();
        foreach (var (wish, amount, way) in items)
        {
            var w = await Full(work.Db).SingleAsync(x => x.Id == wish.Id);
            lines.Add(new CheckoutItem(w.Id, w.Group!.Price!.Value, amount, way));
        }
        var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "/pay", home.Id, items: lines);
        await CheckoutFlow.Approved(work, checkout, false);
        return checkout.Items!.Select(i => i.Result).ToList();
    });

    protected Task SayNo(Home home, Wish wish, bool keep = false) =>
        Run(home.Actor, async work => await WishFlow.SayNo(work, await Full(work.Db).SingleAsync(w => w.Id == wish.Id), keep));

    protected Task Lower(Home home, Wish wish, decimal amount) =>
        Run(home.Actor, async work => await WishFlow.Lower(work, await Full(work.Db).SingleAsync(w => w.Id == wish.Id), amount));

    // ---- Groups and bids ----

    protected async Task<Group> GroupOf(Product product, DateOnly? day = null, Area? area = null)
    {
        await using var db = Db();
        return await db.Groups.AsNoTracking().Include(g => g.Product).Include(g => g.Area).Include(g => g.WinningBid)
            .Where(g => g.ProductId == product.Id && g.Day == (day ?? D) && g.AreaId == (area ?? GreenHill).Id).OrderByDescending(g => g.Id).FirstAsync();
    }

    protected async Task<Group> Now(Group group)
    {
        await using var db = Db();
        return await db.Groups.AsNoTracking().Include(g => g.Product).Include(g => g.Area).Include(g => g.WinningBid).SingleAsync(g => g.Id == group.Id);
    }

    protected static BidInput Terms(Seller s, decimal price, DateOnly? day = null, decimal? minimum = null, bool door = true, bool pickup = true, params PriceStep[] steps) =>
        new(price, [.. steps], minimum, day ?? D, door ? new Window(new TimeOnly(17, 0), new TimeOnly(20, 0)) : null, pickup ? s.PointId : null, Confirmed: true); // the form asked P-4's question already

    protected Task<Bid> Bid(Seller s, Group group, decimal price, params PriceStep[] steps) => Bid(s, group, Terms(s, price, steps: steps));

    protected Task<Bid> Bid(Seller s, Group group, BidInput input) =>
        Run(s.Actor, async work => await BidFlow.Place(work, await work.Group(group.Id), await work.SupplierRow(s.Id), input));

    protected async Task<List<Bid>> BidsOf(Group group)
    {
        await using var db = Db();
        return await db.Bids.AsNoTracking().Where(b => b.GroupId == group.Id).OrderBy(b => b.Id).ToListAsync();
    }

    // ---- Supplier orders and orders ----

    protected async Task<SupplierOrder> SupplierOrderOf(Group group)
    {
        await using var db = Db();
        return await db.SupplierOrders.AsNoTracking().SingleAsync(s => s.GroupId == group.Id);
    }

    protected Task OnSupplierOrder(Seller s, Group group, Func<Work, SupplierOrder, Supplier, Task> action) => Run(s.Actor, async work =>
    {
        var id = await work.Db.SupplierOrders.Where(x => x.GroupId == group.Id).Select(x => x.Id).SingleAsync();
        await action(work, await SupplierOrderFlow.Load(work, id), await work.SupplierRow(s.Id));
    });

    protected Task Accept(Seller s, Group group) => OnSupplierOrder(s, group, SupplierOrderFlow.Accept);
    protected Task Decline(Seller s, Group group) => OnSupplierOrder(s, group, (work, so, supplier) => SupplierOrderFlow.Decline(work, so, supplier));

    protected async Task<Order> OrderOf(Wish wish)
    {
        await using var db = Db();
        return await db.Orders.AsNoTracking().Where(o => o.WishId == wish.Id).OrderByDescending(o => o.Id).FirstAsync();
    }

    protected Task<T> OnOrder<T>(Actor actor, Wish wish, Func<Work, Order, Task<T>> action) => Run(actor, async work =>
    {
        var id = await work.Db.Orders.Where(o => o.WishId == wish.Id).MaxAsync(o => o.Id);
        return await action(work, await OrderFlow.Load(work, id));
    });

    protected Task OnOrder(Actor actor, Wish wish, Func<Work, Order, Task> action) => OnOrder(actor, wish, async (work, order) =>
    {
        await action(work, order);
        return 0;
    });

    protected async Task<HandoverResult> Handover(Seller s, Wish wish, decimal? delivered = null)
    {
        var order = await OrderOf(wish);
        var code = await CodeOf(wish);
        return await OnOrder(s.Actor, wish, (work, o) => OrderFlow.Handover(work, o, code, delivered ?? order.Amount));
    }

    /// <summary>The code of the drop of the newest order of the wish.</summary>
    protected async Task<string> CodeOf(Wish wish)
    {
        var order = await OrderOf(wish);
        await using var db = Db();
        return await db.Drops.Where(d => d.Id == order.DropId).Select(d => d.Code).SingleAsync();
    }

    protected Task<Problem> Report(Home home, Wish wish, ProblemKind kind, decimal quantity) =>
        OnOrder(home.Actor, wish, (work, o) => ProblemFlow.Report(work, o, kind, quantity, "Something was wrong."));

    protected Task OnProblem(Actor actor, Problem problem, Func<Work, Problem, Task> action) =>
        Run(actor, async work => await action(work, await ProblemFlow.Load(work, problem.Id)));

    protected async Task<List<Payment>> PaymentsOf(Wish wish)
    {
        await using var db = Db();
        var order = await OrderOf(wish);
        return await db.Payments.AsNoTracking().Where(p => p.OrderId == order.Id).OrderBy(p => p.Id).ToListAsync();
    }

    protected async Task<Supplier> SupplierNow(Seller s)
    {
        await using var db = Db();
        return await db.Suppliers.AsNoTracking().SingleAsync(x => x.Id == s.Id);
    }

    // ---- A whole sale ----

    public sealed record Sale(Product Product, Group Group, Seller Seller, List<(Home Home, Wish Wish)> Buyers);

    private int _products;

    /// <summary>Households that buy automatically (highest price 2.00), one bid of 1.50 by the seller, money taken and the order accepted:
    /// Monday 21 December, 21:00, delivery on Saturday 26.</summary>
    protected async Task<Sale> Sold(Way way, Seller? seller = null, decimal price = 1.50m, bool accept = true, params decimal[] amounts) =>
        (await Sales(1, way, seller, price, accept, amounts))[0];

    /// <summary>The same for several products at once, all with one seller.</summary>
    protected async Task<List<Sale>> Sales(int count, Way way, Seller? seller = null, decimal price = 1.50m, bool accept = true, params decimal[] amounts)
    {
        seller ??= await Supplier($"Seller {_products + 1}");
        var made = new List<(Product, List<(Home, Wish)>)>();
        for (var i = 0; i < count; i++)
        {
            var product = await Product($"Product {++_products}");
            await ShopPrice(product, 1.80m);
            var buyers = new List<(Home, Wish)>();
            foreach (var amount in amounts.Length == 0 ? [10m] : amounts)
            {
                var home = await Household(prefers: way);
                buyers.Add((home, await Wish(home, product, amount, 2.00m, auto: true)));
            }
            made.Add((product, buyers));
        }
        await GoTo(At(18, 21));
        foreach (var (product, _) in made)
            await Bid(seller, await GroupOf(product), price);
        await GoTo(At(21, 21));
        var sales = new List<Sale>();
        foreach (var (product, buyers) in made)
        {
            var group = await GroupOf(product);
            if (accept)
                await Accept(seller, group);
            sales.Add(new Sale(product, await Now(group), seller, buyers));
        }
        return sales;
    }
}
