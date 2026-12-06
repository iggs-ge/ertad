using Ertad.Data;
using Microsoft.EntityFrameworkCore;
using static Ertad.Data.Category;
using static Ertad.Data.Unit;

namespace Ertad.Seed;

/// <summary>The products and baskets of the first start, with and without demo. The admin changes them in the app.</summary>
public static class Catalogue
{
    private static readonly (Category Category, string Name, Unit Unit, decimal Smallest, decimal Most, string Accept, string Words)[] Products =
    [
        (FoodBasics, "Bread flour", Kg, 1, 50, "White wheat flour, highest grade, 1 to 5 kg bags", "ფქვილი, პურის ფქვილი"),
        (FoodBasics, "Rice", Kg, 1, 30, "Long or round grain, 1 kg bags", "ბრინჯი"),
        (FoodBasics, "Sunflower oil", L, 1, 20, "Refined, 1 l bottles", "ზეთი, მზესუმზირის ზეთი"),
        (FoodBasics, "Sugar", Kg, 1, 50, "White, 1 kg bags", "შაქარი"),
        (FoodBasics, "Salt", Kg, 1, 10, "Fine table salt with iodine", "მარილი"),
        (FoodBasics, "Pasta", Kg, 0.5m, 20, "Durum wheat, any shape", "spaghetti, noodles, macaroni, მაკარონი, სპაგეტი"),
        (FoodBasics, "Buckwheat", Kg, 1, 20, "Roasted, 1 kg bags", "წიწიბურა"),
        (FoodBasics, "Red beans", Kg, 1, 20, "Dry, this year's harvest", "kidney, lobio, ლობიო"),

        (FreshProduce, "Potatoes", Kg, 1, 100, "Washed, 5 cm or larger, no green ones", "potato, კარტოფილი"),
        (FreshProduce, "Onions", Kg, 1, 50, "Yellow, dry, 5 cm or larger", "onion, ხახვი"),
        (FreshProduce, "Tomatoes", Kg, 0.5m, 40, "Ripe and firm, any red kind", "tomato, პომიდორი"),
        (FreshProduce, "Cucumbers", Kg, 0.5m, 30, "Firm, short or long", "cucumber, კიტრი"),
        (FreshProduce, "Carrots", Kg, 1, 30, "Washed, without leaves", "carrot, სტაფილო"),
        (FreshProduce, "Cabbage", Kg, 1, 40, "White, 1 to 3 kg heads", "კომბოსტო"),
        (FreshProduce, "Apples", Kg, 1, 50, "Red or green, sweet, 6 cm or larger", "apple, ვაშლი"),
        (FreshProduce, "Lemons", Kg, 0.5m, 10, "Yellow and firm", "lemon, ლიმონი"),
        (FreshProduce, "Bananas", Kg, 0.5m, 20, "Yellow or nearly, no black spots", "banana, ბანანი"),

        (DairyBreakfast, "Milk", L, 1, 40, "Cow's milk, 2.5 to 3.5 % fat, at least 5 days fresh", "რძე"),
        (DairyBreakfast, "Eggs", Pack, 1, 20, "Pack of 10, medium or large", "egg, კვერცხი"),
        (DairyBreakfast, "Yoghurt", Kg, 0.5m, 20, "Plain, 2 to 4 % fat", "yogurt, matsoni, მაწონი, იოგურტი"),
        (DairyBreakfast, "Cheese", Kg, 0.5m, 10, "Imeretian or similar, fresh", "imeretian, sulguni, ყველი, იმერული, სულგუნი"),
        (DairyBreakfast, "Butter", Kg, 0.5m, 10, "82 % fat, 200 g to 500 g pieces", "კარაქი"),
        (DairyBreakfast, "Oats", Kg, 0.5m, 10, "Rolled oats, fine or coarse", "porridge, oatmeal, შვრია"),
        (DairyBreakfast, "Honey", Kg, 0.5m, 10, "Flower or linden honey, this year's", "თაფლი"),

        (Cleaning, "Washing powder", Pack, 1, 10, "Pack of 3 kg, for white and colours", "laundry, detergent, სარეცხი ფხვნილი"),
        (Cleaning, "Dish soap", L, 1, 10, "Any scent, 0.5 l to 1 l bottles", "washing up liquid, ჭურჭლის სარეცხი"),
        (Cleaning, "Floor cleaner", L, 1, 10, "For tiles and wood", "იატაკის საწმენდი"),
        (Cleaning, "Toilet paper", Pack, 1, 20, "Pack of 8 rolls, 2 or 3 layers", "ტუალეტის ქაღალდი"),
        (Cleaning, "Kitchen paper", Pack, 1, 10, "Pack of 4 rolls", "towels, სამზარეულოს ქაღალდი"),
        (Cleaning, "Bin bags", Pack, 1, 10, "Pack of 30, 35 l", "garbage, trash, ნაგვის პარკი"),

        (Baby, "Nappies", Pack, 1, 10, "Pack of 60, size 3 to 5", "diapers, pampers, პამპერსი, საფენი"),
        (Baby, "Wet wipes", Pack, 1, 20, "Pack of 72, without perfume", "სველი ხელსახოცი"),
        (Baby, "Baby soap", Piece, 1, 10, "Mild, 90 g", "ბავშვის საპონი"),
        (Baby, "Baby shampoo", Piece, 1, 5, "No tears, 300 ml", "ბავშვის შამპუნი"),

        (Pets, "Cat food", Kg, 1, 20, "Dry, for grown cats", "კატის საკვები"),
        (Pets, "Cat litter", Kg, 4, 40, "Clumping, bags of 4 to 10 kg", "კატის ქვიშა, cat sand"),
        (Pets, "Dog food", Kg, 1, 30, "Dry, for grown dogs", "ძაღლის საკვები"),

        (HomeElectronics, "Television, 55 inch", Piece, 1, 2, "4K, smart, 2 years guarantee", "tv, ტელევიზორი"),
        (HomeElectronics, "Vacuum cleaner", Piece, 1, 2, "700 W or more, 2 years guarantee", "hoover, მტვერსასრუტი"),
        (HomeElectronics, "Kettle", Piece, 1, 2, "1.7 l, steel or glass", "ჩაიდანი"),
        (HomeElectronics, "Microwave", Piece, 1, 2, "20 l or more, 2 years guarantee", "oven, მიკროტალღური"),
    ];

