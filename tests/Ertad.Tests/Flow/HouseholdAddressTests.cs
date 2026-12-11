using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Flow;

/// <summary>Version 5.1 address blocker (M-10.1, TECHNICAL.md 14.3): Household, the delivery asked in place and "Keep it" take street, number and flat.</summary>
public class HouseholdAddressTests(TestDatabase database) : FlowTest(database)
{
    private static HouseholdInput Input(AddressInput? address, Way prefers = Way.Door, string? phone = "555 100 200") =>
        new("The Test family (made up)", 3, false, true, address, phone, prefers);

    private Task Change(Home home, HouseholdInput input) => Run(home.Actor, async work => await HouseholdFlow.Change(work, await work.Household(home.Id), input));

    [Fact]
    public async Task Household_saves_street_number_and_flat_with_the_text_and_keys_and_shows_them_back()
    {
        var home = await Household();
        await Change(home, Input(new AddressInput(" Vine St ", " 14 ", " 3 ")));
        var page = await Look(home.UserId, HouseholdViews.Page);
        Assert.Equal((new AddressInput("Vine St", "14", "3"), "14 Vine St, flat 3", false), (page.Address, page.AddressText, page.AskDelivery));
        await using var db = Db();
        var row = await db.Households.SingleAsync(h => h.Id == home.Id);
        Assert.Equal(($"{GreenHill.Id}|vine street|14", $"{GreenHill.Id}|vine street"), (row.BuildingKey, row.StreetKey));
    }

    [Fact]
    public async Task Field_errors_are_keyed_by_the_address_field_and_a_door_needs_an_address()
    {
        var home = await Household();
        var blank = await Refused(ErrorCode.Invalid, home.Actor, async work => await HouseholdFlow.Change(work, await work.Household(home.Id), Input(new AddressInput(" ", "14", null))));
        Assert.Contains("address.street", blank.Errors!.Keys);
        var dots = await Refused(ErrorCode.Invalid, home.Actor, async work => await HouseholdFlow.Change(work, await work.Household(home.Id), Input(new AddressInput("...", "14", null))));
        Assert.Contains("address.street", dots.Errors!.Keys);
        var number = await Refused(ErrorCode.Invalid, home.Actor, async work => await HouseholdFlow.Change(work, await work.Household(home.Id), Input(new AddressInput("Vine Street", "", new string('9', 21)))));
        Assert.Equal(["address.flat", "address.number"], number.Errors!.Keys.Order());

        await Change(home, Input(new AddressInput("Vine Street", "14", null)));
        var door = await Refused(ErrorCode.Invalid, home.Actor, async work => await HouseholdFlow.Change(work, await work.Household(home.Id), Input(null)));
        Assert.Contains("address", door.Errors!.Keys);
        await Change(home, Input(null, Way.Pickup)); // null clears the fields
        await using var db = Db();
        var row = await db.Households.SingleAsync(h => h.Id == home.Id);
        Assert.Equal((null, null, null, null), (row.Street, row.Address, row.BuildingKey, row.StreetKey));
    }

    [Fact]
    public async Task An_old_free_text_address_stays_until_fields_are_saved()
    {
        var home = await Household(); // Build gives a one-line address, as before version 5
        await Change(home, Input(null));
        var page = await Look(home.UserId, HouseholdViews.Page);
        Assert.Null(page.Address);
        Assert.NotNull(page.AddressText);
        Assert.False(page.AskDelivery);
    }

    [Fact]
    public async Task Delivery_asked_in_place_saves_the_fields_and_null_keeps_them()
    {
        var home = await Household(prefers: Way.Pickup);
        await Run(Admin, async work =>
        {
            var h = await work.Household(home.Id);
            (h.Address, h.Phone) = (null, null);
            await work.Save();
        });
        var refused = await Refused(ErrorCode.Invalid, home.Actor, async work => await HouseholdFlow.SetDelivery(work, await work.Household(home.Id), new DeliveryChoice(Way.Door, null, "555 100 201")));
        Assert.Contains("address", refused.Errors!.Keys);
        await Run(home.Actor, async work => await HouseholdFlow.SetDelivery(work, await work.Household(home.Id), new DeliveryChoice(Way.Door, new AddressInput("Vine Road", "3", null), "555 100 201")));
        await Run(home.Actor, async work => await HouseholdFlow.SetDelivery(work, await work.Household(home.Id), new DeliveryChoice(Way.Door, null, null)));
        var page = await Look(home.UserId, HouseholdViews.Page);
        Assert.Equal((new AddressInput("Vine Road", "3", null), "3 Vine Road", "555 100 201", Way.Door, false), (page.Address, page.AddressText, page.Phone, page.Prefers, page.AskDelivery));
    }

    [Fact]
    public async Task The_keys_follow_a_change_of_area()
    {
        var home = await Household();
        await Change(home, Input(new AddressInput("Vine Street", "14", "3")));
        await Run(home.Actor, async work => await HouseholdFlow.ChangeArea(work, await work.Household(home.Id), RiverSide.Id));
        await using (var db = Db())
            Assert.Equal($"{RiverSide.Id}|vine street|14", (await db.Households.SingleAsync(h => h.Id == home.Id)).BuildingKey);
    }

    [Fact]
    public async Task A_captain_does_not_move_its_building_while_its_role_is_active()
    {
        var home = await Household();
        await Change(home, Input(new AddressInput("Vine Street", "14", "3")));
        await Save(new Captain { HouseholdId = home.Id, AreaId = GreenHill.Id, BuildingKey = $"{GreenHill.Id}|vine street|14", StartedAt = At(13, 10), PeriodFrom = At(13, 10) });
        await Change(home, Input(new AddressInput("Vine St.", "14", "5"))); // same building, another spelling and flat
        var moved = await Refused(ErrorCode.NotPossibleNow, home.Actor, async work => await HouseholdFlow.Change(work, await work.Household(home.Id), Input(new AddressInput("Pear Street", "7", "3"))));
        Assert.Contains("captain", moved.Message);
    }
}
