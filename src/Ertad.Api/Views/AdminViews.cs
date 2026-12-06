using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using C = Ertad.Contract;

namespace Ertad.Views;

/// <summary>What the admin sees (TECHNICAL.md 16): all, read. Household address and phone only on supplier order pages and problems.</summary>
public static class AdminViews
{
    private const int Newest = 50;

    // ---- Overview ----

    public static async Task<C.Overview> Overview(View v, DateOnly? fromDay, DateOnly? toDay)
    {
        var to = toDay ?? v.Today;
        var from = fromDay ?? to.AddDays(-29);
        var (start, end) = (Calendar.StartOf(from), Calendar.EndOf(to));
        var payments = await v.Db.Payments.Where(p => p.State == PaymentState.Succeeded && p.CreatedAt >= start && p.CreatedAt < end).Select(p => new { p.Kind, p.Amount, p.SupplierId, p.HouseholdId })
            .ToListAsync();
        decimal Sum(PaymentKind kind) => payments.Where(p => p.Kind == kind).Sum(p => p.Amount);
        var ended = await v.Db.Groups.Where(g => g.EndedAt >= start && g.EndedAt < end || g.OrderedAt >= start && g.OrderedAt < end).Select(g => new { g.State, g.StopReason, g.OrderedAt }).ToListAsync();
        var auctions = await v.Db.Groups.Where(g => g.EndsAt >= start && g.EndsAt < end && g.Rules != null).Select(g => g.Id).ToListAsync();
        var bids = await v.Db.Bids.CountAsync(b => auctions.Contains(b.GroupId));
        var commission = await v.Db.Orders.Where(o => o.PaidOutAt >= start && o.PaidOutAt < end).SumAsync(o => o.Commission ?? 0);
        var saved = (await Savings.Rows(v, null, start, end)).Where(r => r.Kind == C.SavingsKind.Order).Sum(r => r.Saved ?? 0);
        var plans = payments.Where(p => p.Kind == PaymentKind.Charge && p.SupplierId != null).Sum(p => p.Amount);
        var plusFees = payments.Where(p => p.Kind == PaymentKind.Charge && p.HouseholdId != null).Sum(p => p.Amount);
        var returns = Sum(PaymentKind.PlusReturn);
        return new C.Overview(from, to,
        [
            new(C.NumberKey.HouseholdsWithOrder, "Households with an order", await v.Db.Orders.Where(o => o.TakenAt >= start && o.TakenAt < end).Select(o => o.HouseholdId).Distinct().CountAsync(), C.NumberUnit.Number, "Households whose money was taken in this time."),
            new(C.NumberKey.GroupsOrdered, "Groups ordered", ended.Count(g => g.OrderedAt >= start && g.OrderedAt < end), C.NumberUnit.Number, "Groups whose orders were placed in this time."),
            new(C.NumberKey.GroupsStopped, "Groups stopped", ended.Count(g => g.State == GroupState.Stopped), C.NumberUnit.Number, "Groups that stopped in this time, for any reason."),
            new(C.NumberKey.BidsPerAuction, "Bids per auction", auctions.Count == 0 ? 0 : Math.Round((decimal)bids / auctions.Count, 1), C.NumberUnit.Number, "Suppliers that bid, per auction that ended in this time."),
            new(C.NumberKey.SuppliersActive, "Suppliers active", await v.Db.Suppliers.CountAsync(s => s.State == SupplierState.Active), C.NumberUnit.Number, "Now."),
            new(C.NumberKey.SuppliersSuspended, "Suppliers suspended", await v.Db.Suppliers.CountAsync(s => s.State == SupplierState.Suspended), C.NumberUnit.Number, "Now."),
            new(C.NumberKey.Taken, "Taken", Sum(PaymentKind.Take), C.NumberUnit.Money, "Money taken from households at the pay deadlines."),
            new(C.NumberKey.Refunded, "Refunded", Sum(PaymentKind.Refund), C.NumberUnit.Money, "Refunds to households, without Plus returns."),
            new(C.NumberKey.PaidOut, "Paid out", Sum(PaymentKind.Payout), C.NumberUnit.Money, "Payouts to suppliers."),
            new(C.NumberKey.Saved, "Saved by households", saved, C.NumberUnit.Money, "Shop price minus price, times the amount kept, of orders paid out in this time."),
        ],
            [.. ended.Where(g => g.StopReason is not null).GroupBy(g => g.StopReason!.Value).Select(g => new C.StopCount(g.Key, g.Count())).OrderByDescending(s => s.Count)],
            new C.Revenue(commission, plans, plusFees, -returns, commission + plans + plusFees - returns,
                "Commission of orders paid out, plus plan and Plus fees charged, minus Plus returns. All through the test provider."));
    }

