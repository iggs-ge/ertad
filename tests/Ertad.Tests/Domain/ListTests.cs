using Ertad.Data;
using Ertad.Domain;

namespace Ertad.Tests.Domain;

public class ListTests
{
    private static Product P(string name, string words, Unit unit, decimal smallest = 1, decimal most = 50) =>
        new() { Name = name, SearchWords = words, Unit = unit, Smallest = smallest, Most = most };

    private static readonly Product[] Products =
    [
        P("Milk", "რძე", Unit.L), P("Rice", "ბრინჯი", Unit.Kg, 0.5m), P("Washing powder", "laundry, სარეცხი ფხვნილი", Unit.Pack, 1, 5),
        P("Bread flour", "flour, ფქვილი", Unit.Kg, 1), P("Potatoes", "კარტოფილი", Unit.Kg), P("Dish soap", "ჭურჭლის სარეცხი", Unit.L, 0.5m),
        P("Floor cleaner", "იატაკის საწმენდი", Unit.L, 0.5m), P("Honey", "თაფლი", Unit.Kg, 0.1m), P("Buttermilk", "", Unit.L),
    ];

    [Fact]
    public void The_example_of_the_product()
    {
        var rows = ListParser.Parse("milk 4 l weekly, 2 kg rice, washing powder monthly max 25", Products);
        Assert.Equal(["Milk", "Rice", "Washing powder"], rows.Select(r => r.Product!.Name));
        Assert.Equal([4m, 2m, 1m], rows.Select(r => r.Amount!.Value));
        Assert.Equal([HowOften.Weekly, HowOften.Once, HowOften.Every4Weeks], rows.Select(r => r.HowOften));
        Assert.Equal([null, null, 25m], rows.Select(r => r.MaxPrice));
        Assert.All(rows, r => Assert.Empty(r.Notes));
        Assert.Equal("milk 4 l weekly", rows[0].Written);
    }

    [Theory]
    [InlineData("potatoes 1,5 kg", "Potatoes", 2, "Rounded up to 2 kg")]
    [InlineData("rice 500 g", "Rice", 0.5, "500 g = 0.5 kg")]
    [InlineData("RICE 300g", "Rice", 0.5, "Rounded up to 0.5 kg")]
    [InlineData("washing powder 2 kg", "Washing powder", 1, "We sell this by the pack")]
    [InlineData("washing powder 9 packs", "Washing powder", 9, "At most 5 packs")]
    [InlineData("dish soap 750 ml", "Dish soap", 1, "Rounded up to 1 l")]
    public void Other_units_and_steps(string text, string product, decimal amount, string note)
    {
        var row = Assert.Single(ListParser.Parse(text, Products));
        Assert.Equal(product, row.Product?.Name);
        Assert.Equal(amount, row.Amount);
        Assert.Contains(row.Notes, n => n.StartsWith(note));
    }

    [Fact]
    public void Georgian_words()
    {
        var rows = ListParser.Parse("კარტოფილი 10 კგ ყოველკვირა\nრძე 2 ლ; თაფლი 200 გ ყოველთვე", Products);
        Assert.Equal(["Potatoes", "Milk", "Honey"], rows.Select(r => r.Product?.Name));
        Assert.Equal([10m, 2m, 0.2m], rows.Select(r => r.Amount!.Value));
        Assert.Equal([HowOften.Weekly, HowOften.Once, HowOften.Every4Weeks], rows.Select(r => r.HowOften));
    }

    [Theory]
    [InlineData("milk every 2 weeks at most 2.50 per l", HowOften.Every2Weeks, 2.50)]
    [InlineData("milk fortnightly under 3 gel", HowOften.Every2Weeks, 3.0)]
    [InlineData("milk every month up to 2,40", HowOften.Every4Weeks, 2.40)]
    [InlineData("milk every week", HowOften.Weekly, null)]
    public void Rhythm_and_highest_price(string text, HowOften howOften, double? max)
    {
        var row = Assert.Single(ListParser.Parse(text, Products));
        Assert.Equal(("Milk", 1m, howOften, (decimal?)max), (row.Product?.Name, row.Amount!.Value, row.HowOften, row.MaxPrice));
    }

    [Fact]
    public void Unknown_things_keep_what_was_written()
    {
        var row = Assert.Single(ListParser.Parse("gluten free flour 2 kg", Products));
        Assert.Null(row.Product);
        Assert.Null(row.Amount);
        Assert.Equal(("gluten free flour", "2 kg"), (row.FreeText, row.FreeAmount));
        Assert.Equal("Bread flour", row.Near[0].Product.Name);
        Assert.Equal(2, row.Near[0].Amount);
        Assert.Equal(("weekly", null), (ListParser.Parse("weekly", Products)[0].FreeText, ListParser.Parse("weekly", Products)[0].FreeAmount));
        Assert.Equal(("2 kg", null), (ListParser.Parse("2 kg", Products)[0].FreeText, ListParser.Parse("2 kg", Products)[0].FreeAmount));
        var powder = ListParser.Parse("wash powder 3 kg", Products)[0].Near.Single(n => n.Product.Name == "Washing powder");
        Assert.Equal(1, powder.Amount);
        Assert.StartsWith("We sell this by the pack", powder.Notes.Single());
    }

    [Fact]
    public void Search_in_both_languages()
    {
        Assert.Equal(["Milk", "Buttermilk"], ProductSearch.Find(Products, "MILK").Select(p => p.Name));
        Assert.Equal(["Potatoes"], ProductSearch.Find(Products, "კარტ").Select(p => p.Name));
        Assert.Equal(["Washing powder"], ProductSearch.Find(Products, "powd").Select(p => p.Name));
        Assert.Equal(["Bread flour"], ProductSearch.Find(Products, "flour").Select(p => p.Name));
        Assert.Empty(ProductSearch.Find(Products, "  "));
    }
}
