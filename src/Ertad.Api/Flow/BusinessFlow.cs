using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using Group = Ertad.Data.Group;
using Household = Ertad.Data.Household;
using Wish = Ertad.Data.Wish;

namespace Ertad.Flow;

/// <summary>Business households (M-14, P-10, TECHNICAL.md chapter 5 and 8.13): which business amounts count in Q ("sure"), the 90 days of "maybe",
/// the join text, the invoice line and the printable statement.</summary>
public static class BusinessFlow
{
    /// <summary>Fixed in code (version 5): a business whose counted amount was not bought by its own cause counts as "maybe" this long.</summary>
    public const int MaybeDays = 90;

    /// <summary>The InGroup business wishes of these groups that do not count in Q now ("maybe", chapter 5): without automatic yes, without a saved card
    /// (or an Active payer with a card, automatic yeses not stopped and room for the amount), with a highest price below the group's ceiling, or within its maybe days.</summary>
    public static async Task<HashSet<int>> Maybe(AppDb db, Rules rules, DateTimeOffset now, IReadOnlyCollection<int> groupIds)
    {
        var rows = await db.Wishes.AsNoTracking().Where(w => groupIds.Contains(w.GroupId!.Value) && w.State == WishState.InGroup && w.Household.Kind == HouseholdKind.Business)
            .Select(w => new { w.Id, w.HouseholdId, Amount = w.Amount ?? 0, w.AutoBuy, w.MaxPrice, w.Household.CardRef, w.Household.MaybeUntil, w.Group!.Ceiling, w.Group.ProductId })
            .ToListAsync();
        var maybe = new HashSet<int>();
        foreach (var w in rows)
        {
            var counts = w.AutoBuy && !(w.MaybeUntil > now) && !(w.Ceiling is { } c && w.MaxPrice < c)
                && await CardCovers(db, rules, now, w.HouseholdId, w.CardRef, w.Ceiling, w.ProductId, w.Amount);
            if (!counts)
                maybe.Add(w.Id);
        }
        return maybe;
    }

    /// <summary>A saved card of the household, or an Active payer with a card, automatic yeses not stopped and room for the amount at the ceiling
    /// (before the ceiling exists at the newest shop price; without one: any room).</summary>
    private static async Task<bool> CardCovers(AppDb db, Rules rules, DateTimeOffset now, int householdId, string? cardRef, decimal? ceiling, int productId, decimal amount)
    {
        if (await PayerFlow.Active(db, householdId) is not { Payer: { } payer } link)
            return cardRef is not null;
        if (payer.CardRef is null || await PayerFlow.StoppedUntil(db, payer.Id, rules, now) is not null)
            return false;
        var room = await PayerFlow.Room(db, link, rules, now);
        var price = ceiling ?? (await GroupFlow.RecentShopPrice(db, rules, now, productId))?.Price;
        return price is { } p ? room >= Money.Line(p, amount) : room > 0;
    }

    /// <summary>Q: the amounts of the InGroup wishes, without the business amounts that do not count.</summary>
    public static async Task<decimal> Quantity(AppDb db, Rules rules, DateTimeOffset now, int groupId)
    {
        var maybe = await Maybe(db, rules, now, [groupId]);
        var wishes = await db.Wishes.Where(w => w.GroupId == groupId && w.State == WishState.InGroup).Select(w => new { w.Id, Amount = w.Amount ?? 0 }).ToListAsync();
        return wishes.Where(w => !maybe.Contains(w.Id)).Sum(w => w.Amount);
    }

    /// <summary>At E (8.13): a counted business wish whose own cause made it Asked (no card, hold failed, address or phone missing, its payer's room or stop)
    /// makes the business "maybe" for <see cref="MaybeDays"/> days. The winner's day or way changes nothing.</summary>
    public static void NotBought(Work work, Wish wish, Household household)
    {
        if (wish.CountedAtEnd != true)
            return;
        household.MaybeUntil = work.Now.AddDays(MaybeDays);
        work.History($"counted amount of {wish.Product?.Name} not bought: amounts count as maybe until {Texts.Day(Calendar.Day(household.MaybeUntil.Value))}", group: wish.GroupId,
            household: household.Id);
    }

    /// <summary>P-10: the sentence of a bound row, also the answer to a No or a lower amount.</summary>
    public static string BoundText(Wish wish, Group group, decimal held) =>
        Texts.Bound(wish.Amount!.Value, group.Product.Unit, Texts.Price(held), group.AnswerUntil!.Value);

