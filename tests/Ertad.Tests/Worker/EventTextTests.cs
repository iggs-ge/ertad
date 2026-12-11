using Ertad.Worker;

namespace Ertad.Tests.Worker;

/// <summary>PRODUCT D-2: the demo clock names every event of the moment it stops at, the same step of several groups in one line, the story's products first.</summary>
public class EventTextTests
{
    [Fact]
    public void Several_auctions_that_open_at_once_are_named_together_with_the_story_products_first()
    {
        var text = Ticker.EventText([
            ("The auction for Honey opens", "Auctions open", "Honey"),
            ("The auction for Firewood opens", "Auctions open", "Firewood"),
            ("The auction for Onions opens", "Auctions open", "Onions"),
            ("The auction for Churchkhela opens", "Auctions open", "Churchkhela"),
            ("The auction for Boiler service opens", "Auctions open", "Boiler service"),
            ("The auction for Potatoes opens", "Auctions open", "Potatoes"),
            ("The auction for Onions opens", "Auctions open", "Onions"), // the same product in another area is named once
        ]);
        Assert.Equal("Auctions open: Potatoes, Onions, Boiler service, +3", text);
    }

    /// <summary>PRODUCT 13: firewood is counted in m³, never "packs" and never with an s.</summary>
    [Fact]
    public void Cubic_metres_are_written_m3_without_a_plural()
    {
        Assert.Equal("14 m³", Ertad.Domain.Texts.Amount(14, Ertad.Data.Unit.M3));
        Assert.Equal("180.00 ₾ per m³", Ertad.Domain.Texts.PricePer(180m, Ertad.Data.Unit.M3));
    }

    [Fact]
    public void One_group_keeps_its_own_sentence_and_other_steps_follow_once_each()
    {
        Assert.Equal("The auction for Honey opens", Ticker.EventText([("The auction for Honey opens", "Auctions open", "Honey")]));
        Assert.Equal("Auctions open: Honey, Rice. Joining Tea ends. Payouts are made", Ticker.EventText([
            ("The auction for Rice opens", "Auctions open", "Rice"),
            ("The auction for Honey opens", "Auctions open", "Honey"),
            ("Joining Tea ends", "Joining ends", "Tea"),
            ("Payouts are made", null, null),
            ("Payouts are made", null, null),
        ]));
    }
}
