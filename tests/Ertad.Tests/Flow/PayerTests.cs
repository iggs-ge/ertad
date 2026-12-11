using System.Text.Json;
using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md 8.9 and 14.5, version 5.1: a payer abroad pays for a household in Georgia with a foreign test card.</summary>
public class PayerTests(TestDatabase database) : FlowTest(database)
{
    private int _payers;

    private sealed record PayerRow(int Id, int UserId, string Name)
    {
        public Actor Actor => new(ActorKind.Payer, UserId);
    }

    private Task<PayerRow> NewPayer(string name = "Dato", bool card = true) => Run(Actor.Time, async work =>
    {
        var user = await PayerFlow.SignUp(work, new PayerSignUp(name, $"{name.ToLowerInvariant()}.{++_payers}@example.com", "a long password"), "x");
        var payer = await work.Db.Payers.SingleAsync(p => p.UserId == user.Id);
        if (card)
            await PayerFlow.SaveCard(work, payer, await work.Payments.Test.AddMethod(MethodKind.Card, $"payer:{payer.Id}", foreign: true));
        return new PayerRow(payer.Id, user.Id, name);
    });

    private async Task Link(Home home, PayerRow payer, decimal limit)
    {
        var (path, _) = await Run(home.Actor, async work => await PayerFlow.InviteFromHousehold(work, await work.Household(home.Id), limit));
        await Run(payer.Actor, async work =>
            await PayerFlow.Accept(work, await PayerFlow.FindToken(work.Db, path.Split('/')[^1], work.Now), await work.Db.Payers.Include(p => p.User).SingleAsync(p => p.Id == payer.Id)));
    }

