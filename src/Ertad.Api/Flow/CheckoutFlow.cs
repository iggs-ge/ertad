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
        List<CheckoutItem>? items = null, decimal? amount = null, int? payerId = null)
    {
        var checkout = new Checkout
        {
            Id = Tokens.New(), Purpose = purpose, UserId = work.Actor.UserId!.Value, HouseholdId = householdId, SupplierId = supplierId, PayerId = payerId, Items = items, Amount = amount,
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
            case CheckoutPurpose.Pay when checkout.PayerId is { } payerId:
                await PayerFlow.Paid(work, checkout, payerId, saveCard);
                break;
            case CheckoutPurpose.PayerCard:
            {
                var payer = await work.Db.Payers.SingleAsync(p => p.Id == checkout.PayerId);
                await PayerFlow.SaveCard(work, payer, await test.AddMethod(MethodKind.Card, $"payer:{payer.Id}", foreign: true));
                break;
            }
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
            case CheckoutPurpose.Debt:
            {
                // 6.6 "Pay now": what is left of a card-dispute share owed for 30 days or more, charged to the card of this checkout.
                var supplier = await work.SupplierRow(checkout.SupplierId!.Value);
                var charge = await work.Db.SupplierCharges.SingleAsync(c => c.Id == checkout.ChargeId && c.SupplierId == supplier.Id);
                if (charge.Owed <= 0 || charge.EndedAt is not null) // the bank decided for the supplier while the checkout was open: nothing is owed
                    break;
                var card = await test.AddMethod(MethodKind.Card, $"supplier:{supplier.Id}");
                var amount = charge.Owed;
                var key = $"charge:debt:{charge.Id}:{checkout.Id}"; // each checkout is a new try: a refused card is not the answer for ever
                var payment = await work.Payments.Run(PaymentKind.Charge, key, amount, p => p.Charge(key, card, amount), row => (row.SupplierId, row.ChargeId) = (supplier.Id, charge.Id));
                if (payment.State == PaymentState.Succeeded)
                {
                    charge.Covered = charge.Amount;
                    work.History($"paid {Texts.Money(amount)} owed for a card dispute", supplier: supplier.Id);
                    await work.Supplier(supplier.Id, NotificationKind.PlanCharged, null, "Debt paid", $"{Texts.Money(amount)} charged to your test card. You can bid again.", "/supplier/money");
                }
                else
                    await work.Supplier(supplier.Id, NotificationKind.PlanFailed, null, "Debt not paid", "The test card was refused. Try again on Money.", "/supplier/money");
                break;
            }
            case CheckoutPurpose.PayoutAccount:
            {
                var supplier = await work.SupplierRow(checkout.SupplierId!.Value);
                var account = await test.AddMethod(MethodKind.PayoutAccount, $"supplier:{supplier.Id}");
                if (supplier.PayoutRef is { } old)
                    await test.MoveAccount(old, account, work.Now); // 6.2: the held money moves with the account
                SupplierFlow.ConnectPayout(work, supplier, account);
                await work.Save();
                // 6.3: each unpaid payout chain of the supplier is tried again at once with the new account.
                foreach (var id in await Payments.Payments.Unpaid(work.Db).Where(p => p.Kind == PaymentKind.Payout && p.SupplierId == supplier.Id && p.PayoutId != null).OrderBy(p => p.Id).Select(p => p.Id).ToListAsync())
                    await OrderFlow.RetryPayment(work, id);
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
