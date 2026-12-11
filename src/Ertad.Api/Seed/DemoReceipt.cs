using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;

namespace Ertad.Seed;

/// <summary>Version 5.1, receipts (TECHNICAL.md 8.14, 18, PRODUCT M-17, P-16): four Green Hill households typed onions from their shop receipts in the week before S.
/// Their median, 1.50, is newer than the admin's "Demo price check" of S − 10 and within its band, so the onions shop price at S is "Households' receipts, 4 households"
/// at the same number (the story's onions keep their ceiling). Shops, amounts and prices are made up.</summary>
public sealed partial class Demo
{
    private static readonly (int Home, int Day, decimal Kg, decimal Paid)[] OnionReceipts =
        [(1, -6, 2, 3.00m), (2, -5, 1.5m, 2.18m), (3, -4, 3, 4.65m), (7, -2, 2, 3.00m)]; // 1.50, 1.45, 1.55, 1.50 per kg

    private void PlanReceipts()
    {
        foreach (var (index, day, kg, paid) in OnionReceipts)
            Plan(At(day, 20), "receipt", () => Do(_green[index].Actor, async work =>
                await ReceiptFlow.Save(work, await work.Household(_green[index].Id), new ReceiptInput("Corner market (made up)", _s.AddDays(day),
                    [new ReceiptLineInput(_products["Onions"].Id, kg, paid)]))));
    }

    /// <summary>Seed check: the onions shop price at S is the receipts median of 4 households, 1.50.</summary>
    private async Task CheckReceiptsAsync(AppDb db, Action<bool, string> expect)
    {
        var onions = _products["Onions"].Id;
        var shop = (await Views.ShopPrices.Recent(db, Rules.Default, Calendar.Day(End), [onions])).GetValueOrDefault(onions);
        expect(shop is { Price: 1.50m } && shop.Source == Views.ShopPrices.Source(4) && shop.SeenOn == _s.AddDays(-2), "onions: shop price 1.50 from households' receipts, 4 households");
    }
}
