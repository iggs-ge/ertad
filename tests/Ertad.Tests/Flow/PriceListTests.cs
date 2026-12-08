using Ertad.Contract;
using Ertad.Data;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Price lists (decision 7, S-8, TECHNICAL.md 8.8): the examples of S-8.2 and the rules a row's bid follows.</summary>
public class PriceListTests(TestDatabase database) : FlowTest(database)
{
    private Task<PriceRow> Row(Seller s, Product product, decimal limit, bool on = true, decimal? minimum = null) => Run(s.Actor, async work =>
        await PriceListFlow.SaveRow(work, await work.SupplierRow(s.Id), null, new PriceRowInput(product.Id, [GreenHill.Id], limit, true, null, 0, minimum, on)));

    /// <summary>A potatoes group of 10 kg whose ceiling is 1.71; its auction opens on Fri 18 Dec, 20:00.</summary>
    private async Task<Product> Potatoes()
    {
        var product = await Product();
        await ShopPrice(product, 1.80m);
        await Wish(await Household(), product, 10, 2.00m, auto: true);
        return product;
    }

    [Fact]
    public async Task Two_rows_L_leads_just_under_H_and_H_bids_nothing_then_follows_a_hand_bid()
    {
        var product = await Potatoes();
        var (kartli, valley, mountain) = (await Supplier("Kartli Fields"), await Supplier("Valley Harvest"), await Supplier("Mountain Root"));
        await Row(kartli, product, 1.10m);
        await Row(valley, product, 1.30m);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        var bid = Assert.Single(await BidsOf(group));
        Assert.Equal((kartli.Id, 1.28m), (bid.SupplierId, bid.Price)); // limits 1.10 and 1.30: L leads at 1.28, H nothing
        Assert.NotNull(bid.PriceRowId);

        await Bid(mountain, group, 1.20m); // a hand bid of a third supplier: L leads at 1.18; H could not bid
        var bids = await BidsOf(group);
        Assert.Equal(1.18m, bids.Single(b => b.SupplierId == kartli.Id).Price);
        Assert.DoesNotContain(bids, b => b.SupplierId == valley.Id);
        Assert.Equal(3, await VersionsOf(bids.Single(b => b.SupplierId == kartli.Id))); // 1.28 and 1.18, each a version

        // A hand bid lower than its limit allows: the row stays and loses, and says why.
        await Bid(mountain, group, 1.10m);
        Assert.Equal(1.18m, (await BidsOf(group)).Single(b => b.SupplierId == kartli.Id).Price);
        await using var db = Db();
        Assert.Contains("limit", (await db.PriceRows.SingleAsync(r => r.SupplierId == kartli.Id)).Note);
    }

    private async Task<int> VersionsOf(Bid bid)
    {
        await using var db = Db();
        return await db.BidVersions.CountAsync(v => v.BidId == bid.Id) + 1;
    }

    [Theory]
    [InlineData(new[] { 1.20, 1.21 }, 1.20)]
    [InlineData(new[] { 1.10, 1.20, 1.30 }, 1.18)]
    public async Task Examples_of_S_8_2(double[] limits, double leads)
    {
        var product = await Potatoes();
        var sellers = new List<Seller>();
        foreach (var (limit, i) in limits.Select((l, i) => (l, i)))
        {
            var s = await Supplier($"Farm {i} (test)");
            sellers.Add(s);
            await Row(s, product, (decimal)limit);
        }
        await GoTo(At(18, 21));
        var bid = Assert.Single(await BidsOf(await GroupOf(product)));
        Assert.Equal((sellers[0].Id, (decimal)leads), (bid.SupplierId, bid.Price));
    }

