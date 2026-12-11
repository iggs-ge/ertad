using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md 15.2, S-10, DECISIONS v5 #8: the demand forecast. Green Hill delivers on Saturdays; the clock starts Sun 13 Dec, so the weeks
/// are those of Sat 19 Dec, Sat 26 Dec (D), Sat 2 Jan and Sat 9 Jan. Every 2 weeks fits 26 Dec and 9 Jan.</summary>
public class ForecastTests(TestDatabase database) : FlowTest(database)
{
    private async Task<Product> Potatoes()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        return product;
    }

    private Task<Subscription> Subscribe(Home home, Product product, decimal amount, bool auto, Rhythm rhythm = Rhythm.Weekly) =>
        Run(home.Actor, async work => await SubscriptionFlow.AddToOwnList(work, await work.Household(home.Id), rhythm,
            [new ItemInput(product.Id, amount, auto ? 2.00m : null, auto, LimitFrom.Typed)]));

    private Task<Forecast> ForecastOf(Seller seller) => Look(seller.UserId, ForecastViews.Page);

    [Fact]
    public async Task Pro_sees_four_weeks_as_ranges_from_the_subscriptions_due()
    {
        var product = await Potatoes();
        var pro = await Supplier("Mountain Root", pro: true);
        var sure = await Household("Sure");
        await Subscribe(sure, product, 10, auto: true);
        await Subscribe(await Household("No Card", card: false), product, 5, auto: true); // automatic without a card: only in high
        await Subscribe(await Household("Asks"), product, 4, auto: false);
        await Subscribe(await Household("Fortnight"), product, 6, auto: true, Rhythm.Every2Weeks);
        var paused = await Household("Paused");
        var later = await Subscribe(paused, product, 3, auto: false);
        await Run(paused.Actor, async work => await SubscriptionFlow.Pause(work, (await work.FindSubscription(later.Id))!, Dec(30)));
        await Run(sure.Actor, async work =>
        {
            var own = await work.Db.Subscriptions.Where(s => s.HouseholdId == sure.Id).Select(s => s.Id).SingleAsync();
            await SubscriptionFlow.Skip(work, (await work.FindSubscription(own))!, Dec(40)); // Sat 9 Jan
        });

        var forecast = await ForecastOf(pro);
        Assert.True(forecast.Pro);
        Assert.Null(forecast.Upsell);
        Assert.Equal(ForecastViews.Note, forecast.Note);
        var row = Assert.Single(forecast.Rows);
        Assert.Equal(("Potatoes", "Green Hill", (string?)null), (row.Product.Name, row.AreaName, row.Place));
        Assert.Equal([Dec(14), Dec(21), Dec(28), Dec(35)], row.Weeks.Select(w => w.Week));
        // The paused 3 kg comes back from the first day whose wishes are made after 30 Dec (9 Jan closes 3 Jan); the skipped 10 kg is not in 9 Jan.
        Assert.Equal([(10m, 19m, 3), (16m, 25m, 4), (10m, 19m, 3), (6m, 18m, 4)], row.Weeks.Select(w => (w.Low!.Value, w.High!.Value, w.Subscriptions)));
        Assert.Equal("10–19 kg, from 3 subscriptions", row.Weeks[0].Text);
    }

    [Fact]
    public async Task Free_sees_next_weeks_high_only_and_few_households_give_no_number()
    {
        var product = await Potatoes();
        var free = await Supplier("Kartli Fields");
        await Subscribe(await Household(), product, 10, auto: true);
        await Subscribe(await Household(), product, 4, auto: false);

        var few = await ForecastOf(await Supplier("Mountain Root", pro: true));
        Assert.All(Assert.Single(few.Rows).Weeks, w => Assert.Equal(((decimal?)null, (decimal?)null, ForecastViews.FewText), (w.Low, w.High, w.Text))); // G-18: 2 households

        await Subscribe(await Household(), product, 2, auto: false);
        var forecast = await ForecastOf(free);
        Assert.False(forecast.Pro);
        Assert.Equal(ForecastViews.Upsell, forecast.Upsell);
        var week = Assert.Single(Assert.Single(forecast.Rows).Weeks);
        Assert.Equal((Dec(14), (decimal?)null, (decimal?)16m, "up to 16 kg for deliveries from Mon 14 Dec"), (week.Week, week.Low, week.High, week.Text));
    }

    [Fact]
    public async Task The_last_rounds_give_the_paid_share_and_the_one_time_quantity()
    {
        var product = await Potatoes();
        var seller = await Supplier("Mountain Root", pro: true);
        var buyers = new List<(Home Home, Wish Wish)>();
        for (var i = 0; i < 3; i++)
        {
            var home = await Household();
            buyers.Add((home, await Wish(home, product, 10, 2.00m, auto: true)));
        }
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.50m);
        await GoTo(At(21, 12));
        await SayNo(buyers[2].Home, buyers[2].Wish);
        await GoTo(At(21, 21));
        Assert.Equal(GroupState.Ordered, (await Now(group)).State); // Q1 30, Q2 20

        // Known only from the round (no subscription, no coming group): every week is the same, so the page's short list shows one range (5.1 findings).
        var pastOnly = Assert.Single((await ForecastOf(seller)).Rows).Weeks;
        Assert.All(pastOnly, w => Assert.Equal((0, false, pastOnly[0].Low, pastOnly[0].High, pastOnly[0].Text), (w.Subscriptions, w.InGroup, w.Low, w.High, w.Text)));

        await Subscribe(await Household("New"), product, 9, auto: true);
        var row = Assert.Single((await ForecastOf(seller)).Rows);
        // low = 9 × 20/30 = 6; high = 9 + the 30 kg one-time average of the one round
        Assert.Equal((6m, 39m, "6–39 kg, from 1 subscription"), (row.Weeks[0].Low!.Value, row.Weeks[0].High!.Value, row.Weeks[0].Text));
    }

    [Fact]
    public async Task A_coming_group_gives_its_wished_quantity_as_the_floor_of_its_week()
    {
        // 5.1 findings, backend 2: the forecast showed 10–19 kg while the coming potatoes group of that week already had 110 kg wished.
        var product = await Potatoes();
        var pro = await Supplier("Mountain Root", pro: true);
        var free = await Supplier("Kartli Fields");
        await Wish(await Household(), product, 30, 2.00m, auto: true);
        await Wish(await Household(), product, 20, 2.00m, auto: true);
        await Wish(await Household(), product, 25, null, auto: false);
        await Wish(await Household(card: false), product, 5, 2.00m, auto: true); // automatic without a card: not sure
        var group = await GroupOf(product);
        Assert.Equal(GroupState.Open, group.State);

        var row = Assert.Single((await ForecastOf(pro)).Rows);
        var week = row.Weeks.Single(w => w.Week <= group.Day && group.Day < w.Week.AddDays(7));
        Assert.Equal((50m, 80m, "50–80 kg: 80 kg already wished in the coming group"), (week.Low!.Value, week.High!.Value, week.Text));
        // 5.1 findings round 3: without a subscription the week still says its demand is in a group, so the page does not file it under past rounds.
        Assert.Equal((0, true), (week.Subscriptions, week.InGroup));
        Assert.All(row.Weeks.Where(w => w != week), w => Assert.Equal((0m, false), (w.High, w.InGroup))); // no group, no subscription, no round in the other weeks
        Assert.Empty((await ForecastOf(free)).Rows); // Free sees next week only; the group delivers the week after

        // A subscription due that week adds what it is not yet wished in the group.
        await Subscribe(await Household("Weekly"), product, 9, auto: true);
        week = Assert.Single((await ForecastOf(pro)).Rows).Weeks.Single(w => w.Week == week.Week);
        bool inGroup;
        await using (var db = Db())
            inGroup = await db.Wishes.AnyAsync(w => w.GroupId == group.Id && w.SubscriptionId != null);
        Assert.Equal(inGroup ? (59m, 89m, "59–89 kg: 89 kg already wished in the coming group") : (59m, 89m, "59–89 kg: 80 kg already wished in the coming group, plus 1 subscription"),
            (week.Low!.Value, week.High!.Value, week.Text));
    }

    [Fact]
    public async Task Other_categories_and_areas_are_left_out_and_no_household_is_named()
    {
        var product = await Potatoes();
        var milk = await Product("Milk", Unit.L, 1, 20, Categories.DairyBreakfast);
        var greenOnly = await Supplier("Kartli Fields", pro: true, areas: [GreenHill]);
        foreach (var name in new[] { "Lela Kapanadze", "Gio Beridze", "Ana Tsereteli" })
        {
            await Subscribe(await Household(name, RiverSide), product, 5, auto: true);
            await Subscribe(await Household(name + " Two"), milk, 2, auto: true);
        }
        Assert.Empty((await ForecastOf(greenOnly)).Rows);
        var both = await Supplier("Mountain Root", pro: true);
        var json = System.Text.Json.JsonSerializer.Serialize(await ForecastOf(both));
        Assert.Contains("River Side", json);
        Assert.DoesNotContain("Lela", json);
        Assert.DoesNotContain("Milk", json);
    }

    [Fact]
    public async Task A_service_has_a_row_per_building()
    {
        var boiler = new Product { Name = "Boiler service", Unit = Unit.Visit, Smallest = 1, Most = 1, Category = Categories.HomeServices, Accept = "One visit", GroupsBy = GroupsBy.Building };
        await Save(boiler);
        await ShopPrice(boiler, 75.00m);
        var seller = await Supplier("Warm Home Service", pro: true, categories: [Categories.HomeServices], door: false, point: false, areas: [GreenHill]);
        foreach (var (flat, number) in new[] { ("1", "14"), ("2", "14"), ("3", "14"), ("1", "20") })
        {
            var home = await Household();
            await Run(home.Actor, async work =>
            {
                await HouseholdFlow.SetAddress(work, await work.Household(home.Id), new AddressInput("Vine Street", number, flat));
                await work.Save();
            });
            await Subscribe(home, boiler, 1, auto: false, Rhythm.Every4Weeks);
        }

        var rows = (await ForecastOf(seller)).Rows;
        Assert.Equal(["14 Vine Street", "20 Vine Street"], rows.Select(r => r.Place));
        Assert.Equal("0–3 visits, from 3 subscriptions", rows[0].Weeks.Single(w => w.High > 0).Text);
        Assert.Equal(ForecastViews.FewText, rows[1].Weeks.Single(w => w.Text != "Nothing due").Text);
    }
}
