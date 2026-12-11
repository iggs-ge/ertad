using Ertad.Domain;

namespace Ertad.Tests.Domain;

/// <summary>M-10.1 and TECHNICAL.md 7 `Addresses`: one building however the street is typed.</summary>
public class AddressesTests
{
    [Theory]
    [InlineData("Vine St", "vine street")]
    [InlineData("vine street", "vine street")]
    [InlineData("  Vine   Str. ", "vine street")]
    [InlineData("Vine st.", "vine street")]
    [InlineData("Rustaveli ქ.", "rustaveli street")]
    [InlineData("რუსთაველის ქუჩა", "რუსთაველის street")]
    [InlineData("St. Nino's Road", "street nino s road")]
    public void The_street_key_reads_every_spelling_of_street_as_one(string street, string key) => Assert.Equal(key, Addresses.StreetKey(street));

    [Fact]
    public void Fourteen_Vine_St_and_Vine_street_14_are_one_building()
    {
        Assert.Equal("3|vine street|14", Addresses.BuildingKey(3, "Vine St", "14"));
        Assert.Equal(Addresses.BuildingKey(3, "Vine St", "14"), Addresses.BuildingKey(3, "vine street", " 14 "));
        Assert.Equal("3|vine street|12a", Addresses.BuildingKey(3, "Vine Street", "12 A"));
        Assert.NotEqual(Addresses.BuildingKey(3, "Vine St", "14"), Addresses.BuildingKey(4, "Vine St", "14"));
        Assert.Equal("3|vine street", Addresses.StreetKeyOf(3, "Vine St."));
    }

    [Fact]
    public void The_shown_text_and_the_address_key()
    {
        Assert.Equal("14 Vine Street, flat 3", Addresses.Text("Vine Street", "14", "3"));
        Assert.Equal("14 Vine Street", Addresses.Text("Vine Street", "14", null));
        Assert.Equal("14 Vine Street", Addresses.BuildingName("Vine Street", "14"));
        Assert.Equal("3|vine street|14|3b", Addresses.AddressKey("3|vine street|14", "3B", "14 Vine Street, flat 3B"));
        Assert.Equal("near the old bakery", Addresses.AddressKey(null, null, " Near the old bakery "));
    }
}
