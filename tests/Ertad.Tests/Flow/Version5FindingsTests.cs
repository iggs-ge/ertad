using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Version 5 review findings, backend: categories as data, the v5 rules, a business's most, the session's categories.</summary>
public class Version5FindingsTests(TestDatabase database) : FlowTest(database)
{
    [Fact]
    public async Task A_new_category_comes_through_add_with_a_checked_key_name_kind_and_drawing()
    {
        var garden = new CategoryInput(6, 500, null, "Garden and tools", CategoryKind.Goods, "letter", false);
        var row = await Run(Admin, work => CatalogueFlow.AddCategory(work, garden));
        Assert.Equal("gardenAndTools", row.Key);
        var again = await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.AddCategory(work, garden));
        Assert.Equal("name", again.Errors!.Keys.Single());
        var bad = await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.AddCategory(work, garden with { Key = "1-bad", Name = "Bad", Drawing = "nope", Kind = null }));
        Assert.Equal(["drawing", "key", "kind"], bad.Errors!.Keys.Order());
        await Run(Admin, work => CatalogueFlow.SaveCategory(work, "gardenAndTools", 7, name: "Garden"));
        var rows = await Look(null, AdminViews.Categories);
        Assert.Equal(("Garden", 7m, 0.15m, 0), rows.Where(r => r.Key == "gardenAndTools").Select(r => (r.Name, r.CommissionPercent, r.MinCommission, r.Products)).Single());
        Assert.Equal("gardenAndTools", (await Look(null, HouseholdViews.Session)).Categories[^1].Key); // after the seeded ones
    }

    [Fact]
    public async Task A_category_is_changed_only_when_it_exists_and_keys_from_outside_must_be_in_the_table()
    {
        await Refused(ErrorCode.NotFound, Admin, work => CatalogueFlow.SaveCategory(work, "noSuchKey", 5));
        await using (var db = Db())
            Assert.False(await db.Categories.AnyAsync(c => c.Key == "noSuchKey"));

        var product = new ProductInput("Lentils", "", "fodBasics", Unit.Kg, 1, 10, "Dry", true);
        var typo = await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.SaveProduct(work, null, product));
        Assert.Equal("category", typo.Errors!.Keys.Single());

        var signUp = await Assert.ThrowsAsync<DomainException>(() => Supplier("Typo Farm", categories: [Categories.FreshProduce, new string('x', 500)]));
        Assert.Contains("categories", signUp.Errors!.Keys);

        var home = await Household();
        var saveOn = await Refused(ErrorCode.Invalid, home.Actor, async work =>
        {
            var known = await work.CategoryKeys();
            Validation.Run(v => v.Categories(["baby", "made up"], known, "categories"));
        });
        Assert.Equal("categories", saveOn.Errors!.Keys.Single());
    }

    [Fact]
    public async Task Settings_refuse_v5_rules_out_of_range_under_their_own_key()
    {
        async Task<string> Refuse(Rules rules) =>
            (await Refused(ErrorCode.Invalid, Admin, work => CatalogueFlow.SaveSettings(work, new SettingsInput(rules, "555 000 000", "help@example.com")))).Errors!.Keys.Single();
        var ok = Rules.Default with { MinGroupValue = 0 };
        Assert.Equal("rules.receiptMinHouseholds", await Refuse(ok with { ReceiptMinHouseholds = 0 }));
        Assert.Equal("rules.earlyPayoutPercent", await Refuse(ok with { EarlyPayoutPercent = 500 }));
        Assert.Equal("rules.feeTakePercent", await Refuse(ok with { FeeTakePercent = -3 }));
        Assert.Equal("rules.publicMinHouseholds", await Refuse(ok with { PublicMinHouseholds = 1 }));
        Assert.Null(Money.ReceiptsMedian([], ok with { ReceiptMinHouseholds = 0 })); // no 500 even if a 0 ever got in
    }

    [Fact]
    public async Task A_business_may_want_what_its_screen_offers_and_a_home_only_the_product_most()
    {
        var product = await Product(most: 100);
        var home = await Household();
        var cafe = await Household("Corner Cafe (made up)");
        await using (var db = Db())
            await db.Households.Where(h => h.Id == cafe.Id).ExecuteUpdateAsync(s => s.SetProperty(h => h.Kind, HouseholdKind.Business).SetProperty(h => h.CompanyName, "Corner Cafe (made up)").SetProperty(h => h.CompanyCode, "900000001"));
        List<ItemInput> items = [new(product.Id, 500, 2m, false, LimitFrom.Typed)];
        await Run(cafe.Actor, async work => await SubscriptionFlow.Create(work, await work.Household(cafe.Id), "Kitchen", null, Rhythm.Weekly, false, items));
        var refused = await Refused(ErrorCode.Invalid, home.Actor, async work => await SubscriptionFlow.Create(work, await work.Household(home.Id), "Kitchen", null, Rhythm.Weekly, false, items));
        Assert.Equal("At most 100 kg for one household.", refused.Errors!["items[0].amount"].Single());

        Assert.Equal(1000m, product.MostFor(HouseholdKind.Business, Rules.Default));
        var parsed = Assert.Single(ListParser.Parse("potatoes 500 kg", [product], p => p.MostFor(HouseholdKind.Business, Rules.Default)));
        Assert.Empty(parsed.Notes);
        Assert.Contains("At most 100 kg for one household.", Assert.Single(ListParser.Parse("potatoes 500 kg", [product])).Notes);
    }

    [Fact]
    public async Task A_long_lead_category_made_by_an_admin_cannot_repeat()
    {
        await Save(new Category { Key = "furniture", Name = "Furniture", Georgian = "ავეჯი", Kind = CategoryKind.Goods, CommissionPercent = 6, LongLead = true, Drawing = "letter" });
        var sofa = await Product("Sofa", Unit.Piece, 1, 1, "furniture");
        var home = await Household();
        var refused = await Refused(ErrorCode.Invalid, home.Actor, async work =>
            await SubscriptionFlow.Create(work, await work.Household(home.Id), "Room", null, Rhythm.Every4Weeks, false, [new(sofa.Id, 1, 500m, false, LimitFrom.Typed)]));
        Assert.Equal("Furniture cannot repeat.", refused.Errors!["items[0].productId"].Single());
    }

    [Fact]
    public async Task The_session_names_every_category_in_seeded_order_with_the_hours_of_the_rules()
    {
        var session = await Look(null, HouseholdViews.Session);
        Assert.Equal(Ertad.Seed.Catalogue.Seeded.Select(c => c.Key), session.Categories.Select(c => c.Key));
        Assert.Equal(("Food basics", CategoryKind.Goods, "grains"), (session.Categories[0].Name, session.Categories[0].Kind, session.Categories[0].Drawing));
        Assert.Equal((48, 2, 3), (session.Terms.HandOnHours, session.Terms.CollectDays, session.Terms.DecideDays));
    }
}

