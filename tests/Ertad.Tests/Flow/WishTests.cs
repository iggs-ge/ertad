using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md 8.1: the rows of the wishes at and after the end of the auction, and the sentences a household reads about them.</summary>
public class WishTests(TestDatabase database) : FlowTest(database)
{
    private async Task<Ertad.Contract.Wish> Listed(Home home, Wish wish) =>
        (await Look(home.UserId, WishViews.Lists)) is var lists ? lists.NeedAnswer.Concat(lists.Active).Concat(lists.Ended).Single(w => w.Id == wish.Id) : null!;

    [Fact]
    public async Task Every_asked_reason_of_product_7_1()
    {
        var product = await Product();
        var pickupOnly = await Product("Onions");
        await ShopPrice(product, 1.80m);
        await ShopPrice(pickupOnly, 1.80m);
        var seller = await Supplier("Reason Farm");
        var high = await Household();
        var noAddress = await Household();
        var noCard = await Household(card: false);
        var early = await Household();
        var door = await Household(prefers: Way.Door);
        var wishes = new[]
        {
            (high, await Wish(high, product, 2, 1.40m, auto: true), "0.10 ₾ above your highest price"),
            (noAddress, await Wish(noAddress, product, 2, 2.00m, auto: true), "Add your address and phone for door delivery, or choose pickup"), // both ways offered: nothing chosen in advance
            (noCard, await Wish(noCard, product, 2, 2.00m, auto: true), "No saved test card"),
            (early, await Wish(early, product, 2, 2.00m, auto: true), "The supplier delivers on Sat 26 Dec, after your date"),
            (door, await Wish(door, pickupOnly, 2, 2.00m, auto: true), "Only pickup: please choose"),
        };
        await using (var db = Db())
        {
            await db.Households.Where(h => h.Id == noAddress.Id).ExecuteUpdateAsync(h => h.SetProperty(x => x.Address, (string?)null));
            await db.Wishes.Where(w => w.Id == wishes[3].Item2.Id).ExecuteUpdateAsync(w => w.SetProperty(x => x.NeededBy, Dec(25))); // changed after it joined
        }
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await Bid(seller, await GroupOf(pickupOnly), Terms(seller, 1.50m, door: false));
        await GoTo(At(20, 21));
        foreach (var (home, wish, reason) in wishes)
        {
            var now = await Now(wish);
            Assert.Equal((WishState.Asked, reason), (now.State, now.AskedReason));
            Assert.Contains(reason, (await Listed(home, wish)).Status.Text);
        }
    }

    [Fact]
    public async Task No_twice_is_no_lower_after_no_says_what_is_true_and_after_the_deadline_nothing_changes()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Answer Farm");
        var home = await Household();
        var wish = await Wish(home, product, 4, 2.00m, auto: true);
        var paid = await Household(card: false);
        var paidWish = await Wish(paid, product, 4, 2.00m, auto: true);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.50m);
        await GoTo(At(20, 21));

        // The automatic yes is Ertad's, and it says so; a yes the household paid itself is "you said yes".
        Assert.Equal(WishState.Yes, (await Now(wish)).State);
        Assert.StartsWith("We said yes for you at 1.50 ₾ (your highest 2.00 ₾). 6.00 ₾ is held", (await Listed(home, wish)).Status.Text);
        Assert.All(await Pay(paid, (paidWish, 4, Way.Door)), Assert.Null);
        Assert.StartsWith("You said yes. 6.00 ₾ is held", (await Listed(paid, paidWish)).Status.Text);

        await SayNo(home, wish);
        await SayNo(home, wish); // a second window
        Assert.Equal(WishState.No, (await Now(wish)).State);
        Assert.Single(await PaymentsOf(wish), p => p.Kind == PaymentKind.Release);
        var lower = await Assert.ThrowsAsync<DomainException>(() => Lower(home, wish, 2));
        Assert.Contains("not possible now", lower.Message);
        Assert.Contains("Pay to say yes again", lower.Message);

        Assert.All(await Pay(home, (wish, 4, Way.Door)), Assert.Null);
        Assert.Equal(WishState.Yes, (await Now(wish)).State);
        Assert.StartsWith("You said yes.", (await Listed(home, wish)).Status.Text); // paid again: no longer automatic

        Clock.Now = (await Now(group)).AnswerUntil!.Value.AddMinutes(-1);
        await Tick();
        Clock.Now = Clock.Now.AddMinutes(1);
        var late = await Assert.ThrowsAsync<DomainException>(() => SayNo(home, wish));
        Assert.Contains("cannot be changed any more", late.Message);
    }

    [Fact]
    public async Task At_the_deadline_no_answer_and_no_with_keep_wait_for_another_group_and_a_plain_no_ends()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        var seller = await Supplier("Deadline Farm");
        var buyer = await Household();
        await Wish(buyer, product, 10, 2.00m, auto: true);
        var silent = await Household();
        var silentWish = await Wish(silent, product, 3);
        var keeps = await Household();
        var keepsWish = await Wish(keeps, product, 3);
        var ends = await Household();
        var endsWish = await Wish(ends, product, 3);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        await Bid(seller, group, 1.50m);
        await GoTo(At(20, 21));
        Assert.All(new[] { silentWish, keepsWish, endsWish }, w => Assert.Equal(WishState.Asked, Now(w).Result.State));
        await SayNo(keeps, keepsWish, keep: true);
        await SayNo(ends, endsWish, keep: false);
        await GoTo(At(21, 21));

        Assert.Equal(GroupState.Ordered, (await Now(group)).State);
        foreach (var wish in new[] { silentWish, keepsWish })
        {
            var now = await Now(wish);
            Assert.True(now.State is WishState.Waiting or WishState.InGroup && now.GroupId != group.Id, $"{now.State} in {now.GroupId}");
        }
        var ended = await Now(endsWish);
        Assert.Equal((WishState.Ended, WishEnd.SaidNo), (ended.State, ended.EndReason));
        var late = await Household();
        Assert.Equal(ErrorCode.GroupClosed, (await Assert.ThrowsAsync<DomainException>(() => Join(late, group, 2))).Code);
    }
}