    /// <summary>A row alone opens at the last winning price there (90 days) when it is below the ceiling 1.71, never under its limit.</summary>
    [Theory]
    [InlineData(1.10, 1.45)]
    [InlineData(1.50, 1.50)]
    public async Task A_row_alone_opens_at_the_last_winning_price_not_the_ceiling(double limit, double opens)
    {
        var product = await Potatoes();
        await using (var db = Db())
        {
            db.Groups.Add(new Ertad.Data.Group { Code = "LASTWIN1", ProductId = product.Id, AreaId = GreenHill.Id, Day = Dec(12), State = GroupState.Done,
                OpensAt = At(4, 20), ClosesAt = At(7, 20), EndsAt = At(7, 20), Price = 1.45m });
            await db.SaveChangesAsync();
        }
        var kartli = await Supplier("Kartli Fields");
        await Row(kartli, product, (decimal)limit);
        await GoTo(At(18, 21));
        Assert.Equal((decimal)opens, Assert.Single(await BidsOf(await GroupOf(product))).Price);
    }

    [Fact]
    public async Task A_row_saved_while_the_auction_is_live_bids_at_once_and_a_hand_bid_takes_the_bid_from_its_row()
    {
        var product = await Potatoes();
        var kartli = await Supplier("Kartli Fields");
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        Assert.Empty(await BidsOf(group));
        await Row(kartli, product, 1.10m);
        Assert.Equal(1.71m, Assert.Single(await BidsOf(group)).Price); // no other bid: the ceiling

        await Bid(kartli, group, 1.60m); // by hand: the row bids no more here
        var valley = await Supplier("Valley Harvest");
        await Bid(valley, group, 1.50m);
        var own = (await BidsOf(group)).Single(b => b.SupplierId == kartli.Id);
        Assert.Equal((1.60m, (int?)null), (own.Price, own.PriceRowId));

        var page = await Look(kartli.UserId, SupplierViews.PriceList);
        var live = Assert.Single(Assert.Single(page.Rows).Live);
        Assert.Equal((1.60m, 1.50m, false), (live.MyPrice, live.Lowest, live.Leading));
    }

    [Fact]
    public async Task A_row_switched_off_does_not_bid_and_its_minimum_is_checked_as_a_hand_bid()
    {
        var product = await Potatoes();
        var (kartli, valley) = (await Supplier("Kartli Fields"), await Supplier("Valley Harvest"));
        var off = await Row(kartli, product, 1.10m, on: false);
        await Row(valley, product, 1.20m, minimum: 50);
        await GoTo(At(18, 21));
        var group = await GroupOf(product);
        Assert.Empty(await BidsOf(group));
        await using (var db = Db())
            Assert.Contains("minimum", (await db.PriceRows.SingleAsync(r => r.SupplierId == valley.Id)).Note);

        await Run(kartli.Actor, async work => await PriceListFlow.SwitchRow(work, await work.SupplierRow(kartli.Id), await work.Db.PriceRows.SingleAsync(r => r.Id == off.Id), true));
        Assert.Equal(kartli.Id, Assert.Single(await BidsOf(group)).SupplierId);
    }

    [Fact]
    public async Task A_row_takes_only_its_own_products_and_areas_and_two_rows_that_are_on_may_not_overlap()
    {
        var product = await Potatoes();
        var milk = await Product("Milk", Unit.L, category: Categories.DairyBreakfast);
        var kartli = await Supplier("Kartli Fields", areas: [GreenHill]);
        var input = new PriceRowInput(milk.Id, [GreenHill.Id], 1.10m, true, null, 0, null, true);
        var refused = await Refused(ErrorCode.Invalid, kartli.Actor, async work => await PriceListFlow.SaveRow(work, await work.SupplierRow(kartli.Id), null, input));
        Assert.Equal("productId", Assert.Single(refused.Errors!).Key);
        refused = await Refused(ErrorCode.Invalid, kartli.Actor, async work => await PriceListFlow.SaveRow(work, await work.SupplierRow(kartli.Id), null, input with { ProductId = product.Id, AreaIds = [RiverSide.Id] }));
        Assert.Contains("areaIds", refused.Errors!.Keys);
        await Row(kartli, product, 1.10m);
        refused = await Refused(ErrorCode.Invalid, kartli.Actor, async work => await PriceListFlow.SaveRow(work, await work.SupplierRow(kartli.Id), null, input with { ProductId = product.Id }));
        Assert.Equal("areaIds", Assert.Single(refused.Errors!).Key);
    }
}
