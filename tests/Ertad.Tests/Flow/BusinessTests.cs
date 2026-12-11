using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md chapter 5 and 8.13, M-14, P-10, Y-9 (c), version 5.1: cafes, small restaurants and offices as business households.</summary>
public class BusinessTests(TestDatabase database) : FlowTest(database)
{
    private int _codes;

    private Task<Home> Business(string name = "Corner Cafe", bool card = true, bool address = true, Way prefers = Way.Door) => Run(Actor.Time, async work =>
    {
        var user = await HouseholdFlow.AddUser(work, $"Owner of {name}", $"owner.{++_codes}@example.com", "x", Role.Member);
        work.Actor = new Actor(ActorKind.Member, user.Id);
        var household = await HouseholdFlow.Create(work, user, new NewHousehold(GreenHill.Id, 1, false, false, HouseholdKind.Business,
            new Company(name, $"40000{_codes:D4}", "about 100 kg a week")));
        (household.Address, household.Phone, household.Prefers) = (address ? "2 Mill Square" : null, address ? "555 100 300" : null, prefers);
        if (card)
            await HouseholdFlow.SaveCard(work, household, await work.Payments.Test.AddMethod(MethodKind.Card, $"household:{household.Id}"));
        await work.Save();
        return new Home(household.Id, user.Id, name);
    });

