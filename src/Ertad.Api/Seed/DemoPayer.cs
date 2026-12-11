using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Seed;

/// <summary>Version 5.1, payer abroad (TECHNICAL.md 18, 8.9): Tamar Lomidze lives alone in Green Hill, 3 Linden Street, with door delivery. Her son Dato
/// pays from abroad with a foreign test card (3-D Secure, test) since S − 60, up to 200.00 in any 30 days. Three dairy rounds of White Cow Dairy were held on his
/// card and confirmed by Tamar's code, so he is no longer new; her milk of S + 5 is an automatic yes held on his card at S, and he added tomatoes to her list
/// for S + 12. All made up.</summary>
public sealed partial class Demo
{
    public const int PayerStartDay = -60;
    public const decimal PayerLimit = 200.00m;

    private Home _tamar = null!;
    private int _dato, _datoUser;

    private async Task PayerPeopleAsync()
    {
        _tamar = await HouseholdAsync("Tamar Lomidze", EmailOf(DemoPerson.Tamar), _greenHill, 1, false, false, Way.Door, new AddressInput("Linden Street", "3", null), true, DemoAnswer.None); // version 5.1: asked rows wait for Tamar or Dato (M-12.3)
        await Do(_tamar.Actor, async work =>
        {
            (await work.Household(_tamar.Id)).Name = "Tamar";
            await work.Save();
        });
        (_dato, _datoUser) = await Do(Actor.Time, async work =>
        {
            var user = await PayerFlow.SignUp(work, new PayerSignUp("Dato Lomidze", EmailOf(DemoPerson.Dato), "made-up-password"), PasswordHash);
            var payer = await work.Db.Payers.SingleAsync(p => p.UserId == user.Id);
            await PayerFlow.SaveCard(work, payer, await work.Payments.Test.AddMethod(MethodKind.Card, $"payer:{payer.Id}", foreign: true));
            return (payer.Id, user.Id);
        });
    }

    private void PlanPayer()
    {
        Plan(At(PayerStartDay, 9), "Tamar asks Dato to pay", async () =>
        {
            var (path, _) = await Do(_tamar.Actor, async work => await PayerFlow.InviteFromHousehold(work, await work.Household(_tamar.Id), PayerLimit));
            await Do(new Actor(ActorKind.Payer, _datoUser), async work =>
                await PayerFlow.Accept(work, await PayerFlow.FindToken(work.Db, path.Split('/')[^1], work.Now), await work.Db.Payers.Include(p => p.User).SingleAsync(p => p.Id == _dato)));
        });
        // Oats (k = 5), butter (k = 4) and eggs (k = 1) of White Cow Dairy at her door: automatic yeses on Dato's card, confirmed by her code.
        foreach (var (product, k) in new[] { ("Oats", 5), ("Butter", 4), ("Eggs", 1) })
        {
            var day = _s.AddDays(-9 - 7 * k);
            Plan(Calendar.ClosesAt(day, false, Rules.Default).AddDays(-7).AddMinutes(40), $"Tamar joins {product}", async () =>
            {
                var group = await GroupOf(product, _greenHill, day);
                await Do(_tamar.Actor, async work => await WishFlow.Join(work, await work.Household(_tamar.Id), await work.Group(group), 1, ShopPrices[product], true, false));
            });
        }
        // S + 5: milk, held on Dato's card at the end of its auction.
        Plan(At(-6, 10, 40), "Tamar milk", () => OneTime(_tamar, "Milk", 2, 3.40m, true));
        // S + 12: tomatoes, added by Dato to her list.
        Plan(At(-1, 12, 30), "Dato adds tomatoes", () => Do(new Actor(ActorKind.Payer, _datoUser), async work =>
        {
            work.ActingPayer = _dato;
            var p = await work.Db.Products.SingleAsync(x => x.Id == _products["Tomatoes"].Id);
            await WishFlow.Add(work, await work.Household(_tamar.Id), p, 2, 4.00m, true, null);
            await PayerFlow.TellAdded(work, _tamar.Id, _dato, ["tomatoes"]);
        }));
    }

    /// <summary>Seed check, version 5.1: Dato's link, his card, his confirmed orders and Tamar's milk on his card.</summary>
    private async Task CheckPayerAsync(AppDb db, Action<bool, string> expect)
    {
        expect(await db.PayerLinks.AnyAsync(l => l.PayerId == _dato && l.HouseholdId == _tamar.Id && l.State == PayerLinkState.Active && l.MonthlyLimit == PayerLimit),
            "Dato pays for Tamar, up to 200.00");
        expect(await db.Payers.AnyAsync(p => p.Id == _dato && p.CardRef != null), "Dato: a saved foreign test card");
        expect(await db.Orders.CountAsync(o => o.PayerId == _dato && o.ConfirmedBy == ConfirmedBy.Code && o.Foreign && o.ThreeDs) == 3, "Dato: 3 orders confirmed by Tamar's code");
        expect(!await PayerFlow.IsNew(db, _dato, Rules.Default), "Dato: not new");
        var milk = _products["Milk"].Id;
        var day = _s.AddDays(5);
        expect(await db.Orders.AnyAsync(o => o.PayerId == _dato && o.HouseholdId == _tamar.Id && o.State == OrderState.Held && o.Group.ProductId == milk && o.Group.Day == day),
            "Tamar: milk of S + 5 held on Dato's card");
        expect(await db.Wishes.AnyAsync(w => w.HouseholdId == _tamar.Id && w.AddedByPayerId == _dato && w.ProductId == _products["Tomatoes"].Id), "Tamar: tomatoes added by Dato");
        expect((await db.Notifications.Where(n => n.HouseholdId == _tamar.Id && n.Kind == NotificationKind.PayerAdded).ToListAsync()).Any(n => n.Lines.Any(l => l.Contains("added tomatoes"))),
            "Tamar: told that Dato added tomatoes");
    }
}
