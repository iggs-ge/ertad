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
        var known = await work.CategoryKeys();
        var season = input.SeasonId is { } sid ? await work.Db.Seasons.AnyAsync(s => s.Id == sid) : true;
        Validation.Run(v =>
        {
            v.Text(input.Name, "name");
            v.Check(season, "seasonId", "Choose one of the seasons.");
            v.Check(!taken, "name", NameTaken);
            v.OptionalText(input.SearchWords, "searchWords");
            v.Categories([input.Category], known, "category");
            v.Text(input.Accept, "accept", Validation.MaxNote);
            if (v.Amount(input.Smallest, "smallest") && v.Amount(input.Most, "most"))
                v.Check(input.Most >= input.Smallest && input.Most % input.Smallest == 0, "most", $"Enter a multiple of {Texts.Number(input.Smallest)}.");
        });
        if (id is not null && input.Unit != product.Unit && await work.Db.Wishes.AnyAsync(w => w.ProductId == id))
            throw new DomainException(ErrorCode.InUse, "The unit cannot change any more, because households have wished for this product.");
        (product.Name, product.SearchWords, product.Category, product.Unit) = (input.Name.Trim(), input.SearchWords.Trim(), input.Category, input.Unit);
        (product.Smallest, product.Most, product.Accept, product.Active) = (input.Smallest, input.Most, input.Accept.Trim(), input.Active);
        product.SeasonId = input.SeasonId; // 8.12: counts from the next placement; groups keep their mark
        if (id is null)
            work.Db.Add(product);
        await work.Save();
        return product;
    }

    // ---- Seasons (A-9, 8.12) ----

    /// <summary>Easter offsets the admin may give: up to this many days before or after Orthodox Easter.</summary>
    public const int EasterDaysMost = 90;

    /// <summary>Saves a seasonal event and which products belong to it (a product is in one event at most: one taken from another moves here;
    /// one left out is all year again). The dates count from the next placement; groups that exist keep running.</summary>
    public static async Task<Season> SaveSeason(Work work, int? id, C.SeasonInput input)
    {
        var season = id is null ? new Season() : await work.Db.Seasons.FindAsync(id) ?? throw DomainException.NotFound();
        var name = input.Name?.Trim() ?? "";
        var taken = await work.Db.Seasons.AnyAsync(s => s.Id != id && s.Name.ToLower() == name.ToLower());
        var ids = input.ProductIds ?? [];
        var known = await work.Db.Products.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToListAsync();
        (int Month, int Day)? from = null, to = null;
        int? fromOffset = null, toOffset = null;
        Validation.Run(v =>
        {
            v.Text(input.Name, "name");
            v.Check(!taken, "name", NameTaken);
            if (input.Rule == SeasonRule.Fixed)
            {
                from = MonthDay(input.From);
                to = MonthDay(input.To);
                v.Check(from is not null, "from", "Enter a date as month and day, for example 09-01.");
                v.Check(to is not null, "to", "Enter a date as month and day, for example 12-31.");
            }
            else
            {
                fromOffset = Offset(input.From);
                toOffset = Offset(input.To);
                var range = $"Enter days from Easter, from -{EasterDaysMost} to {EasterDaysMost}, for example -21.";
                if (v.Check(fromOffset is not null, "from", range) & v.Check(toOffset is not null, "to", range))
                    v.Check(fromOffset <= toOffset, "to", "The last day cannot be before the first day.");
            }
            v.Check(ids.Count <= 200 && ids.Distinct().Count() == ids.Count && known.Count == ids.Count, "productIds", "Choose products of the catalogue, each once.");
        });
        season.Name = name;
        season.Rule = input.Rule;
        (season.FromMonth, season.FromDay, season.ToMonth, season.ToDay) = (from?.Month, from?.Day, to?.Month, to?.Day);
        (season.FromOffset, season.ToOffset) = (fromOffset, toOffset);
        if (id is null)
            work.Db.Add(season);
        await work.Save();
        await work.Db.Products.Where(p => p.SeasonId == season.Id && !ids.Contains(p.Id)).ExecuteUpdateAsync(p => p.SetProperty(x => x.SeasonId, (int?)null));
        await work.Db.Products.Where(p => ids.Contains(p.Id)).ExecuteUpdateAsync(p => p.SetProperty(x => x.SeasonId, season.Id));
        work.History($"season saved: {name}");
        return season;
    }

    private static (int Month, int Day)? MonthDay(string? text)
    {
        var parts = (text ?? "").Trim().Split('-');
        return parts.Length == 2 && int.TryParse(parts[0], out var m) && int.TryParse(parts[1], out var d) && m is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(2000, m)
            ? (m, d) : null;
    }

    private static int? Offset(string? text) =>
        int.TryParse((text ?? "").Trim(), System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var n) && Math.Abs(n) <= EasterDaysMost ? n : null;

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
        var categories = await work.CategoryRows();
        Validation.Run(v =>
        {
            v.Text(input.Name, "name");
            v.Check(input.Items.Count is > 0 and <= Validation.MaxRows, "items", $"Choose 1 to {Validation.MaxRows} products.");
            foreach (var (i, item) in input.Items.Index())
            {
                if (!v.Check(products.TryGetValue(item.ProductId, out var product), $"items[{i}].productId", "This product does not exist."))
                    continue;
                v.Check(ids.IndexOf(item.ProductId) == i, $"items[{i}].productId", "This product is there twice.");
                v.Repeats(product!, categories, $"items[{i}].productId");
                // An amount per person is rounded up for the household, so it may be smaller than the smallest amount.
                if (item.PerPerson)
                    v.Amount(item.Amount, $"items[{i}].amount");
                else
                    v.AmountOf(product!, item.Amount, $"items[{i}].amount", product!.Most); // baskets are for a home; a business multiplies on its own list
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

    /// <summary>A-4: a change of a category that exists (PUT); the key and kind stay. A new one comes only through <see cref="AddCategory"/>.</summary>
    public static async Task SaveCategory(Work work, string category, decimal percent, decimal? newSupplierLimit = null, string? name = null, string? drawing = null, bool? longLead = null)
    {
        var row = await work.Db.Categories.SingleOrDefaultAsync(c => c.Key == category) ?? throw DomainException.NotFound();
        var taken = name is not null && await work.Db.Categories.AnyAsync(c => c.Key != category && c.Name.ToLower() == name.Trim().ToLower());
        Validation.Run(v =>
        {
            CheckCategory(v, percent, newSupplierLimit, name, drawing);
            v.Check(!taken, "name", NameTaken);
        });
        var rates = await work.Db.Categories.Where(c => c.Key != category).Select(c => new ValueTuple<string, decimal>(c.Name, c.CommissionPercent)).ToListAsync();
        if (PlusRefusal(work.Rules, [.. rates, (name?.Trim() ?? row.Name, percent)]) is { } why)
            throw DomainException.Invalid("commissionPercent", why);
        row.CommissionPercent = percent;
        if (newSupplierLimit is { } limit)
            row.NewSupplierLimit = limit;
        (row.Name, row.Drawing, row.LongLead) = (name?.Trim() ?? row.Name, drawing ?? row.Drawing, longLead ?? row.LongLead);
        work.History($"commission of {category} set to {percent:0.##} %");
        await work.Save();
    }

    /// <summary>A-4 (POST): a new category as data; its key is made from the name in camelCase unless given, and never changes.</summary>
    public static async Task<Category> AddCategory(Work work, C.CategoryInput input)
    {
        var name = input.Name?.Trim() ?? "";
        var key = input.Key ?? KeyFrom(name);
        var keyTaken = await work.Db.Categories.AnyAsync(c => c.Key.ToLower() == key.ToLower());
        var nameTaken = await work.Db.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower());
        Validation.Run(v =>
        {
            v.Check(!nameTaken, "name", NameTaken);
            if (v.Check(System.Text.RegularExpressions.Regex.IsMatch(key, "^[a-z][A-Za-z]{1,39}$"), input.Key is null ? "name" : "key", "Use 2 to 40 letters (a to z) for the key."))
                v.Check(!keyTaken, input.Key is null ? "name" : "key", "This key is there already.");
            v.Check(input.Kind is not null, "kind", "Choose goods or a service.");
            v.Check(input.Drawing is not null, "drawing", "Choose a drawing.");
            CheckCategory(v, input.CommissionPercent, input.NewSupplierLimit, name, input.Drawing);
        });
        if (PlusRefusal(work.Rules, [.. await work.Db.Categories.Select(c => new ValueTuple<string, decimal>(c.Name, c.CommissionPercent)).ToListAsync(), (name, input.CommissionPercent)]) is { } why)
            throw DomainException.Invalid("commissionPercent", why);
        var row = new Category
        {
            Key = key, Name = name, Kind = input.Kind!.Value, Drawing = input.Drawing!, CommissionPercent = input.CommissionPercent, NewSupplierLimit = input.NewSupplierLimit,
            LongLead = input.LongLead ?? false,
        };
        work.Db.Add(row);
        work.History($"category {name} added at {input.CommissionPercent:0.##} %");
        await work.Save();
        return row;
    }

    private static void CheckCategory(Validation v, decimal percent, decimal? newSupplierLimit, string? name, string? drawing)
    {
        v.Check(percent is >= 0 and <= 20 && decimal.Round(percent, 2) == percent, "commissionPercent", "Enter 0 to 20 %, with at most 2 decimals.");
        v.Check(newSupplierLimit is not { } l || l is > 0 and <= 100000 && decimal.Round(l, 2) == l, "newSupplierLimit", "Enter an amount above 0.");
        if (name is not null)
            v.Text(name, "name", Validation.MaxName);
        v.Check(drawing is null || Categories.Drawings.Contains(drawing), "drawing", "Choose a drawing from the list.");
    }

    /// <summary>"Garden and tools" → "gardenAndTools"; letters only.</summary>
    private static string KeyFrom(string name)
    {
        var words = System.Text.RegularExpressions.Regex.Split(name, "[^A-Za-z]+").Where(w => w.Length > 0).ToList();
        return string.Concat(words.Select((w, i) => i == 0 ? w.ToLowerInvariant() : char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
    }

    /// <summary>Counts for auctions that open and periods that start later (A-7): groups and periods keep their copy.</summary>
    public static async Task SaveSettings(Work work, C.SettingsInput input)
    {
        var r = input.Rules;
        Validation.Run(v =>
        {
            v.Phone(input.Phone);
            v.Text(input.Phone, "phone", Validation.MaxPhone);
            v.Email(input.Email);
            void Between(decimal value, decimal min, decimal max, string field) => v.Check(value >= min && value <= max, $"rules.{field}", $"Enter {min} to {max}.");
            Between(r.CloseDaysBefore, 2, 13, "closeDaysBefore");
            Between(r.CloseDaysBeforeLongLead, r.CloseDaysBefore, 27, "closeDaysBeforeLongLead");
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
            Between(r.FreeWins, 0, 1000, "freeWins");
            Between(r.FreeWinFrom, 0, 100000, "freeWinFrom");
            Between(r.MinGroupValue, 0, 100000, "minGroupValue");
            Between(r.PlusCapFees, 1, 1000, "plusCapFees");
            Between(r.FreeAreas, 1, 100, "freeAreas");
            Between(r.ProReduction, 0, 20, "proReduction");
            Between(r.PlusFee, 0, 10000, "plusFee");
            Between(r.PlusReturnPercent, 0, 100, "plusReturnPercent");
            Between(r.CeilingMarginPercent, 0, 50, "ceilingMarginPercent");
            Between(r.BidFloorPercent, 1, 90, "bidFloorPercent");
            Between(r.ConfirmBelowPercent, 1, 90, "confirmBelowPercent");
            Between(r.PartAnswerHours, 1, 168, "partAnswerHours");
            Between(r.ClaimHalfFrom, 1, 100, "claimHalfFrom");
            Between(r.ClaimRefuseFrom, 1, 100, "claimRefuseFrom");
            v.Check(r.ClaimHalfFrom <= r.ClaimRefuseFrom, "rules.claimHalfFrom", "Half can only come before refused.");
            Between(r.SupplierLostHouseholds, 1, 100, "supplierLostHouseholds");
            Between(r.NewSupplierDeliveries, 0, 100, "newSupplierDeliveries");
            Between(r.FreeExtraWinFee, 0, 1000, "freeExtraWinFee");
            // version 5 (TECHNICAL.md 7): the same ranges as the admin's form where it names them; a count that something needs is at least 1
            Between(r.MinCommission, 0, 100, "minCommission");
            Between(r.EarlyPayoutPercent, 1, 90, "earlyPayoutPercent");
            Between(r.EarlyFeePercent, 0, 10, "earlyFeePercent");
            Between(r.EarlyFeeProPercent, 0, 10, "earlyFeeProPercent");
            Between(r.EarlyMinDone, 0, 1000, "earlyMinDone");
            Between(r.BusinessMostTimes, 1, 100, "businessMostTimes");
            Between(r.BusinessPlusFee, 0, 10000, "businessPlusFee");
            Between(r.NewPayerLimit, 0, 100000, "newPayerLimit");
            Between(r.NewPayerConfirmed, 0, 100, "newPayerConfirmed");
            Between(r.PayerDisputesStop, 1, 100, "payerDisputesStop");
            Between(r.CaptainMinNeighbours, 1, 100, "captainMinNeighbours");
            Between(r.CaptainMinOrders, 0, 100000, "captainMinOrders");
            Between(r.HandOnHours, 1, 168, "handOnHours");
            Between(r.ServiceMinHouseholds, 1, 100, "serviceMinHouseholds");
            Between(r.PublicMinHouseholds, 2, 100, "publicMinHouseholds");
            Between(r.ReferenceDays, 1, 730, "referenceDays");
            Between(r.ReceiptDays, 1, 365, "receiptDays");
            Between(r.ReceiptMinHouseholds, 1, 100, "receiptMinHouseholds");
            Between(r.ReceiptOutlierPercent, 1, 100, "receiptOutlierPercent");
            Between(r.ReceiptBandPercent, 1, 100, "receiptBandPercent");
            Between(r.SuspendMissedFrom, 1, 1000, "suspendMissedFrom");
            Between(r.SuspendMissedPercent, 0, 100, "suspendMissedPercent");
            Between(r.SuspendMinRatedOrders, 1, 100, "suspendMinRatedOrders");
            Between(r.FeeTakePercent, 0, 10, "feeTakePercent");
            Between(r.FeeForeignPercent, 0, 10, "feeForeignPercent");
            Between(r.FeeOperation, 0, 10, "feeOperation");
        });
        if (PlusRefusal(r, await work.Db.Categories.Select(c => new ValueTuple<string, decimal>(c.Name, c.CommissionPercent)).ToListAsync()) is { } why)
            throw new DomainException(ErrorCode.Invalid, why)
            {
                Errors = new() { [!r.CommissionOn ? "rules.plusOn" : r.PlusReturnPercent <= 0 ? "rules.plusReturnPercent" : "rules.proReduction"] = [why], ["rules.feeTakePercent"] = [why] },
            };
        (work.Settings.Rules, work.Settings.Phone, work.Settings.Email) = (r, input.Phone.Trim(), input.Email.Trim());
        work.History("changed the settings");
    }

    /// <summary>The sentence when the Plus rule (P-18) would break, else null (12.2).</summary>
    public static string? PlusRefusal(Rules r, IReadOnlyCollection<(string Name, decimal Percent)> rates)
    {
        if (Money.PlusFits(r, rates.Select(c => c.Percent)))
            return null;
        if (!r.CommissionOn)
            return "Plus needs commission on.";
        if (r.PlusReturnPercent <= 0)
            return "Plus needs a return above 0 %.";
        var least = r.PlusReturnPercent + r.ProReduction + r.FeeTakePercent;
        return $"Plus returns {Texts.Number(r.PlusReturnPercent)} % and the take fee is {Texts.Number(r.FeeTakePercent)} %, so with the Pro reduction of {Texts.Number(r.ProReduction)} {(r.ProReduction == 1 ? "point" : "points")} every category needs at least {Texts.Number(least)} %: "
            + string.Join(", ", rates.Where(c => c.Percent < least).OrderBy(c => c.Name).Select(c => $"{c.Name} ({Texts.Number(c.Percent)} %)")) + ".";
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