    // ---- Cases ----

    public static async Task<List<C.Case>> Cases(View v)
    {
        var cases = new List<C.Case>();
        var problems = await v.Db.Problems.AsNoTracking().Include(p => p.Order.Group.Product).Include(p => p.Order.Household).Include(p => p.Order.SupplierOrder!.Supplier)
            .Where(p => p.State == ProblemState.Disputed).ToListAsync();
        cases.AddRange(problems.Select(p => new C.Case(CaseKind.DisputedProblem, p.Id, p.AnsweredAt ?? p.CreatedAt, $"Disputed problem: {p.Order.Group.Product.Name}",
            $"{p.Order.Household.Name} reports {Texts.Amount(p.Quantity, p.Order.Group.Product.Unit)}; {p.Order.SupplierOrder!.Supplier.Name} disputes it.", p.DecideUntil, $"/admin/cases",
            new C.CaseProblem(p.OrderId, p.Order.Group.Product.Name, p.Order.Household.Name, p.Order.SupplierOrder.Supplier.Name, p.Quantity,
                Math.Min(Money.Line(p.Order.Price, p.Quantity), p.Order.Total - p.Order.Refunded), p.Text, p.SupplierReason ?? ""), null)));
        cases.AddRange((await v.Db.PasswordRequests.AsNoTracking().Where(r => r.DoneAt == null).ToListAsync()).Select(r => new C.Case(CaseKind.PasswordRequest, r.Id, r.CreatedAt,
            "Password request", $"{r.Email} asks for a new password. Make a password link and give it to the person.", null, null, null, null, r.Email)));
        var free = await v.Db.Wishes.AsNoTracking().Include(w => w.Household.Area).Where(w => w.State == WishState.Waiting && w.ProductId == null).ToListAsync();
        cases.AddRange(free.Select(w => new C.Case(CaseKind.FreeText, w.Id, w.CreatedAt, $"Wish: \"{w.FreeText}\"", "Match it to a product, or say that we cannot get it.", null, "/admin/catalogue",
            null, new C.CaseWish(w.FreeText!, w.FreeAmount, w.Household.Name, w.Household.Area.Name))));
        var waiting = await v.Db.Groups.AsNoTracking().Include(g => g.Product).Include(g => g.Area).Where(g => g.State == GroupState.Open && g.WaitingFor != null).ToListAsync();
        cases.AddRange(waiting.Select(g => new C.Case(g.WaitingFor == WaitingFor.NoSupplier ? CaseKind.NoSupplier : CaseKind.NoPriceLimit, g.Id, g.OpensAt,
            $"{g.Product.Name}, {g.Area.Name}: {Texts.Waiting(g.WaitingFor!.Value)}", $"Delivery {Texts.Day(g.Day)}. The group stops at {Texts.Time(g.ClosesAt)} without an auction.", null, $"/g/{g.Code}", null, null)));
        var old = v.Today.AddDays(-v.Rules.ShopPriceDays);
        var products = await v.Db.Products.AsNoTracking().Where(p => v.Db.Groups.Any(g => g.ProductId == p.Id && (g.State == GroupState.Open || g.State == GroupState.Auction))
            && !v.Db.ShopPrices.Any(s => s.ProductId == p.Id && s.SeenOn >= old)).ToListAsync();
        cases.AddRange(products.Select(p => new C.Case(CaseKind.OldShopPrice, p.Id, v.Now, $"{p.Name}: no recent shop price", $"Add a shop price of the last {v.Rules.ShopPriceDays} days, so that the ceiling and the savings can use it.",
            null, "/admin/catalogue", null, null)));
        var failed = await Ertad.Payments.Payments.Open(v.Db).AsNoTracking().ToListAsync();
        cases.AddRange(failed.Select(p => new C.Case(CaseKind.FailedPayment, p.Id, p.CreatedAt, $"Failed {p.Kind}: {Texts.Money(p.Amount)}", p.Error ?? "The test provider refused it.", null, "/admin/payments", null, null)));
        var mails = await v.Db.Messages.Where(m => m.State == MessageState.Failed)
            .Select(m => new { m.Id, m.CreatedAt, m.SupplierId, m.Subject, m.Error, Name = v.Db.Suppliers.Where(s => s.Id == m.SupplierId).Select(s => s.Name).First() }).ToListAsync();
        cases.AddRange(mails.Select(m => new C.Case(CaseKind.FailedEmail, m.Id, m.CreatedAt, $"Email to {m.Name} failed", $"{m.Subject}: {m.Error}", null, $"/admin/suppliers/{m.SupplierId}", null, null)));
        var errors = await v.Db.JobErrors.AsNoTracking().OrderBy(e => e.Key).ToListAsync();
        cases.AddRange(errors.Select((e, i) => new C.Case(CaseKind.SystemError, i + 1, e.At, $"A step of the worker failed: {e.Key}", e.Text, null, null, null, null)));
        return [.. cases.OrderBy(c => c.At).ThenBy(c => c.Kind).ThenBy(c => c.Id)];
    }

