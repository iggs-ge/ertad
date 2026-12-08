using System.Net;
using System.Text;
using System.Text.Json;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Seed;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ertad.Tests.Api;

/// <summary>The app with the demo seeded once, on Friday 18 December 2026 (S). Real time runs 60 times as fast during the seed, as on a slow
/// database: the demo must come out the same (A_second_reset_gives_the_same_demo seeds again with the clock standing still).</summary>
public class DemoApp : ApiFactory
{
    protected override bool Demo => true;

    protected override async Task PrepareAsync()
    {
        Clock.Speed = 60;
        try
        {
            await Ertad.Seed.Demo.SeedAsync(Services);
        }
        finally
        {
            Clock.Speed = 0;
        }
    }

    public async Task<Caller> As(DemoPerson person)
    {
        var caller = Visitor();
        await caller.Post<Session>("/account/demo", new DemoSignIn(person));
        return caller;
    }

    /// <summary>Groups, orders and payments, with days counted from S, without ids and random codes, sorted (rows made in one run may get their ids in another order).</summary>
    public async Task<string> PictureAsync()
    {
        await using var db = Db();
        var s = (await db.Settings.SingleAsync()).SeededOn!.Value;
        var text = new StringBuilder();
        foreach (var g in await db.Groups.OrderBy(g => g.Id).Select(g => new { g.Product.Name, g.AreaId, g.Day, g.State, g.Price, g.Ceiling, Wishes = db.Wishes.Count(w => w.GroupId == g.Id) }).ToListAsync())
            text.AppendLine($"{g.Name} {g.AreaId} {g.Day.DayNumber - s.DayNumber} {g.State} {g.Price} {g.Ceiling} {g.Wishes}");
        foreach (var o in await db.Orders.OrderBy(o => o.Id).Select(o => new { o.HouseholdId, o.State, o.Total, o.Refunded, o.Payout, o.PlusReturn }).ToListAsync())
            text.AppendLine($"{o.HouseholdId} {o.State} {o.Total} {o.Refunded} {o.Payout} {o.PlusReturn}");
        foreach (var p in await db.Payments.OrderBy(p => p.Id).Select(p => new { p.Kind, p.State, p.Amount }).ToListAsync())
            text.AppendLine($"{p.Kind} {p.State} {p.Amount}");
        text.AppendLine($"{await db.Suppliers.CountAsync(x => x.State == SupplierState.Suspended)} {await db.Problems.CountAsync()} {await db.Wishes.CountAsync()}");
        return string.Join('\n', text.ToString().Split('\n').Order(StringComparer.Ordinal));
    }
}

/// <summary>The two demo classes seed a whole demo each and take minutes. They run alone, after the parallel collections, so that they do not share the
/// machine and the database server with them (full runs aborted with "Test host process crashed" while these were running; alone they passed).</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DemoCollection
{
    public const string Name = "Demo";
}

[Collection(DemoCollection.Name)]
public class DemoTests(DemoApp app) : IClassFixture<DemoApp>
{
    private static readonly DateOnly S = Calendar.Day(ApiFactory.Start);
    private static DateTimeOffset At(int day, int hour, int minute = 0) => Calendar.At(S.AddDays(day), new TimeOnly(hour, minute));

    private static async Task To(Caller admin, DateTimeOffset time, bool isEvent = false)
    {
        for (var i = 0; i < 500; i++)
        {
            var now = (await admin.Get<Session>("/session")).Now;
            if (now >= time)
                return;
            await admin.Post<ClockAnswer>("/admin/clock", new ClockInput(!isEvent || time - now >= TimeSpan.FromHours(1) ? ClockStep.Hour : ClockStep.NextEvent));
        }
        throw new InvalidOperationException("The clock did not get there.");
    }

