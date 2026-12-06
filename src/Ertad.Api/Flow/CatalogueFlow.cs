using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Flow;

/// <summary>What the admin keeps up to date: products, shop prices, baskets, categories, areas, settings (A-3 to A-7).</summary>
public static class CatalogueFlow
{
    private const string NameTaken = "This name is there already.";

    // ---- Products ----

    public static async Task<Product> SaveProduct(Work work, int? id, C.ProductInput input)
    {
        var product = id is null ? new Product() : await work.Db.Products.FindAsync(id) ?? throw DomainException.NotFound();
        var taken = await work.Db.Products.AnyAsync(p => p.Id != id && p.Name.ToLower() == input.Name.Trim().ToLower());
        Validation.Run(v =>
        {
            v.Text(input.Name, "name");
            v.Check(!taken, "name", NameTaken);
            v.OptionalText(input.SearchWords, "searchWords");
            v.Text(input.Accept, "accept", Validation.MaxNote);
            if (v.Amount(input.Smallest, "smallest") && v.Amount(input.Most, "most"))
                v.Check(input.Most >= input.Smallest && input.Most % input.Smallest == 0, "most", $"Enter a multiple of {Texts.Number(input.Smallest)}.");
        });
        if (id is not null && input.Unit != product.Unit && await work.Db.Wishes.AnyAsync(w => w.ProductId == id))
            throw new DomainException(ErrorCode.InUse, "The unit cannot change any more, because households have wished for this product.");
        (product.Name, product.SearchWords, product.Category, product.Unit) = (input.Name.Trim(), input.SearchWords.Trim(), input.Category, input.Unit);
        (product.Smallest, product.Most, product.Accept, product.Active) = (input.Smallest, input.Most, input.Accept.Trim(), input.Active);
        if (id is null)
            work.Db.Add(product);
        await work.Save();
        return product;
    }

    public static async Task AddShopPrice(Work work, int productId, C.ShopPriceInput input)
    {
        if (!await work.Db.Products.AnyAsync(p => p.Id == productId))
            throw DomainException.NotFound();
        Validation.Run(v =>
        {
            v.Price(input.Price, "price");
            v.Text(input.Source, "source");
            v.Check(input.SeenOn <= work.Today, "seenOn", "The date cannot be in the future.");
        });
        work.Db.Add(new ShopPrice { ProductId = productId, Price = input.Price, Source = input.Source.Trim(), SeenOn = input.SeenOn });
    }

    public static async Task RemoveShopPrice(Work work, int id)
    {
        var price = await work.Db.ShopPrices.FindAsync(id) ?? throw DomainException.NotFound();
        work.Db.Remove(price);
    }

    // ---- Baskets, areas, settings ----

    public static async Task SaveBasket(Work work, int id, C.BasketInput input)
    {
        var basket = await work.Db.Baskets.Include(b => b.Items).SingleOrDefaultAsync(b => b.Id == id) ?? throw DomainException.NotFound();
        var ids = input.Items.Select(i => i.ProductId).ToList();
        var products = await work.Db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        Validation.Run(v =>
        {
            v.Text(input.Name, "name");
            v.Check(input.Items.Count is > 0 and <= Validation.MaxRows, "items", $"Choose 1 to {Validation.MaxRows} products.");
            foreach (var (i, item) in input.Items.Index())
            {
                if (!v.Check(products.TryGetValue(item.ProductId, out var product), $"items[{i}].productId", "This product does not exist."))
                    continue;
                v.Check(ids.IndexOf(item.ProductId) == i, $"items[{i}].productId", "This product is there twice.");
                v.Check(product!.Category != Category.HomeElectronics, $"items[{i}].productId", "Home electronics cannot be in a basket, because they do not repeat.");
                // An amount per person is rounded up for the household, so it may be smaller than the smallest amount.
                if (item.PerPerson)
                    v.Amount(item.Amount, $"items[{i}].amount");
                else
                    v.AmountOf(product, item.Amount, $"items[{i}].amount");
            }
        });
        (basket.Name, basket.Rhythm) = (input.Name.Trim(), input.Rhythm);
        work.Db.RemoveRange(basket.Items);
        await work.Save();
        basket.Items = [.. input.Items.Select(i => new BasketItem { ProductId = i.ProductId, Amount = i.Amount, PerPerson = i.PerPerson })];
    }