    // ---- Suppliers ----

    public static async Task<List<C.AdminSupplierRow>> Suppliers(View v)
    {
        var suppliers = await v.Db.Suppliers.AsNoTracking().OrderBy(s => s.Name).ToListAsync();
        var rows = new List<C.AdminSupplierRow>();
        foreach (var s in suppliers)
            rows.Add(new C.AdminSupplierRow(s.Id, s.Name, s.CompanyCode, await BidFlow.PlanOf(v.Db, s.Id, v.Now), s.State, await SupplierViews.Record(v, s), Calendar.Day(s.TermsAt)));
        return rows;
    }

    public static async Task<C.AdminSupplier> Supplier(View v, int id)
    {
        var s = await v.Db.Suppliers.AsNoTracking().Include(x => x.User).SingleOrDefaultAsync(x => x.Id == id) ?? throw DomainException.NotFound();
        var bids = await v.Db.Bids.Where(b => b.SupplierId == id).OrderByDescending(b => b.PlacedAt).Take(Newest)
            .Select(b => new C.AdminBid(b.GroupId, b.Group.Product.Name, b.Group.Area.Name, b.Group.Day, b.State, b.Price, b.PlacedAt)).ToListAsync();
        var orders = await v.Db.SupplierOrders.AsNoTracking().Include(so => so.Group.Product).Include(so => so.Group.Area).Include(so => so.Bid)
            .Where(so => so.SupplierId == id).OrderByDescending(so => so.Id).Take(Newest).ToListAsync();
        var ids = orders.Select(o => o.Id).ToList();
        var memberOrders = (await v.Db.Orders.AsNoTracking().Where(o => ids.Contains(o.SupplierOrderId!.Value)).ToListAsync()).ToLookup(o => o.SupplierOrderId!.Value);
        var history = await v.Db.History.Where(h => h.SupplierId == id).OrderByDescending(h => h.Id).Take(Newest).Select(h => new C.AdminHistory(h.CreatedAt, h.Text)).ToListAsync();
        return new C.AdminSupplier(s.Id, s.Name, s.CompanyCode, await BidFlow.PlanOf(v.Db, s.Id, v.Now), s.State, await SupplierViews.Record(v, s), Calendar.Day(s.TermsAt),
            s.Contact, s.User.Email ?? "", s.Phone, await SupplierViews.Profile(v, s.Id), s.PayoutRef is not null, bids,
            [.. orders.Select(so =>
            {
                var counted = memberOrders[so.Id].Where(o => o.State != OrderState.Released).ToList();
                var kept = counted.Sum(o => o.Kept);
                var commission = counted.Sum(o => o.Commission ?? Money.Commission(o.Kept, so.Bid.CommissionPercent));
                return new C.SupplierOrderRow(so.Id, so.GroupId, Map.Product(so.Group.Product), so.Group.Area.Name, so.State, so.BidId != so.Group.WinningBidId, so.Quantity, counted.Count,
                    so.Price, kept, commission, kept - commission, so.Bid.DeliveryDay, WishFlow.Ways(so.Bid), so.AcceptUntil, new C.Status(Tone.Neutral, so.State.ToString()));
            })], history);
    }

    // ---- Catalogue, areas, payments, settings ----

    public static async Task<List<C.CategoryRow>> Categories(View v) =>
        await v.Db.Categories.OrderBy(c => c.Key).Select(c => new C.CategoryRow(c.Key, c.CommissionPercent, v.Db.Products.Count(p => p.Category == c.Key))).ToListAsync();

