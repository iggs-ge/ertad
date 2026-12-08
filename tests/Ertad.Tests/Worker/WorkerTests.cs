using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Worker;

/// <summary>TECHNICAL.md 9 and 19, Worker and Concurrency: every step twice is once, one broken unit stops nothing else, reminders once,
/// and the lock orders bids, joins and the end of an auction.</summary>
public class WorkerTests(TestDatabase database) : FlowTest(database)
{
    private async Task<(Product Product, List<(Home Home, Wish Wish)> Buyers)> WishesAsync(int households, decimal amount = 10, bool auto = true)
    {
        var product = await Product($"Product {Guid.NewGuid():N}"[..20]);
        await ShopPrice(product, 1.80m);
        var buyers = new List<(Home, Wish)>();
        for (var i = 0; i < households; i++)
        {
            var home = await Household();
            buyers.Add((home, await Wish(home, product, amount, auto ? 2.00m : null, auto)));
        }
        return (product, buyers);
    }

    /// <summary>All that the steps write, as one text.</summary>
    private async Task<string> Snapshot()
    {
        await using var db = Db();
        var lines = (await db.Notifications.AsNoTracking().Select(n => new { n.Id, n.Title, n.Lines }).ToListAsync()).Select(n => $"{n.Id}:{n.Title}:{n.Lines.Count}");
        return string.Join("\n",
            $"payments {await db.Payments.CountAsync()}", $"history {await db.History.CountAsync()}", $"messages {await db.Messages.CountAsync()}",
            $"records {await db.RecordEvents.CountAsync()}", $"notifications {string.Join(",", lines)}",
            $"groups {string.Join(",", await db.Groups.OrderBy(g => g.Id).Select(g => g.Id + ":" + g.State + ":" + g.AnswerUntil).ToListAsync())}",
            $"wishes {string.Join(",", await db.Wishes.OrderBy(w => w.Id).Select(w => w.Id + ":" + w.State + ":" + w.GroupId).ToListAsync())}",
            $"orders {string.Join(",", await db.Orders.OrderBy(o => o.Id).Select(o => o.Id + ":" + o.State + ":" + o.Refunded + ":" + o.ToldDayBefore).ToListAsync())}",
            $"supplierOrders {string.Join(",", await db.SupplierOrders.OrderBy(s => s.Id).Select(s => s.Id + ":" + s.State + ":" + s.ToldDayBefore).ToListAsync())}",
            $"bids {string.Join(",", await db.Bids.OrderBy(b => b.Id).Select(b => b.Id + ":" + b.State).ToListAsync())}");
    }

    /// <summary>As <see cref="FlowTest.GoTo"/>, but at each event the worker runs twice, and the second run must change nothing.</summary>
    private async Task GoToTwice(DateTimeOffset time)
    {
        async Task Twice()
        {
            await Tick();
            var once = await Snapshot();
            await Tick();
            Assert.Equal(once, await Snapshot());
        }
        await Twice();
        while (await Ticker.NextEventAsync(Clock.Now) is { } next && next.At <= time)
        {
            Clock.Now = next.At > Clock.Now ? next.At : Clock.Now.AddSeconds(1);
            await Twice();
        }
        Clock.Now = time;
        await Twice();
    }

    [Fact]
    public async Task Every_step_twice_is_once_and_reminders_come_once()
    {
        var (product, buyers) = await WishesAsync(2);
        var asked = await Household();
        var askedWish = await Wish(asked, product, 5); // no highest price: asked to pay, does not answer
        var seller = await Supplier("Twice Farm");
        await GoToTwice(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.50m);
        await GoToTwice(At(21, 21));
        await Accept(seller, group);
        await GoToTwice(At(26, 18));
        foreach (var (_, wish) in buyers)
            await Handover(seller, wish);
        await GoToTwice(At(29, 12));

        Assert.Equal(GroupState.Done, (await Now(group)).State);
        Assert.NotEqual(group.Id, (await Now(askedWish)).GroupId); // no answer: the wish went on to the next group
        await using var db = Db();
        var notices = await db.Notifications.AsNoTracking().ToListAsync();
        Assert.Single(notices, n => n.HouseholdId == asked.Id && n.Kind == NotificationKind.PayReminder);
        foreach (var (home, _) in buyers)
            Assert.Single(notices, n => n.HouseholdId == home.Id && n.Kind == NotificationKind.Tomorrow && n.Lines.Count == 1);
        Assert.Single(notices, n => n.Kind == NotificationKind.DeliveryTomorrow);
        Assert.Equal(1, await db.Payments.CountAsync(p => p.Kind == PaymentKind.Payout)); // one daily payout per supplier (6.5)
    }

    [Fact]
    public async Task One_broken_group_does_not_stop_the_others_and_is_a_case()
    {
        var (first, _) = await WishesAsync(1);
        var (second, _) = await WishesAsync(1);
        var seller = await Supplier("Steady Farm");
        await GoTo(At(18, 21));
        var broken = await GroupOf(first);
        var other = await GroupOf(second);
        await Bid(seller, broken, 1.50m);
        await Bid(seller, other, 1.50m);
        await GoTo(At(20, 19));
        // DDL takes no parameters; the id is an int of the test, so the text is built first.
        var trigger = $"""
            create or replace function test_break() returns trigger language plpgsql as $$
            begin if new.id = {broken.Id} then raise exception 'broken for the test'; end if; return new; end $$;
            create trigger test_break before update on groups for each row execute function test_break();
            """;
        await using (var db = Db())
            await db.Database.ExecuteSqlRawAsync(trigger);
        try
        {
            Clock.Now = At(20, 20);
            await Tick();
            Assert.Equal(GroupState.Auction, (await Now(broken)).State);
            Assert.Equal(GroupState.Answering, (await Now(other)).State);
            var cases = await Look(null, Views.AdminViews.Cases);
            Assert.Single(cases, c => c.Kind == CaseKind.SystemError && c.Title.Contains($"group:{broken.Id}"));
        }
        finally
        {
            await using var db = Db();
            await db.Database.ExecuteSqlRawAsync("drop trigger if exists test_break on groups; drop function if exists test_break();");
        }
        Clock.Now = At(20, 20, 1);
        await Tick();
        Assert.Equal(GroupState.Answering, (await Now(broken)).State);
        await using (var db = Db())
            Assert.False(await db.JobErrors.AnyAsync()); // the case is over once the step works
    }

