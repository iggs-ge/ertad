using Ertad.Config;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md 6 and 9: payments once, failures, Plus periods and the worker after a pause.</summary>
public class PaymentTests(TestDatabase database) : FlowTest(database)
{
    [Fact]
    public async Task Every_key_is_used_once_although_the_steps_run_twice()
    {
        var sale = await Sold(Way.Door, amounts: [10, 6]);
        await GoTo(At(26, 18));
        foreach (var (_, wish) in sale.Buyers)
            await Handover(sale.Seller, wish, wish == sale.Buyers[0].Wish ? 9 : 6);
        await GoTo(At(28, 19));
        await Tick();
        await Tick();
        foreach (var (_, wish) in sale.Buyers)
            await OnOrder(Actor.Time, wish, OrderFlow.PayOut);
        await using var db = Db();
        var payments = await db.Payments.ToListAsync();
        Assert.Equal(payments.Count, payments.Select(p => p.Key).Distinct().Count());
        Assert.Equal(payments.Count, await db.TestProviderOps.CountAsync());
        Assert.Equal(2, payments.Count(p => p.Kind == PaymentKind.Payout));
        Assert.Equal(1.50m, payments.Single(p => p.Kind == PaymentKind.Refund).Amount);
    }

    [Fact]
    public async Task A_failed_hold_leaves_the_wish_asked()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Kartli Fields");
        var home = await Household();
        var wish = await Wish(home, product, 4, 2.00m, auto: true);
        await Run(home.Actor, async work => await work.Payments.Test.RemoveMethod((await work.Household(home.Id)).CardRef!, work.Now));
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(20, 20));
        var now = await Now(wish);
        Assert.Equal(WishState.Asked, now.State);
        Assert.NotNull(now.AskedReason);
        // A new card on the hosted page holds it.
        Assert.All(await Pay(home, (wish, 4, Way.Door)), Assert.Null);
        Assert.Equal((WishState.Yes, OrderState.Held), ((await Now(wish)).State, (await OrderOf(wish)).State));
    }

    [Fact]
    public async Task A_failed_payout_waits_for_a_retry_that_pays_once()
    {
        var sale = await Sold(Way.Door);
        var wish = sale.Buyers[0].Wish;
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        await Run(sale.Seller.Actor, async work => await work.Payments.Test.RemoveMethod((await work.SupplierRow(sale.Seller.Id)).PayoutRef!, work.Now));
        await GoTo(At(28, 18, 5));
        Assert.Equal(OrderState.Confirmed, (await OrderOf(wish)).State);
        int failed;
        await using (var db = Db())
        {
            var payout = await db.Payments.SingleAsync(p => p.Kind == PaymentKind.Payout);
            Assert.Equal(PaymentState.Failed, payout.State);
            failed = payout.Id;
            Assert.Equal(failed, (await Ertad.Payments.Payments.Open(db).SingleAsync()).Id);
        }
        await Run(sale.Seller.Actor, async work =>
            SupplierFlow.ConnectPayout(work, await work.SupplierRow(sale.Seller.Id), await work.Payments.Test.AddMethod(MethodKind.PayoutAccount, "supplier")));
        await Run(Admin, work => OrderFlow.RetryPayment(work, failed));
        await Assert.ThrowsAsync<DomainException>(() => Run(Admin, work => OrderFlow.RetryPayment(work, failed)));
        await Tick();
        Assert.Equal(OrderState.PaidOut, (await OrderOf(wish)).State);
        await using (var db = Db())
            Assert.Equal(14.25m, await db.Payments.Where(p => p.Kind == PaymentKind.Payout && p.State == PaymentState.Succeeded).SumAsync(p => p.Amount));
    }

    [Fact]
    public async Task The_test_provider_stores_no_card_number_and_payments_have_no_http_client()
    {
        string[] words = ["number", "pan", "cvv", "cvc", "expiry"];
        foreach (var type in typeof(TestProviderMethod).Assembly.GetTypes().Where(t => t.Namespace == "Ertad.Data"))
            Assert.DoesNotContain(type.GetProperties(), p => words.Any(w => p.Name.Equals(w, StringComparison.OrdinalIgnoreCase) || p.Name.EndsWith("CardNumber")));
        foreach (var file in Directory.GetFiles(Path.Combine(ProjectPaths.Root, "src", "Ertad.Api", "Payments")))
            Assert.DoesNotContain("HttpClient", File.ReadAllText(file));
    }

    [Fact]
    public async Task Plus_needs_a_card_a_failed_charge_ends_it_and_its_return_is_still_paid()
    {
        var without = await Household(card: false);
        Assert.Equal(ErrorCode.NoSavedCard, (await Assert.ThrowsAsync<DomainException>(() => Run(without.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(without.Id))))).Code);

        var sale = await Sold(Way.Door);
        var (home, wish) = sale.Buyers[0];
        await Run(home.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(home.Id))); // after the money was taken: no return
        await GoTo(At(26, 18));
        await Handover(sale.Seller, wish);
        await GoTo(At(28, 18, 1));
        Assert.Equal(0m, (await OrderOf(wish)).PlusReturn);

        await Run(home.Actor, async work => await work.Payments.Test.RemoveMethod((await work.Household(home.Id)).CardRef!, work.Now));
        await GoTo(At(21, 21).AddDays(30).AddMinutes(1));
        await using var db = Db();
        Assert.False(await PeriodFlow.HasPlus(db, home.Id, Clock.Now));
        Assert.Equal(PeriodState.Failed, (await db.Periods.Where(p => p.HouseholdId == home.Id).OrderByDescending(p => p.Id).FirstAsync()).State);
    }

    [Fact]
    public async Task A_member_with_plus_when_the_money_was_taken_gets_the_return_after_plus_ended()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Kartli Fields");
        var home = await Household();
        await Run(home.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(home.Id)));
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.50m);
        await GoTo(At(21, 21));
        await Accept(seller, group);
        Assert.True((await OrderOf(wish)).Plus);
        await Run(home.Actor, async work => await PeriodFlow.CancelPlus(work, await work.Household(home.Id)));
        await GoTo(At(26, 18));
        await Handover(seller, wish);
        await GoTo(At(13, 10).AddDays(30).AddMinutes(1)); // Plus ended
        await GoTo(At(28, 18, 1));
        Assert.Equal((0.75m, 0.37m), ((await OrderOf(wish)).Commission, (await OrderOf(wish)).PlusReturn));
    }

    [Fact]
    public async Task After_a_pause_of_the_app_households_get_the_full_answer_time()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Kartli Fields");
        var home = await Household();
        await Wish(home, product, 4);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.50m);
        Clock.Now = At(21, 22); // E was Sunday 20:00
        await Tick();
        group = await Now(group);
        Assert.Equal((GroupState.Answering, At(22, 22)), (group.State, group.AnswerUntil));
    }

    [Fact]
    public async Task A_pause_that_makes_the_delivery_day_too_late_stops_the_group()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Kartli Fields");
        var home = await Household();
        var wish = await Wish(home, product, 4, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.50m);
        Clock.Now = At(23, 20);
        await Tick();
        Assert.Equal((GroupState.Stopped, StopReason.TooLate), ((await Now(group)).State, (await Now(group)).StopReason));
        Assert.Empty(await Run(Actor.Time, async work => await work.Db.Orders.Where(o => o.State == OrderState.Held).ToListAsync()));
        Assert.NotEqual(WishState.Yes, (await Now(wish)).State);
    }
}
