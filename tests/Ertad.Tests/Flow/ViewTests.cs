using Ertad.Contract;
using Ertad.Data;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>What households and suppliers read after the auction: My list, Home, notifications, the supplier's orders, money and auctions.</summary>
public class ViewTests(TestDatabase database) : FlowTest(database)
{
    [Fact]
    public async Task My_list_says_collect_by_for_an_order_ready_for_pickup()
    {
        var sale = await Sold(Way.Pickup);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(26, 10));
        await OnOrder(sale.Seller.Actor, wish, OrderFlow.Ready);
        var lists = await Look(home.UserId, WishViews.Lists);
        var listed = lists.Active.Single(w => w.Id == wish.Id);
        Assert.Equal(Tone.Warn, listed.Status.Tone);
        Assert.StartsWith("Ready for pickup. Collect by", listed.Status.Text);
    }

    [Fact]
    public async Task Delivered_orders_wait_for_their_payout_apart_and_money_shows_them_in_any_month()
    {
        var sale = await Sold(Way.Door, amounts: [10, 6]);
        await GoTo(At(26, 18));
        foreach (var (_, wish) in sale.Buyers)
            await Handover(sale.Seller, wish);
        var lists = await Look(sale.Seller.UserId, SupplierViews.OrderLists);
        Assert.Empty(lists.Active);
        var row = Assert.Single(lists.WaitingForPayout);
        Assert.StartsWith("All delivered. A payout of ", row.Status.Text);
        Assert.Contains("if no problem is reported", row.Status.Text);

        var january = await Look(sale.Seller.UserId, v => SupplierViews.Money(v, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31)));
        Assert.Empty(january.Orders);
        Assert.Equal(2, january.Coming.Count);
        Assert.All(january.Coming, c => Assert.True(c is { State: MoneyRowState.Waiting, Until: not null, Payout: > 0, Commission: not null }, c.ToString()));
        Assert.Equal(row.Payout, january.Coming.Sum(c => c.Payout));
        Assert.Equal(row.Payout, january.Totals.Waiting);
        Assert.True((await Look(sale.Seller.UserId, v => SupplierViews.OrderPage(v, row.Id))).WaitingForPayout);

        var auction = await Look(sale.Seller.UserId, v => SupplierViews.AuctionPage(v, sale.Group.Id));
        Assert.Equal(0, auction.AutomaticAtLowest);
        Assert.Equal(16, auction.Quantity);
        Assert.StartsWith("You won at 1.50 ₾ per kg, for 16 kg at the end. 16 kg was ordered.", auction.Result);

        await GoTo(At(29, 12));
        lists = await Look(sale.Seller.UserId, SupplierViews.OrderLists);
        Assert.Empty(lists.WaitingForPayout);
        Assert.Single(lists.Past);
        Assert.False((await Look(sale.Seller.UserId, v => SupplierViews.OrderPage(v, row.Id))).WaitingForPayout);
        var paidOut = await Look(sale.Seller.UserId, v => SupplierViews.Money(v, null, null));
        Assert.Empty(paidOut.Coming);
        Assert.Equal(0, paidOut.Totals.Waiting);
        Assert.EndsWith("Delivered.", (await Look(sale.Seller.UserId, v => SupplierViews.AuctionPage(v, sale.Group.Id))).Result);
    }

    [Fact]
    public async Task Before_the_opening_the_automatic_quantity_counts_at_the_ceiling_it_would_have()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Early Farm");
        var high = await Household();
        await Wish(high, product, 10, 2.00m, auto: true);
        var low = await Household();
        await Wish(low, product, 10, 1.50m, auto: true); // below the ceiling of 1.80: not automatic there
        var page = await Look(seller.UserId, SupplierViews.AuctionsPage);
        var row = page.Coming.Single(r => r.Product.Id == product.Id);
        Assert.Null(row.Ceiling);
        Assert.Equal(10, row.AutomaticAtLowest);
        await GoTo(At(18, 21));
        row = (await Look(seller.UserId, SupplierViews.AuctionsPage)).Live.Single(r => r.Product.Id == product.Id);
        Assert.Equal((1.80m, 10m), (row.Ceiling, row.AutomaticAtLowest));
    }

    [Fact]
    public async Task Home_counts_no_plus_fee_as_a_loss_and_savings_keep_it_as_its_own_row()
    {
        var home = await Household();
        await Run(home.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(home.Id)));
        var page = await Look(home.UserId, HouseholdViews.Home);
        Assert.Equal(0, page.SavedThisMonth);
        var savings = await Look(home.UserId, Savings.Page);
        Assert.Equal(0, savings.ThisMonth);
        Assert.All(savings.Months, m => Assert.Equal(0, m.Saved)); // no bar below zero for the fee
        var month = Assert.Single(savings.Months, m => m.PlusFees != 0);
        Assert.True(month.PlusFees < 0 && month.PlusFees == savings.PlusFees && savings.Total == savings.PlusFees, $"{month}, total {savings.Total}");
    }

    [Fact]
    public async Task Notifications_that_come_together_name_each_product()
    {
        var seller = await Supplier("Together Farm");
        var home = await Household();
        var other = await Household();
        var products = new[] { await Product("Milk", Unit.L), await Product("Eggs", Unit.Pack) };
        foreach (var product in products)
        {
            await ShopPrice(product, 1.80m);
            await Wish(home, product, 2, 2.00m, auto: true);
            await Wish(other, product, 2);
        }
        await GoTo(At(18, 21));
        foreach (var product in products)
            await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(21, 21));
        foreach (var product in products)
            await Accept(seller, await GroupOf(product));
        await GoTo(At(25, 10));
        await using var db = Db();
        var notices = await db.Notifications.AsNoTracking().Where(n => n.HouseholdId == home.Id).ToListAsync();
        var tomorrow = Assert.Single(notices, n => n.Kind == NotificationKind.Tomorrow);
        Assert.Equal("2 deliveries tomorrow", tomorrow.Title);
        Assert.Equal(["Eggs", "Milk"], tomorrow.Lines.Select(l => l.Split(',')[0]).Order());
        Assert.All(tomorrow.Lines, l => Assert.Contains("Your code", l));
        Assert.Equal("2 products ordered", Assert.Single(notices, n => n.Kind == NotificationKind.Ordered).Title);
        var yeses = Assert.Single(notices, n => n.Kind == NotificationKind.YesForYou);
        Assert.Equal("2 automatic yeses", yeses.Title);
        Assert.Equal(["Eggs: yes", "Milk: yes"], yeses.Lines.Select(l => l.Split(',')[0]).Order());
        var asked = await db.Notifications.AsNoTracking().Where(n => n.HouseholdId == other.Id && n.Kind == NotificationKind.PayNeeded).ToListAsync();
        Assert.Equal("2 prices to pay", Assert.Single(asked).Title);
        Assert.Equal(["Eggs", "Milk"], asked[0].Lines.Select(l => l.Split(':')[0]).Order());
    }

    [Fact]
    public async Task One_notification_alone_keeps_the_product_name_as_written()
    {
        var seller = await Supplier("Title Farm");
        var home = await Household();
        var product = await Product("Television, 55 inch", Unit.Piece);
        await ShopPrice(product, 1.80m);
        await Wish(home, product, 1, 2.00m, auto: true);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(21, 21));
        await using var db = Db();
        var yes = await db.Notifications.AsNoTracking().SingleAsync(n => n.HouseholdId == home.Id && n.Kind == NotificationKind.YesForYou);
        Assert.Equal("Television, 55 inch: 1.50 ₾ held", yes.Title);
    }

    [Fact]
    public async Task A_payout_that_a_problem_holds_back_is_never_promised_by_the_report_time()
    {
        var sale = await Sold(Way.Door, amounts: [10, 6]);
        await GoTo(At(26, 18));
        foreach (var (_, w) in sale.Buyers)
            await Handover(sale.Seller, w);
        var (home, wish) = sale.Buyers[0];
        await GoTo(At(27, 10));
        var problem = await Report(home, wish, ProblemKind.Missing, 1);

        var row = Assert.Single((await Look(sale.Seller.UserId, SupplierViews.OrderLists)).WaitingForPayout);
        Assert.Equal(Tone.Warn, row.Status.Tone);
        Assert.Contains("is held while a problem is open", row.Status.Text);
        Assert.Contains("Answer it by", row.Status.Text);
        var money = await Look(sale.Seller.UserId, v => SupplierViews.Money(v, null, null));
        var held = Assert.Single(money.Coming, c => c.State == MoneyRowState.Held);
        Assert.Equal(problem.AnswerUntil, held.Until);
        Assert.Matches("^Held: .+ reported a problem. Answer it by .+ under Problems, or it is accepted. A refund lowers the payout.$", held.Held);
        Assert.Single(money.Coming, c => c is { State: MoneyRowState.Waiting, Held: null });

        await OnProblem(sale.Seller.Actor, problem, (work, p) => ProblemFlow.Dispute(work, p, "All was there."));
        await GoTo(At(29, 12)); // the report time ended: the other order is paid, this one waits for Ertad
        var page = await Look(sale.Seller.UserId, v => SupplierViews.OrderPage(v, row.Id));
        Assert.DoesNotContain("comes by", page.Status.Text);
        Assert.DoesNotContain("if no problem is reported", page.Status.Text);
        Assert.Contains("Ertad decides by", page.Status.Text);
        Assert.Contains("Ertad decides by", page.Deliveries.Single(d => d.State == OrderState.Confirmed).Status.Text);
        money = await Look(sale.Seller.UserId, v => SupplierViews.Money(v, null, null));
        held = Assert.Single(money.Coming);
        Assert.Equal(MoneyRowState.Held, held.State);
        Assert.True(held.Until > Clock.Now);
        Assert.Contains("Ertad decides by", held.Held);
        var steps = Assert.Single((await Look(home.UserId, v => OrderViews.Page(v, problem.OrderId))).Problems).Steps;
        Assert.Contains(steps, s => s.StartsWith("The supplier disputes it: \"All was there.\" Ertad decides by")); // one full stop, the supplier's

        // Paid out in these days, though the money was taken before them.
        var late = await Look(sale.Seller.UserId, v => SupplierViews.Money(v, Dec(28), Dec(31)));
        Assert.Empty(late.Orders);
        var paid = Assert.Single(late.PaidOut);
        Assert.Equal(MoneyRowState.Paid, paid.State);
        Assert.Equal(paid.Payout, late.PaidOutTotal);
    }

    [Fact]
    public async Task A_supplier_that_connects_its_payout_account_after_the_opening_can_bid()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        await Supplier("Paid Farm");
        var late = await Supplier("Late Farm");
        await using (var db = Db())
            await db.Suppliers.Where(s => s.Id == late.Id).ExecuteUpdateAsync(u => u.SetProperty(s => s.PayoutRef, (string?)null));
        var home = await Household();
        await Wish(home, product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        Assert.Contains(late.Id, group.Eligible);
        var live = Assert.Single((await Look(late.UserId, SupplierViews.AuctionsPage)).Live, r => r.GroupId == group.Id);
        Assert.Equal("Connect a payout account first (Money).", (await Look(late.UserId, v => SupplierViews.AuctionPage(v, live.GroupId))).CannotBid);
        await Refused(ErrorCode.NoPayoutAccount, late.Actor, async work => await BidFlow.Place(work, await work.Group(group.Id), await work.SupplierRow(late.Id), Terms(late, 1.60m)));

        await Run(Actor.Time, async work =>
        {
            SupplierFlow.ConnectPayout(work, await work.SupplierRow(late.Id), "payout:late");
            await work.Save();
        });
        await Bid(late, group, 1.60m);
        Assert.Single(await BidsOf(group), b => b.SupplierId == late.Id);
    }

    [Fact]
    public async Task An_auction_does_not_open_while_no_supplier_of_it_has_a_payout_account()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var only = await Supplier("Unpaid Farm");
        await using (var db = Db())
            await db.Suppliers.Where(s => s.Id == only.Id).ExecuteUpdateAsync(u => u.SetProperty(s => s.PayoutRef, (string?)null));
        await Wish(await Household(), product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        Assert.Equal((GroupState.Open, WaitingFor.NoSupplier), (group.State, group.WaitingFor));
    }

    [Fact]
    public async Task The_pay_terms_name_the_take_time_of_each_item_when_they_differ()
    {
        var seller = await Supplier("Terms Farm");
        var home = await Household();
        var products = new[] { await Product("Milk", Unit.L), await Product("Rice") };
        foreach (var product in products)
        {
            await ShopPrice(product, 1.80m);
            await Wish(home, product, 2, 2.00m, auto: true);
        }
        await GoTo(At(18, 21));
        foreach (var product in products)
            await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(C.AddMinutes(1));
        var rice = await GroupOf(products[1]);
        Assert.Equal(GroupState.Answering, rice.State);
        var later = rice.AnswerUntil!.Value.AddMinutes(2); // as after an auction that was extended
        await using (var db = Db())
            await db.Groups.Where(g => g.Id == rice.Id).ExecuteUpdateAsync(u => u.SetProperty(g => g.AnswerUntil, later));
        var terms = (await Look(home.UserId, v => PayViews.Page(v, null))).Terms[0];
        Assert.Contains($"Milk on {Ertad.Domain.Texts.Time((await GroupOf(products[0])).AnswerUntil!.Value)}; Rice on {Ertad.Domain.Texts.Time(later)}", terms);
    }
    [Fact]
    public async Task The_amount_to_pay_counts_no_item_the_household_said_no_to()
    {
        var seller = await Supplier("No Farm");
        var home = await Household();
        var products = new[] { await Product("Milk", Unit.L), await Product("Rice") };
        var wishes = new List<Wish>();
        foreach (var product in products)
        {
            await ShopPrice(product, 1.80m);
            wishes.Add(await Wish(home, product, 2, 2.00m));
        }
        await GoTo(At(18, 21));
        foreach (var product in products)
            await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(C.AddMinutes(1));
        var before = await Look(home.UserId, v => PayViews.Page(v, null));
        Assert.Equal(before.Items.Sum(i => i.Total), before.ToPayTotal);
        await SayNo(home, wishes[0]);
        var after = await Look(home.UserId, v => PayViews.Page(v, null));
        Assert.Equal(after.Items.Single(i => i.Answer == PayAnswer.Asked).Total, after.ToPayTotal);
        Assert.Contains(after.Items, i => i.Answer == PayAnswer.No && i.CanPay); // it keeps its own Pay button (G-5)
    }
}