    /// <summary>Bids race the end while the clock runs: none is kept after the end, and each late bid moved the end.</summary>
    [Fact]
    public async Task Bids_and_the_end_at_the_same_time()
    {
        var (product, _) = await WishesAsync(2);
        var sellers = new List<Seller>();
        for (var i = 0; i < 8; i++)
            sellers.Add(await Supplier($"Race Farm {i}"));
        await GoTo(At(20, 19, 59));
        var group = await GroupOf(product);
        Clock.Speed = 30;
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var bidding = sellers.Select((s, i) => Task.Run(async () =>
        {
            for (var k = 0; k < 5 && !stop.IsCancellationRequested; k++)
            {
                try
                {
                    await Bid(s, group, 1.79m - 0.02m * (i + sellers.Count * k));
                }
                catch (DomainException)
                {
                }
                await Task.Delay(100 * (i % 3 + 1));
            }
        })).ToList();
        while ((await Now(group)).State == GroupState.Auction && !stop.IsCancellationRequested)
        {
            await Tick();
            await Task.Delay(50);
        }
        await Task.WhenAll(bidding);
        Clock.Speed = 0;

        group = await Now(group);
        Assert.NotEqual(GroupState.Auction, group.State);
        var rules = Rules.Default;
        var planned = group.ClosesAt;
        await using var db = Db();
        var versions = await db.BidVersions.AsNoTracking().Where(v => db.Bids.Any(b => b.Id == v.BidId && b.GroupId == group.Id)).ToListAsync();
        Assert.NotEmpty(versions);
        Assert.All(versions, v => Assert.True(v.At < group.EndsAt, $"a bid at {v.At:O} after the end {group.EndsAt:O}"));
        foreach (var v in versions.Where(v => v.At >= planned.AddMinutes(-rules.AntiSnipingMinutes)))
        {
            var moved = new DateTimeOffset(v.At.Ticks - v.At.Ticks % TimeSpan.TicksPerMinute, v.At.Offset).AddMinutes(rules.AntiSnipingMinutes); // to the minute (Calendar.Extended)
            var cap = planned.AddMinutes(rules.AntiSnipingMaxMinutes);
            Assert.True(group.EndsAt >= (moved < cap ? moved : cap), $"the bid at {v.At:O} should have moved the end {group.EndsAt:O}");
        }
        Assert.Equal(versions.Min(v => v.Price), group.Price);
    }

    /// <summary>Joins race the end while the clock runs: Q1 is the sum of those that joined.</summary>
    [Fact]
    public async Task Twenty_joins_and_the_end_Q1_is_the_sum_of_those_that_joined()
    {
        var (product, buyers) = await WishesAsync(1);
        var seller = await Supplier("Join Farm");
        var homes = new List<Home>();
        for (var i = 0; i < 20; i++)
            homes.Add(await Household());
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.50m);
        await GoTo(At(20, 19, 59).AddSeconds(30));
        Clock.Speed = 30;
        var joining = homes.Select((home, i) => Task.Run(async () =>
        {
            await Task.Delay(75 * i);
            try
            {
                return (Wish?)await Join(home, group, i + 1);
            }
            catch (DomainException e) when (e.Code == ErrorCode.GroupClosed)
            {
                return null;
            }
        })).ToList();
        while ((await Now(group)).State == GroupState.Auction)
        {
            await Tick();
            await Task.Delay(30);
        }
        var joined = (await Task.WhenAll(joining)).OfType<Wish>().ToList();
        Clock.Speed = 0;

        group = await Now(group);
        Assert.Equal(GroupState.Answering, group.State);
        Assert.InRange(joined.Count, 1, 19); // some before the end, some after
        Assert.Equal(buyers.Sum(b => b.Wish.Amount) + joined.Sum(w => w.Amount), group.QuantityAtEnd);
        foreach (var wish in joined)
            Assert.Equal((WishState.Asked, group.Id), ((await Now(wish)).State, (await Now(wish)).GroupId));
    }

    [Fact]
    public async Task The_same_key_twice_at_once_has_one_effect()
    {
        var home = await Household("Key Person");
        var answers = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => Writer.OnceAsync(home.Actor, $"u{home.UserId}", "same-key", async work =>
        {
            work.History("did it", household: home.Id);
            await work.Save();
            return new StoredAnswer(200, $$"""{"made":{{await work.Db.History.CountAsync(h => h.HouseholdId == home.Id && h.Text == "did it")}}}""");
        }))));
        Assert.Equal(answers[0], answers[1]);
        await using var db = Db();
        Assert.Equal(1, await db.History.CountAsync(h => h.HouseholdId == home.Id && h.Text == "did it"));
    }
}