    private async Task<(Product Product, Seller Seller)> Market()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        return (product, await Supplier("Kartli Fields"));
    }

    private async Task<decimal> Q(Group group) =>
        await Run(Actor.Time, async work => (await BidFlow.Limits(work.Db, await work.Group(group.Id), [], work.Now)).Quantity);

    [Fact]
    public async Task A_business_signs_up_with_its_company_and_a_home_cannot_give_one()
    {
        var cafe = await Business();
        await using (var db = Db())
        {
            var row = await db.Households.SingleAsync(h => h.Id == cafe.Id);
            Assert.Equal((HouseholdKind.Business, "Corner Cafe", "Corner Cafe", 1), (row.Kind, row.Name, row.CompanyName, row.People));
        }
        var page = await Look(cafe.UserId, HouseholdViews.Page);
        Assert.Equal((HouseholdKind.Business, "Corner Cafe"), (page.Kind, page.Company!.Name));

        var refused = await Refused(ErrorCode.Invalid, Actor.Time, async work =>
        {
            var user = await HouseholdFlow.AddUser(work, "Wrong code", "wrong.code@example.com", "x", Role.Member);
            await HouseholdFlow.Create(work, user, new NewHousehold(GreenHill.Id, 1, false, false, HouseholdKind.Business, new Company("Bad Cafe", "12345", "a lot")), "household.");
        });
        Assert.Contains("household.company.code", refused.Errors!.Keys);
        await Refused(ErrorCode.Invalid, Actor.Time, async work =>
        {
            var user = await HouseholdFlow.AddUser(work, "A home", "a.home@example.com", "x", Role.Member);
            await HouseholdFlow.Create(work, user, new NewHousehold(GreenHill.Id, 2, false, false, HouseholdKind.Home, new Company("Home Ltd", "400000099", "x")));
        });
        await Refused(ErrorCode.CompanyCodeInUse, Actor.Time, async work =>
        {
            var user = await HouseholdFlow.AddUser(work, "Copy", "copy@example.com", "x", Role.Member);
            var code = await work.Db.Households.Where(h => h.Id == cafe.Id).Select(h => h.CompanyCode).SingleAsync();
            await HouseholdFlow.Create(work, user, new NewHousehold(GreenHill.Id, 1, false, false, HouseholdKind.Business, new Company("Copy Cafe", code!, "x")));
        });
        // The kind stays: a home cannot become a business by giving a company later.
        var home = await Household("Nino");
        await Refused(ErrorCode.Invalid, home.Actor, async work =>
            await HouseholdFlow.Change(work, await work.Household(home.Id), new HouseholdInput("Nino", 2, false, false, null, "555 100 200", Way.Pickup, new Company("X", "400000098", "x"))));
    }

    [Fact]
    public async Task A_business_may_want_ten_times_the_most_and_its_join_form_says_what_binding_means()
    {
        var (product, _) = await Market();
        var cafe = await Business();
        var wish = await Wish(cafe, product, 1000, 1.80m, auto: true); // most 100 × businessMostTimes 10
        Assert.Equal(1000m, wish.Amount);
        var other = await Business("Office Lunch");
        var group = await GroupOf(product);
        await Refused(ErrorCode.Invalid, other.Actor, async work =>
            await WishFlow.Join(work, await work.Household(other.Id), await work.Group(group.Id), 1001, 1.80m, true, false));
        var keti = await Household("Keti");
        await Refused(ErrorCode.Invalid, keti.Actor, async work =>
            await WishFlow.Join(work, await work.Household(keti.Id), await work.Group(group.Id), 101, 1.80m, true, false));
        var page = await Look(other.UserId, v => GroupViews.Page(v, group.Code));
        Assert.StartsWith("Your 1 kg counts for the price when you buy automatically. When bidding ends and your card holds it, you cannot lower it or say no.", page.JoinText);
        Assert.Equal(1000m, page.Product.Most);
        Assert.Null((await Look(keti.UserId, v => GroupViews.Page(v, group.Code))).JoinText);
    }

    [Fact]
    public async Task Only_a_sure_business_amount_counts_for_the_price_Y9c()
    {
        var (product, seller) = await Market();
        var home = await Household();
        await Wish(home, product, 10, 2.00m, auto: true);
        var asking = await Business("Asks Cafe");
        await Wish(asking, product, 100, 1.80m); // no automatic yes
        var low = await Business("Low Cafe");
        await Wish(low, product, 100, 1.50m, auto: true); // below the ceiling of 1.71
        var noCard = await Business("No Card Cafe", card: false);
        await Wish(noCard, product, 100, 1.80m, auto: true);
        var sure = await Business("Sure Cafe");
        await Wish(sure, product, 100, 1.80m, auto: true);

        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        Assert.Equal(GroupState.Auction, group.State);
        Assert.Equal(1.71m, group.Ceiling); // the businesses count like one typical household in the middle price (P-3): their 100 kg do not lift it
        Assert.Equal(110m, await Q(group));
        var row = Assert.Single((await Look(seller.UserId, SupplierViews.AuctionsPage)).Live);
        Assert.Equal((110m, 110m, 300m), (row.Quantity, row.Sure, row.Maybe));
    }

    [Fact]
    public async Task A_counted_business_yes_is_bound_no_no_and_no_lower_P10()
    {
        var (product, seller) = await Market();
        var cafe = await Business();
        var wish = await Wish(cafe, product, 100, 1.80m, auto: true);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(20, 21));

        var now = await Now(wish);
        Assert.Equal((WishState.Yes, true, true), (now.State, now.CountedAtEnd, now.Bound));
        var shown = await Look(cafe.UserId, v => WishViews.One(v, wish.Id));
        Assert.False(shown.Can.SayNo);
        Assert.False(shown.Can.Lower);
        Assert.True(shown.Bound);
        Assert.StartsWith("Bound: your 100 kg counted for the price. 150.00 ₾ is held and taken on Mon 21 Dec, 20:0", shown.Status.Text);
        var no = await Assert.ThrowsAsync<DomainException>(() => SayNo(cafe, wish));
        Assert.Equal(ErrorCode.NotPossibleNow, no.Code);
        Assert.StartsWith("Bound: your 100 kg counted for the price.", no.Message);
        Assert.Equal(ErrorCode.NotPossibleNow, (await Assert.ThrowsAsync<DomainException>(() => Lower(cafe, wish, 50))).Code);

        await GoTo(At(21, 21));
        Assert.Equal(OrderState.Ordered, (await OrderOf(wish)).State);
    }

    [Fact]
    public async Task A_counted_business_not_bought_by_its_own_cause_is_maybe_for_90_days_but_not_by_the_winners_way()
    {
        var (product, seller) = await Market();
        var noAddress = await Business("No Address Cafe", address: false);
        var own = await Wish(noAddress, product, 50, 1.80m, auto: true);
        var pickupOnly = await Business("Pickup Cafe", prefers: Way.Pickup);
        var winners = await Wish(pickupOnly, product, 50, 1.80m, auto: true);
        await GoTo(At(18, 21));
        var doorOnly = Terms(seller, 1.50m, pickup: false);
        await Bid(seller, await GroupOf(product), doorOnly);
        await GoTo(At(20, 21));

        var a = await Now(own);
        Assert.Equal((WishState.Asked, true, false), (a.State, a.CountedAtEnd, a.Bound));
        var b = await Now(winners);
        Assert.Equal((WishState.Asked, true, false), (b.State, b.CountedAtEnd, b.Bound));
        Assert.StartsWith("Only door delivery", b.AskedReason);
        await using (var db = Db())
        {
            var maybe = await db.Households.Where(h => h.Id == noAddress.Id).Select(h => h.MaybeUntil).SingleAsync();
            Assert.Equal((await Now(await GroupOf(product))).EndsAt!.Value.AddDays(BusinessFlow.MaybeDays), maybe); // set at E
            Assert.Null(await db.Households.Where(h => h.Id == pickupOnly.Id).Select(h => h.MaybeUntil).SingleAsync());
        }
        // An asked row is not bound: it may say no.
        await SayNo(pickupOnly, winners);
        Assert.Equal(WishState.No, (await Now(winners)).State);

        // The next group: the cafe without address counts as "maybe", the other one counts.
        var next = await Product("Onions");
        await ShopPrice(next, 1.80m);
        await Wish(noAddress, next, 50, 1.80m, auto: true);
        await Wish(pickupOnly, next, 40, 1.80m, auto: true);
        var group = await GroupOf(next, D.AddDays(7));
        Assert.Equal(40m, await Run(Actor.Time, work => work.Quantity(work.Group(group.Id).Result)));
        Assert.StartsWith("Until ", (await Look(noAddress.UserId, v => GroupViews.Page(v, group.Code))).JoinText);
    }

    [Fact]
    public async Task The_supplier_reads_whom_to_invoice_and_both_sides_have_a_statement()
    {
        var (product, seller) = await Market();
        var cafe = await Business();
        var wish = await Wish(cafe, product, 100, 1.80m, auto: true);
        var home = await Household();
        var homeWish = await Wish(home, product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.50m);
        await GoTo(At(21, 21));
        await Accept(seller, group);

        var so = await SupplierOrderOf(group);
        var page = await Look(seller.UserId, v => SupplierViews.OrderPage(v, so.Id));
        var row = page.Deliveries.Single(d => d.Amount == 100);
        var code = await Run(Actor.Time, async work => await work.Db.Households.Where(h => h.Id == cafe.Id).Select(h => h.CompanyCode).SingleAsync());
        Assert.Equal($"Issue your invoice to: Corner Cafe, ID {code}", row.InvoiceTo);
        Assert.Equal(new Statement(D, product.Name, 100, Unit.Kg, 1.50m, 150.00m, "Kartli Fields", "Corner Cafe", code!), row.Statement);
        var homeRow = page.Deliveries.Single(d => d.Amount == 10);
        Assert.Null(homeRow.InvoiceTo);
        Assert.Null(homeRow.Statement);

        var order = await OrderOf(wish);
        Assert.Equal(row.Statement, (await Look(cafe.UserId, v => OrderViews.Page(v, order.Id))).Statement);
        Assert.Null((await Look(home.UserId, v => OrderViews.Page(v, OrderOf(homeWish).Result.Id))).Statement);
        await GoTo(Calendar.At(D, new TimeOnly(9, 0)));
        var drops = await Look(seller.UserId, v => SupplierViews.Drops(v, D));
        Assert.Contains(drops.Drops.SelectMany(d => d.Orders), o => o.InvoiceTo == $"Issue your invoice to: Corner Cafe, ID {code}");
        var overview = await Look(Admin.UserId, v => AdminViews.Overview(v, null, null));
        Assert.Equal((2m, 1m, 0m), (overview.Numbers.Single(n => n.Key == NumberKey.HouseholdsWithOrder).Value, overview.Numbers.Single(n => n.Key == NumberKey.Businesses).Value,
            overview.Numbers.Single(n => n.Key == NumberKey.Payers).Value)); // A-1: businesses with orders
    }

    [Fact]
    public async Task A_business_paid_by_a_payer_counts_only_within_its_room_and_ending_the_link_keeps_the_bound_hold()
    {
        var (product, seller) = await Market();
        var cafe = await Business(card: false);
        var payer = await Run(Actor.Time, async work =>
        {
            var user = await PayerFlow.SignUp(work, new PayerSignUp("Dato", "dato.business@example.com", "a long password"), "x");
            var row = await work.Db.Payers.SingleAsync(x => x.UserId == user.Id);
            await PayerFlow.SaveCard(work, row, await work.Payments.Test.AddMethod(MethodKind.Card, $"payer:{row.Id}", foreign: true));
            return (row.Id, user.Id);
        });
        var (path, _) = await Run(cafe.Actor, async work => await PayerFlow.InviteFromHousehold(work, await work.Household(cafe.Id), 300m));
        await Run(new Actor(ActorKind.Payer, payer.Item2), async work =>
            await PayerFlow.Accept(work, await PayerFlow.FindToken(work.Db, path.Split('/')[^1], work.Now), await work.Db.Payers.Include(x => x.User).SingleAsync(x => x.Id == payer.Item1)));
        var wish = await Wish(cafe, product, 100, 1.80m, auto: true);
        var group = await GroupOf(product);
        var join = (await Look(cafe.UserId, v => GroupViews.Page(v, group.Code))).JoinText!;
        Assert.Contains("When bidding ends and Dato's card holds it", join);
        Assert.Contains("If the hold fails, Dato's limit does not cover it,", join);
        Assert.Equal(0m, await Run(Actor.Time, work => work.Quantity(work.Group(group.Id).Result))); // a new payer: 150.00 of room, the 100 kg need 171.00 at the shop limit

        await Run(cafe.Actor, async work => await WishFlow.Change(work, await work.Db.Wishes.Include(w => w.Household).Include(w => w.Product).Include(w => w.Group).SingleAsync(w => w.Id == wish.Id),
            new WishChange(50, 1.80m, true, LimitFrom.Typed, null)));
        Assert.Equal(50m, await Run(Actor.Time, work => work.Quantity(work.Group(group.Id).Result)));
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(20, 21));
        var now = await Now(wish);
        Assert.Equal((WishState.Yes, true), (now.State, now.Bound));
        Assert.Equal((int?)payer.Item1, (await OrderOf(wish)).PayerId);

        await Run(cafe.Actor, async work => await PayerFlow.End(work, (await PayerFlow.Active(work.Db, cafe.Id))!, LinkSide.Household));
        Assert.Equal((WishState.Yes, OrderState.Held), ((await Now(wish)).State, (await OrderOf(wish)).State));
        await GoTo(At(21, 21));
        Assert.NotNull((await OrderOf(wish)).TakenAt);
        var overview = await Look(Admin.UserId, v => AdminViews.Overview(v, null, null));
        Assert.Equal((1m, 1m), (overview.Numbers.Single(n => n.Key == NumberKey.Payers).Value, overview.Numbers.Single(n => n.Key == NumberKey.Businesses).Value)); // A-1
    }

    [Fact]
    public async Task A_business_whose_payer_has_its_automatic_yeses_stopped_is_told_its_amount_does_not_count()
    {
        var sale = await Sold(Way.Door);
        var (product, _) = await Market();
        var cafe = await Business(card: false);
        var payer = await Run(Actor.Time, async work =>
        {
            var user = await PayerFlow.SignUp(work, new PayerSignUp("Dato", "dato.stopped@example.com", "a long password"), "x");
            var row = await work.Db.Payers.SingleAsync(x => x.UserId == user.Id);
            await PayerFlow.SaveCard(work, row, await work.Payments.Test.AddMethod(MethodKind.Card, $"payer:{row.Id}", foreign: true));
            return (row.Id, user.Id);
        });
        var (path, _) = await Run(cafe.Actor, async work => await PayerFlow.InviteFromHousehold(work, await work.Household(cafe.Id), 300m));
        await Run(new Actor(ActorKind.Payer, payer.Item2), async work =>
            await PayerFlow.Accept(work, await PayerFlow.FindToken(work.Db, path.Split('/')[^1], work.Now), await work.Db.Payers.Include(x => x.User).SingleAsync(x => x.Id == payer.Item1)));
        var wish = await Wish(cafe, product, 50, 1.80m, auto: true);
        Group group;
        await using (var db = Db())
            group = await db.Groups.AsNoTracking().SingleAsync(g => g.Id == db.Wishes.Single(w => w.Id == wish.Id).GroupId);
        var orderId = (await OrderOf(sale.Buyers[0].Wish)).Id;
        await using (var db = Db())
        {
            foreach (var _ in Enumerable.Range(0, Rules.Default.PayerDisputesStop))
                db.Add(new CardDispute { OrderId = orderId, SupplierId = sale.Seller.Id, HouseholdId = sale.Buyers[0].Home.Id, ProviderRef = "x", State = DisputeState.ForHousehold,
                    DecidedAt = Clock.Now, PayerId = payer.Item1, CountsPayer = true });
            await db.SaveChangesAsync();
        }

        var join = (await Look(cafe.UserId, v => GroupViews.Page(v, group.Code))).JoinText!;
        Assert.StartsWith("Your 50 kg counts for the price only once Dato's automatic yeses start again.", join);
        Assert.DoesNotContain("When bidding ends and Dato's card holds it", join);
        Assert.Equal(0m, await Run(Actor.Time, work => work.Quantity(work.Group(group.Id).Result)));
    }

    [Fact]
    public async Task Business_texts_use_its_amount_in_the_group_its_card_and_payer_and_the_auction_page_has_sure_and_maybe()
    {
        var (product, seller) = await Market();
        var cafe = await Business();
        var counted = await Wish(cafe, product, 100, 1.80m, auto: true);
        var noCard = await Business("Phantom Diner", card: false);
        var notCounted = await Wish(noCard, product, 60, 1.80m, auto: true);
        var group = await GroupOf(product);

        // (b) the amount it has in the group; (d) no payer named without a payer.
        var join = (await Look(cafe.UserId, v => GroupViews.Page(v, group.Code))).JoinText!;
        Assert.StartsWith("Your 100 kg counts for the price when you buy automatically.", join);
        Assert.DoesNotContain("payer", join);
        // (c) a counted row is not told it can change after the end.
        var status = (await Look(cafe.UserId, v => WishViews.One(v, counted.Id))).Status.Text;
        Assert.StartsWith("Your 100 kg counts for the price. When the auction ends on ", status);
        Assert.Contains("Once held you cannot lower it or say no", status);
        Assert.DoesNotContain("change it", status);
        // (d) without a card the amount does not count, and nothing is held on a card it does not have.
        Assert.StartsWith("Your 60 kg counts for the price only with a saved test card", (await Look(noCard.UserId, v => GroupViews.Page(v, group.Code))).JoinText);
        var noCardStatus = (await Look(noCard.UserId, v => WishViews.One(v, notCounted.Id))).Status.Text;
        Assert.StartsWith("You are not bound. You have no saved test card", noCardStatus);
        Assert.DoesNotContain("saved test card if", noCardStatus);

        // (a) the auction page has sure and maybe as its row.
        await GoTo(At(18, 21));
        var row = Assert.Single((await Look(seller.UserId, SupplierViews.AuctionsPage)).Live);
        var page = await Look(seller.UserId, v => SupplierViews.AuctionPage(v, row.GroupId));
        Assert.Equal((100m, 60m), (row.Sure, row.Maybe));
        Assert.Equal((row.Sure, row.Maybe), (page.Sure, page.Maybe));

        // /pay: a bound row says it is bound, not only "Yes, because".
        await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(20, 21));
        var item = (await Look(cafe.UserId, v => PayViews.Page(v, null))).Items.Single(i => i.WishId == counted.Id);
        Assert.True(item.Bound);
        Assert.StartsWith("Bound: your 100 kg counted for the price.", item.Status.Text);
    }

    [Fact]
    public async Task Business_Plus_costs_the_business_fee_and_its_cap_follows()
    {
        var cafe = await Business();
        await Run(cafe.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(cafe.Id)));
        await using (var db = Db())
            Assert.Equal(Rules.Default.BusinessPlusFee, (await db.Periods.SingleAsync(p => p.HouseholdId == cafe.Id)).Fee);
        var plus = await Look(cafe.UserId, HouseholdViews.Plus);
        Assert.Equal(10.00m, plus.Fee);
        Assert.Contains("up to 50.00 ₾ per 30 days, for 10.00 ₾ per 30 days.", plus.Text);
    }
}