    public static async Task<List<C.ProductRow>> Products(View v, int? id = null)
    {
        var from = v.Today.AddDays(-v.Rules.ShopPriceDays);
        var rows = await v.Db.Products.AsNoTracking().Where(p => id == null || p.Id == id).OrderBy(p => p.Category).ThenBy(p => p.Name).ThenBy(p => p.Id).Select(p => new
        {
            p, Fixed = v.Db.Wishes.Any(w => w.ProductId == p.Id), Open = v.Db.Groups.Count(g => g.ProductId == p.Id && (g.State == GroupState.Open || g.State == GroupState.Auction)),
            Shop = v.Db.ShopPrices.Where(s => s.ProductId == p.Id).OrderByDescending(s => s.SeenOn).ThenByDescending(s => s.Id).FirstOrDefault(),
        }).ToListAsync();
        return [.. rows.Select(r => new C.ProductRow(r.p.Name, r.p.SearchWords, r.p.Category, r.p.Unit, r.p.Smallest, r.p.Most, r.p.Accept, r.p.Active, r.p.Id, r.Fixed,
            Map.ShopPrice(r.Shop?.Price, r.Shop?.Source, r.Shop?.SeenOn), r.Shop is null || r.Shop.SeenOn < from, r.Open))];
    }

    public static async Task<List<C.ShopPriceRow>> ShopPrices(View v, int productId)
    {
        if (!await v.Db.Products.AnyAsync(p => p.Id == productId))
            throw DomainException.NotFound();
        return await v.Db.ShopPrices.Where(s => s.ProductId == productId).OrderByDescending(s => s.SeenOn).ThenByDescending(s => s.Id)
            .Select(s => new C.ShopPriceRow(s.Price, s.Source, s.SeenOn, s.Id, true)).ToListAsync();
    }

    public static async Task<List<C.BasketRow>> Baskets(View v, int? id = null) =>
        [.. (await v.Db.Baskets.AsNoTracking().Include(b => b.Items).ThenInclude(i => i.Product).Where(b => id == null || b.Id == id).OrderBy(b => b.Sort).ToListAsync())
            .Select(b => new C.BasketRow(b.Id, b.Name, b.Rhythm, b.SuggestFor, [.. b.Items.OrderBy(i => i.Id).Select(i => new C.BasketRowItem(Map.Product(i.Product), i.Amount, i.PerPerson))]))];

    public static async Task<List<C.AreaRow>> Areas(View v, int? id = null)
    {
        var served = (await v.Db.Suppliers.Select(s => s.AreaIds).ToListAsync()).SelectMany(a => a).ToList();
        return [.. (await v.Db.Areas.AsNoTracking().Where(a => id == null || a.Id == id).OrderBy(a => a.Id)
            .Select(a => new { a, Fixed = v.Db.Groups.Any(g => g.AreaId == a.Id), Homes = v.Db.Households.Count(h => h.AreaId == a.Id && h.ClosedAt == null) }).ToListAsync())
            .Select(x => new C.AreaRow(x.a.Id, x.a.Name, x.a.FirstDeliveryDay, x.Fixed, x.Homes, served.Count(i => i == x.a.Id)))];
    }

    public static async Task<List<C.PaymentRow>> Payments(View v, PaymentState? state, int limit, int? id = null)
    {
        var rows = await v.Db.Payments.AsNoTracking().Where(p => (state == null || p.State == state) && (id == null || p.Id == id)).OrderByDescending(p => p.Id).Take(Math.Clamp(limit, 1, 1000))
            .Select(p => new
            {
                p, Supplier = v.Db.Suppliers.Where(s => s.Id == p.SupplierId).Select(s => s.Name).FirstOrDefault(),
                Household = v.Db.Households.Where(h => h.Id == p.HouseholdId).Select(h => h.Name).FirstOrDefault(),
            }).ToListAsync();
        var open = await Ertad.Payments.Payments.Open(v.Db).Select(p => p.Id).ToListAsync();
        return [.. rows.Select(r => new C.PaymentRow(r.p.Id, r.p.Kind, r.p.State, r.p.Amount, r.p.Key, r.p.ProviderRef, r.p.Error, r.p.CreatedAt, r.p.OrderId, r.p.SupplierId, r.Supplier, r.Household,
            open.Contains(r.p.Id) && r.p.Kind is PaymentKind.Refund or PaymentKind.PlusReturn or PaymentKind.Payout, Ertad.Payments.TestProvider.Label))];
    }

    public static C.SettingsPage Settings(View v) => new(v.Rules, v.Settings.Phone, v.Settings.Email, v.EmailSetUp, "Counts for auctions that open and periods that start later.");
}
