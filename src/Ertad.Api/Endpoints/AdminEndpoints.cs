using Ertad.Contract;
using Ertad.Data;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Endpoints;

/// <summary>TECHNICAL.md chapter 16: the small admin role. It sees all, decides disputes, suspends and lifts, keeps the catalogue and the rules.</summary>
public static class AdminEndpoints
{
    public static void MapAdmin(this RouteGroupBuilder api)
    {
        var admin = api.MapGroup("/admin").RequireAuthorization(Access.Admin);
        admin.MapGet("/overview", (Call call, DateOnly? from, DateOnly? to) => call.Read(v => AdminViews.Overview(v, from, to)));

        // ---- Cases ----
        admin.MapGet("/cases", (Call call) => call.Read(AdminViews.Cases));
        admin.MapPost("/cases/problems/{id:int}/decide", (Call call, int id, DecideInput input) => OnCase(call, work =>
            ProblemFlow.DecideCase(work, id, input.Quantity, input.Reason)));
        admin.MapPost("/cases/password-requests/{id:int}/done", (Call call, int id) => OnCase(call, work => HouseholdFlow.PasswordRequestDone(work, id)));
        admin.MapPost("/cases/mismatches/{id:int}/done", (Call call, int id) => OnCase(call, work => Reconcile.Done(work, id)));
        admin.MapPost("/cases/wishes/{id:int}/match", (Call call, int id, MatchInput input) => OnCase(call, async work =>
        {
            var product = await work.Db.Products.SingleOrDefaultAsync(p => p.Id == input.ProductId && p.Active) ?? throw DomainException.Invalid("productId", "Choose a product that we offer.");
            await WishFlow.Match(work, await FreeWish(work, id), product, input.Amount);
        }));
        admin.MapPost("/cases/wishes/{id:int}/cannot-get", (Call call, int id, TextAnswer input) => OnCase(call, async work => await WishFlow.CannotGet(work, await FreeWish(work, id), input.Text)));

        // ---- Suppliers ----
        admin.MapGet("/suppliers", (Call call) => call.Read(AdminViews.Suppliers));
        admin.MapGet("/suppliers/{id:int}", (Call call, int id) => call.Read(v => AdminViews.Supplier(v, id)));
        admin.MapPost("/suppliers/{id:int}/suspend", (Call call, int id, ReasonInput input) => OnSupplier(call, id, (work, s) =>
        {
            Validation.Run(v => v.Text(input.Reason, "reason", Validation.MaxText));
            if (s.State == SupplierState.Suspended)
                throw DomainException.NotNow("This supplier is suspended already.");
            return SupplierFlow.Suspend(work, s, input.Reason.Trim(), byAdmin: true);
        }));
        admin.MapPost("/suppliers/{id:int}/lift", (Call call, int id) => OnSupplier(call, id, (work, s) => SupplierFlow.Lift(work, s, byAdmin: true)));

        // ---- Catalogue ----
        admin.MapGet("/categories", (Call call) => call.Read(AdminViews.Categories));
        admin.MapPost("/categories", (Call call, CategoryInput input) => call.Save(async (work, look) =>
        {
            await CatalogueFlow.AddCategory(work, input);
            return await AdminViews.Categories(await look());
        }));
        admin.MapPut("/categories/{category}", (Call call, string category, CategoryInput input) => call.Save(async (work, look) =>
        {
            await CatalogueFlow.SaveCategory(work, category, input.CommissionPercent, input.NewSupplierLimit, input.Name, input.Drawing, input.LongLead);
            return await AdminViews.Categories(await look());
        }));
        admin.MapGet("/seasons", (Call call) => call.Read(AdminViews.Seasons));
        admin.MapPost("/seasons", (Call call, SeasonInput input) => call.Save(async (work, look) =>
        {
            await CatalogueFlow.SaveSeason(work, null, input);
            return await AdminViews.Seasons(await look());
        }));
        admin.MapPut("/seasons/{id:int}", (Call call, int id, SeasonInput input) => call.Save(async (work, look) =>
        {
            await CatalogueFlow.SaveSeason(work, id, input);
            return await AdminViews.Seasons(await look());
        }));
        admin.MapGet("/products",(Call call) => call.Read(v => AdminViews.Products(v)));
        admin.MapPost("/products", (Call call, ProductInput input) => call.Save(async (work, look) =>
        {
            var product = await CatalogueFlow.SaveProduct(work, null, input);
            return (await AdminViews.Products(await look(), product.Id)).Single();
        }));
        admin.MapPut("/products/{id:int}", (Call call, int id, ProductInput input) => call.Save(async (work, look) =>
        {
            await CatalogueFlow.SaveProduct(work, id, input);
            return (await AdminViews.Products(await look(), id)).Single();
        }));
        admin.MapGet("/products/{id:int}/shop-prices", (Call call, int id) => call.Read(v => AdminViews.ShopPrices(v, id)));
        admin.MapPost("/products/{id:int}/shop-prices", (Call call, int id, ShopPriceInput input) => call.Save(async (work, look) =>
        {
            await CatalogueFlow.AddShopPrice(work, id, input);
            return await AdminViews.ShopPrices(await look(), id);
        }));
        admin.MapDelete("/shop-prices/{id:int}", (Call call, int id) => call.Save(async (work, look) =>
        {
            await CatalogueFlow.RemoveShopPrice(work, id);
            return new Nothing();
        }));
        admin.MapGet("/baskets", (Call call) => call.Read(v => AdminViews.Baskets(v)));
        admin.MapPut("/baskets/{id:int}", (Call call, int id, BasketInput input) => call.Save(async (work, look) =>
        {
            await CatalogueFlow.SaveBasket(work, id, input);
            return (await AdminViews.Baskets(await look(), id)).Single();
        }));
        admin.MapGet("/areas", (Call call) => call.Read(v => AdminViews.Areas(v)));
        admin.MapPost("/areas", (Call call, AreaInput input) => call.Save(async (work, look) =>
        {
            var area = await CatalogueFlow.SaveArea(work, null, input);
            return (await AdminViews.Areas(await look(), area.Id)).Single();
        }));
        admin.MapPut("/areas/{id:int}", (Call call, int id, AreaInput input) => call.Save(async (work, look) =>
        {
            await CatalogueFlow.SaveArea(work, id, input);
            return (await AdminViews.Areas(await look(), id)).Single();
        }));

        // ---- Payments, settings, people ----
        admin.MapGet("/payments", (Call call, Pick<PaymentState>? state, DateOnly? day, int limit = 200) => call.Read(v => AdminViews.PaymentsPage(v, new Ertad.Payments.TestProvider(v.Db), state?.Value, limit, day)));
        admin.MapPost("/payments/orders/{orderId:int}/dispute", (Call call, int orderId, DisputeInput input) => call.Save(async (work, look) =>
        {
            await DisputeFlow.Open(work, orderId, input.Amount, input.Kind);
            var v = await look();
            return await AdminViews.PaymentsPage(v, new Ertad.Payments.TestProvider(v.Db), null, 200);
        }));
        admin.MapPost("/payments/disputes/{id:int}/decide", (Call call, int id, DisputeDecision input) => call.Save(async (work, look) =>
        {
            await DisputeFlow.Decide(work, id, input.ForSupplier);
            var v = await look();
            return await AdminViews.PaymentsPage(v, new Ertad.Payments.TestProvider(v.Db), null, 200);
        }));
        admin.MapPost("/payments/{id:int}/retry", (Call call, int id) => call.Save(async (work, look) =>
        {
            await OrderFlow.RetryPayment(work, id);
            return (await AdminViews.Payments(await look(), null, 1, id)).Single();
        }));
        admin.MapGet("/settings", (Call call) => call.Read(v => Task.FromResult(AdminViews.Settings(v))));
        admin.MapPut("/settings", (Call call, SettingsInput input) => call.Save(async (work, look) =>
        {
            await CatalogueFlow.SaveSettings(work, input);
            await work.Save();
            return AdminViews.Settings(await look());
        }));
        admin.MapPost("/password-link", (Call call, EmailInput input) => call.Save(async (work, look) =>
        {
            var email = input.Email.Trim().ToLowerInvariant();
            var user = await work.Db.Users.SingleOrDefaultAsync(u => u.Email == email && u.DeletedAt == null && u.Role != Role.Admin)
                ?? throw DomainException.Invalid("email", "There is no member or supplier with this email.");
            var (path, expires) = await HouseholdFlow.PasswordLink(work, user);
            return new LinkAnswer(path, expires);
        }));
        admin.MapGet("/households/{id:int}", (Call call, int id) => call.Read(v => AdminViews.Household(v, id)));
        admin.MapPost("/clock", DemoClock.MoveAsync);
    }

    private static async Task<Data.Wish> FreeWish(Work work, int id) =>
        await work.Db.Wishes.Include(w => w.Household).SingleOrDefaultAsync(w => w.Id == id && w.ProductId == null) ?? throw DomainException.NotFound();

    private static Task<IResult> OnCase(Call call, Func<Work, Task> action) => call.Save(async (work, look) =>
    {
        await action(work);
        return await AdminViews.Cases(await look());
    });

    private static Task<IResult> OnSupplier(Call call, int id, Func<Work, Data.Supplier, Task> action) => call.Save(async (work, look) =>
    {
        await action(work, await work.SupplierRow(id));
        return await AdminViews.Supplier(await look(), id);
    });
}
