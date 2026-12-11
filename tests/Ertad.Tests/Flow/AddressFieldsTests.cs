using System.Text.Json;
using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ertad.Tests.Flow;

/// <summary>Version 5.1 address blocker: street, number and flat in every request and in Household (M-10.1), and the migration of old one-line addresses.</summary>
public class AddressFieldsTests : IAsyncLifetime
{
    private readonly TestDatabase _database = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _database.DisposeAsync();

    /// <summary>An old address "7 Pear Street, flat 3, …" becomes fields with the same keys as Domain/Addresses.cs; any other text stays and is asked again.</summary>
    [Fact]
    public async Task Old_one_line_addresses_become_street_number_and_flat_with_the_keys_of_the_csharp_rule()
    {
        string[] old = ["7 Pear Street, flat 3, Green Hill (made up)", "20 Hill Road, Green Hill (made up)", "14 Vine St.", "12a Rustaveli ქ., Flat 5", "Near the old bakery (made up)"];
        int area;
        await using (var db = _database.NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261207233833_Version5");
            db.Now = DateTimeOffset.UtcNow;
            var row = new Area { Name = "Test Hill (made up)", FirstDeliveryDay = new DateOnly(2026, 8, 1) };
            db.Add(row);
            db.AddRange(old.Select(a => new Household { Name = a, Area = row, People = 2, Address = a, Prefers = Way.Door, Phone = "555 100 200" }));
            await db.SaveChangesAsync();
            area = row.Id;
        }
        await using (var db = _database.NewContext())
        {
            await db.Database.MigrateAsync();
            var rows = await db.Households.AsNoTracking().ToDictionaryAsync(h => h.Name);
            void Is(string name, string street, string number, string? flat, string text)
            {
                var h = rows[name];
                Assert.Equal((street, number, flat, text), (h.Street, h.HouseNumber, h.Flat, h.Address));
                Assert.Equal((Addresses.BuildingKey(area, street, number), Addresses.StreetKeyOf(area, street)), (h.BuildingKey, h.StreetKey));
            }
            Is(old[0], "Pear Street", "7", "3", "7 Pear Street, flat 3");
            Is(old[1], "Hill Road", "20", null, "20 Hill Road");
            Is(old[2], "Vine St.", "14", null, "14 Vine St.");
            Is(old[3], "Rustaveli ქ.", "12a", "5", "12a Rustaveli ქ., flat 5");
            Assert.Equal($"{area}|vine street|14", rows[old[2]].BuildingKey);
            Assert.Equal($"{area}|rustaveli street|12a", rows[old[3]].BuildingKey);
            var other = rows[old[4]];
            Assert.Equal((old[4], null, null, null), (other.Address, other.Street, other.BuildingKey, other.StreetKey));
        }
    }

    /// <summary>The bodies the web sends (tests/requests) are read by the server's records as they are: an address is an object, never one text.</summary>
    [Theory]
    [InlineData("household-input", typeof(HouseholdInput))]
    [InlineData("delivery-choice", typeof(DeliveryChoice))]
    [InlineData("keep", typeof(KeepInput))]
    public void The_web_request_bodies_fit_the_server_records(string file, Type type)
    {
        var json = File.ReadAllText(Path.Combine(ProjectPaths.Root, "tests", "requests", file + ".json"));
        var read = JsonSerializer.Deserialize(json, type, JsonDefaults.Api)!;
        var address = (AddressInput?)type.GetProperty("Address")!.GetValue(read);
        Assert.NotNull(address);
        Assert.False(string.IsNullOrWhiteSpace(address.Street));
    }
}