    /// <summary>Product 13, story of the video, through the API (TECHNICAL.md 19: 133.62 taken and accepted at once, 9.96, 0.15, 3.92).</summary>
    [Fact]
    public async Task The_story_of_the_video()
    {
        var (nino, keti, kartli, admin) = (await app.As(DemoPerson.Nino), await app.As(DemoPerson.Keti), await app.As(DemoPerson.Kartli), await app.As(DemoPerson.Admin));
        Assert.Equal(At(0, 10), (await admin.Get<Session>("/session")).Now, TimeSpan.FromMinutes(1));

        // 1. Nino pays for milk and eggs on the test provider page.
        var pay = await nino.Get<PayPage>("/member/pay");
        Assert.All(pay.Items.Where(i => i.Product.Name is "Rice" or "Bread flour" or "Sugar"), i => Assert.Equal(PayAnswer.Yes, i.Answer));
        var asked = pay.Items.Where(i => i.Product.Name is "Milk" or "Eggs").ToList();
        Assert.Equal(2, asked.Count);
        var start = await nino.Post<CheckoutStart>("/member/pay", new PayInput([.. asked.Select(i => new PayLine(i.WishId, i.Price, i.Amount, i.Way ?? i.Ways[0]))]));
        var checkout = start.CheckoutPath[(start.CheckoutPath.LastIndexOf('/') + 1)..];
        await nino.Post<JsonElement>($"/test-provider/checkouts/{checkout}/approve", new ApproveInput(false));
        var paid = await nino.Get<PayPage>("/member/pay");
        Assert.All(paid.Items, i => Assert.Equal(PayAnswer.Yes, i.Answer));
        // The paid milk row offers "Next time buy automatically up to …" (decision 8a); one tap, and the row no longer offers it.
        var milk = paid.Items.Single(i => i.Product.Name == "Milk");
        Assert.Equal($"Next time buy automatically up to {Texts.Plain(milk.Price)} (this price)", milk.NextTime?.Text);
        var tapped = await nino.Post<PayPage>($"/member/pay/{milk.WishId}/next-time");
        Assert.Null(tapped.Items.Single(i => i.WishId == milk.WishId).NextTime);
        Assert.Equal("notFound", (await keti.Refused(HttpMethod.Post, $"/member/pay/{milk.WishId}/next-time")).Code); // another household

        // 2. The auction opens at S + 4, 20:00; Mountain Root bids by plan; Kartli bids 1.40.
        await To(admin, At(4, 20), isEvent: true);
        var live = (await kartli.Get<AuctionsPage>("/supplier/auctions")).Live;
        var row = live.Single(r => r.Product.Name == "Potatoes");
        // Kartli Fields' price-list row bids on the onions at once and is the only bidder (D-3, S-8.2): alone, it opens at the last winning price there, below the ceiling.
        var onions = live.Single(r => r.Product.Name == "Onions" && r.Day == row.Day);
        Assert.Equal((true, true, 1), (onions.ByPriceList, onions.Leading, onions.Bids));
        Assert.True(onions.MyPrice < onions.Ceiling, $"{onions.MyPrice} at the ceiling {onions.Ceiling}");
        var auction = await kartli.Get<AuctionPage>($"/supplier/auctions/{row.GroupId}");
        Assert.Equal((1.60m, 13, 110m), (auction.Ceiling, auction.Households, auction.Quantity));
        BidInput Bid(decimal price) => new(price, [], null, auction.Form!.Days[^1], auction.Form.Door, auction.Form.Points.FirstOrDefault()?.Id);

        // A supplier that signs up while the auction is live may bid at once (8.3: by its present profile): told, then a bid at the ceiling after connecting payout.
        var newcomer = app.Visitor();
        var code = $"000{Random.Shared.Next(100_000, 999_999)}";
        await newcomer.Post<SignedUp>("/account/supplier-sign-up", new SupplierSignUp("Newcomer Farm (made up)", "Contact Person", "555 300 499", [Categories.FreshProduce],
            [(await nino.Get<Session>("/session")).Household!.AreaId], null, [new PointInput(null, "Newcomer shop", "9 Market Street", [.. Enum.GetValues<Weekday>()], new TimeOnly(9, 0), new TimeOnly(20, 0))], true,
            code, $"n{code}@example.invalid", "a long made-up password", true));
        Assert.Contains("Potatoes", string.Join(" ", (await newcomer.Get<List<Ertad.Contract.Notification>>("/notifications")).SelectMany(n => n.Lines)));
        var payout = await newcomer.Post<CheckoutStart>("/supplier/payout-account");
        await newcomer.Post<JsonElement>($"/test-provider/checkouts/{payout.CheckoutPath[(payout.CheckoutPath.LastIndexOf('/') + 1)..]}/approve", new ApproveInput(false));
        var form = (await newcomer.Get<AuctionPage>($"/supplier/auctions/{row.GroupId}")).Form!;
        await newcomer.Post<AuctionPage>($"/supplier/auctions/{row.GroupId}/bid", new BidInput(1.60m, [], null, form.Days[^1], null, form.Points[0].Id));
        await To(admin, At(5, 10));
        Assert.Equal(1.45m, (await kartli.Get<AuctionPage>($"/supplier/auctions/{row.GroupId}")).Lowest);
        Assert.Equal("bidTooHigh", (await kartli.Refused(HttpMethod.Post, $"/supplier/auctions/{row.GroupId}/bid", Bid(1.44m))).Code);
        await kartli.Post<AuctionPage>($"/supplier/auctions/{row.GroupId}/bid", Bid(1.40m));

        // 3. Keti joins with 10 kg; the clock stops at 19:57 of the last day; Kartli bids 1.31 and the end moves to 20:02.
        await To(admin, At(5, 12));
        // The Join dialog asks her address or pickup (M-5.7): she prefers the door and has no address; she picks pickup.
        Assert.True((await keti.Get<Session>("/session")).Household!.AskDelivery);
        await keti.Post<JsonElement>("/member/household/delivery", new DeliveryChoice(Way.Pickup, null, null));
        Assert.False((await keti.Get<Session>("/session")).Household!.AskDelivery);
        await keti.Post<JsonElement>($"/member/groups/{row.Code}/join", new JoinGroup(10, null, false, LimitFrom.Typed));
        Assert.Equal(120m, (await kartli.Get<AuctionPage>($"/supplier/auctions/{row.GroupId}")).Quantity);
        await To(admin, At(6, 19, 57), isEvent: true);
        Assert.Equal(1.33m, (await kartli.Get<AuctionPage>($"/supplier/auctions/{row.GroupId}")).Lowest);
        // Mountain Root and Valley Harvest bid too: Kartli sees their prices in the history, never their names or the households.
        foreach (var hidden in new[] { "Mountain Root", "Valley Harvest", "Lomidze", "Vine Street" })
            Assert.DoesNotContain(hidden, kartli.LastJson);
        await keti.Get<JsonElement>($"/groups/{row.Code}");
        foreach (var hidden in new[] { "Kartli", "Mountain Root", "Valley Harvest", "Lomidze", "Vine Street" })
            Assert.DoesNotContain(hidden, keti.LastJson);
        var after = await kartli.Post<AuctionPage>($"/supplier/auctions/{row.GroupId}/bid", Bid(1.31m));
        Assert.Equal(At(6, 20, 2), after.EndsAt!.Value, TimeSpan.FromMinutes(1));
        await To(admin, after.EndsAt.Value, isEvent: true);
        var visitor = app.Visitor();
        await visitor.Get<JsonElement>($"/groups/{row.Code}");
        foreach (var hidden in new[] { "Kartli", "Mountain Root", "Valley Harvest", "Lomidze" }) // the winner is not named for visitors
            Assert.DoesNotContain(hidden, visitor.LastJson);

        // 4. Nino is an automatic yes (13.10 held); Keti pays herself; 133.62 is taken and accepted at once (automatic accept).
        var potatoes = (await nino.Get<PayPage>("/member/pay")).Items.Single(i => i.Product.Name == "Potatoes");
        Assert.Equal((PayAnswer.Yes, 13.10m), (potatoes.Answer, potatoes.Total));
        var ketiItem = (await keti.Get<PayPage>("/member/pay")).Items.Single(i => i.Product.Name == "Potatoes");
        var ketiStart = await keti.Post<CheckoutStart>("/member/pay", new PayInput([new PayLine(ketiItem.WishId, ketiItem.Price, ketiItem.Amount, Way.Pickup)]));
        await keti.Post<JsonElement>($"/test-provider/checkouts/{ketiStart.CheckoutPath[(ketiStart.CheckoutPath.LastIndexOf('/') + 1)..]}/approve", new ApproveInput(true));
        await To(admin, At(7, 20, 2), isEvent: true);
        var so = (await kartli.Get<SupplierOrderLists>("/supplier/orders")).Active.Single(o => o.Product.Name == "Potatoes");
        Assert.Equal((102m, 133.62m, SupplierOrderState.Accepted), (so.Quantity, so.Total, so.State));
        Assert.StartsWith("Accepted automatically", so.Status.Text);

        // 5. Delivery day: Kartli types Nino's code; Nino reports 2 kg rotten; Kartli accepts: 2.62 back.
        var order = (await nino.Get<OrderLists>("/member/orders")).Coming.SelectMany(d => d.Orders).Single(o => o.Product.Name == "Potatoes");
        await To(admin, At(12, 18, 10));
        var page = await nino.Get<OrderPage>($"/member/orders/{order.Id}");
        // Story step 6: Kartli types Nino's code and ticks both orders of her drop, potatoes and onions.
        var both = (await nino.Get<OrderLists>("/member/orders")).Coming.Single(d => d.Id == page.DropId);
        Assert.Equal(["Onions", "Potatoes"], both.Orders.Select(o => o.Product.Name).Order());
        await kartli.Post<JsonElement>($"/supplier/drops/{page.DropId}/handover", new HandoverInput(page.Code!, [.. both.Orders.Select(o => new HandoverItem(o.Id, o.Amount))]));
        await To(admin, At(13, 10));
        await nino.Post<OrderPage>($"/member/orders/{order.Id}/problem", new ProblemInput(ProblemKind.Damaged, 2, "Two kilos were rotten."));
        var problem = (await kartli.Get<SupplierProblems>("/supplier/problems")).Rows.Single(p => p.OrderId == order.Id);
        Assert.Equal(2.62m, problem.RefundIfAccepted);
        await kartli.Post<SupplierProblem>($"/supplier/problems/{problem.Id}/answer", new ProblemAnswer(ProblemAnswerKind.Accept, null, null));

        // 6. 48 hours on: payout 9.96, Plus return 0.15, saving 3.92.
        await To(admin, At(14, 20, 11));
        var money = (await kartli.Get<SupplierMoney>($"/supplier/money?from={S:yyyy-MM-dd}")).Orders.Single(r => r.OrderId == order.Id);
        Assert.Equal((13.10m, 2.62m, 0.52m, 9.96m), (money.Taken, money.Refunds, money.Commission, money.Payout));
        var lines = (await nino.Get<List<SavingsLine>>("/member/savings/lines")).Where(l => l.OrderId == order.Id).ToList();
        Assert.Equal(3.92m, lines.Single(l => l.Kind == SavingsKind.Order).Saved);
        Assert.Equal(0.15m, lines.Single(l => l.Kind == SavingsKind.PlusReturn).Saved);
        Assert.True((await admin.Get<Overview>("/admin/overview")).Revenue.Commission > 0);

        // D-6: on to S + 28 with no hand action. Every potato order was handed over (11 by plan, Nino's by hand): none refunded as not delivered,
        // Kartli Fields has no missed mark, no seeded order from S on is Not collected, and no job failed.
        while ((await admin.Get<Session>("/session")).Now < At(28, 10))
            await admin.Post<ClockAnswer>("/admin/clock", new ClockInput(ClockStep.Day));
        await using (var db = app.Db())
        {
            var kartliId = await db.Suppliers.Where(x => x.Name == "Kartli Fields").Select(x => x.Id).SingleAsync();
            var states = await db.Orders.Where(o => o.GroupId == row.GroupId).Select(o => o.State).ToListAsync();
            Assert.True(states.Count >= 12, $"{states.Count} potato orders");
            Assert.All(states, s => Assert.True(s is OrderState.Confirmed or OrderState.PaidOut, $"potato order {s}"));
            Assert.False(await db.Payments.AnyAsync(p => p.Reason == RefundReason.NotDelivered && p.SupplierId == kartliId));
            Assert.Empty(await db.Orders.Where(o => o.DeliveryDay >= S && db.Payments.Any(p => p.OrderId == o.Id && p.Reason == RefundReason.NotDelivered))
                .Select(o => $"{o.Group.Product.Name} {o.SupplierOrder!.Supplier.Name} {o.DeliveryDay} {o.Way} household {o.HouseholdId}").ToListAsync());
            Assert.False(await db.PassOns.AnyAsync(p => p.SupplierId == kartliId && p.CountsAsMissed));
            Assert.Empty(await db.Orders.Where(o => o.State == OrderState.NotCollected && o.DeliveryDay >= S.AddDays(-2))
                .Select(o => $"{o.Group.Product.Name} {o.SupplierOrder!.Supplier.Name} {o.DeliveryDay} household {o.HouseholdId} {o.ConfirmedAt}").ToListAsync());
            Assert.Empty(await db.JobErrors.Select(e => e.Key + " " + e.Text).ToListAsync());
            Assert.Equal(SupplierState.Active, await db.Suppliers.Where(x => x.Id == kartliId).Select(x => x.State).SingleAsync());
        }

        // The clock never goes back.
        var before = (await admin.Get<Session>("/session")).Now;
        await admin.Post<ClockAnswer>("/admin/clock", new ClockInput(ClockStep.Hour));
        Assert.True((await admin.Get<Session>("/session")).Now > before);
    }
}

