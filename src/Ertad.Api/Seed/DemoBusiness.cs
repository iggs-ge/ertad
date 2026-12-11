using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Seed;

/// <summary>Version 5.1, business household (M-14, TECHNICAL.md 18, 8.13): Corner Cafe, River Side, made-up company ID 400000001, door delivery, a saved test card,
/// Business Plus since S − 30. Its milk of S − 14 was delivered by White Cow Dairy and confirmed by its code; its milk of S is delivered today (the supplier's
/// list says whom to invoice). From S − 3 its weekly list (milk 20 l, bread flour 25 kg, automatic) puts 20 l "sure" into Milk, River Side, S + 7, whose
/// auction runs until S + 1, 20:00 with White Cow Dairy leading. Hill Office (made-up company ID 400000002, saved test card, no address or phone yet) had 15 l
/// counted in the milk of S; at its end it was asked, because its address and phone were missing (its own cause, P-10), so until E + 90 days its amounts count
/// as "maybe": its 15 l, unanswered and so moved on to Milk, River Side, S + 7 (one-time wish kept, 7.1), is White Cow Dairy's "maybe". All made up.</summary>
public sealed partial class Demo
{
    public const string CafeCode = "400000001", OfficeCode = "400000002";

    private Home? _cafe, _office;

    private async Task BusinessPeopleAsync()
    {
        _cafe = await Do(Actor.Time, async work =>
        {
            var user = await HouseholdFlow.AddUser(work, "Manana Gelovani", EmailOf(DemoPerson.Cafe), PasswordHash, Role.Member);
            work.Actor = new Actor(ActorKind.Member, user.Id);
            var cafe = await HouseholdFlow.Create(work, user, new NewHousehold(_riverSide.Id, 1, false, false, HouseholdKind.Business,
                new Company("Corner Cafe", CafeCode, "about 20 l milk and 25 kg flour a week")));
            await HouseholdFlow.Change(work, cafe, new HouseholdInput(cafe.Name, 1, false, false, new AddressInput("Mill Square", "2", null), "555 100 300", Way.Door));
            await HouseholdFlow.SaveCard(work, cafe, await work.Payments.Test.AddMethod(MethodKind.Card, $"household:{cafe.Id}"));
            cafe.DemoAnswer = DemoAnswer.Pay;
            return new Home(cafe.Id, user.Id, cafe.Name, 1);
        });
        _office = await Do(Actor.Time, async work =>
        {
            var user = await HouseholdFlow.AddUser(work, "Levan Kiknadze", EmailOf(DemoPerson.Office), PasswordHash, Role.Member);
            work.Actor = new Actor(ActorKind.Member, user.Id);
            var office = await HouseholdFlow.Create(work, user, new NewHousehold(_riverSide.Id, 1, false, false, HouseholdKind.Business,
                new Company("Hill Office", OfficeCode, "about 15 l milk a week for the staff kitchen")));
            await HouseholdFlow.SaveCard(work, office, await work.Payments.Test.AddMethod(MethodKind.Card, $"household:{office.Id}"));
            office.DemoAnswer = DemoAnswer.None; // it never answered the ask of S
            return new Home(office.Id, user.Id, office.Name, 1);
        });
    }

    private void PlanBusiness()
    {
        var cafe = _cafe!;
        Plan(At(-30, 9, 15), "Corner Cafe Plus", () => Do(cafe.Actor, async work => await PeriodFlow.JoinPlus(work, await work.Household(cafe.Id))));
        // Milk of River Side for S − 14 and S: three neighbours each and the cafe's 20 l; White Cow Dairy wins 15 % below the shop price.
        RiverMilk(-14, _river.Take(3));
        RiverMilk(0, _river.Skip(3).Take(3));
        // S + 7: five neighbours want milk, the cafe's weekly list adds 20 l (and 25 kg bread flour, bid by Sunny Pantry).
        Plan(At(-4, 10, 30), "River Side milk", async () =>
        {
            foreach (var (home, i) in _river.Take(5).Select((h, i) => (h, i)))
                await OneTime(home, "Milk", 2 + i % 2, 3.40m, i != 4); // one without automatic yes: "maybe" for the suppliers
        });
        Plan(At(-3, 10), "Corner Cafe weekly list", () => Do(cafe.Actor, async work =>
            await SubscriptionFlow.AddToOwnList(work, await work.Household(cafe.Id), Rhythm.Weekly,
                [new ItemInput(_products["Milk"].Id, 20, 3.40m, true, LimitFrom.Typed), new ItemInput(_products["Bread flour"].Id, 25, 1.60m, true, LimitFrom.Typed)])));
        _noBid.Add($"Bread flour/{_riverSide.Id}/{_s.AddDays(7)}");
        Plan(At(-1, 20, 20), "River Side flour bid", async () =>
            await AddBid(await GroupOf("Bread flour", _riverSide, _s.AddDays(7)), "Sunny Pantry", At(-1, 22, 30), 1.45m));
    }

