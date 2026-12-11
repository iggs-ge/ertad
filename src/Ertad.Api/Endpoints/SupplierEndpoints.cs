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
            var limits = await BidFlow.Limits(work.Db, group, active, work.Now);
            var own = active.SingleOrDefault(b => b.SupplierId == s.Id);
            var removed = own is null ? [] : input.Steps.Except(Auction.KeptSteps(input.Price, input.Steps)).ToList();
            string? refusal = null, confirm = null;
            try
            {
                await BidFlow.Place(work, group, s, input with { Confirmed = false }, settle: false);
            }
            catch (DomainException e) when (e.Code == ErrorCode.ConfirmNeeded)
            {
                confirm = e.Message;
            }
            catch (DomainException e) when (e.Code != ErrorCode.Invalid)
            {
                refusal = e.Message;
            }
            var steps = own is null ? input.Steps : [.. Auction.KeptSteps(input.Price, input.Steps)];
            var priceNow = Money.PriceAt(input.Price, steps, limits.Quantity);
            var percent = own?.CommissionPercent ?? await BidFlow.RateFor(work.Db, group, s.Id, work.Now);
            var (automatic, all) = await BidFlow.AmountsAt(work.Db, group, input.Price, work.Now);
            var visits = input.Windows?.Sum(w => w.Visits); // 8.11: a service bid is paid for at most the visits of its windows
            // per household order, as PayoutFlow counts it: the minimum commission applies to each order, not to the whole group
            var (total, commission) = Money.OrdersAt(priceNow, Texts.Capped(all, visits), percent, work.RulesOf(group).MinCommission);
            var extra = await BidFlow.ExtraWinText(work.Db, group, s.Id, work.Now, true);
            var fee = extra is null ? (decimal?)null : Money.ExtraWinFee(work.RulesOf(group).FreeExtraWinFee, Money.Payout(total, commission));
            var totals = Texts.BidTotals(input.Price, steps, percent, work.RulesOf(group).MinCommission, automatic, all, group.Product.Unit, visits);
            return new BidPreview(priceNow, total, commission, Money.Payout(total, commission), fee, removed, refusal, confirm, extra, totals);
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
        supplier.MapGet("/drops", (Call call, DateOnly? day) => call.Read(v => SupplierViews.Drops(v, day)));
        supplier.MapPost("/drops/{dropId:int}/handover", (Call call, int dropId, HandoverInput input, CodeGuard guard) => call.SaveSupplier<object>(async (work, s, look) =>
        {
            guard.Check(s.Id);
            var drop = await work.Db.Drops.SingleOrDefaultAsync(d => d.Id == dropId && d.SupplierId == s.Id) ?? throw DomainException.NotFound();
            var (result, left, done) = await OrderFlow.Handover(work, drop, input.Code.Trim(), input.Items ?? []);
            switch (result)
            {
                case HandoverResult.WrongCode:
                    guard.Wrong(s.Id);
                    return new Refused(new DomainException(ErrorCode.WrongCode, "This is not the code of this delivery. Ask the household for the code on its order page."));
                case HandoverResult.TooManyTries:
                    return new Refused(new DomainException(ErrorCode.TooManyTries, "Too many wrong codes for this delivery. Use \"Handed over without code\"."));
            }
            var v = await look();
            // A captain drop: each flat with what it got (5.1 tester's findings, web 10).
            var ids = done.Select(o => o.Id).ToList();
            Dictionary<int, string?> flats = drop.CaptainId is null ? [] : await work.Db.Orders.Where(o => ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.Household.Flat);
            return new HandoverDone(Texts.Confirmed(done.Select(o => (flats.GetValueOrDefault(o.Id), o.Group.Product.Name, o.Delivered!.Value, o.Group.Product.Unit))),
                left is null ? null : await SupplierViews.Hit(v, left.Id));
        }));
        supplier.MapPost("/deliveries/{orderId:int}/without-code", (Call call, int orderId) => OnDelivery(call, orderId, OrderFlow.WithoutCode));
        supplier.MapPost("/deliveries/{orderId:int}/nobody-home", (Call call, int orderId) => OnDelivery(call, orderId, OrderFlow.NobodyHome));
        supplier.MapPost("/deliveries/{orderId:int}/ready", (Call call, int orderId) => OnDelivery(call, orderId, OrderFlow.Ready));
        supplier.MapPost("/deliveries/{orderId:int}/worker", (Call call, int orderId, WorkerInput input) => OnDelivery(call, orderId, (work, order) => ServiceFlow.NameWorker(work, order, input.FirstName)));

        // ---- Problems (S-5) ----
        supplier.MapGet("/problems", (Call call) => call.Read(SupplierViews.Problems));
        supplier.MapPost("/problems/{id:int}/answer", (Call call, int id, ProblemAnswer input) => call.SaveSupplier(async (work, s, look) =>
        {
            var problem = await ProblemFlow.Load(work, id);
            if (problem.Order.SupplierOrder?.SupplierId != s.Id)
                throw DomainException.NotFound();
            foreach (var report in await CaptainFlow.DropReports(work, problem)) // a captain drop's report is answered once for every flat (M-13.6)
                await (input.Answer switch
                {
                    ProblemAnswerKind.Accept => ProblemFlow.Accept(work, report),
                    ProblemAnswerKind.Part => ProblemFlow.OfferPart(work, report, input.Quantity ?? 0),
                    _ => ProblemFlow.Dispute(work, report, input.Reason),
                });
            var v = await look();
            return await SupplierViews.ProblemRow(v, id);
        }));

        // ---- Demand forecast (S-10, 15.2) ----
        supplier.MapGet("/forecast", (Call call) => call.Read(ForecastViews.Page));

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
        supplier.MapPost("/early-payout", (Call call, EarlyInput input) => call.SaveSupplier(async (work, s, look) =>
        {
            await SupplierFlow.SetEarly(work, s, input.On);
            return await SupplierViews.Money(await look(), null, null);
        }));
        supplier.MapGet("/profile", (Call call) => call.Read(SupplierViews.OwnProfile));
        supplier.MapPut("/profile", (Call call, SupplierProfileChange input) => call.SaveSupplier(async (work, s, look) =>
        {
            await SupplierFlow.ChangeProfile(work, s, input);
            return await SupplierViews.OwnProfile(await look());
        }));
        supplier.MapPost("/debts/{chargeId:int}/pay", (Call call, int chargeId) => call.SaveSupplier(async (work, s, look) =>
        {
            var debt = await BidFlow.Debt(work.Db, s.Id, work.Now);
            if (debt?.Id != chargeId)
                throw DomainException.NotNow("Nothing is owed for 30 days or more on this charge.");
            var checkout = await CheckoutFlow.Start(work, CheckoutPurpose.Debt, "/supplier/money", supplierId: s.Id, amount: debt.Owed);
            checkout.ChargeId = debt.Id;
            await work.Save();
            return new CheckoutStart(work.Payments.Test.HostedPath(checkout));
        }));

        // ---- Price list (S-8) ----
        supplier.MapGet("/price-list", (Call call) => call.Read(SupplierViews.PriceList));
        supplier.MapPost("/price-list", (Call call, PriceRowInput input) => call.SaveSupplier(async (work, s, look) =>
        {
            await PriceListFlow.SaveRow(work, s, null, input);
            return await SupplierViews.PriceList(await look());
        }));
        supplier.MapPut("/price-list/{id:int}", (Call call, int id, PriceRowInput input) => OnRow(call, id, (work, s, row) => PriceListFlow.SaveRow(work, s, row, input)));
        supplier.MapPost("/price-list/{id:int}/on", (Call call, int id, OnInput input) => OnRow(call, id, (work, s, row) => PriceListFlow.SwitchRow(work, s, row, input.On)));
        supplier.MapDelete("/price-list/{id:int}", (Call call, int id) => OnRow(call, id, PriceListFlow.DeleteRow));

        supplier.MapPost("/payout-account", (Call call) => call.SaveSupplier(async (work, s, look) =>
            new CheckoutStart(work.Payments.Test.HostedPath(await CheckoutFlow.Start(work, CheckoutPurpose.PayoutAccount, "/supplier", supplierId: s.Id)))));
    }

    /// <summary>A row of the supplier's own price list (another supplier's row is not found).</summary>
    private static Task<IResult> OnRow(Call call, int id, Func<Work, Supplier, PriceRow, Task> action) => call.SaveSupplier(async (work, s, look) =>
    {
        await action(work, s, await work.Db.PriceRows.SingleOrDefaultAsync(r => r.Id == id && r.SupplierId == s.Id) ?? throw DomainException.NotFound());
        return await SupplierViews.PriceList(await look());
    });

    /// <summary>A group the supplier may see as an auction: eligible, or with an own bid (else 404, as the page).</summary>
    private static async Task<Group> VisibleGroup(Work work, int groupId)
    {
        var group = await work.Db.Groups.Where(g => g.Id == groupId).Select(g => (int?)g.Id).SingleOrDefaultAsync() is { } id ? await work.Group(id) : throw DomainException.NotFound();
        var supplierId = work.Actor.SupplierId!.Value;
        if (!GroupFlow.Serves(await work.SupplierRow(supplierId), group.Product.Category, group.AreaId) && !await work.Db.Bids.AnyAsync(b => b.GroupId == groupId && b.SupplierId == supplierId))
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