[Collection(DemoCollection.Name)]
public class DemoResetAndAccessTests(DemoApp app) : IClassFixture<DemoApp>
{
    [Fact]
    public async Task A_second_reset_gives_the_same_demo()
    {
        await using (var db = app.Db())
            Assert.True(await db.Settings.AnyAsync(s => s.IsDemo));
        var first = await app.PictureAsync();
        await Ertad.Seed.Demo.SeedAsync(app.Services);
        var (a, b) = (first.Split('\n'), (await app.PictureAsync()).Split('\n'));
        var at = Enumerable.Range(0, Math.Min(a.Length, b.Length)).FirstOrDefault(i => a[i] != b[i], -1);
        Assert.True(at < 0 && a.Length == b.Length, at < 0 ? $"{a.Length} and {b.Length} lines" : $"line {at}: {a[at]} | {b[at]}");
        var s10 = Calendar.At(Calendar.Day(ApiFactory.Start), new TimeOnly(10, 0));
        Assert.Equal(s10, app.Now, TimeSpan.FromMinutes(1));
        await using var again = app.Db();
        Assert.Equal(s10, app.Clock.Now.AddSeconds((await again.Settings.SingleAsync()).ClockOffsetSeconds), TimeSpan.FromMinutes(1)); // stored for the next start
    }

