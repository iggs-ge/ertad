using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;
using Supplier = Ertad.Data.Supplier;

namespace Ertad.Endpoints;

/// <summary>TECHNICAL.md chapter 15. Everything starts from the supplier of the signed-in user; what it may not see is a 404.</summary>
public static class SupplierEndpoints
{
    public static void MapSupplier(this RouteGroupBuilder api)
    {
        var supplier = api.MapGroup("/supplier").RequireAuthorization(Access.Supplier);

        // ---- Auctions (S-2, S-3) ----
        supplier.MapGet("/auctions", (Call call) => call.Read(SupplierViews.AuctionsPage));
        supplier.MapGet("/auctions/{groupId:int}", (Call call, int groupId) => call.Read(v => SupplierViews.AuctionPage(v, groupId)));
        supplier.MapPost("/auctions/{groupId:int}/preview", (Call call, int groupId, BidInput input) => call.PreviewSupplier(async (work, s, look) =>
        {
            var group = await VisibleGroup(work, groupId);
            var active = await BidFlow.Active(work, group);
            var limits = await BidFlow.Limits(work.Db, group, active);
            var own = active.SingleOrDefault(b => b.SupplierId == s.Id);
            var removed = own is null ? [] : input.Steps.Except(Auction.KeptSteps(input.Price, input.Steps)).ToList();
            string? refusal = null;
            try
            {
                await BidFlow.Place(work, group, s, input);
            }
            catch (DomainException e) when (e.Code != ErrorCode.Invalid)
            {
                refusal = e.Message;
            }
            var steps = own is null ? input.Steps : [.. Auction.KeptSteps(input.Price, input.Steps)];
            var priceNow = Money.PriceAt(input.Price, steps, limits.Quantity);
            var total = Money.Line(priceNow, limits.Quantity);
            var commission = Money.Commission(total, own?.CommissionPercent ?? await BidFlow.RateFor(work.Db, group, s.Id, work.Now));
            return new BidPreview(priceNow, total, commission, Money.Payout(total, commission), removed, refusal);
        }));
        supplier.MapPost("/auctions/{groupId:int}/bid", (Call call, int groupId, BidInput input) => call.SaveSupplier(async (work, s, look) =>
        {
            await BidFlow.Place(work, await VisibleGroup(work, groupId), s, input);
            return await SupplierViews.AuctionPage(await look(), groupId);
        }));

        // ---- Orders (S-4) ----
        supplier.MapGet("/orders", (Call call) => call.Read(SupplierViews.OrderLists));
        supplier.MapGet("/orders/{id:int}", (Call call, int id) => call.Read(v => SupplierViews.OrderPage(v, id)));
        supplier.MapPost("/orders/{id:int}/accept", (Call call, int id) => OnOrder(call, id, (work, so, s) => SupplierOrderFlow.Accept(work, so, s)));
        supplier.MapPost("/orders/{id:int}/decline", (Call call, int id) => OnOrder(call, id, (work, so, s) => SupplierOrderFlow.Decline(work, so, s)));
        supplier.MapPost("/orders/{id:int}/cannot-deliver", (Call call, int id, ReasonInput input) => OnOrder(call, id, (work, so, _) => SupplierOrderFlow.CannotDeliver(work, so, input.Reason)));

        // ---- Handover (S-4.3) ----
        supplier.MapGet("/codes/{code}", async (Call call, string code, CodeGuard guard) =>
        {
            var hit = await call.ReadAsync(async v =>
            {
                guard.Check(v.Supplier!.Id);
                var found = await SupplierViews.Code(v, code.Trim());
                if (found is null)
                    guard.Wrong(v.Supplier.Id);
                return found;
            });
            return hit is null ? ProblemDocument.From(new DomainException(ErrorCode.WrongCode, "This code is not one of your orders to hand over.")) : Call.Answer(hit);
        });
        supplier.MapPost("/deliveries/{orderId:int}/handover", (Call call, int orderId, HandoverInput input, CodeGuard guard) => call.SaveSupplier<object>(async (work, s, look) =>
        {
            guard.Check(s.Id);
            var order = await OrderFlow.Load(work, orderId);
            switch (await OrderFlow.Handover(work, order, input.Code.Trim(), input.Delivered))
            {
                case HandoverResult.WrongCode:
                    guard.Wrong(s.Id);
                    return new Refused(new DomainException(ErrorCode.WrongCode, "This is not the code of this order. Ask the household for the code on its order page."));
                case HandoverResult.TooManyTries:
                    return new Refused(new DomainException(ErrorCode.TooManyTries, "Too many wrong codes for this order. Use \"Handed over without code\"."));
            }
            return await SupplierViews.OrderPage(await look(), order.SupplierOrderId!.Value);
        }));
        supplier.MapPost("/deliveries/{orderId:int}/without-code", (Call call, int orderId) => OnDelivery(call, orderId, OrderFlow.WithoutCode));
        supplier.MapPost("/deliveries/{orderId:int}/nobody-home", (Call call, int orderId) => OnDelivery(call, orderId, OrderFlow.NobodyHome));
        supplier.MapPost("/deliveries/{orderId:int}/ready", (Call call, int orderId) => OnDelivery(call, orderId, OrderFlow.Ready));

        // ---- Problems (S-5) ----
        supplier.MapGet("/problems", (Call call) => call.Read(SupplierViews.Problems));
        supplier.MapPost("/problems/{id:int}/answer", (Call call, int id, ProblemAnswer input) => call.SaveSupplier(async (work, s, look) =>
        {
            var problem = await ProblemFlow.Load(work, id);
            if (problem.Order.SupplierOrder?.SupplierId != s.Id)
                throw DomainException.NotFound();
            await (input.Accept ? ProblemFlow.Accept(work, problem) : ProblemFlow.Dispute(work, problem, input.Reason));
            var v = await look();
            return SupplierViews.Problem(v, await v.Db.Problems.AsNoTracking().Include(p => p.Order.Group.Product).Include(p => p.Order.Household).SingleAsync(p => p.Id == id));
        }));

        // ---- Money, plan, profile (S-6, S-7) ----
        supplier.MapGet("/money", (Call call, DateOnly? from, DateOnly? to) => call.Read(v => SupplierViews.Money(v, from, to)));
        supplier.MapPost("/plan", (Call call, PlanInput input) => call.SaveSupplier(async (work, s, look) =>
        {
            if (!work.Rules.PlansOn)
                throw DomainException.NotNow("There are no plans now: every supplier bids without limits.");
            CheckoutStart? start = null;
            if (input.Plan == Plan.Pro)
            {
                if (await BidFlow.PlanOf(work.Db, s.Id, work.Now) == Plan.Pro)
                    throw DomainException.NotNow("You are on Pro already.");
                start = new CheckoutStart(work.Payments.Test.HostedPath(await CheckoutFlow.Start(work, CheckoutPurpose.Pro, "/supplier/money", supplierId: s.Id, amount: work.Rules.ProFee)));
            }
            else
                await PeriodFlow.ToFree(work, s);
            return new PlanAnswer(start, await SupplierViews.Money(await look(), null, null));
        }));
        supplier.MapDelete("/card", (Call call) => call.SaveSupplier(async (work, s, look) =>
        {
            await SupplierFlow.RemoveCard(work, s);
            return await SupplierViews.Money(await look(), null, null);
        }));
        supplier.MapGet("/profile", (Call call) => call.Read(SupplierViews.OwnProfile));
        supplier.MapPut("/profile", (Call call, SupplierProfileChange input) => call.SaveSupplier(async (work, s, look) =>
        {
            await SupplierFlow.ChangeProfile(work, s, input);
            return await SupplierViews.OwnProfile(await look());
        }));
        supplier.MapPost("/payout-account", (Call call) => call.SaveSupplier(async (work, s, look) =>
            new CheckoutStart(work.Payments.Test.HostedPath(await CheckoutFlow.Start(work, CheckoutPurpose.PayoutAccount, "/supplier", supplierId: s.Id)))));
    }