    private void RiverMilk(int dayOffset, IEnumerable<Home> neighbours)
    {
        var day = _s.AddDays(dayOffset);
        var closes = Calendar.ClosesAt(day, false, Rules.Default);
        var opens = Calendar.OpensAt(closes, Rules.Default);
        var homes = neighbours.ToList();
        Plan(closes.AddDays(-7).AddMinutes(20), $"River Side milk {dayOffset}", async () =>
        {
            var group = await Do(Actor.Time, async work => (await Placement.OpenGroup(work, await work.Db.Products.SingleAsync(p => p.Id == _products["Milk"].Id),
                await work.Db.Areas.SingleAsync(a => a.Id == _riverSide.Id), day)).Id);
            foreach (var home in homes.Append(_cafe!).Concat(dayOffset == 0 ? [_office!] : []))
                await Do(home.Actor, async work => await WishFlow.Join(work, await work.Household(home.Id), await work.Group(group), home == _cafe ? 20 : home == _office ? 15 : 2, 3.40m, true, false));
            await AddBid(group, "White Cow Dairy", opens.AddHours(1), Money.Down(ShopPrices["Milk"] * 0.85m));
        });
    }

    /// <summary>Seed check, version 5.1 business: Corner Cafe, its Business Plus, a delivered order with a statement, today's delivery, and its 20 l sure in Milk, River Side, S + 7.</summary>
    private async Task CheckBusinessAsync(AppDb db, Action<bool, string> expect)
    {
        var id = _cafe!.Id;
        expect(await db.Households.AnyAsync(h => h.Id == id && h.Kind == HouseholdKind.Business && h.CompanyCode == CafeCode && h.Name == "Corner Cafe"), "Corner Cafe: a business, ID 400000001");
        expect(await db.Periods.AnyAsync(p => p.HouseholdId == id && p.Kind == PeriodKind.Plus && p.State == PeriodState.Active && p.Fee == Rules.Default.BusinessPlusFee),
            "Corner Cafe: Business Plus at 10.00");
        var milk = _products["Milk"].Id;
        var (past, today, next) = (_s.AddDays(-14), _s, _s.AddDays(7));
        expect(await db.Orders.AnyAsync(o => o.HouseholdId == id && o.Group.ProductId == milk && o.DeliveryDay == past && o.ConfirmedBy == ConfirmedBy.Code),
            "Corner Cafe: milk of S − 14 confirmed by its code");
        expect(await db.Orders.AnyAsync(o => o.HouseholdId == id && o.Group.ProductId == milk && o.DeliveryDay == today && o.State == OrderState.Ordered && o.Way == Way.Door),
            "Corner Cafe: milk of S at its door today");
        var group = await db.Groups.AsNoTracking().SingleOrDefaultAsync(g => g.ProductId == milk && g.AreaId == _riverSide.Id && g.Day == next);
        expect(group?.State == GroupState.Auction && await db.Wishes.AnyAsync(w => w.GroupId == group.Id && w.HouseholdId == id && w.State == WishState.InGroup && w.Amount == 20),
            "Milk, River Side, S + 7: Auction with Corner Cafe's 20 l");
        expect(group is not null && await db.Wishes.Where(w => w.GroupId == group.Id && w.State == WishState.InGroup).Select(w => w.HouseholdId).Distinct().CountAsync() == 7,
            "Milk, River Side, S + 7: 7 households");
        var office = _office!.Id;
        var endOfS = await db.Groups.Where(g => g.ProductId == milk && g.AreaId == _riverSide.Id && g.Day == today).Select(g => g.EndsAt).SingleOrDefaultAsync();
        var maybeUntil = await db.Households.Where(h => h.Id == office).Select(h => h.MaybeUntil).SingleAsync();
        expect(endOfS is { } e && maybeUntil == e.AddDays(BusinessFlow.MaybeDays) && !await db.Orders.AnyAsync(o => o.HouseholdId == office),
            "Hill Office: its 15 l counted in the milk of S, was asked at E (no address or phone), not bought, and counts as maybe for 90 days from E");
        var maybe = group is null ? [] : await BusinessFlow.Maybe(db, group.Rules ?? Rules.Default, _clock.GetUtcNow(), [group.Id]);
        expect(group is not null && maybe.SetEquals(await db.Wishes.Where(w => w.GroupId == group.Id && w.HouseholdId == office && w.State == WishState.InGroup && w.Amount == 15)
            .Select(w => w.Id).ToListAsync()) && maybe.Count == 1, "Milk, River Side, S + 7: Corner Cafe's 20 l sure, Hill Office's 15 l maybe");
        expect(group is not null && await db.Bids.AnyAsync(b => b.GroupId == group.Id && b.State == BidState.Active && b.SupplierId == _suppliers["White Cow Dairy"].Id),
            "Milk, River Side, S + 7: White Cow Dairy bids");
    }
}