    /// <summary>Every endpoint of the app, as visitor and as each role (TECHNICAL.md 10 and 19). Calls that would change something are only made with a role that is refused.</summary>
    [Fact]
    public async Task Every_endpoint_lets_in_only_its_role()
    {
        var people = new Dictionary<string, Caller>
        {
            ["visitor"] = app.Visitor(), ["member"] = await app.As(DemoPerson.Nino), ["supplier"] = await app.As(DemoPerson.Kartli), ["admin"] = await app.As(DemoPerson.Admin),
        };
        var allowed = new Dictionary<string, string[]>
        {
            [Endpoints.Access.SignedIn] = ["member", "supplier", "admin"], [Endpoints.Access.SignedInMember] = ["member"], [Endpoints.Access.Member] = ["member"],
            [Endpoints.Access.Supplier] = ["supplier"], [Endpoints.Access.Admin] = ["admin"],
        };
        var endpoints = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/") && !e.RoutePattern.RawText.Contains("**")).ToList();
        Assert.True(endpoints.Count > 100, $"{endpoints.Count} endpoints");
        var wrong = new List<string>();
        foreach (var endpoint in endpoints)
        {
            var policy = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).LastOrDefault(p => p is not null);
            var path = System.Text.RegularExpressions.Regex.Replace(endpoint.RoutePattern.RawText![4..], "{[^}]+}", m => m.Value switch
            {
                var v when v.Contains(":int") => "999999", "{day}" => "2026-12-19", "{category}" => "freshProduce", _ => "nothing",
            });
            foreach (var method in endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods)
                foreach (var (who, caller) in people)
                {
                    var may = policy is null || allowed[policy].Contains(who);
                    if (may && method != "GET")
                        continue;
                    var response = await caller.SendAsync(new HttpMethod(method), path, method == "GET" ? null : new { });
                    var status = response.StatusCode;
                    var expected = may ? "not 401 or 403" : who == "visitor" ? "401" : "403";
                    var ok = may ? status is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) : status == (who == "visitor" ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden);
                    if (!ok)
                        wrong.Add($"{method} {endpoint.RoutePattern.RawText} as {who}: {(int)status}, expected {expected}");
                }
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    /// <summary>Real answers of every read, kept in tests/fixtures for web/tests/contract.test.ts (TECHNICAL.md 19, Contract).</summary>
    [Fact]
    public async Task Answers_are_kept_for_the_web_contract()
    {
        var (nino, kartli, admin, visitor) = (await app.As(DemoPerson.Nino), await app.As(DemoPerson.Kartli), await app.As(DemoPerson.Admin), app.Visitor());
        await using var db = app.Db();
        var home = await db.Users.Where(u => u.Name.StartsWith("Nino")).Select(u => u.HouseholdId!.Value).FirstAsync();
        var kartliId = await db.Suppliers.Where(s => s.Name == "Kartli Fields").Select(s => s.Id).SingleAsync();
        var potatoes = await db.Groups.Where(g => g.Product.Name == "Potatoes").OrderByDescending(g => g.Day).Select(g => new { g.Id, g.Code }).FirstAsync();
        var live = await db.Groups.Where(g => g.State == GroupState.Auction).OrderBy(g => g.Id).Select(g => new { g.Id, g.Code }).FirstAsync();
        var order = await db.Orders.Where(o => o.HouseholdId == home && o.State != OrderState.Held && o.State != OrderState.Released).OrderBy(o => o.Id).Select(o => o.Id).FirstAsync();
        var supplierOrder = await db.SupplierOrders.Where(o => o.SupplierId == kartliId).OrderByDescending(o => o.Id).Select(o => o.Id).FirstAsync();
        var code = await db.Drops.Where(d => d.SupplierId == kartliId && d.ClosedAt == null && d.UsedAt == null).OrderBy(d => d.Id).Select(d => d.Code).FirstOrDefaultAsync();
        var subscription = await db.Subscriptions.Where(s => s.HouseholdId == home).OrderBy(s => s.Id).Select(s => s.Id).FirstAsync();
        var (basket, product, area) = (await db.Baskets.OrderBy(b => b.Id).Select(b => b.Id).FirstAsync(), await db.Products.Where(p => p.Name == "Potatoes").Select(p => p.Id).SingleAsync(), await db.Areas.OrderBy(a => a.Id).Select(a => a.Id).FirstAsync());
        var checkout = (await nino.Post<CheckoutStart>("/member/card", new CardInput("/household"))).CheckoutPath.Split('/').Last();

        var reads = new List<(string Name, Caller Who, string Path)>
        {
            ("session", nino, "/session"), ("session-supplier", kartli, "/session"), ("session-visitor", visitor, "/session"), ("start", visitor, "/start"), ("prices", visitor, "/prices"), ("share", visitor, $"/share/{potatoes.Code}"), ("areas", visitor, "/areas"),
            ("group-page-member", nino, $"/groups/{potatoes.Code}"), ("group-page-visitor", visitor, $"/groups/{live.Code}"), ("group-page-supplier", kartli, $"/groups/{potatoes.Code}"),
            ("product-hits", visitor, "/products?q=pot"), ("supplier-profile", visitor, $"/suppliers/{kartliId}"), ("sell-terms", visitor, "/sell/terms"), ("sell-demand", visitor, "/sell/demand"),
            ("home", nino, "/member/home"), ("group-cards", nino, "/member/groups"), ("wish-lists", nino, "/member/wishes"), ("possible-day", nino, $"/member/wishes/day?productId={product}"),
            ("pay", nino, "/member/pay"), ("baskets", nino, "/member/baskets"), ("basket", nino, $"/member/baskets/{basket}"), ("subscriptions", nino, "/member/subscriptions"),
            ("first-days", nino, "/member/subscriptions/first-days"), ("subscription", nino, $"/member/subscriptions/{subscription}"), ("order-lists", nino, "/member/orders"),
            ("order-page", nino, $"/member/orders/{order}"), ("again", nino, $"/member/orders/{order}/again"), ("savings", nino, "/member/savings"), ("savings-lines", nino, "/member/savings/lines"),
            ("household", nino, "/member/household"), ("area-change", nino, $"/member/household/area/{area}"), ("plus", nino, "/member/plus"), ("account", nino, "/member/account"),
            ("notifications", nino, "/notifications"), ("test-checkout", nino, $"/test-provider/checkouts/{checkout}"),
            ("auctions", kartli, "/supplier/auctions"), ("auction-page", kartli, $"/supplier/auctions/{potatoes.Id}"), ("supplier-order-lists", kartli, "/supplier/orders"),
            ("supplier-order-page", kartli, $"/supplier/orders/{supplierOrder}"), ("supplier-problems", kartli, "/supplier/problems"), ("supplier-money", kartli, "/supplier/money"),
            ("supplier-profile-own", kartli, "/supplier/profile"), ("supplier-notifications", kartli, "/notifications"), ("price-list", kartli, "/supplier/price-list"),
            ("supplier-drops", kartli, "/supplier/drops"),
            ("overview", admin, "/admin/overview"), ("cases", admin, "/admin/cases"), ("admin-suppliers", admin, "/admin/suppliers"), ("admin-supplier", admin, $"/admin/suppliers/{kartliId}"),
            ("categories", admin, "/admin/categories"), ("products", admin, "/admin/products"), ("shop-prices", admin, $"/admin/products/{product}/shop-prices"), ("basket-rows", admin, "/admin/baskets"),
            ("area-rows", admin, "/admin/areas"), ("payments", admin, "/admin/payments?limit=50"), ("settings", admin, "/admin/settings"),
        };
        if (code is not null)
            reads.Add(("code-hit", kartli, $"/supplier/codes/{code}"));
        foreach (var (name, who, path) in reads)
        {
            await who.Get<JsonElement>(path);
            Fixtures.Keep(name, who.LastJson);
        }
    }

