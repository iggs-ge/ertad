using System.Text.Json;
using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Tests.Api;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md 8.12 and 19 "Seasons (8.12)", PRODUCT 7.9 and A-9: seasonal products take wishes only inside their event, wait with "Opens on …",
/// end with "The season is over. Keep your wish for next year?", and the admin keeps the events. Delivery days are Saturdays (19 Dec, 26 Dec, 2 Jan …);
/// the clock starts Sun 13 Dec, 10:00, when the first group a new wish can start is the one of 26 Dec.</summary>
public class SeasonTests(TestDatabase database) : FlowTest(database)
{
    private async Task<Product> Seasonal(string name, string from, string to)
    {
        var (fm, fd) = (int.Parse(from[..2]), int.Parse(from[3..]));
        var (tm, td) = (int.Parse(to[..2]), int.Parse(to[3..]));
        var season = new Season { Name = $"{name} season", Rule = SeasonRule.Fixed, FromMonth = fm, FromDay = fd, ToMonth = tm, ToDay = td };
        await Save(season);
        var product = new Product { Name = name, Unit = Unit.Kg, Smallest = 1, Most = 10, Category = Categories.FeastsSchool, Accept = "This year's", SeasonId = season.Id };
        await Save(product);
        await ShopPrice(product, 32.00m);
        return product;
    }

