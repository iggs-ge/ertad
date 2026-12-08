using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Endpoints;

/// <summary>The hosted page of the built-in test provider (TECHNICAL.md 6.2, 14.4). No card number exists anywhere: "Approve (test)" makes a method reference.</summary>
public static class TestProviderEndpoints
{
    public static void MapTestProvider(this RouteGroupBuilder api)
    {
        var provider = api.MapGroup("/test-provider/checkouts").RequireAuthorization(Access.SignedIn);
        provider.MapGet("/{id}", (Call call, string id) => call.Read(async v =>
        {
            var checkout = await v.Db.Checkouts.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && c.UserId == v.User!.Id) ?? throw DomainException.NotFound();
            return await Page(v.Db, checkout, v.Now);
        }));
        provider.MapPost("/{id}/approve", (Call call, string id, ApproveInput input) => call.Save(async (work, look) =>
        {
            var checkout = await CheckoutFlow.Open(work, id);
            await CheckoutFlow.Approved(work, checkout, input.SaveCard);
            return new ReturnPathAnswer(checkout.ReturnPath);
        }));
        provider.MapPost("/{id}/decline", (Call call, string id) => call.Save(async (work, look) =>
        {
            var checkout = await CheckoutFlow.Open(work, id);
            await CheckoutFlow.Declined(work, checkout);
            return new ReturnPathAnswer(checkout.ReturnPath);
        }));
    }

    private static async Task<TestCheckout> Page(AppDb db, Checkout c, DateTimeOffset now)
    {
        var state = c.State == CheckoutState.Open && now >= c.ExpiresAt ? CheckoutState.Expired : c.State;
        List<CheckoutLine> lines = [];
        string title;
        switch (c.Purpose)
        {
            case CheckoutPurpose.Pay:
                var ids = c.Items!.Select(i => i.WishId).ToList();
                var names = await db.Wishes.Where(w => ids.Contains(w.Id)).Select(w => new { w.Id, w.Product!.Name, w.Product.Unit }).ToDictionaryAsync(w => w.Id);
                lines = [.. c.Items!.Select(i => new CheckoutLine(names.TryGetValue(i.WishId, out var n) ? $"{n.Name}, {Texts.Amount(i.Amount, n.Unit)} at {Texts.PricePer(i.Price, n.Unit)}" : "Removed item",
                    Money.Line(i.Price, i.Amount)))];
                title = "Hold on your test card";
                break;
            case CheckoutPurpose.SaveCard:
                title = "Save a test card";
                break;
            case CheckoutPurpose.Pro:
                lines = [new CheckoutLine($"Pro for {PeriodFlow.Days} days", c.Amount ?? 0)];
                title = "Pro plan";
                break;
            case CheckoutPurpose.Debt:
                lines = [new CheckoutLine("Owed for a card dispute", c.Amount ?? 0)];
                title = "Pay what you owe";
                break;
            default:
                title = "Connect a test payout account";
                break;
        }
        return new TestCheckout(c.Id, c.Purpose, title, lines, c.Purpose is CheckoutPurpose.Pay or CheckoutPurpose.Pro or CheckoutPurpose.Debt ? c.Amount : null, c.Purpose == CheckoutPurpose.Pay, state, c.ReturnPath);
    }
}
