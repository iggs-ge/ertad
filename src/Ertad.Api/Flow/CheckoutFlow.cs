using Ertad.Config;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>Visits of the hosted page of the test provider (TECHNICAL.md 6.2, 8.7).</summary>
public static class CheckoutFlow
{
    public const int Minutes = 30;

    public static async Task<Checkout> Start(Work work, CheckoutPurpose purpose, string returnPath, int? householdId = null, int? supplierId = null,
        List<CheckoutItem>? items = null, decimal? amount = null)
    {
        var checkout = new Checkout
        {
            Id = Tokens.New(), Purpose = purpose, UserId = work.Actor.UserId!.Value, HouseholdId = householdId, SupplierId = supplierId, Items = items, Amount = amount,
            State = CheckoutState.Open, ReturnPath = returnPath, ExpiresAt = work.Now.AddMinutes(Minutes),
        };
        work.Db.Add(checkout);
        await work.Save();
        return checkout;
    }

    /// <summary>Only the user who started it, while it is open and not expired.</summary>
    public static async Task<Checkout> Open(Work work, string id)
    {
        var checkout = await work.Db.Checkouts.SingleOrDefaultAsync(c => c.Id == id);
        if (checkout is null || checkout.UserId != work.Actor.UserId || checkout.State != CheckoutState.Open || work.Now >= checkout.ExpiresAt)
            throw DomainException.NotFound();
        return checkout;
    }

    /// <summary>"Approve (test)": the provider makes the method, then the purpose is done in the same run.</summary>
    public static async Task Approved(Work work, Checkout checkout, bool saveCard)
    {
        checkout.State = CheckoutState.Approved;
        checkout.DoneAt = work.Now;
        var test = work.Payments.Test;
        switch (checkout.Purpose)
        {
            case CheckoutPurpose.Pay:
            case CheckoutPurpose.SaveCard:
            {
                var household = await work.Household(checkout.HouseholdId!.Value);
                var card = await test.AddMethod(MethodKind.Card, $"household:{household.Id}");
                if (checkout.Purpose == CheckoutPurpose.SaveCard || saveCard)
                    await HouseholdFlow.SaveCard(work, household, card);
                if (checkout.Purpose == CheckoutPurpose.Pay)
                {
                    var results = new List<CheckoutItem>();
                    foreach (var item in checkout.Items!)
                    {
                        var wish = await work.Db.Wishes.Include(w => w.Household).Include(w => w.Product).Include(w => w.Group!.WinningBid).Include(w => w.Group!.Product)
                            .SingleOrDefaultAsync(w => w.Id == item.WishId && w.HouseholdId == household.Id);
                        var result = wish is null ? "This item does not exist any more." : await WishFlow.Pay(work, wish, item, card);
                        results.Add(item with { Result = result });
                    }
                    checkout.Items = results;
                    var held = results.Where(r => r.Result is null).ToList();
                    if (held.Count > 0)
                        await work.Member(household.Id, NotificationKind.Paid, null, "Held on your test card", n => "Held on your test card",
                            $"{Texts.Money(held.Sum(i => Money.Line(i.Price, i.Amount)))} held for {Texts.Products(held.Count)}. It is taken at the pay deadline.", "/pay");
                }
                break;
            }
            case CheckoutPurpose.Pro:
            {
                var supplier = await work.SupplierRow(checkout.SupplierId!.Value);
                supplier.CardRef = await test.AddMethod(MethodKind.Card, $"supplier:{supplier.Id}");
                supplier.CardSavedAt = work.Now;
                await PeriodFlow.StartPro(work, supplier);
                break;
            }
            case CheckoutPurpose.PayoutAccount:
            {
                var supplier = await work.SupplierRow(checkout.SupplierId!.Value);
                SupplierFlow.ConnectPayout(work, supplier, await test.AddMethod(MethodKind.PayoutAccount, $"supplier:{supplier.Id}"));
                break;
            }
        }
        await work.Save();
    }

    public static async Task Declined(Work work, Checkout checkout)
    {
        checkout.State = CheckoutState.Declined;
        checkout.DoneAt = work.Now;
        await work.Save();
    }

    /// <summary>T: Open past expires_at → Expired.</summary>
    public static async Task Expire(Work work)
    {
        foreach (var checkout in await work.Db.Checkouts.Where(c => c.State == CheckoutState.Open && c.ExpiresAt <= work.Now).ToListAsync())
            checkout.State = CheckoutState.Expired;
        await work.Save();
    }
}