    private Task<T> Mine<T>(Home home, Func<View, Task<T>> page) => Look(home.UserId, page);

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, JsonDefaults.Api);

    [Fact]
    public async Task A_wish_before_the_event_waits_and_is_placed_from_its_first_day()
    {
        var product = await Seasonal("Churchkhela", "01-02", "01-31");
        var home = await Household();
        var wish = await Wish(home, product, 2);

        var now = await Now(wish);
        Assert.Equal(WishState.Waiting, now.State);
        Assert.Equal(Calendar.StartOf(new DateOnly(2027, 1, 2)).AddDays(Rules.Default.WishDays), now.LastsUntil); // its 60 days start when the event opens
        var lists = await Mine(home, WishViews.Lists);
        var row = lists.Active.Single(w => w.Id == wish.Id);
        Assert.Equal("Opens on 2 Jan 2027. You are not bound.", row.Status.Text);
        Assert.False(row.Product!.Season!.Open);
        var possible = await Mine(home, v => WishViews.Possible(v, product.Id, null));
        Assert.Null(possible.Day);
        Assert.StartsWith("Opens on 2 Jan 2027.", possible.Text);
        Assert.Equal(new DateOnly(2027, 1, 2), possible.FirstDay);

        await GoTo(At(31, 12)); // nothing before the event
        Assert.Equal(WishState.Waiting, (await Now(wish)).State);
        await GoTo(Calendar.At(new DateOnly(2027, 1, 2), new TimeOnly(1, 0)));
        now = await Now(wish);
        Assert.Equal(WishState.InGroup, now.State);
        Assert.Equal(new DateOnly(2027, 1, 16), now.Day); // 9 Jan closes 3 Jan, 20:00: less than 2 days away
        Assert.Equal(product.SeasonId, now.Group!.SeasonId);
    }

    [Fact]
    public async Task Groups_only_for_days_inside_the_event_and_the_mark_on_the_card()
    {
        var product = await Seasonal("Churchkhela", "12-01", "12-27");
        var home = await Household();
        var wish = await Wish(home, product, 2);
        var now = await Now(wish);
        Assert.Equal(D, now.Day);
        var page = await Mine(home, v => GroupViews.Page(v, now.Group!.Code));
        Assert.Equal("Churchkhela season", page.Season);
        Fixtures.Keep("group-page-season", Json(page));

        var later = await Seasonal("Paska bread", "12-01", "12-24"); // 19 Dec is too soon, 26 Dec is after the event
        var other = await Wish(home, later, 1);
        Assert.Equal(WishState.Waiting, (await Now(other)).State);
        Assert.Equal("Waiting for a group. You are not bound.", (await Mine(home, WishViews.Lists)).Active.Single(w => w.Id == other.Id).Status.Text);
    }

    [Fact]
    public async Task Inside_the_event_without_a_day_left_no_date_of_next_year_is_offered()
    {
        var product = await Seasonal("Baby soap", "12-01", "12-13"); // ends today, Sun 13 Dec (tester: "Change it to Mon 6 Dec" of 2027)
        var home = await Household();
        foreach (var neededBy in new DateOnly?[] { null, new DateOnly(2026, 12, 19) })
        {
            var possible = await Mine(home, v => WishViews.Possible(v, product.Id, neededBy));
            Assert.Null(possible.Day);
            Assert.Equal("No delivery day is left in Baby soap season. Your wish waits and ends with the season; you are not bound.", possible.Text);
            Assert.Equal(new DateOnly(2027, 12, 4), possible.FirstDay); // next year's first Saturday: the text offers no date
            if (neededBy is null)
                Fixtures.Keep("possible-day-season", Json(possible));
        }

        var inReach = await Seasonal("Churchkhela", "12-01", "12-27"); // 26 Dec is in reach: a date too early inside the event is still offered
        var early = await Mine(home, v => WishViews.Possible(v, inReach.Id, new DateOnly(2026, 12, 14)));
        Assert.Null(early.Day);
        Assert.True(early.FirstDay <= new DateOnly(2026, 12, 27));
        Assert.EndsWith("Change your date?", early.Text);
    }

    [Fact]
    public async Task When_the_event_ends_a_waiting_wish_ends_and_can_wait_for_next_year()
    {
        var product = await Seasonal("Paska bread", "12-01", "12-24");
        var home = await Household();
        var wish = await Wish(home, product, 3, 12.00m, true);
        Assert.Equal(WishState.Waiting, (await Now(wish)).State);

        await GoTo(At(24, 23));
        Assert.Equal(WishState.Waiting, (await Now(wish)).State);
        await GoTo(At(25, 1));
        var ended = await Now(wish);
        Assert.Equal((WishState.Ended, WishEnd.SeasonOver), (ended.State, ended.EndReason));
        Assert.Equal(Texts.SeasonOverText, ended.EndText);
        await using (var db = Db())
        {
            var notice = await db.Notifications.SingleAsync(n => n.HouseholdId == home.Id && n.Kind == NotificationKind.SeasonOver);
            Assert.Contains("Keep your wish for next year?", string.Join(" ", notice.Lines));
        }
        var row = (await Mine(home, WishViews.Lists)).Ended.Single(w => w.Id == wish.Id);
        Assert.True(row.Can.NextSeason);

        var next = await Run(home.Actor, async work => await WishFlow.NextSeason(work, await work.Db.Wishes.Include(w => w.Product).Include(w => w.Household).SingleAsync(w => w.Id == wish.Id)));
        var kept = await Now(next);
        Assert.Equal((WishState.Waiting, 3m, 12.00m, true), (kept.State, kept.Amount!.Value, kept.MaxPrice!.Value, kept.AutoBuy));
        Assert.Equal(Calendar.StartOf(new DateOnly(2027, 12, 1)).AddDays(Rules.Default.WishDays), kept.LastsUntil);
        var lists = await Mine(home, WishViews.Lists);
        Assert.Equal("Opens on 1 Dec 2027. You are not bound.", lists.Active.Single(w => w.Id == next.Id).Status.Text);
        var old = lists.Ended.Single(w => w.Id == wish.Id);
        Assert.False(old.Can.NextSeason); // wanted again
        Assert.Equal((Texts.SeasonOverDone, Texts.SeasonOverDone), (old.Status.Text, old.EndText)); // the question is not asked any more
        Fixtures.Keep("wish-lists-season", Json(lists));
        await Refused(ErrorCode.AlreadyWanted, home.Actor, async work =>
            await WishFlow.NextSeason(work, await work.Db.Wishes.Include(w => w.Product).Include(w => w.Household).SingleAsync(w => w.Id == wish.Id)));

        await GoTo(At(31, 12)); // made after this year's event: it waits for next year's, not ended again
        Assert.Equal(WishState.Waiting, (await Now(next)).State);
    }

    [Fact]
    public async Task A_wish_in_a_group_runs_on_after_the_event()
    {
        var product = await Seasonal("Churchkhela", "12-01", "12-26");
        var seller = await Supplier("Sunny Pantry", categories: [Categories.FeastsSchool]);
        var home = await Household();
        var wish = await Wish(home, product, 2, 32.00m, true);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 30.00m);
        await GoTo(At(21, 21));
        var g = await Now(await GroupOf(product));
        Assert.True(g.State == GroupState.Ordered, $"{g.State} {g.StopReason} {(await Now(wish)).State}");
        await Accept(seller, g);
        await GoTo(At(26, 18));
        await Handover(seller, wish);
        await GoTo(At(27, 1)); // the event ended on 26 Dec: the delivered wish is not touched
        var now = await Now(wish);
        Assert.True(now.State != WishState.Ended, $"{now.EndReason}: {now.EndText}");
        Assert.Equal(WishState.Received, now.State);
    }

    [Fact]
    public async Task A_subscription_makes_seasonal_wishes_only_for_days_inside_the_event()
    {
        var product = await Seasonal("Bottled water", "12-20", "12-31");
        var potatoes = await Product();
        var home = await Household();
        await Run(home.Actor, async work => await SubscriptionFlow.AddToOwnList(work, await work.Household(home.Id), Rhythm.Weekly,
            [new ItemInput(product.Id, 2, null, false, LimitFrom.Typed), new ItemInput(potatoes.Id, 5, null, false, LimitFrom.Typed)]));
        await GoTo(At(14, 12));
        await using var db = Db();
        var made = await db.Wishes.Where(w => w.HouseholdId == home.Id && w.SubscriptionId != null).Select(w => new { w.ProductId, w.Day }).ToListAsync();
        Assert.Contains(made, w => w.ProductId == potatoes.Id && w.Day == Dec(19));
        Assert.DoesNotContain(made, w => w.ProductId == product.Id && w.Day == Dec(19));
        Assert.All(made.Where(w => w.ProductId == product.Id), w => Assert.True(w.Day >= Dec(20)));
        Assert.False(await db.Notifications.AnyAsync(n => n.HouseholdId == home.Id && n.Kind == NotificationKind.SeasonOver));
    }

    [Fact]
    public async Task The_admin_keeps_the_events_and_their_products()
    {
        var bread = await Product("Paska bread", Unit.Piece, 1, 6, Categories.FeastsSchool);
        var school = await Product("School supplies set", Unit.Pack, 1, 4, Categories.FeastsSchool);
        var rows = await Run(Admin, async work =>
        {
            await CatalogueFlow.SaveSeason(work, null, new SeasonInput("Easter feast", SeasonRule.Easter, "-21", "-1", [bread.Id]));
            await CatalogueFlow.SaveSeason(work, null, new SeasonInput("Back to school", SeasonRule.Fixed, "08-15", "09-15", [school.Id]));
            return 0;
        });
        var seasons = await Look(null, AdminViews.Seasons);
        var easter = seasons.Single(s => s.Name == "Easter feast");
        Assert.Equal((new DateOnly(2026, 3, 22), new DateOnly(2026, 4, 11)), (easter.ThisYear.From, easter.ThisYear.To)); // Easter 2026 is 12 Apr
        Assert.Equal(("-21", "-1"), (easter.From, easter.To));
        Assert.Equal([bread.Id], easter.ProductIds);
        Assert.False(easter.Open);
        // Closed and past this year: the next dates, not a past "this year" (5.1 tester's findings, web 8). Orthodox Easter 2027 is 2 May.
        Assert.Equal(new SeasonDays(new DateOnly(2027, 4, 11), new DateOnly(2027, 5, 1)), easter.Next);
        Assert.Equal(("08-15", "09-15"), (seasons.Single(s => s.Name == "Back to school").From, seasons.Single(s => s.Name == "Back to school").To));

        // A waiting wish is counted; moving the product to another event takes it out of the first
        var home = await Household();
        await Wish(home, bread, 1);
        Assert.Equal(1, (await Look(null, AdminViews.Seasons)).Single(s => s.Name == "Easter feast").WaitingWishes);
        await Run(Admin, work => CatalogueFlow.SaveSeason(work, seasons.Single(s => s.Name == "Back to school").Id,
            new SeasonInput("Back to school", SeasonRule.Fixed, "08-15", "09-15", [school.Id, bread.Id])));
        seasons = await Look(null, AdminViews.Seasons);
        Assert.Empty(seasons.Single(s => s.Name == "Easter feast").ProductIds);
        Assert.Equal([bread.Id, school.Id], seasons.Single(s => s.Name == "Back to school").ProductIds.Order());

        // Refused: a wrong date, an Easter range backwards, a name taken, an unknown product
        var invalid = await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.SaveSeason(work, null, new SeasonInput("Winter", SeasonRule.Fixed, "13-01", "02-30", [])));
        Assert.True(invalid.Errors!.ContainsKey("from") && invalid.Errors.ContainsKey("to"));
        invalid = await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.SaveSeason(work, null, new SeasonInput("Lent", SeasonRule.Easter, "-5", "-10", [])));
        Assert.True(invalid.Errors!.ContainsKey("to"));
        invalid = await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.SaveSeason(work, null, new SeasonInput("easter FEAST", SeasonRule.Easter, "-3", "0", [])));
        Assert.True(invalid.Errors!.ContainsKey("name"));
        invalid = await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.SaveSeason(work, null, new SeasonInput("Harvest", SeasonRule.Fixed, "09-01", "10-31", [999999])));
        Assert.True(invalid.Errors!.ContainsKey("productIds"));

        // A product saved with a season that does not exist is refused; with one it keeps it
        var input = new ProductInput("Walnuts", "nuts", Categories.FeastsSchool, Unit.Kg, 1, 10, "Shelled", true, 999999);
        invalid = await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.SaveProduct(work, null, input));
        Assert.True(invalid.Errors!.ContainsKey("seasonId"));
        var walnuts = await Run(Admin, work => CatalogueFlow.SaveProduct(work, null, input with { SeasonId = easter.Id }));
        Assert.Equal(easter.Id, (await Look(null, v => AdminViews.Products(v, walnuts.Id))).Single().SeasonId);
    }
}
