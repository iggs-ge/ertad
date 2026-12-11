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

    /// <returns>The clock's last answer (null when it was there already).</returns>
    private static async Task<ClockAnswer?> To(Caller admin, DateTimeOffset time, bool isEvent = false)
    {
        ClockAnswer? last = null;
        for (var i = 0; i < 500; i++)
        {
            var now = (await admin.Get<Session>("/session")).Now;
            if (now >= time)
                return last;
            last = await admin.Post<ClockAnswer>("/admin/clock", new ClockInput(!isEvent || time - now >= TimeSpan.FromHours(1) ? ClockStep.Hour : ClockStep.NextEvent));
        }
        throw new InvalidOperationException("The clock did not get there.");
    }

    /// <summary>Product 13, story of the video, through the API (TECHNICAL.md 19: 133.62 taken and accepted at once, 9.96, 0.15, 3.92).</summary>
    [Fact]
    public async Task The_story_of_the_video()
    {
        var (nino, keti, kartli, admin) = (await app.As(DemoPerson.Nino), await app.As(DemoPerson.Keti), await app.As(DemoPerson.Kartli), await app.As(DemoPerson.Admin));
        Assert.Equal(At(0, 10), (await admin.Get<Session>("/session")).Now, TimeSpan.FromMinutes(1));

        // PRODUCT 13 story steps 1 and 2 at S: the start line, the Home header with its one Due and one more, Eka's present period, the share text.
        var startPage = await app.Visitor().Get<StartPage>("/start");
        Assert.Equal("Last 30 days: 24 households in Green Hill paid on average 15 % less than the shop price.", startPage.Line?.Text);
        Assert.Equal($"Your first delivery: about {Texts.Day(S.AddDays(12))}. After that, every week on {S.AddDays(12).DayOfWeek}.", startPage.FirstDelivery);
        var ninoHome = await nino.Get<HomePage>("/member/home");
        Assert.Equal("Green Hill · 25 households this week", ninoHome.Header);
        Assert.Equal((1, 2, 0), (ninoHome.Collect.Count, ninoHome.ToPay?.Count, ninoHome.Decide.Count)); // the Due and "1 more needs you"
        var ekaProgress = (await (await app.As(DemoPerson.Eka)).Get<CaptainAnswer>("/member/captain")).Page!.Progress;
        Assert.Equal("Reached: Plus is free for your next period.", ekaProgress.Text);
        Assert.StartsWith("Flats 15 and 17 do not count toward free Plus", ekaProgress.NotCounted); // version 5.2: one flat (Lela, Nodar), one card (Ana)
        var storyGroup = (await nino.Get<List<GroupCard>>("/member/groups")).Single(g => g.Product.Name == "Potatoes");
        Assert.Equal($"Potatoes, Green Hill · 110 kg · 13 households · bidding ends {Texts.Day(S.AddDays(6))}, 20:00 · last time 1.53 ₾, shop 1.80 ₾",
            (await nino.Get<SharePage>($"/share/{storyGroup.Code}")).Text.Split(" · http")[0]);
        // Admin Payments: every held account agrees with the test provider, White Cow Dairy's early payouts included.
        async Task HeldAgrees() => Assert.Empty((await admin.Get<PaymentsPage>("/admin/payments?limit=1")).Held.Where(h => h.Ours != h.Provider)
            .Select(h => $"{h.SupplierName} {h.Ours} {h.Provider}"));
        await HeldAgrees();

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
        Assert.Equal($"Next time buy automatically up to {Texts.Money(milk.Price)} (this price)", milk.NextTime?.Text);
        var tapped = await nino.Post<PayPage>($"/member/pay/{milk.WishId}/next-time");
        Assert.Null(tapped.Items.Single(i => i.WishId == milk.WishId).NextTime);
        Assert.Equal("notFound", (await keti.Refused(HttpMethod.Post, $"/member/pay/{milk.WishId}/next-time")).Code); // another household

        // 2. The auction opens at S + 4, 20:00; Mountain Root bids by plan; Kartli bids 1.40.
        // D-2: the clock names every auction that opens at that moment, the story's products first (PRODUCT 13 story step 3).
        var opened = (await To(admin, At(4, 20), isEvent: true))!;
        Assert.Equal(At(4, 20), opened.Now, TimeSpan.FromSeconds(1));
        int opening;
        await using (var db = app.Db())
            opening = await db.Groups.Where(g => g.OpensAt == At(4, 20)).Select(g => g.Product.Name).Distinct().CountAsync();
        Assert.True(opening >= 6, $"{opening} auctions open"); // the 5 story products, Honey and the subscription groups of S + 12
        Assert.StartsWith($"It is {Texts.Time(At(4, 20))} now. Auctions open: Potatoes, Onions, Boiler service, +{opening - 3}.", opened.Text);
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
        Assert.Equal(2m, (await keti.Get<GroupPage>($"/groups/{row.Code}")).SuggestedAmount); // M-5.7: 1 kg per person in the vegetables basket × her 2 people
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
        // PRODUCT 13 step 5: Tamar's 5 kg taken from Dato's card; Eka and her 4 neighbours bought automatically, the neighbours through her.
        await using (var db = app.Db())
        {
            var bought = await db.Orders.Where(o => o.Group.Id == row.GroupId).Select(o => new { o.Household.Name, o.Total, o.PayerId, o.Way, o.State }).ToListAsync();
            Assert.Contains(bought, o => o.Name == "Tamar" && o.Total == 6.55m && o.PayerId != null);
            Assert.Equal(4, bought.Count(o => o.Way == Way.Captain));
        }

        // 5. Delivery day: Kartli types Nino's code; Nino reports 2 kg rotten; Kartli accepts: 2.62 back.
        var order = (await nino.Get<OrderLists>("/member/orders")).Coming.SelectMany(d => d.Orders).Single(o => o.Product.Name == "Potatoes");
        await To(admin, At(12, 18, 10));
        var page = await nino.Get<OrderPage>($"/member/orders/{order.Id}");
        // Story step 6: Kartli types Nino's code and ticks both orders of her drop, potatoes and onions.
        var both = (await nino.Get<OrderLists>("/member/orders")).Coming.Single(d => d.Id == page.DropId);
        Assert.Equal(["Onions", "Potatoes"], both.Orders.Select(o => o.Product.Name).Order());
        await kartli.Post<JsonElement>($"/supplier/drops/{page.DropId}/handover", new HandoverInput(page.Code!, [.. both.Orders.Select(o => new HandoverItem(o.Id, o.Amount))]));
        // The order's own product first, then the rest of the drop (story step 6: "potatoes 10 kg, onions 2 kg").
        Assert.EndsWith(": potatoes 10 kg, onions 2 kg", (await nino.Get<OrderPage>($"/member/orders/{order.Id}")).ConfirmedText);
        // Story step 6, Eka: her captain drop of potatoes was confirmed with the captain code at 18:05 by plan (D-3); signed in, she hands on with each neighbour's code.
        await To(admin, At(12, 19));
        var eka = await app.As(DemoPerson.Eka);
        var potatoDrop = (await eka.Get<CaptainAnswer>("/member/captain")).Page!.Drops.Single(d => d.Day == S.AddDays(12) && d.Orders.Any(o => o.Product == "Potatoes"));
        Assert.StartsWith("Confirmed with your captain code at 18:05", potatoDrop.Text, StringComparison.Ordinal);
        await using (var db = app.Db())
        {
            var captainOrders = await db.Orders.Where(o => o.GroupId == row.GroupId && o.Way == Way.Captain).ToListAsync();
            Assert.Equal(4, captainOrders.Count);
            Assert.All(captainOrders, o => Assert.Equal(ConfirmedBy.Captain, o.ConfirmedBy));
            // In the demo the page gives the presenter each neighbour's own code (the neighbours are no one-tap people).
            Assert.Equal(captainOrders.Select(o => (o.Id, o.HandOnCode)).OrderBy(x => x.Id), potatoDrop.Orders.Where(o => o.Product == "Potatoes").Select(o => (o.Id, o.DemoCode)).OrderBy(x => x.Id));
        }
        foreach (var o in potatoDrop.Orders.Where(o => o.Product == "Potatoes"))
            await eka.Post<JsonElement>("/member/captain/hand-on", new HandOnInput(o.Id, o.DemoCode!));
        Assert.All((await eka.Get<CaptainAnswer>("/member/captain")).Page!.Drops.SelectMany(d => d.Orders).Where(o => o.Until is null), o => Assert.Null(o.DemoCode));
        await using (var db = app.Db())
            Assert.All(await db.Orders.Where(o => o.GroupId == row.GroupId && o.Way == Way.Captain).ToListAsync(), o => Assert.Equal(HandOn.Code, o.HandOn));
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
        await HeldAgrees();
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
            // D-3: no late or missed mark for Kartli Fields in the walk.
            Assert.Empty(await db.RecordEvents.Where(r => r.SupplierId == kartliId).Join(db.SupplierOrders, r => r.SupplierOrderId, so => so.Id, (r, so) => new { r.Kind, so.Group.Product.Name, so.Group.Day, Late = db.Orders.Where(o => o.SupplierOrderId == so.Id && o.Late).Select(o => o.Way + " " + o.State + " " + o.HandedOverAt + " " + o.ReadyAt + " " + o.ConfirmedAt).ToList() }).ToListAsync());
            Assert.Empty(await db.Orders.Where(o => o.State == OrderState.NotCollected && o.DeliveryDay >= S.AddDays(-2))
                .Select(o => $"{o.Group.Product.Name} {o.SupplierOrder!.Supplier.Name} {o.DeliveryDay} household {o.HouseholdId} {o.ConfirmedAt}").ToListAsync());
            Assert.Empty(await db.JobErrors.Select(e => e.Key + " " + e.Text).ToListAsync());
            Assert.Equal(SupplierState.Active, await db.Suppliers.Where(x => x.Id == kartliId).Select(x => x.State).SingleAsync());
            // D-3 (version 5.2): every captain drop is handed on with the neighbours' codes (by plan, or by the presenter at step 6), so Eka is still captain.
            var ekaHome = await db.Users.Where(u => u.Name == "Eka Beridze").Select(u => u.HouseholdId!.Value).SingleAsync();
            Assert.Null(await db.Captains.Where(c => c.HouseholdId == ekaHome).Select(c => c.EndedAt).SingleAsync());
            Assert.Empty(await db.Orders.Where(o => o.CaptainId != null && o.HandOn == HandOn.NoCode).Select(o => $"{o.Group.Product.Name} {o.DeliveryDay}").ToListAsync());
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
        // The first seed ran with real time at 60 times its speed: past 12 real minutes (a loaded machine) real time had reached the next day, and a reset then
        // takes that day as S, with other weekdays and so other rounds. "The same demo" means a reset on the same day: real time back to the first seed's start.
        app.Clock.Now = ApiFactory.Start;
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
            ["payer"] = await app.As(DemoPerson.Dato),
        };
        var allowed = new Dictionary<string, string[]>
        {
            [Endpoints.Access.SignedIn] = ["member", "supplier", "admin", "payer"], [Endpoints.Access.SignedInMember] = ["member"], [Endpoints.Access.Member] = ["member"],
            [Endpoints.Access.Supplier] = ["supplier"], [Endpoints.Access.Admin] = ["admin"], [Endpoints.Access.Payer] = ["payer"],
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
            ("seasons", admin, "/admin/seasons"),
        };
        reads.Add(("captain", await app.As(DemoPerson.Eka), "/member/captain"));
        reads.Add(("household-captain", await app.As(DemoPerson.Eka), "/member/household"));
        reads.Add(("captain-none", await app.As(DemoPerson.Keti), "/member/captain")); // version 5.2: not captain is an answer, not a 404
        reads.Add(("admin-household", admin, $"/admin/households/{await db.Users.Where(u => u.Name == "Eka Beridze").Select(u => u.HouseholdId!.Value).SingleAsync()}"));
        // Version 5.1: Dato pays for Tamar from abroad.
        var dato = await app.As(DemoPerson.Dato);
        var tamar = await db.Households.Where(h => h.Name == "Tamar").Select(h => h.Id).SingleAsync();
        var datoOrder = await db.Orders.Where(o => o.HouseholdId == tamar && o.PayerId != null && o.State != OrderState.Held).OrderByDescending(o => o.Id).Select(o => o.Id).FirstAsync();
        reads.AddRange([("session-payer", dato, "/session"), ("payer-home", dato, "/payer/home"), ("payer-household", dato, $"/payer/h/{tamar}"),
            ("payer-orders", dato, $"/payer/h/{tamar}/orders"), ("payer-order", dato, $"/payer/h/{tamar}/orders/{datoOrder}"), ("payer-savings", dato, $"/payer/h/{tamar}/savings"),
            ("payer-pay", dato, $"/payer/h/{tamar}/pay"), ("payer-notifications", dato, "/notifications"),
            ("household-payer", await app.As(DemoPerson.Nino), "/member/household/payer"),
            // Tamar's own side: her Household page with Dato's box (holds, the limit now) and her /pay with his card named (version 5.1).
            ("household-tamar", await app.As(DemoPerson.Tamar), "/member/household"), ("pay-tamar", await app.As(DemoPerson.Tamar), "/member/pay"),
            // Version 5.2 (M-10.3): her Plus page counts only her own card and says that Dato's orders get no return.
            ("plus-tamar", await app.As(DemoPerson.Tamar), "/member/plus")]);
        // Version 5.1: Corner Cafe, a business household (M-14), and White Cow Dairy, which delivers its milk.
        var (cafe, whiteCow) = (await app.As(DemoPerson.Cafe), await app.As(DemoPerson.WhiteCow));
        var cafeId = await db.Households.Where(h => h.Name == "Corner Cafe").Select(h => h.Id).SingleAsync();
        var cafeOrder = await db.Orders.Where(o => o.HouseholdId == cafeId && o.TakenAt != null).OrderBy(o => o.Id).Select(o => new { o.Id, o.SupplierOrderId }).FirstAsync();
        var cafeToday = await db.Orders.Where(o => o.HouseholdId == cafeId && o.TakenAt != null).OrderByDescending(o => o.Id).Select(o => o.SupplierOrderId!.Value).FirstAsync();
        var cafeGroup = await db.Wishes.Where(w => w.HouseholdId == cafeId && w.State == WishState.InGroup && w.Group!.State == GroupState.Auction).Select(w => w.Group!.Code).FirstAsync();
        reads.AddRange([("session-business", cafe, "/session"), ("household-business", cafe, "/member/household"), ("plus-business", cafe, "/member/plus"),
            ("order-page-business", cafe, $"/member/orders/{cafeOrder.Id}"), ("group-page-business", cafe, $"/groups/{cafeGroup}"),
            ("auctions-business", whiteCow, "/supplier/auctions"), ("supplier-order-page-business", whiteCow, $"/supplier/orders/{cafeToday}"),
            ("supplier-drops-business", whiteCow, "/supplier/drops")]);
        // The cafe's counted rows on My list, and White Cow's auction page of the milk with sure and maybe (tester's findings).
        var milkGroup = await db.Wishes.Where(w => w.HouseholdId == cafeId && w.State == WishState.InGroup && w.Product!.Name == "Milk").Select(w => w.GroupId!.Value).FirstAsync();
        reads.AddRange([("wish-lists-business", cafe, "/member/wishes"), ("auction-page-business", whiteCow, $"/supplier/auctions/{milkGroup}")]);
        // Version 5.1: the demand forecast (15.2), Pro (Mountain Root, 4 weeks with ranges) and Free (Kartli Fields, next week's high).
        reads.AddRange([("forecast", await app.As(DemoPerson.MountainRoot), "/supplier/forecast"), ("forecast-free", kartli, "/supplier/forecast")]);
        if (code is not null)
            reads.Add(("code-hit", kartli, $"/supplier/codes/{code}"));
        foreach (var (name, who, path) in reads)
        {
            await who.Get<JsonElement>(path);
            Fixtures.Keep(name, who.LastJson);
        }
        // Version 5.2 (M-10.3, P-20): every order of Tamar's last 30 days is on Dato's card, so her Plus page counts 0 and offers no Join.
        var tamarPlus = await (await app.As(DemoPerson.Tamar)).Get<PlusPage>("/member/plus");
        Assert.Equal((0m, false), (tamarPlus.Last30Days, tamarPlus.CanJoin));
        Assert.StartsWith("Orders your payer pays get no Plus return.", tamarPlus.PayerText);
        // Version 5.1: Keti's receipt check (14.7, a read by POST, as only the typed lines are sent).
        var keti = await app.As(DemoPerson.Keti);
        await keti.Post<JsonElement>("/member/receipts/check", await KetisReceipt(db));
        Fixtures.Keep("receipt-check", keti.LastJson);
    }

    /// <summary>PRODUCT 13, Keti: potatoes 3 kg for 5.40, and honey, which was never bought here.</summary>
    private async Task<ReceiptInput> KetisReceipt(AppDb db)
    {
        var products = await db.Products.Where(p => p.Name == "Potatoes" || p.Name == "Honey").ToDictionaryAsync(p => p.Name, p => p.Id);
        return new ReceiptInput("Corner market (made up)", Calendar.Day(app.Now), [new(products["Potatoes"], 3, 5.40m), new(products["Honey"], 1, 18.00m)]);
    }

    /// <summary>PRODUCT 13 step 4, M-17: Keti reads the price Green Hill paid last for potatoes and the saving she would have had; nothing is stored by the check.</summary>
    [Fact]
    public async Task Keti_checks_a_receipt_against_the_price_here()
    {
        var keti = await app.As(DemoPerson.Keti);
        await using var db = app.Db();
        var reports = await db.PriceReports.CountAsync();
        var check = await keti.Post<ReceiptCheck>("/member/receipts/check", await KetisReceipt(db));
        var last = await db.Groups.Where(g => g.Product.Name == "Potatoes" && g.Area.Name == "Green Hill" && g.Price != null
                && (g.State == GroupState.Ordered || g.State == GroupState.Done)).OrderByDescending(g => g.EndsAt).Select(g => new { Price = g.Price!.Value, g.Day }).FirstAsync();
        var (potatoes, honey) = (check.Lines[0], check.Lines[1]);
        Assert.Equal((last.Price, last.Day, 5.40m - Money.Line(last.Price, 3)), (potatoes.LastHere!.Value, potatoes.LastDay!.Value, potatoes.Saving!.Value));
        Assert.StartsWith($"Here on {Texts.Day(last.Day)}: ", potatoes.Text);
        Assert.Equal(Texts.NotInGroupYet, honey.Text);
        Assert.Equal(potatoes.Saving, check.Total);
        Assert.Equal(reports, await db.PriceReports.CountAsync());
        Assert.DoesNotContain("Lomidze", keti.LastJson);
    }

    /// <summary>8.14: the receipt photo never reaches the server. No endpoint reads a form or a file; every body is JSON.</summary>
    [Fact]
    public void No_endpoint_takes_a_file()
    {
        var endpoints = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().Where(e => e.RoutePattern.RawText!.StartsWith("/api/")).ToList();
        Assert.Contains(endpoints, e => e.RoutePattern.RawText == "/api/member/receipts");
        var wrong = endpoints.Where(e => e.Metadata.GetMetadata<Microsoft.AspNetCore.Http.Metadata.IAcceptsMetadata>() is { } accepts
                && accepts.ContentTypes.Any(t => !t.StartsWith("application/json", StringComparison.OrdinalIgnoreCase)))
            .Select(e => e.RoutePattern.RawText).ToList();
        Assert.True(wrong.Count == 0, string.Join(", ", wrong));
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
        Assert.All(auctions.Ended.Where(r => r.Leading), r => Assert.True(r.Bids >= 1, $"{r.Product.Name}: won with {r.Bids} bids"));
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

    /// <summary>15.2, S-10: the forecast names no household, and potatoes in Green Hill show with numbers for Mountain Root (Pro).</summary>
    [Fact]
    public async Task The_forecast_shows_potatoes_in_Green_Hill_and_no_household()
    {
        var mountain = await app.As(DemoPerson.MountainRoot);
        var forecast = await mountain.Get<Forecast>("/supplier/forecast");
        Assert.True(forecast.Pro);
        var potatoes = Assert.Single(forecast.Rows, r => r.Product.Name == "Potatoes" && r.AreaName == "Green Hill");
        Assert.All(potatoes.Weeks, w => Assert.NotNull(w.High));
        await using var db = app.Db();
        foreach (var name in await db.Households.Select(h => h.Name).ToListAsync())
            Assert.DoesNotContain($"\"{name}", mountain.LastJson);
        Assert.Null((await (await app.As(DemoPerson.Kartli)).Get<Forecast>("/supplier/forecast")).Rows.FirstOrDefault()?.Weeks.Single().Low);
    }

    /// <summary>5.2 tester: the record's rating says it counts the last 10 rated orders and names the count households see, never "4.7 from 10" against "82 ratings".</summary>
    [Fact]
    public async Task The_supplier_record_says_its_rating_window_and_what_households_see()
    {
        var own = await (await app.As(DemoPerson.WhiteCow)).Get<SupplierOwnProfile>("/supplier/profile");
        Assert.True(own.Public.Ratings > 10);
        Assert.Equal(10, own.Record.Ratings);
        var line = Assert.Single(own.Record.Thresholds, t => t.StartsWith("Rating: "));
        Assert.Equal($"Rating: {own.Record.Rating:0.0} over your last 10 rated orders; households see {own.Public.Rating:0.0} from {own.Public.Ratings} ratings in all. Below 3.0 over the last 10, with at least 5 ratings, suspends you.", line);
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
        // A payer reads and acts only for the households of its Active links (14.5).
        var dato = await app.As(DemoPerson.Dato);
        calls.AddRange([(dato, HttpMethod.Get, $"/payer/h/{nino}", null), (dato, HttpMethod.Get, $"/payer/h/{nino}/orders/{order}", null), (dato, HttpMethod.Get, $"/payer/h/{nino}/pay", null),
            (dato, HttpMethod.Post, $"/payer/h/{nino}/wishes/{wish}/remove", null), (dato, HttpMethod.Put, $"/payer/h/{nino}/limit", new LimitInput(10)), (dato, HttpMethod.Post, $"/payer/h/{nino}/end", null)]);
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