    private async Task<(Product Product, Seller Seller)> Market()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        return (product, await Supplier("Kartli Fields"));
    }

    /// <summary>Bid 1.50 at Fri 18 Dec 21:00; the auction ends on Sunday and automatic yeses are held.</summary>
    private async Task<Group> Auction(Product product, Seller seller)
    {
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await GoTo(At(20, 21)); // after the auction ends (Sun 20:02), before the answer deadline
        return await GroupOf(product);
    }

    [Fact]
    public async Task An_automatic_yes_is_held_on_the_payers_foreign_card_and_both_read_it()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);

        Assert.Equal(WishState.Yes, (await Now(wish)).State);
        var order = await OrderOf(wish);
        Assert.Equal((OrderState.Held, (int?)dato.Id, true, true, 15.00m), (order.State, order.PayerId, order.Foreign, order.ThreeDs, order.Total));
        var shown = await Look(home.UserId, v => WishViews.One(v, wish.Id));
        Assert.Equal("Dato pays", shown.PaidBy);
        Assert.Contains("held on Dato's card", shown.Status.Text);
        await using (var db = Db())
        {
            var told = await db.Notifications.SingleAsync(n => n.UserId == dato.UserId && n.Kind == NotificationKind.YesForYou);
            Assert.StartsWith(Texts.Cap((await db.Households.SingleAsync(h => h.Id == home.Id)).Name) + ": ", told.Lines.Single());
            Assert.Equal($"/payer/h/{home.Id}/orders", told.Link);
        }
        await GoTo(At(21, 21));
        order = await OrderOf(wish);
        Assert.Equal((OrderState.Ordered, false), (order.State, order.Plus)); // no Plus return on what a payer paid
        Assert.Equal(15.00m, await Run(Actor.Time, work => PayerFlow.Used(work.Db, dato.Id, home.Id, work.Now)));
    }

    [Fact]
    public async Task Above_the_limit_the_household_is_asked_and_the_payer_by_hand_is_refused()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer();
        await Link(home, dato, 10m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        var now = await Now(wish);
        Assert.Equal((WishState.Asked, "Over Dato's monthly limit: pay yourself or ask Dato"), (now.State, now.AskedReason));

        var page = await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, null));
        var item = Assert.Single(page.Items);
        Assert.True(item.CanPay);
        var refusal = await Run(dato.Actor, async work =>
        {
            var w = await work.Db.Wishes.Include(x => x.Household).Include(x => x.Product).Include(x => x.Group!.WinningBid).Include(x => x.Group!.Product).SingleAsync(x => x.Id == wish.Id);
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "", home.Id, items: [new CheckoutItem(w.Id, 1.50m, 10, item.Way!.Value)], amount: 15m, payerId: dato.Id);
            await CheckoutFlow.Approved(work, checkout, false);
            return checkout.Items!.Single().Result;
        });
        Assert.Contains("above your limit", refusal);
        Assert.Equal(WishState.Asked, (await Now(wish)).State);

        // The household can always pay with its own card.
        Assert.Equal([null], await Pay(home, (wish, 10, Way.Door)));
        Assert.Null((await OrderOf(wish)).PayerId);
    }

    [Fact]
    public async Task The_payer_pays_an_asked_row_by_hand_on_its_card()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer(card: false);
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        Assert.Equal("Dato pays by hand for now", (await Now(wish)).AskedReason);
        var result = await Run(dato.Actor, async work =>
        {
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "", home.Id, items: [new CheckoutItem(wish.Id, 1.50m, 10, Way.Door)], amount: 15m, payerId: dato.Id);
            await CheckoutFlow.Approved(work, checkout, true);
            return checkout.Items!.Single().Result;
        });
        Assert.Null(result);
        var order = await OrderOf(wish);
        Assert.Equal((OrderState.Held, (int?)dato.Id, true), (order.State, order.PayerId, order.Foreign));
        await using var db = Db();
        Assert.NotNull((await db.Payers.SingleAsync(p => p.Id == dato.Id)).CardRef); // saved with this approval
    }

    [Fact]
    public async Task The_payer_cannot_pay_over_the_households_no_and_is_told_who_said_no()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer(card: false);
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        await SayNo(home, wish, keep: true);

        var refused = await Refused(ErrorCode.NotPossibleNow, dato.Actor, async work =>
        {
            var w = await Full(work.Db).SingleAsync(x => x.Id == wish.Id);
            await PayerFlow.CheckPayable(work, w, w.Group, await work.Household(home.Id), await work.Db.Payers.Include(p => p.User).SingleAsync(p => p.Id == dato.Id));
        });
        string name;
        await using (var db = Db())
            name = await db.Households.Where(h => h.Id == home.Id).Select(h => h.Name).SingleAsync();
        // 5.1 findings: the household said no, not the payer; the same words as the payer's Pay page.
        Assert.EndsWith($"cannot be paid any more. {name} said no. Nothing is held. The wish waits for the next group.", refused.Message);
        var row = Assert.Single((await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, null))).Items);
        Assert.EndsWith(row.Status.Text, refused.Message);
    }

    [Fact]
    public async Task A_new_payer_has_150_per_30_days_over_all_homes()
    {
        var (product, seller) = await Market();
        var dato = await NewPayer();
        var first = await Household("Tamar");
        var second = await Household("Nana");
        await Link(first, dato, 200m);
        await Link(second, dato, 200m);
        var a = await Wish(first, product, 60, 2.00m, auto: true); // 90.00
        var b = await Wish(second, product, 60, 2.00m, auto: true); // 90.00: above 150 − 90
        await Auction(product, seller);
        var states = new[] { (await Now(a)).State, (await Now(b)).State };
        Assert.Equal(1, states.Count(s => s == WishState.Yes));
        Assert.Equal(1, states.Count(s => s == WishState.Asked));
        Assert.True(await Run(Actor.Time, work => PayerFlow.IsNew(work.Db, dato.Id, work.Rules)));
        var home = await Look(dato.UserId, PayerViews.Home);
        Assert.True(home.IsNew);
        Assert.Contains("Deliveries through a building captain do not count", home.NewText);
    }

    [Fact]
    public async Task Ending_the_link_lets_the_held_order_go_and_asks_the_household()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        Assert.Equal(OrderState.Held, (await OrderOf(wish)).State);

        await Run(dato.Actor, async work => await PayerFlow.End(work, await work.Db.PayerLinks.SingleAsync(l => l.HouseholdId == home.Id && l.State == PayerLinkState.Active), LinkSide.Payer));
        var now = await Now(wish);
        Assert.Equal((WishState.Asked, "Dato no longer pays for you"), (now.State, now.AskedReason));
        Assert.Equal(OrderState.Released, (await OrderOf(wish)).State);
        await using (var db = Db())
        {
            var told = await db.Notifications.SingleAsync(n => n.UserId == home.UserId && n.Kind == NotificationKind.PayerEnded);
            Assert.Contains("pay 15.00 ₾ by", told.Lines.Single());
            Assert.Contains("Nothing is taken from your card unless you pay.", told.Lines.Single());
        }
        // The household pays itself; a new payer can be invited.
        Assert.Equal([null], await Pay(home, (wish, 10, Way.Door)));
        Assert.True((await Look(home.UserId, v => PayerViews.Box(v, home.Id))).CanInvite);
    }

    [Fact]
    public async Task Refunds_of_a_payer_order_go_back_to_the_payers_card_and_say_so()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        await GoTo(At(21, 21));
        await Accept(seller, await GroupOf(product));
        await GoTo(At(26, 18));
        await Handover(seller, wish, 8);
        var order = await OrderOf(wish);
        Assert.Equal((3.00m, ConfirmedBy.Code), (order.Refunded, order.ConfirmedBy));
        await using (var db = Db())
        {
            var refund = await db.TestProviderOps.SingleAsync(o => o.Kind == TestOpKind.Refund);
            Assert.Equal(order.TakeRef, refund.ParentRef); // back along the payer's take, to its card
            var told = await db.Notifications.SingleAsync(n => n.UserId == home.UserId && n.Kind == NotificationKind.Refunded);
            Assert.Contains("Dato's card", told.Lines.Single());
            Assert.Single(await db.Notifications.Where(n => n.UserId == dato.UserId && n.Kind == NotificationKind.Refunded).ToListAsync());
        }
        var page = await Look(home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal("Paid by Dato", page.PaidBy);
        Assert.Contains("Dato's card", Assert.Single(page.Refunds).Text);
    }

    [Fact]
    public async Task A_payer_never_reads_a_code_an_address_a_phone_or_a_members_name()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar Secretname");
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        await GoTo(At(21, 21));
        await Accept(seller, await GroupOf(product));
        var code = await CodeOf(wish);
        var order = await OrderOf(wish);
        await using (var db = Db())
        {
            var household = await db.Households.SingleAsync(h => h.Id == home.Id);
            var answers = JsonSerializer.Serialize(new object[]
            {
                await Look(dato.UserId, v => PayerViews.Orders(v, home.Id)), await Look(dato.UserId, v => PayerViews.Order(v, home.Id, order.Id)),
                await Look(dato.UserId, v => PayerViews.Household(v, home.Id)), await Look(dato.UserId, PayerViews.Home),
                await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, null)), await Look(dato.UserId, HouseholdViews.Notifications),
            }, JsonDefaults.Api);
            Assert.DoesNotContain(code, answers);
            Assert.DoesNotContain(household.Address!, answers);
            Assert.DoesNotContain(household.Phone!, answers);
            Assert.DoesNotContain("Secretname", answers);
        }
        var page = await Look(dato.UserId, v => PayerViews.Order(v, home.Id, order.Id));
        Assert.Equal((null, false, false, false), (page.Code, page.CanReport, page.CanRate, page.CanGotIt));
        Assert.NotNull((await Look(home.UserId, v => OrderViews.Page(v, order.Id))).Code); // the household still has it

        // Only Active links: another household is 404.
        var other = await Household("Nana");
        var refused = await Assert.ThrowsAsync<DomainException>(() => Look(dato.UserId, v => PayerViews.Household(v, other.Id)));
        Assert.Equal(ErrorCode.NotFound, refused.Code);
    }

    [Fact]
    public async Task The_household_accepts_the_offer_it_read_never_a_newer_one()
    {
        var home = await Household("Tamar");
        var other = await Household("Nana");
        var (dato, levan) = (await NewPayer(), await NewPayer("Levan"));
        var email = await Run(Actor.Time, async work => (await work.Db.Users.SingleAsync(u => u.Id == home.UserId)).Email!);
        await Run(dato.Actor, async work => await PayerFlow.InviteHousehold(work, await work.Db.Payers.Include(p => p.User).SingleAsync(p => p.Id == dato.Id), email, 120m));
        var read = (await Look(home.UserId, v => PayerViews.Box(v, home.Id))).Link!;
        Assert.True(read.CanAccept);
        // A second offer comes in while Tamar reads Dato's.
        await Run(levan.Actor, async work => await PayerFlow.InviteHousehold(work, await work.Db.Payers.Include(p => p.User).SingleAsync(p => p.Id == levan.Id), email, 500m));
        await Refused(ErrorCode.LinkNotFound, other.Actor, async work => await PayerFlow.AcceptOffer(work, other.Id, read.Id));
        await Run(home.Actor, async work => await PayerFlow.AcceptOffer(work, home.Id, read.Id));
        await using var db = Db();
        var active = await db.PayerLinks.SingleAsync(l => l.HouseholdId == home.Id && l.State == PayerLinkState.Active);
        Assert.Equal(dato.Id, active.PayerId);
    }

    [Fact]
    public async Task Invitations_by_email_give_the_same_answer_and_links_work_once()
    {
        var home = await Household("Tamar");
        var dato = await NewPayer();
        var email = await Run(Actor.Time, async work => (await work.Db.Users.SingleAsync(u => u.Id == home.UserId)).Email!);
        var known = await Run(dato.Actor, async work => await PayerFlow.InviteHousehold(work, await work.Db.Payers.Include(p => p.User).SingleAsync(p => p.Id == dato.Id), email, 120m));
        var unknown = await Run(dato.Actor, async work => await PayerFlow.InviteHousehold(work, await work.Db.Payers.Include(p => p.User).SingleAsync(p => p.Id == dato.Id), "nobody@example.com", 120m));
        Assert.Equal(known, unknown);
        await using (var db = Db())
            Assert.Single(await db.PayerLinks.ToListAsync());
        var box = await Look(home.UserId, v => PayerViews.Box(v, home.Id));
        Assert.True(box.Link!.CanAccept);
        await Run(home.Actor, async work => await PayerFlow.Accept(work, await work.Db.PayerLinks.SingleAsync(l => l.HouseholdId == home.Id), null));
        Assert.Equal(PayerLinkState.Active, (await Look(home.UserId, v => PayerViews.Box(v, home.Id))).Link!.State);

        // A second payer cannot become active while one is.
        await Refused(ErrorCode.NotPossibleNow, home.Actor, async work => await PayerFlow.InviteFromHousehold(work, await work.Household(home.Id), 100m));

        // A household's token: once, and not after 7 days.
        var other = await Household("Nana");
        var (path, _) = await Run(other.Actor, async work => await PayerFlow.InviteFromHousehold(work, await work.Household(other.Id), null));
        var token = path.Split('/')[^1];
        await Run(dato.Actor, async work => await PayerFlow.Accept(work, await PayerFlow.FindToken(work.Db, token, work.Now), await work.Db.Payers.SingleAsync(p => p.Id == dato.Id)));
        await Refused(ErrorCode.LinkNotFound, dato.Actor, async work => await PayerFlow.FindToken(work.Db, token, work.Now));
        var third = await Household("Gia");
        var (late, _) = await Run(third.Actor, async work => await PayerFlow.InviteFromHousehold(work, await work.Household(third.Id), null));
        await GoTo(Clock.Now.AddDays(PayerFlow.InviteDays).AddMinutes(1));
        await Refused(ErrorCode.LinkNotFound, dato.Actor, async work => await PayerFlow.FindToken(work.Db, late.Split('/')[^1], work.Now));
        await using (var db = Db())
            Assert.Equal(PayerLinkState.Ended, (await db.PayerLinks.SingleAsync(l => l.HouseholdId == third.Id)).State); // the worker ended it
        Assert.Equal(2, (await Look(dato.UserId, PayerViews.Self)).Households.Count);
    }

    [Fact]
    public async Task Wishes_the_payer_adds_carry_its_tag_and_only_they_can_be_removed()
    {
        var (product, _) = await Market();
        var other = await Product("Onions");
        var home = await Household("Tamar");
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var added = await Run(dato.Actor, async work =>
        {
            work.ActingPayer = dato.Id;
            return await WishFlow.Add(work, await work.Household(home.Id), await work.Db.Products.SingleAsync(p => p.Id == product.Id), 5, 2.00m, true, null);
        });
        var own = await Wish(home, other, 2);
        var list = await Look(dato.UserId, v => PayerViews.Household(v, home.Id));
        var mine = Assert.Single(list.Wishes, w => w.Id == added.Id);
        Assert.Equal(("Added by you", true), (mine.AddedBy, mine.Can.Remove)); // the payer reads its own tag as "you" (version 5.1)
        var theirs = Assert.Single(list.Wishes, w => w.Id == own.Id);
        Assert.Equal((null, false, false), (theirs.AddedBy, theirs.Can.Remove, theirs.Can.Change));
        await Refused(ErrorCode.NotPossibleNow, dato.Actor, async work => await PayerFlow.Remove(work, await work.Db.Wishes.SingleAsync(w => w.Id == own.Id), await work.Db.Payers.SingleAsync(p => p.Id == dato.Id)));
        await Run(dato.Actor, async work => await PayerFlow.Remove(work, await work.Db.Wishes.Include(w => w.Product).SingleAsync(w => w.Id == added.Id), await work.Db.Payers.SingleAsync(p => p.Id == dato.Id)));
        Assert.Equal(WishState.Ended, (await Now(added)).State);
    }

    [Fact]
    public async Task A_fraud_dispute_on_a_3DS_payment_confirmed_by_code_is_decided_for_the_supplier_at_once_and_other_disputes_count_on_the_payer()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var neighbour = await Household("Nana");
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        var plain = await Wish(neighbour, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        await GoTo(At(21, 21));
        await Accept(seller, await GroupOf(product));
        await GoTo(At(26, 18));
        await Handover(seller, wish);
        await Handover(seller, plain);
        var order = await OrderOf(wish);

        var fraud = await Run(Admin, work => DisputeFlow.Open(work, order.Id, 15m, DisputeKind.Fraud));
        Assert.Equal((DisputeState.ForSupplier, true, (int?)dato.Id), (fraud.State, fraud.Shifted, fraud.PayerId));
        Assert.Equal(15.00m, (await OrderOf(wish)).Kept); // nothing moved

        var notReceived = await Run(Admin, work => DisputeFlow.Open(work, order.Id, 5m));
        await Run(Admin, work => DisputeFlow.Decide(work, notReceived.Id, forSupplier: false));
        var plainOrder = await OrderOf(plain);
        var fraudWithoutPayer = await Run(Admin, work => DisputeFlow.Open(work, plainOrder.Id, 5m, DisputeKind.Fraud)); // no 3-D Secure: decided by the bank as before
        Assert.Equal(DisputeState.Open, fraudWithoutPayer.State);
        await Run(Admin, work => DisputeFlow.Decide(work, fraudWithoutPayer.Id, forSupplier: false));
        await using var db = Db();
        var counted = await db.CardDisputes.SingleAsync(d => d.Id == notReceived.Id);
        Assert.Equal((true, false), (counted.CountsPayer, counted.CountsHousehold));
        var household = await db.CardDisputes.SingleAsync(d => d.Id == fraudWithoutPayer.Id);
        Assert.Equal((false, true), (household.CountsPayer, household.CountsHousehold));
        var record = (await Look(dato.UserId, PayerViews.Home)).Record;
        Assert.Equal(1, record.Claims);
        Assert.Null(record.AutosStopped);
    }

    [Fact]
    public async Task Two_disputes_decided_for_the_payer_stop_its_automatic_yeses()
    {
        var sale = await Sold(Way.Door);
        var home = sale.Buyers[0].Home;
        var dato = await NewPayer();
        await Link(home, dato, 500m);
        var orderId = (await OrderOf(sale.Buyers[0].Wish)).Id;
        await using (var db = Db())
        {
            foreach (var _ in Enumerable.Range(0, 2))
                db.Add(new CardDispute { OrderId = orderId, SupplierId = sale.Seller.Id, HouseholdId = home.Id, ProviderRef = "x", State = DisputeState.ForHousehold, DecidedAt = Clock.Now, PayerId = dato.Id, CountsPayer = true });
            await db.SaveChangesAsync();
        }
        var stopped = (await Look(dato.UserId, PayerViews.Home)).Record.AutosStopped;
        Assert.NotNull(stopped);
        Assert.Equal(Clock.Now.AddDays(Rules.Default.RecordDays), stopped.Until);
        Assert.True(await Run(Actor.Time, async work => (await PayerFlow.Source(work, await work.Household(home.Id)))!.Stopped));
    }

    [Fact]
    public async Task The_payer_hears_its_month_once_on_the_first()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        await GoTo(At(21, 21));
        await Accept(seller, await GroupOf(product));
        await GoTo(At(26, 18));
        await Handover(seller, wish);
        await GoTo(At(32, 9, 30));
        await using (var before = Db())
            Assert.False(await before.Notifications.AnyAsync(n => n.UserId == dato.UserId && n.Kind == NotificationKind.PayerMonth)); // not before 10:00
        await GoTo(At(32, 10, 30)); // Fri 1 Jan, 10:30
        await Tick();
        await using var db = Db();
        var month = await db.Notifications.SingleAsync(n => n.UserId == dato.UserId && n.Kind == NotificationKind.PayerMonth);
        Assert.Equal("December: you sent 15.00 ₾ and saved 3.00 ₾.", month.Lines.Single());
    }

    // ---- Version 5.1, tester's findings ----

    /// <summary>A household named "Tamar", as in the demo.</summary>
    private async Task<Home> Tamar()
    {
        var home = await Household("Tamar");
        await Run(Actor.Time, async work =>
        {
            (await work.Household(home.Id)).Name = "Tamar";
            await work.Save();
        });
        return home;
    }

    private async Task<List<Notification>> NoticesOf(int userId, NotificationKind kind)
    {
        await using var db = Db();
        return await db.Notifications.Where(n => n.UserId == userId && n.Kind == kind).OrderBy(n => n.Id).ToListAsync();
    }

    [Fact]
    public async Task What_the_payer_adds_tells_the_household_and_gets_the_shop_price_as_its_automatic_highest_price()
    {
        var (product, seller) = await Market();
        var home = await Tamar();
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        await GoTo(Clock.Now.AddMinutes(10)); // not together with the notice of the new link
        var added = await Run(dato.Actor, async work =>
        {
            work.ActingPayer = dato.Id;
            var (max, auto, from) = await PayerFlow.Defaults(work, product.Id, null, false, LimitFrom.Typed);
            var wish = await WishFlow.Add(work, await work.Household(home.Id), await work.Db.Products.SingleAsync(p => p.Id == product.Id), 10, max, auto, null, from);
            await PayerFlow.TellAdded(work, home.Id, dato.Id, ["potatoes"]);
            return wish;
        });
        Assert.Equal((1.80m, true, LimitFrom.ShopPrice), (added.MaxPrice, added.AutoBuy, added.LimitFrom));
        var told = Assert.Single(await NoticesOf(home.UserId, NotificationKind.PayerAdded), n => n.Title.Contains("added potatoes"));
        Assert.Equal("Dato added potatoes to your list. You can remove it on My list until the money is taken.", told.Lines.Single());
        Assert.Equal("/list", told.Link);
        Assert.DoesNotContain(await NoticesOf(dato.UserId, NotificationKind.PayerAdded), n => n.Title.Contains("added")); // only the side that did not act

        // "Ask me" keeps the household asked, but the group still gets a highest price; without a shop price the row stays as sent.
        Assert.Equal((1.80m, false, LimitFrom.Typed), await Run(dato.Actor, work => PayerFlow.Defaults(work, product.Id, null, false, LimitFrom.Typed, askMe: true)));
        var other = await Product("Honey");
        Assert.Equal(((decimal?)null, false, LimitFrom.Typed), await Run(dato.Actor, work => PayerFlow.Defaults(work, other.Id, null, false, LimitFrom.Typed)));

        await Auction(product, seller); // not stuck: it is held on Dato's card
        Assert.Equal(WishState.Yes, (await Now(added)).State);
        Assert.Equal((int?)dato.Id, (await OrderOf(added)).PayerId);
    }

    [Fact]
    public async Task Each_side_reads_who_pays_in_its_own_words()
    {
        var (product, seller) = await Market();
        var onions = await Product("Onions");
        await ShopPrice(onions, 1.80m);
        var home = await Tamar();
        var dato = await NewPayer("Dato Lomidze");
        await Link(home, dato, 200m);
        var auto = await Wish(home, product, 10, 2.00m, auto: true);
        var asked = await Wish(home, onions, 2);

        // Before the auction: the automatic row will be held on Dato's card.
        Assert.Contains("on Dato Lomidze's saved card", (await Look(home.UserId, v => WishViews.One(v, auto.Id))).Status.Text);
        var before = (await Look(dato.UserId, v => PayerViews.Household(v, home.Id))).Wishes.Single(w => w.Id == auto.Id).Status.Text;
        Assert.Contains("Tamar is not bound yet", before);
        Assert.Contains("on your saved card", before);
        Assert.Contains("Otherwise we ask Tamar", before);

        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await Bid(seller, await GroupOf(onions), 1.50m);
        await GoTo(At(20, 21));

        // The payer pays the asked onions by hand; Tamar's list says Dato said yes, on his card.
        var paid = await Run(dato.Actor, async work =>
        {
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "", home.Id, items: [new CheckoutItem(asked.Id, 1.50m, 2, Way.Door)], amount: 3m, payerId: dato.Id);
            await CheckoutFlow.Approved(work, checkout, false);
            return checkout.Items!.Single().Result;
        });
        Assert.Null(paid);
        var hers = await Look(home.UserId, v => WishViews.One(v, asked.Id));
        Assert.StartsWith("Dato Lomidze said yes.", hers.Status.Text);
        Assert.Contains("held on Dato Lomidze's card", hers.Status.Text);

        // Dato reads his own card as "your card", never his name; Tamar in the third person; no "be at home" or "your door".
        var order = await OrderOf(auto);
        var page = await Look(dato.UserId, v => PayerViews.Order(v, home.Id, order.Id));
        Assert.Contains("held on your card", page.Status.Text);
        Assert.Equal("Paid by you", page.PaidBy);
        var list = await Look(dato.UserId, v => PayerViews.Household(v, home.Id));
        Assert.StartsWith("You said yes.", list.Wishes.Single(w => w.Id == asked.Id).Status.Text);
        Assert.StartsWith("We said yes for Tamar", list.Wishes.Single(w => w.Id == auto.Id).Status.Text);
        Assert.Equal("You pay", list.Wishes.Single(w => w.Id == auto.Id).PaidBy);
        var pay = await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, null));
        var json = JsonSerializer.Serialize(new object[] { page, list, pay }, JsonDefaults.Api);
        foreach (var wrong in new[] { "Dato Lomidze", "Be at home", "be at home", "your door", "You said no", "your test card", "Tamar's card" })
            Assert.DoesNotContain(wrong, json);
        Assert.Contains(pay.Terms, t => t.StartsWith("Tamar receives the delivery."));
        var title = Assert.Single(await NoticesOf(dato.UserId, NotificationKind.Paid)).Title;
        Assert.Equal("Tamar · Held on your card", title);

        // A row Tamar pays with her own card reads as hers to Dato.
        await Run(dato.Actor, async work => await PayerFlow.End(work, await work.Db.PayerLinks.SingleAsync(l => l.HouseholdId == home.Id && l.State == PayerLinkState.Active), LinkSide.Payer));
        await Link(home, dato, 200m);
        Assert.Equal([null], await Pay(home, (auto, 10, Way.Door)));
        var own = (await Look(dato.UserId, v => PayerViews.Household(v, home.Id))).Wishes.Single(w => w.Id == auto.Id);
        Assert.StartsWith("Tamar said yes.", own.Status.Text);
        Assert.Contains("held on Tamar's card", own.Status.Text);
        Assert.Null(own.PaidBy);
    }

    [Fact]
    public async Task A_refund_of_a_problem_on_a_payers_order_names_the_payers_card()
    {
        var (product, seller) = await Market();
        var home = await Tamar();
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        await GoTo(At(21, 21));
        await Accept(seller, await GroupOf(product));
        await GoTo(At(26, 18));
        await Handover(seller, wish);
        var problem = await Report(home, wish, ProblemKind.Damaged, 2);
        await OnProblem(seller.Actor, problem, (work, p) => ProblemFlow.Accept(work, p));

        var told = Assert.Single(await NoticesOf(home.UserId, NotificationKind.ProblemAnswered)).Lines.Single();
        Assert.Contains("refunded to Dato's card", told);
        var orderId = (await OrderOf(wish)).Id;
        var page = await Look(home.UserId, v => OrderViews.Page(v, orderId));
        var steps = string.Join(" ", Assert.Single(page.Problems).Steps);
        Assert.Contains("Dato's card", steps);
        Assert.DoesNotContain("your card", steps);
    }

    [Fact]
    public async Task A_new_payer_never_reads_the_earlier_payer_and_the_household_reads_that_the_link_ended()
    {
        var (product, seller) = await Market();
        var home = await Tamar();
        var dato = await NewPayer("Dato Lomidze");
        await Link(home, dato, 200m);
        var added = await Run(dato.Actor, async work =>
        {
            work.ActingPayer = dato.Id;
            return await WishFlow.Add(work, await work.Household(home.Id), await work.Db.Products.SingleAsync(p => p.Id == product.Id), 5, 2.00m, true, null);
        });
        await Auction(product, seller);
        await Run(dato.Actor, async work => await PayerFlow.End(work, await work.Db.PayerLinks.SingleAsync(l => l.HouseholdId == home.Id && l.State == PayerLinkState.Active), LinkSide.Payer));
        Assert.Equal("Dato Lomidze no longer pays for you", (await Now(added)).AskedReason);

        // Tamar: no tag and no payer Remove on a row Dato can no longer remove; her Household page says the link ended.
        var row = await Look(home.UserId, v => WishViews.One(v, added.Id));
        Assert.Equal((null, false), (row.AddedBy, row.Can.Remove));
        await Refused(ErrorCode.NotPossibleNow, home.Actor, async work => await PayerFlow.Remove(work, await work.Db.Wishes.Include(w => w.Product).SingleAsync(w => w.Id == added.Id), null));
        var box = await Look(home.UserId, v => PayerViews.Box(v, home.Id));
        Assert.StartsWith("Dato Lomidze no longer pays for you since ", box.Ended);

        var levan = await NewPayer("Levan Kapanadze");
        await Link(home, levan, 300m);
        Assert.Null((await Look(home.UserId, v => PayerViews.Box(v, home.Id))).Ended);
        var json = JsonSerializer.Serialize(new object[]
        {
            await Look(levan.UserId, v => PayerViews.Household(v, home.Id)), await Look(levan.UserId, v => PayerViews.Pay(v, home.Id, null)),
            await Look(levan.UserId, v => PayerViews.Orders(v, home.Id)), await Look(levan.UserId, PayerViews.Home),
        }, JsonDefaults.Api);
        Assert.DoesNotContain("Dato", json);
        Assert.Contains("An earlier payer no longer pays for Tamar", json);
    }

    [Fact]
    public async Task Over_the_limit_the_household_hears_why_it_is_asked()
    {
        var (product, seller) = await Market();
        var home = await Tamar();
        var dato = await NewPayer();
        await Link(home, dato, 10m);
        await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        var line = Assert.Single(await NoticesOf(home.UserId, NotificationKind.PayNeeded)).Lines.Single();
        Assert.EndsWith("Over Dato's monthly limit: pay yourself or ask Dato.", line);
        var payer = await Look(dato.UserId, v => PayerViews.Household(v, home.Id));
        Assert.Contains("Over your limit for Tamar: pay it here, or Tamar pays it.", Assert.Single(payer.Wishes).Status.Text);
    }

    [Fact]
    public async Task The_payers_test_page_offers_to_save_a_card_only_while_it_has_none()
    {
        var (product, seller) = await Market();
        var home = await Tamar();
        var dato = await NewPayer();
        await Link(home, dato, 10m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        var id = await Run(dato.Actor, async work =>
            (await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "", home.Id, items: [new CheckoutItem(wish.Id, 1.50m, 5, Way.Door)], amount: 7.5m, payerId: dato.Id)).Id);
        await using var db = Db();
        var checkout = await db.Checkouts.SingleAsync(c => c.Id == id);
        Assert.False((await Endpoints.TestProviderEndpoints.PageFor(db, checkout, Clock.Now)).CanSaveCard);
    }

    // ---- Version 5.1, tester's second findings ----

    [Fact]
    public async Task The_households_pay_page_and_problem_form_name_the_payers_card()
    {
        var (product, seller) = await Market();
        var home = await Tamar();
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var auto = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);

        var page = await Look(home.UserId, v => PayViews.Page(v, null));
        Assert.StartsWith("Dato's card is only held now, not charged.", page.Terms[0]);
        Assert.Contains("the money goes back to Dato's card by the rules", page.Terms[^1]);
        Assert.Equal("Held on Dato's card now, not taken", page.HeldText);
        Assert.DoesNotContain(page.Terms, t => t.Contains("Your card") || t.Contains("you get the money back"));
        var his = await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, null));
        Assert.Equal("Held on your card now, not taken", his.HeldText);
        Assert.StartsWith("Your card is only held now, not charged. The payment provider", his.Terms[0]);

        var order = await OrderOf(auto);
        Assert.Equal("Money back goes to Dato's card.", (await Look(home.UserId, v => OrderViews.Page(v, order.Id))).RefundTo);
        Assert.Equal("Money back goes to your card.", (await Look(dato.UserId, v => PayerViews.Order(v, home.Id, order.Id))).RefundTo);
    }

    [Fact]
    public async Task Pay_terms_name_both_cards_when_the_household_pays_some_itself()
    {
        var (product, seller) = await Market();
        var onions = await Product("Onions");
        await ShopPrice(onions, 1.80m);
        var home = await Tamar();
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var auto = await Wish(home, product, 10, 2.00m, auto: true);
        var own = await Wish(home, onions, 2);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await Bid(seller, await GroupOf(onions), 1.50m);
        await GoTo(At(20, 21));
        Assert.Equal(WishState.Yes, (await Now(auto)).State);
        Assert.Equal([null], await Pay(home, (own, 2, Way.Door)));

        var page = await Look(home.UserId, v => PayViews.Page(v, null));
        Assert.StartsWith("Your card and Dato's card are only held now, not charged.", page.Terms[0]);
        Assert.Contains("the money goes back to the card that paid it (your card and Dato's card)", page.Terms[^1]);
        Assert.Equal("Held now, not taken: 3.00 ₾ on your test card, 15.00 ₾ on Dato's card", page.HeldText);
    }

    [Fact]
    public async Task The_household_reads_the_limit_that_applies_now_and_where_automatic_yeses_are_held()
    {
        var home = await Tamar();
        var dato = await NewPayer(card: false);
        await Link(home, dato, 500m);

        var box = await Look(home.UserId, v => PayerViews.Box(v, home.Id));
        Assert.Equal(150m, box.Link!.Limit); // new: newPayerLimit applies
        Assert.Equal("Dato pays for your orders, up to 150.00 ₾ in any 30 days while Dato is new on Ertad, then up to 500.00 ₾.", box.Link.Text);
        Assert.StartsWith("Dato has not saved a card yet, so every price is asked", box.Holds);
        Assert.Equal(box.Link.Text, (await Look(home.UserId, v => PayerViews.HomeLine(v, home.Id)))!.Text);
        var told = Assert.Single(await NoticesOf(home.UserId, NotificationKind.PayerAdded)).Lines.Single();
        Assert.DoesNotContain("Automatic yeses are held on that card", told);
        Assert.Contains("Dato has not saved a card yet", told);

        await Run(dato.Actor, async work =>
            await PayerFlow.SaveCard(work, await work.Db.Payers.SingleAsync(p => p.Id == dato.Id), await work.Payments.Test.AddMethod(MethodKind.Card, $"payer:{dato.Id}", foreign: true)));
        box = await Look(home.UserId, v => PayerViews.Box(v, home.Id));
        Assert.Equal("Automatic yeses are held on Dato's card while they fit Dato's limit of 150.00 ₾ in any 30 days; above it you are asked and can pay with your own card.", box.Holds);
        Assert.Contains("150.00 ₾ left of 150.00 ₾", (await Look(dato.UserId, v => PayerViews.Household(v, home.Id))).Text);
    }

    [Fact]
    public async Task Ending_the_link_renews_the_reason_of_rows_asked_because_of_the_payer_and_tells_the_payer_what_was_let_go()
    {
        var (product, seller) = await Market();
        var onions = await Product("Onions");
        await ShopPrice(onions, 1.80m);
        var home = await Tamar();
        var dato = await NewPayer();
        await Link(home, dato, 10m);
        var held = await Wish(home, product, 6, 2.00m, auto: true); // 9.00
        var over = await Wish(home, onions, 10, 2.00m, auto: true); // 15.00: over the limit
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await Bid(seller, await GroupOf(onions), 1.50m);
        await GoTo(At(20, 21));
        Assert.Equal(WishState.Yes, (await Now(held)).State);
        Assert.Equal("Over Dato's monthly limit: pay yourself or ask Dato", (await Now(over)).AskedReason);

        await Run(home.Actor, async work => await PayerFlow.End(work, await work.Db.PayerLinks.SingleAsync(l => l.HouseholdId == home.Id && l.State == PayerLinkState.Active), LinkSide.Household));
        Assert.Equal(("Dato no longer pays for you", "Dato no longer pays for you"), ((await Now(held)).AskedReason, (await Now(over)).AskedReason));
        Assert.Contains("Dato no longer pays for you", (await Look(home.UserId, v => WishViews.One(v, over.Id))).Status.Text);
        var asked = Assert.Single(await NoticesOf(home.UserId, NotificationKind.PayNeeded)).Lines.Single();
        Assert.DoesNotContain("Over Dato's monthly limit", asked);
        Assert.EndsWith("Dato no longer pays for you.", asked);
        var ended = Assert.Single(await NoticesOf(home.UserId, NotificationKind.PayerEnded)).Lines.Single();
        Assert.Contains("pay 9.00 ₾ by", ended);
        Assert.Contains("pay 15.00 ₾ by", ended);
        Assert.EndsWith("Nothing is taken from your card unless you pay.", ended);
        var his = Assert.Single(await NoticesOf(dato.UserId, NotificationKind.PayerEnded));
        Assert.Contains("9.00 ₾ held on your card for orders not placed yet was let go: nothing is taken for it.", his.Lines.Single());
        Assert.Equal($"/payer/h/{home.Id}/orders", his.Link);
    }

    [Fact]
    public async Task After_the_link_ended_the_payer_still_reads_the_orders_on_its_card_and_nothing_else()
    {
        var (product, seller) = await Market();
        var onions = await Product("Onions");
        await ShopPrice(onions, 1.80m);
        var home = await Tamar();
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var paid = await Wish(home, product, 10, 2.00m, auto: true);
        var own = await Wish(home, onions, 2);
        await GoTo(At(18, 21));
        await Bid(seller, await GroupOf(product), 1.50m);
        await Bid(seller, await GroupOf(onions), 1.50m);
        await GoTo(At(20, 21));
        Assert.Equal([null], await Pay(home, (own, 2, Way.Door)));
        await GoTo(At(21, 21));
        var (his, hers) = (await OrderOf(paid), await OrderOf(own));
        Assert.Equal((OrderState.Ordered, OrderState.Ordered), (his.State, hers.State));

        await Run(home.Actor, async work => await PayerFlow.End(work, await work.Db.PayerLinks.SingleAsync(l => l.HouseholdId == home.Id && l.State == PayerLinkState.Active), LinkSide.Household));

        var orders = await Look(dato.UserId, v => PayerViews.Orders(v, home.Id));
        var ids = orders.Coming.SelectMany(d => d.Orders.Select(o => o.Id)).Concat(orders.Waiting.Select(o => o.Id)).Concat(orders.Months.SelectMany(m => m.Orders.Select(o => o.Id))).ToList();
        Assert.Equal([his.Id], ids);
        Assert.Equal("Paid by you", (await Look(dato.UserId, v => PayerViews.Order(v, home.Id, his.Id))).PaidBy);
        Assert.Equal(ErrorCode.NotFound, (await Assert.ThrowsAsync<DomainException>(() => Look(dato.UserId, v => PayerViews.Order(v, home.Id, hers.Id)))).Code);
        var household = await Look(dato.UserId, v => PayerViews.Household(v, home.Id));
        Assert.StartsWith("You no longer pay for Tamar since ", household.Ended);
        Assert.Equal((0, 0), (household.Wishes.Count, household.Subscriptions.Count));
        Assert.Empty((await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, null))).Items);
        await Look(dato.UserId, v => PayerViews.Savings(v, home.Id));
        var listed = Assert.Single((await Look(dato.UserId, PayerViews.Home)).Households);
        Assert.Equal((home.Id, true), (listed.Id, listed.Ended is not null));
        // Nothing can be done for the household any more.
        Assert.Empty((await Look(dato.UserId, PayerViews.Self)).Households);
    }

    [Fact]
    public async Task The_payers_home_and_savings_count_a_saving_in_the_month_the_supplier_is_paid()
    {
        var (product, seller) = await Market();
        var home = await Tamar();
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        await GoTo(At(21, 21));
        await Accept(seller, await GroupOf(product));
        var month = (await Look(dato.UserId, PayerViews.Home)).Month;
        Assert.Equal((15.00m, 0m), (month.Sent, month.Saved)); // placed, not yet delivered and paid out
        await GoTo(At(26, 18));
        await Handover(seller, wish);
        await GoTo(At(31, 21));
        Assert.Equal(OrderState.PaidOut, (await OrderOf(wish)).State);

        month = (await Look(dato.UserId, PayerViews.Home)).Month;
        var savings = await Look(dato.UserId, v => PayerViews.Savings(v, home.Id));
        Assert.Equal((3.00m, 3.00m), (month.Saved, savings.ThisMonth));
        Assert.Equal(3.00m, (await Look(dato.UserId, v => PayerViews.Household(v, home.Id))).SavedThisMonth);
        Assert.DoesNotContain(savings.Method, m => m.Contains("Plus"));
    }

    // ---- Version 5.2: what the 5.1 walk left open (v51-open.json, payer abroad) ----

    [Fact]
    public async Task Plus_counts_only_own_card_orders_and_is_not_offered_when_the_payer_paid_every_order()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        await GoTo(At(21, 21)); // taken on Dato's card
        Assert.Equal((int?)dato.Id, (await OrderOf(wish)).PayerId);

        var plus = await Look(home.UserId, HouseholdViews.Plus);
        Assert.Equal(0m, plus.Last30Days); // P-20: a payer's order is not counted
        Assert.EndsWith("Your last 30 days: 0.00 ₾", plus.PaysOffText);
        Assert.Equal("Orders your payer pays get no Plus return. Every order of your last 30 days was paid by Dato, so Plus would return nothing on them.", plus.PayerText);
        Assert.False(plus.CanJoin); // M-10.3
        var refused = await Refused(ErrorCode.NotPossibleNow, home.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(home.Id)));
        Assert.Contains("paid by your payer", refused.Message);

        // An order on her own card: counted, and Plus is offered again; the line about the payer stays while the link is Active.
        var own = await Product("Onions");
        await ShopPrice(own, 1.80m);
        var mine = await Wish(home, own, 4, 2.00m);
        await GoTo(At(25, 21));
        await Bid(seller, await GroupOf(own, D.AddDays(7)), Terms(seller, 1.50m, day: D.AddDays(7)));
        await GoTo(At(27, 21));
        Assert.Equal([null], await Pay(home, (mine, 4, Way.Door)));
        await GoTo(At(28, 21));
        Assert.Null((await OrderOf(mine)).PayerId);
        plus = await Look(home.UserId, HouseholdViews.Plus);
        Assert.Equal(6.00m, plus.Last30Days);
        Assert.True(plus.CanJoin);
        Assert.Equal("Orders your payer pays get no Plus return.", plus.PayerText);
        await Run(home.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(home.Id)));

        // Without a payer link there is no payer line.
        Assert.Null((await Look((await Household("Nana")).UserId, HouseholdViews.Plus)).PayerText);
    }

    [Fact]
    public async Task An_address_added_after_bidding_ended_clears_the_stale_reason_on_both_pay_pages()
    {
        var (product, seller) = await Market();
        var home = await Household("Keti");
        await using (var db = Db())
        {
            var row = await db.Households.SingleAsync(h => h.Id == home.Id);
            (row.Address, row.Phone) = (null, null);
            await db.SaveChangesAsync();
        }
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        Assert.StartsWith(Texts.AddressReason, (await Now(wish)).AskedReason);
        var before = Assert.Single((await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, null))).Items);
        Assert.False(before.CanPay);

        await Run(home.Actor, async work => await HouseholdFlow.SetDelivery(work, await work.Household(home.Id), new DeliveryChoice(Way.Door, new AddressInput("Vine Street", "14", "3"), "555 100 200")));
        var item = Assert.Single((await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, null))).Items);
        Assert.True(item.CanPay);
        Assert.DoesNotContain("address", item.Status.Text);
        Assert.DoesNotContain("address", Assert.Single((await Look(home.UserId, v => PayViews.Page(v, null))).Items).Status.Text);
        Assert.DoesNotContain("address", (await Look(home.UserId, v => WishViews.One(v, wish.Id))).Status.Text);
    }

    [Fact]
    public async Task After_approving_on_the_foreign_card_the_payers_banner_says_your_card()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer(card: false);
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        var id = await Run(dato.Actor, async work =>
        {
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "", home.Id, items: [new CheckoutItem(wish.Id, 1.50m, 10, Way.Door)], amount: 15m, payerId: dato.Id);
            await CheckoutFlow.Approved(work, checkout, false);
            return checkout.Id;
        });
        var page = await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, id));
        Assert.Equal("Approved. The amounts are held on your card.", page.Checkout!.Text);
    }

    [Fact]
    public async Task A_second_checkout_of_a_paid_row_holds_nothing_and_says_so()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var wish = await Wish(home, product, 10);
        await Auction(product, seller);
        Assert.Equal(WishState.Asked, (await Now(wish)).State);
        // Double tap or two tabs: two hosted pages are open for the same row, and both are approved.
        var (first, second) = await Run(home.Actor, async work =>
        {
            var a = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "/pay", home.Id, items: [new CheckoutItem(wish.Id, 1.50m, 10, Way.Door)]);
            var b = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "/pay", home.Id, items: [new CheckoutItem(wish.Id, 1.50m, 10, Way.Door)]);
            await CheckoutFlow.Approved(work, a, false);
            await CheckoutFlow.Approved(work, b, false);
            return (a.Id, b.Id);
        });
        await using (var db = Db())
            Assert.Equal(1, await db.Payments.CountAsync(p => p.Kind == PaymentKind.Hold && db.Orders.Any(o => o.Id == p.OrderId && o.WishId == wish.Id)));
        var good = (await Look(home.UserId, v => PayViews.Page(v, first))).Checkout!;
        Assert.Equal((true, "Approved. The amounts are held on your test card."), (good.Held, good.Text));
        var again = (await Look(home.UserId, v => PayViews.Page(v, second))).Checkout!;
        Assert.Equal((CheckoutState.Approved, false), (again.State, again.Held));
        Assert.Equal($"Nothing was held for this payment. {product.Name}: already paid by an earlier payment. Nothing more is held for it.", again.Text);
    }

    [Fact]
    public async Task A_payers_second_checkout_of_a_row_it_paid_holds_nothing_and_says_so()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer(card: false);
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        var (first, second) = await Run(dato.Actor, async work =>
        {
            var a = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "", home.Id, items: [new CheckoutItem(wish.Id, 1.50m, 10, Way.Door)], amount: 15m, payerId: dato.Id);
            var b = await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "", home.Id, items: [new CheckoutItem(wish.Id, 1.50m, 10, Way.Door)], amount: 15m, payerId: dato.Id);
            await CheckoutFlow.Approved(work, a, false);
            await CheckoutFlow.Approved(work, b, false);
            return (a.Id, b.Id);
        });
        await using (var db = Db())
            Assert.Equal(1, await db.Payments.CountAsync(p => p.Kind == PaymentKind.Hold && db.Orders.Any(o => o.Id == p.OrderId && o.WishId == wish.Id)));
        Assert.True((await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, first))).Checkout!.Held);
        var again = (await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, second))).Checkout!;
        Assert.Equal((false, $"Nothing was held for this payment. {product.Name}: already paid by an earlier payment. Nothing more is held for it."), (again.Held, again.Text));
    }

    [Fact]
    public async Task The_household_reads_that_a_card_dispute_was_its_payers()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer();
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        await GoTo(At(21, 21));
        await Accept(seller, await GroupOf(product));
        await GoTo(At(26, 18));
        await Handover(seller, wish);
        var order = await OrderOf(wish);
        await Run(Admin, work => DisputeFlow.Open(work, order.Id, 15m, DisputeKind.Fraud));

        var page = await Look(home.UserId, v => OrderViews.Page(v, order.Id));
        Assert.Equal("Dato's bank disputed this payment as fraud. It was decided for the supplier, because Dato paid with 3-D Secure and the delivery was confirmed by your code: 15.00 ₾ stays paid.",
            page.Dispute!.Text);
        Assert.Equal("Dato's card dispute was decided for the supplier: 2.00 ₾ stays paid.", Texts.DisputeText(DisputeState.ForSupplier, 2m, "Dato"));
        Assert.Equal("The card dispute was decided for the supplier: 2.00 ₾ stays paid.", Texts.DisputeText(DisputeState.ForSupplier, 2m));
    }

    [Fact]
    public async Task No_new_link_while_an_invitation_waits()
    {
        var home = await Household("Tamar");
        Assert.True((await Look(home.UserId, v => PayerViews.Box(v, home.Id))).CanInvite);
        await Run(home.Actor, async work => await PayerFlow.InviteFromHousehold(work, await work.Household(home.Id), 200m));
        var box = await Look(home.UserId, v => PayerViews.Box(v, home.Id));
        Assert.Equal((false, PayerLinkState.Invited), (box.CanInvite, box.Link!.State));
        await Refused(ErrorCode.NotPossibleNow, home.Actor, async work => await PayerFlow.InviteFromHousehold(work, await work.Household(home.Id), 200m));

        // Withdrawn: a new link can be made again.
        await Run(home.Actor, async work => await PayerFlow.End(work, await work.Db.PayerLinks.SingleAsync(l => l.HouseholdId == home.Id), LinkSide.Household));
        Assert.True((await Look(home.UserId, v => PayerViews.Box(v, home.Id))).CanInvite);
    }

    [Fact]
    public async Task The_card_page_names_the_new_payer_cap_and_the_recovery_code()
    {
        var home = await Household("Tamar");
        var dato = await NewPayer();
        await Link(home, dato, 400m);
        var row = Assert.Single((await Look(dato.UserId, PayerViews.Home)).Households);
        Assert.Equal((400m, (decimal?)150m), (row.Limit, row.Cap));
        Assert.Equal("While you are new: 0.00 ₾ used of 150.00 ₾ in the last 30 days. Your limit of 400.00 ₾ for Tamar's home applies after 2 deliveries confirmed by code with no dispute.", row.LimitText);

        Assert.Null((await Look(dato.UserId, PayerViews.Home)).RecoveryAt);
        await Run(dato.Actor, async work =>
        {
            AccountFlow.NewRecoveryCode(work, await work.Db.Users.SingleAsync(u => u.Id == dato.UserId));
            await work.Save();
        });
        Assert.NotNull((await Look(dato.UserId, PayerViews.Home)).RecoveryAt);

        await using (var db = Db())
        {
            var settings = await db.Settings.SingleAsync();
            settings.Rules = settings.Rules with { NewPayerConfirmed = 0 };
            await db.SaveChangesAsync();
        }
        row = Assert.Single((await Look(dato.UserId, PayerViews.Home)).Households);
        Assert.Equal((decimal?)400m, row.Cap);
        Assert.Equal("0.00 ₾ used of 400.00 ₾ in the last 30 days.", row.LimitText);
    }

    [Fact]
    public async Task The_payer_never_pays_over_the_households_no()
    {
        var (product, seller) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer(card: false);
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);
        await Auction(product, seller);
        var item = Assert.Single((await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, null))).Items);
        Assert.True(item.CanPay); // Asked: the payer may pay it
        var checkoutId = await Run(dato.Actor, async work =>
            (await CheckoutFlow.Start(work, CheckoutPurpose.Pay, "", home.Id, items: [new CheckoutItem(wish.Id, 1.50m, 10, Way.Door)], amount: 15m, payerId: dato.Id)).Id);
        await SayNo(home, wish, keep: true); // the household answers No between the checkout and the approval

        item = Assert.Single((await Look(dato.UserId, v => PayerViews.Pay(v, home.Id, null))).Items);
        Assert.Equal((PayAnswer.No, false), (item.Answer, item.CanPay));
        Assert.DoesNotContain((await Look(dato.UserId, v => PayerViews.Household(v, home.Id))).Wishes, w => w.Id == wish.Id && w.Can.Pay);
        var result = await Run(dato.Actor, async work =>
        {
            var checkout = await work.Db.Checkouts.SingleAsync(c => c.Id == checkoutId);
            await CheckoutFlow.Approved(work, checkout, false);
            return checkout.Items!.Single().Result;
        });
        Assert.Contains("has answered this already", result);
        Assert.Equal(WishState.No, (await Now(wish)).State);
        await using var db = Db();
        Assert.False(await db.Orders.AnyAsync(o => o.WishId == wish.Id && o.State == OrderState.Held));
    }

    [Fact]
    public async Task My_list_promises_no_hold_on_a_payers_card_that_is_not_saved()
    {
        var (product, _) = await Market();
        var home = await Household("Tamar");
        var dato = await NewPayer(card: false);
        await Link(home, dato, 200m);
        var wish = await Wish(home, product, 10, 2.00m, auto: true);

        var status = (await Look(home.UserId, v => WishViews.One(v, wish.Id))).Status.Text;
        Assert.DoesNotContain("saved card", status);
        Assert.StartsWith("You are not bound. When the auction ends on ", status);
        Assert.EndsWith("we ask you to pay. Dato has not saved a card yet, so every price is asked: Dato or you can pay it on Pay.", status);
        var payerReads = (await Look(dato.UserId, v => PayerViews.Household(v, home.Id))).Wishes.Single(w => w.Id == wish.Id).Status.Text;
        Assert.Contains("You have not saved a card yet, so every price is asked: you or Tamar", payerReads);

        await Run(dato.Actor, async work =>
            await PayerFlow.SaveCard(work, await work.Db.Payers.SingleAsync(p => p.Id == dato.Id), await work.Payments.Test.AddMethod(MethodKind.Card, $"payer:{dato.Id}", foreign: true)));
        Assert.Contains("we hold the price on Dato's saved card", (await Look(home.UserId, v => WishViews.One(v, wish.Id))).Status.Text);
    }
}