    /// <summary>Answers never hold other households, other bidders or the highest prices of households.</summary>
    [Fact]
    public async Task Answers_do_not_tell_what_others_should_not_see()
    {
        var (keti, kartli) = (await app.As(DemoPerson.Keti), await app.As(DemoPerson.Kartli));
        await using var db = app.Db();
        var potatoes = await db.Groups.Where(g => g.Product.Name == "Potatoes" && g.State == GroupState.Open).SingleAsync();
        foreach (var path in new[] { $"/groups/{potatoes.Code}", "/member/home", "/member/wishes" })
        {
            await keti.Get<JsonElement>(path);
            Assert.DoesNotContain("Lomidze", keti.LastJson);
            Assert.DoesNotContain("Vine Street", keti.LastJson);
        }
        // Every auction Kartli can open, and every group with bids for a visitor: no other supplier, no household.
        var others = await db.Suppliers.Where(s => s.Name != "Kartli Fields").Select(s => s.Name).ToListAsync();
        var auctions = await kartli.Get<AuctionsPage>("/supplier/auctions");
        var rows = auctions.Coming.Concat(auctions.Live).Concat(auctions.Ended).ToList();
        Assert.NotEmpty(rows); // at S Kartli was alone in its auctions; the story test checks a page with other bidders
        foreach (var row in rows)
        {
            await kartli.Get<JsonElement>($"/supplier/auctions/{row.GroupId}");
            foreach (var hidden in others.Append("Lomidze").Append("Vine Street"))
                Assert.False(kartli.LastJson.Contains(hidden), $"{hidden} on the auction page of {row.Product.Name} ({row.State})");
        }
        var visitor = app.Visitor();
        var withBids = await db.Groups.Where(g => db.Bids.Any(b => b.GroupId == g.Id)).Select(g => g.Code).ToListAsync();
        Assert.NotEmpty(withBids);
        foreach (var code in withBids)
        {
            await visitor.Get<JsonElement>($"/groups/{code}");
            foreach (var hidden in others.Append("Kartli Fields").Append("Lomidze"))
                Assert.False(visitor.LastJson.Contains(hidden), $"{hidden} on the group page {code} for a visitor");
        }
    }