    public static async Task<Area> SaveArea(Work work, int? id, C.AreaInput input)
    {
        var area = id is null ? new Area() : await work.Db.Areas.FindAsync(id) ?? throw DomainException.NotFound();
        var taken = await work.Db.Areas.AnyAsync(a => a.Id != id && a.Name.ToLower() == input.Name.Trim().ToLower());
        Validation.Run(v =>
        {
            v.Text(input.Name, "name");
            v.Check(!taken, "name", NameTaken);
        });
        if (id is not null && input.FirstDeliveryDay != area.FirstDeliveryDay && await work.Db.Groups.AnyAsync(g => g.AreaId == id))
            throw new DomainException(ErrorCode.InUse, "The first delivery day cannot change any more, because there are groups in this area.");
        (area.Name, area.FirstDeliveryDay) = (input.Name.Trim(), input.FirstDeliveryDay);
        if (id is null)
            work.Db.Add(area);
        await work.Save();
        return area;
    }

    public static async Task SaveCategory(Work work, Category category, decimal percent)
    {
        Validation.Run(v => v.Check(percent is >= 0 and <= 20 && decimal.Round(percent, 2) == percent, "commissionPercent", "Enter 0 to 20 %, with at most 2 decimals."));
        var row = await work.Db.Categories.SingleOrDefaultAsync(c => c.Key == category);
        if (row is null)
            work.Db.Add(row = new CategoryRate { Key = category });
        row.CommissionPercent = percent;
        work.History($"commission of {category} set to {percent:0.##} %");
        await work.Save();
    }

    /// <summary>Counts for auctions that open and periods that start later (A-7): groups and periods keep their copy.</summary>
    public static void SaveSettings(Work work, C.SettingsInput input)
    {
        var r = input.Rules;
        Validation.Run(v =>
        {
            v.Phone(input.Phone);
            v.Text(input.Phone, "phone", Validation.MaxPhone);
            v.Email(input.Email);
            void Between(decimal value, decimal min, decimal max, string field) => v.Check(value >= min && value <= max, $"rules.{field}", $"Enter {min} to {max}.");
            Between(r.CloseDaysBefore, 2, 13, "closeDaysBefore");
            Between(r.CloseDaysBeforeHomeElectronics, r.CloseDaysBefore, 27, "closeDaysBeforeHomeElectronics");
            Between(r.AuctionHours, 1, 168, "auctionHours");
            Between(r.AntiSnipingMinutes, 0, 30, "antiSnipingMinutes");
            Between(r.AntiSnipingMaxMinutes, r.AntiSnipingMinutes, 240, "antiSnipingMaxMinutes");
            Between(r.MinStepPercent, 0, 10, "minStepPercent");
            Between(r.AnswerHours, 1, 72, "answerHours");
            Between(r.AcceptHours, 1, 48, "acceptHours");
            Between(r.TakeoverHours, 1, 48, "takeoverHours");
            Between(r.TakeoverMax, 0, 5, "takeoverMax");
            Between(r.ConfirmWithoutCodeHours, 1, 168, "confirmWithoutCodeHours");
            Between(r.ReportHours, 1, 168, "reportHours");
            Between(r.SupplierAnswerHours, 1, 168, "supplierAnswerHours");
            Between(r.DecideDays, 1, 30, "decideDays");
            Between(r.RateDays, 1, 60, "rateDays");
            Between(r.CancelAfterTakeoverHours, 1, 72, "cancelAfterTakeoverHours");
            Between(r.CollectDays, 0, 7, "collectDays");
            Between(r.ShopPriceDays, 1, 365, "shopPriceDays");
            Between(r.WishDays, 7, 365, "wishDays");
            Between(r.SuspendMissed, 1, 20, "suspendMissed");
            Between(r.SuspendLate, 1, 10, "suspendLate");
            Between(r.SuspendRatingBelow, 1, 5, "suspendRatingBelow");
            Between(r.SuspendMinRatings, 1, 10, "suspendMinRatings");
            Between(r.WarnRatingBelow, r.SuspendRatingBelow, 5, "warnRatingBelow");
            Between(r.RecordDays, 7, 365, "recordDays");
            Between(r.SuspendDays, 1, 365, "suspendDays");
            Between(r.ProFee, 0, 10000, "proFee");
            Between(r.FreeAuctions, 0, 1000, "freeAuctions");
            Between(r.FreeAreas, 1, 100, "freeAreas");
            Between(r.ProReduction, 0, 20, "proReduction");
            Between(r.PlusFee, 0, 10000, "plusFee");
            Between(r.PlusReturnPercent, 0, 100, "plusReturnPercent");
        });
        (work.Settings.Rules, work.Settings.Phone, work.Settings.Email) = (r, input.Phone.Trim(), input.Email.Trim());
        work.History("changed the settings");
    }

    /// <summary>A failed email is tried again.</summary>
    public static async Task RetryMessage(Work work, int id)
    {
        var message = await work.Db.Messages.FindAsync(id) ?? throw DomainException.NotFound();
        if (message.State != MessageState.Failed)
            throw DomainException.NotNow("Only a message that failed can be tried again.");
        (message.State, message.Tries, message.NextTryAt, message.Error) = (MessageState.Waiting, 0, work.Now, null);
    }
}