    /// <summary>M-14, the join form of a business: whether its amount would count, and what binding means; null for a home.
    /// <paramref name="amount"/>: its amount in the group, else the suggested one; <paramref name="payer"/>: the Active payer's name;
    /// <paramref name="card"/>: the card that holds automatic yeses is saved (the payer's while one is Active).</summary>
    public static string? JoinText(Household home, DateTimeOffset now, decimal amount, Unit unit, string? payer, bool card, bool stopped)
    {
        if (home.Kind != HouseholdKind.Business)
            return null;
        if (home.MaybeUntil > now)
            return $"Until {Texts.Day(Calendar.Day(home.MaybeUntil.Value))} your amounts count as \"maybe\", not for the price, because an amount that counted was not bought.";
        var what = Texts.Amount(amount, unit);
        if (!card)
            return payer is null
                ? $"Your {what} counts for the price only with a saved test card and automatic buying. Without a card suppliers see it as \"maybe\", and after the auction we ask you to pay."
                : $"Your {what} counts for the price only once {payer} has saved a card. Until then suppliers see it as \"maybe\", and after the auction we ask you to pay.";
        if (stopped)
            return $"Your {what} counts for the price only once {payer}'s automatic yeses start again. Until then suppliers see it as \"maybe\", and after the auction we ask you to pay.";
        var text = $"Your {what} counts for the price when you buy automatically. When bidding ends and your card holds it, you cannot lower it or say no. "
            + $"If the hold fails{(payer is null ? "" : $", {payer}'s limit does not cover it")}, or your address or phone is missing, it is not bought, and for {MaybeDays} days your amounts no longer count for the price.";
        return Texts.OnPayerCard(text, payer);
    }

    /// <summary>The status of an InGroup business row whose amount counts now (P-10): it binds once held at E, so it never says that it can be changed then.</summary>
    public static string CountedStatus(Wish wish, Group group) =>
        $"Your {Texts.Amount(wish.Amount ?? 0, group.Product.Unit)} counts for the price. When the auction ends on {Texts.Time(group.JoinUntil)} or a little later, we hold the price on your saved test card"
        + (wish.MaxPrice is { } max ? $" if it is at or below {Texts.Price(max)}" : "")
        + ". Once held you cannot lower it or say no, and it is taken at the pay deadline. If it cannot be held, we ask you.";

    /// <summary>The status of an automatic InGroup row without a card to hold it (no saved card and no Active payer): it is asked at the end.</summary>
    public static string NoCardStatus(Group group) =>
        $"You are not bound. You have no saved test card, so when the auction ends on {Texts.Time(group.JoinUntil)} or a little later we ask you to pay. Save a card to buy automatically.";

    /// <summary>The supplier's line for an order of a business (M-14).</summary>
    public static string? InvoiceTo(Household h) =>
        h.Kind == HouseholdKind.Business ? $"Issue your invoice to: {h.CompanyName}, ID {h.CompanyCode}" : null;

    /// <summary>The printable statement of a business's order once its money was taken (M-14); null otherwise.</summary>
    public static Statement? StatementOf(Order o, Household h, string product, Unit unit, string? supplier) =>
        h.Kind != HouseholdKind.Business || o.TakenAt is null || supplier is null || o.DeliveryDay is not { } day ? null
            : new Statement(day, product, o.Amount, unit, o.Price, o.Total - o.Refunded, supplier, h.CompanyName!, h.CompanyCode!);

    /// <summary>Sign-up and Household: a business's company, checked (M-14).</summary>
    public static void Check(Validation v, Company? company, string path)
    {
        v.Check(company is not null, path + "company", "A business gives its company name, ID and usual order.");
        if (company is null)
            return;
        v.Text(company.Name, path + "company.name");
        v.Check(System.Text.RegularExpressions.Regex.IsMatch(company.Code ?? "", "^[0-9]{9}$"), path + "company.code", "The company ID has exactly 9 digits.");
        v.Text(company.UsualOrder, path + "company.usualOrder");
    }

    /// <summary>Stores the company; the code is unique among households.</summary>
    public static async Task Save(Work work, Household household, Company company)
    {
        var code = company.Code.Trim();
        if (await work.Db.Households.AnyAsync(h => h.CompanyCode == code && h.Id != household.Id))
            throw new DomainException(ErrorCode.CompanyCodeInUse, "A business with this company ID is on Ertad already.");
        (household.CompanyName, household.CompanyCode, household.UsualOrder) = (company.Name.Trim(), code, company.UsualOrder.Trim());
    }
}
