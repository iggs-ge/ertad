using System.Net;
using System.Text.Json;
using Ertad.Config;

namespace Ertad.Tests.Api;

/// <summary>Version 5.1: the bodies in tests/requests/*.json are what the web sends (web/tests/requests.test.tsx checks that). They are posted
/// here unchanged, not built from the C# records, so a server that takes another address shape than the web sends fails here (it answered 400).</summary>
public class RequestShapesTests(AccountApp app) : IClassFixture<AccountApp>
{
    private static JsonElement Request(string name) =>
        JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(ProjectPaths.Root, "tests", "requests", name + ".json")));

    private static async Task<JsonElement> Taken(Caller caller, HttpMethod method, string path, JsonElement body)
    {
        var response = await caller.SendAsync(method, path, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{method} {path}: {(int)response.StatusCode} {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    private static (string?, string?, string?) Address(JsonElement page)
    {
        var address = page.GetProperty("address");
        return (address.GetProperty("street").GetString(), address.GetProperty("number").GetString(), address.GetProperty("flat").GetString());
    }

    [Fact]
    public async Task The_household_form_of_the_web_is_saved_with_street_number_and_flat()
    {
        var (_, member) = await app.Member();
        var sent = Request("household-input");
        var page = await Taken(member, HttpMethod.Put, "/member/household", sent);
        Assert.Equal(Address(sent), Address(page));
        Assert.Equal("14 Vine Street, flat 3", page.GetProperty("addressText").GetString());
        var again = await member.Get<JsonElement>("/member/household");
        Assert.Equal(Address(sent), Address(again));
    }

    [Fact]
    public async Task Door_delivery_asked_in_place_is_saved_with_street_number_and_flat()
    {
        var (_, member) = await app.Member();
        var sent = Request("delivery-choice");
        var page = await Taken(member, HttpMethod.Post, "/member/household/delivery", sent);
        Assert.Equal(Address(sent), Address(page));
        Assert.Equal("door", page.GetProperty("prefers").GetString());
        Assert.False((await member.Get<JsonElement>("/session")).GetProperty("household").GetProperty("askDelivery").GetBoolean());
    }

    /// <summary>"Keep it" needs an order taken over by another supplier; the flow is tested in Version3Tests. Here: its body reads with the API's own options.</summary>
    [Fact]
    public void The_keep_body_of_the_web_reads_as_KeepInput()
    {
        var keep = JsonSerializer.Deserialize<Ertad.Contract.KeepInput>(Request("keep").GetRawText(), JsonDefaults.Api)!;
        Assert.Equal(new Ertad.Contract.AddressInput("Pear Street", "7", "4"), keep.Address);
        Assert.Equal("555 100 202", keep.Phone);
    }
}
