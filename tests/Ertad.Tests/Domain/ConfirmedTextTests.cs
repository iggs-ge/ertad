using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Tests.Domain;

/// <summary>The supplier's handover answer (5.1 tester's findings, web 10): on a captain drop each flat with what it got.</summary>
public class ConfirmedTextTests
{
    [Fact]
    public void A_household_drop_lists_the_products()
    {
        Assert.Equal("You confirmed potatoes 10 kg, onions 2 kg.", Texts.Confirmed([(null, "Potatoes", 10m, Unit.Kg), (null, "Onions", 2m, Unit.Kg)]));
    }

    [Fact]
    public void A_captain_drop_names_each_flat_in_number_order()
    {
        Assert.Equal("You confirmed flat 5: potatoes 8 kg; flat 12: potatoes 9 kg, onions 2 kg.",
            Texts.Confirmed([("12", "Potatoes", 9m, Unit.Kg), ("12", "Onions", 2m, Unit.Kg), ("5", "Potatoes", 8m, Unit.Kg)]));
    }

    [Fact]
    public void Flats_sort_by_their_number_then_their_text()
    {
        // 5.1 findings, backend 3: the supplier's list and the captain's list read 5, 7, 9, 12, not 12, 5, 7, 9.
        string?[] flats = ["12", "5", "12b", "A", "9", "12a", null, "7"];
        Assert.Equal(new[] { "5", "7", "9", "12", "12a", "12b", null, "A" }, flats.OrderBy(Addresses.FlatOrder).ToArray());
    }
}