    private static readonly (string Name, Rhythm Rhythm, BasketFor For, bool PerPerson, (string Product, decimal Amount)[] Items)[] Baskets =
    [
        ("Family basics", Rhythm.Weekly, BasketFor.Everyone, true, [("Milk", 1), ("Bread flour", 0.5m), ("Rice", 0.25m), ("Sunflower oil", 0.25m), ("Eggs", 0.5m), ("Sugar", 0.25m)]),
        ("Cleaning", Rhythm.Every4Weeks, BasketFor.Cleaning, false, [("Washing powder", 1), ("Dish soap", 1), ("Floor cleaner", 1), ("Toilet paper", 1)]),
        ("Baby", Rhythm.Every2Weeks, BasketFor.Baby, false, [("Nappies", 1), ("Wet wipes", 2), ("Baby soap", 1)]),
        ("Pets", Rhythm.Every4Weeks, BasketFor.Pets, false, [("Cat food", 2), ("Cat litter", 8)]),
        ("Breakfast", Rhythm.Weekly, BasketFor.DairyBreakfast, true, [("Yoghurt", 0.5m), ("Cheese", 0.25m), ("Oats", 0.25m), ("Honey", 0.1m)]),
        ("Fresh fruit and vegetables", Rhythm.Weekly, BasketFor.FreshProduce, true, [("Potatoes", 1), ("Onions", 0.5m), ("Tomatoes", 0.75m), ("Apples", 1)]),
    ];

    /// <summary>Commission per category (product 13).</summary>
    public static readonly Dictionary<Category, decimal> Rates = new()
    {
        [FreshProduce] = 5, [FoodBasics] = 4, [DairyBreakfast] = 5, [Cleaning] = 6, [Baby] = 6, [Pets] = 6, [HomeElectronics] = 3,
    };

    public static async Task AddAsync(AppDb db)
    {
        foreach (var (category, percent) in Rates)
            db.Add(new CategoryRate { Key = category, CommissionPercent = percent });
        foreach (var (category, name, unit, smallest, most, accept, words) in Products)
            db.Add(new Product { Category = category, Name = name, Unit = unit, Smallest = smallest, Most = most, Accept = accept, SearchWords = words });
        await db.SaveChangesAsync();
        var products = await db.Products.ToDictionaryAsync(p => p.Name);
        foreach (var ((name, rhythm, suggestFor, perPerson, items), sort) in Baskets.Select((b, i) => (b, i + 1)))
            db.Add(new Basket
            {
                Name = name, Rhythm = rhythm, SuggestFor = suggestFor, Sort = sort,
                Items = [.. items.Select(i => new BasketItem { Product = products[i.Product], Amount = i.Amount, PerPerson = perPerson })],
            });
        await db.SaveChangesAsync();
    }
}