    /// <summary>A group the supplier may see as an auction: eligible, or with an own bid (else 404, as the page).</summary>
    private static async Task<Group> VisibleGroup(Work work, int groupId)
    {
        var group = await work.Db.Groups.Where(g => g.Id == groupId).Select(g => (int?)g.Id).SingleOrDefaultAsync() is { } id ? await work.Group(id) : throw DomainException.NotFound();
        var supplierId = work.Actor.SupplierId!.Value;
        if (!group.Eligible.Contains(supplierId) && !await work.Db.Bids.AnyAsync(b => b.GroupId == groupId && b.SupplierId == supplierId))
            throw DomainException.NotFound();
        return group;
    }

    private static Task<IResult> OnOrder(Call call, int id, Func<Work, SupplierOrder, Supplier, Task> action) => call.SaveSupplier(async (work, s, look) =>
    {
        var so = await SupplierOrderFlow.Load(work, id);
        var offered = await SupplierOrderFlow.Offered(work.Db, so);
        if (so.SupplierId != s.Id && offered?.SupplierId != s.Id)
            throw DomainException.NotFound();
        await action(work, so, s);
        return await SupplierViews.OrderPage(await look(), id);
    });

    private static Task<IResult> OnDelivery(Call call, int orderId, Func<Work, Order, Task> action) => call.SaveSupplier(async (work, s, look) =>
    {
        var order = await OrderFlow.Load(work, orderId);
        await action(work, order); // the flow checks that the order is of this supplier
        return await SupplierViews.OrderPage(await look(), order.SupplierOrderId!.Value);
    });
}