    /// <summary>TECHNICAL.md 19: an id of another household or another supplier is not found (404), also for actions.</summary>
    [Fact]
    public async Task Ids_of_another_household_or_supplier_are_not_found()
    {
        var (keti, kartli) = (await app.As(DemoPerson.Keti), await app.As(DemoPerson.Kartli));
        await using var db = app.Db();
        var nino = await db.Users.Where(u => u.Name.StartsWith("Nino")).Select(u => u.HouseholdId!.Value).FirstAsync();
        var order = await db.Orders.Where(o => o.HouseholdId == nino).OrderBy(o => o.Id).Select(o => o.Id).FirstAsync();
        var wish = await db.Wishes.Where(w => w.HouseholdId == nino && w.State == WishState.Asked).Select(w => w.Id).FirstAsync();
        var subscription = await db.Subscriptions.Where(s => s.HouseholdId == nino).Select(s => s.Id).FirstAsync();
        var kartliId = await db.Suppliers.Where(s => s.Name == "Kartli Fields").Select(s => s.Id).SingleAsync();
        var otherOrder = await db.SupplierOrders.Where(s => s.SupplierId != kartliId && (s.State == SupplierOrderState.Accepted || s.State == SupplierOrderState.Delivering))
            .Select(s => new { s.Id, Order = db.Orders.Where(o => o.SupplierOrderId == s.Id).Select(o => o.Id).First() }).FirstAsync();
        var otherDrop = await db.Drops.Where(d => d.SupplierId != kartliId).OrderBy(d => d.Id).Select(d => d.Id).FirstAsync();
        var otherProblem = await db.Problems.Where(p => p.Order.SupplierOrder!.SupplierId != kartliId).Select(p => p.Id).FirstOrDefaultAsync();
        var day = DateOnly.FromDateTime(app.Now.UtcDateTime).AddDays(7);
        var calls = new List<(Caller Who, HttpMethod Method, string Path, object? Body)>
        {
            (keti, HttpMethod.Get, $"/member/orders/{order}", null), (keti, HttpMethod.Get, $"/member/orders/{order}/again", null),
            (keti, HttpMethod.Post, $"/member/orders/{order}/got-it", null), (keti, HttpMethod.Post, $"/member/orders/{order}/problem", new ProblemInput(ProblemKind.Damaged, 1, "Not mine.")),
            (keti, HttpMethod.Post, $"/member/orders/{order}/rating", new RatingInput(1, null)), (keti, HttpMethod.Post, $"/member/orders/{order}/cancel", null),
            (keti, HttpMethod.Put, $"/member/wishes/{wish}", new WishChange(1, null, false, LimitFrom.Typed, null)), (keti, HttpMethod.Post, $"/member/wishes/{wish}/leave", null),
            (keti, HttpMethod.Post, $"/member/wishes/{wish}/keep", null), (keti, HttpMethod.Post, $"/member/pay/{wish}/no", new KeepWishInput(false)),
            (keti, HttpMethod.Post, $"/member/pay/{wish}/amount", new AmountInput(1)), (keti, HttpMethod.Post, $"/member/pay/{wish}/way", new WayInput(Way.Pickup)),
            (keti, HttpMethod.Get, $"/member/subscriptions/{subscription}", null), (keti, HttpMethod.Post, $"/member/subscriptions/{subscription}/cancel", null),
            (keti, HttpMethod.Post, $"/member/subscriptions/{subscription}/pause", new PauseInput(null)), (keti, HttpMethod.Post, $"/member/subscriptions/{subscription}/skip", new DayInput(day)),
            (kartli, HttpMethod.Get, $"/supplier/orders/{otherOrder.Id}", null), (kartli, HttpMethod.Post, $"/supplier/orders/{otherOrder.Id}/accept", null),
            (kartli, HttpMethod.Post, $"/supplier/orders/{otherOrder.Id}/decline", null), (kartli, HttpMethod.Post, $"/supplier/orders/{otherOrder.Id}/cannot-deliver", new ReasonInput("Not mine.")),
            (kartli, HttpMethod.Post, $"/supplier/drops/{otherDrop}/handover", new HandoverInput("000000", [new HandoverItem(otherOrder.Order, 1)])), (kartli, HttpMethod.Post, $"/supplier/deliveries/{otherOrder.Order}/without-code", null),
            (kartli, HttpMethod.Post, $"/supplier/deliveries/{otherOrder.Order}/nobody-home", null), (kartli, HttpMethod.Post, $"/supplier/deliveries/{otherOrder.Order}/ready", null),
        };
        if (otherProblem != 0)
            calls.Add((kartli, HttpMethod.Post, $"/supplier/problems/{otherProblem}/answer", new ProblemAnswer(ProblemAnswerKind.Accept, null, null)));
        var wrong = new List<string>();
        foreach (var (who, method, path, body) in calls)
        {
            var response = await who.SendAsync(method, path, body);
            if (response.StatusCode != HttpStatusCode.NotFound)
                wrong.Add($"{method} {path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }
}