/// <summary>Version 5.2: the demo was not the same twice (DemoResetAndAccessTests.A_second_reset_gives_the_same_demo, one payout 12.24 or 116.31).</summary>
public class SameOrderTests(TestDatabase database) : FlowTest(database)
{
    /// <summary>A subscription's items come from the database in no fixed order (here the row of the first item was written again, so it is read last). Its wishes, the new
    /// groups they open and so the orders must still be made in the order of the items: early payout pays "in order of id" up to its cover (P-22), so another
    /// order of ids pays other orders early.</summary>
    [Fact]
    public async Task A_subscription_makes_its_wishes_in_the_order_of_its_items()
    {
        var home = await Household();
        var eggs = await Product("Eggs", Unit.Pack);
        var milk = await Product("Milk", Unit.L);
        var subscription = await Run(home.Actor, async work => await SubscriptionFlow.Create(work, await work.Household(home.Id), "Weekly", null, Rhythm.Weekly, true,
            [new ItemInput(eggs.Id, 2, null, false, LimitFrom.Typed), new ItemInput(milk.Id, 4, null, false, LimitFrom.Typed)]));
        var rice = await Product("Rice");
        var other = await Run(home.Actor, async work => await SubscriptionFlow.Create(work, await work.Household(home.Id), "Other", null, Rhythm.Every4Weeks, false,
            [new ItemInput(rice.Id, 1, null, false, LimitFrom.Typed)]));
        await using (var db = Db())
        {
            // moved away and back: the row of eggs is written again at the end of the table and of the subscription's index
            foreach (var to in new[] { other.Id, subscription.Id })
                await db.Set<SubscriptionItem>().Where(i => i.ProductId == eggs.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.SubscriptionId, to));
            await db.Wishes.Where(w => w.SubscriptionId == subscription.Id).ExecuteUpdateAsync(s => s.SetProperty(w => w.State, WishState.Ended));
        }
        await Run(home.Actor, async work => await SubscriptionFlow.MakeAgain(work, (await work.FindSubscription(subscription.Id))!));
        await using var check = Db();
        var made = await check.Wishes.Where(w => w.SubscriptionId == subscription.Id && w.State != WishState.Ended).OrderBy(w => w.Id).Select(w => new { w.Day, w.ProductId }).ToListAsync();
        Assert.NotEmpty(made);
        Assert.All(made.GroupBy(w => w.Day), day => Assert.Equal([eggs.Id, milk.Id], day.Select(w => w.ProductId))); // eggs, the first item, first on every day
    }
}
