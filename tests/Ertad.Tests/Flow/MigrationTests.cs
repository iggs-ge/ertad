using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ertad.Tests.Flow;

/// <summary>TECHNICAL.md 19 "Settings and migration": a database at version 2 migrated to version 3 keeps its data (chapter 0).</summary>
public class MigrationTests : IAsyncLifetime
{
    private readonly TestDatabase _database = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task A_version_2_database_gets_the_version_3_rules_without_free_auctions()
    {
        await using (var db = _database.NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261205132449_Version2");
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO settings (id, clock_offset_seconds, created_at, email, is_demo, phone, rules)
                VALUES (1, 0, now(), 'help@example.com', false, '555 000 000', '{{"freeAuctions":10,"plusFee":4.00,"proReduction":1,"plusOn":true}}');
                """);
        }
        await using (var db = _database.NewContext())
        {
            await db.Database.MigrateAsync();
            var json = await db.Database.SqlQueryRaw<string>("SELECT rules::text AS \"Value\" FROM settings").SingleAsync();
            Assert.DoesNotContain("freeAuctions", json);
            var rules = (await db.Settings.SingleAsync()).Rules;
            Assert.Equal((5, 2.00m, 1.5m, 5m), (rules.FreeWins, rules.PlusFee, rules.PlusReturnPercent, rules.CeilingMarginPercent));
        }
    }

    [Fact]
    public async Task Plus_orders_taken_under_version_2_keep_their_terms_and_old_plus_periods_are_not_reviewed_again()
    {
        await using (var db = _database.NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261205132449_Version2");
            await db.Database.OpenConnectionAsync();
            await using var command = db.Database.GetDbConnection().CreateCommand();
            // Made up: one area, one supplier, one household. Group 1 has a Plus order taken and not paid out (winning bid at 4 %); group 2 is in its auction
            // at a 2 % rate (below 1.5 + the Pro reduction); group 3 is done and paid out.
            command.CommandText = """
                INSERT INTO settings (id, clock_offset_seconds, created_at, email, is_demo, phone, rules)
                VALUES (1, 0, now(), 'help@example.com', false, '555 000 000', '{"freeAuctions":10,"plusFee":4.00,"plusReturnPercent":50,"proReduction":1,"plusOn":true}');
                INSERT INTO areas (id, name, first_delivery_day, created_at) VALUES (1, 'Green Hill', '2026-11-01', now());
                INSERT INTO products (id, name, search_words, category, unit, smallest, most, accept, active, created_at) VALUES (1, 'Potatoes', 'potatoes', 'FreshProduce', 'Kg', 1, 100, 'Any', true, now());
                INSERT INTO users (id, name, role, session_number, created_at) VALUES (1, 'Giorgi', 'Supplier', 0, now());
                INSERT INTO suppliers (id, user_id, name, company_code, contact, categories, area_ids, suspended_by_admin, created_at, door_area_ids) VALUES (1, 1, 'Kartli Fields', '123456789', 'Giorgi', '{FreshProduce}', '{1}', false, now(), '{1}');
                INSERT INTO households (id, name, area_id, people, has_baby, has_pets, save_on, prefers, created_at) VALUES (1, 'Nino', 1, 2, false, false, '{}', 'Door', now());
                INSERT INTO groups (id, code, product_id, area_id, day, state, closes_at, created_at, eligible, commission_percent, rules) VALUES
                    (1, 'g1', 1, 1, '2026-12-26', 'Ordered', now(), now(), '{}', 5, '{"plusReturnPercent":50,"proReduction":1,"plusOn":true}'),
                    (2, 'g2', 1, 1, '2026-12-27', 'Auction', now(), now(), '{}', 2, '{"plusReturnPercent":50,"proReduction":1,"plusOn":true}'),
                    (3, 'g3', 1, 1, '2026-12-05', 'Done', now(), now(), '{}', 5, '{"plusReturnPercent":50,"proReduction":1,"plusOn":true}');
                INSERT INTO bids (id, group_id, supplier_id, state, price, steps, delivery_day, door_from, door_to, commission_percent, seq, first_at, placed_at, created_at) VALUES
                    (1, 1, 1, 'Won', 1.5, '[]', '2026-12-26', '17:00', '20:00', 4, 1, now(), now(), now()),
                    (2, 3, 1, 'Won', 1.5, '[]', '2026-12-05', '17:00', '20:00', 5, 2, now(), now(), now());
                UPDATE groups SET winning_bid_id = id WHERE id = 1;
                UPDATE groups SET winning_bid_id = 2 WHERE id = 3;
                INSERT INTO wishes (id, household_id, product_id, group_id, amount, auto_buy, state, created_at) VALUES (1, 1, 1, 1, 10, false, 'Ordered', now()), (2, 1, 1, 3, 10, false, 'Ordered', now());
                INSERT INTO orders (id, wish_id, household_id, group_id, wrong_codes, state, way, price, late, refunded, total, plus, told_day_before, created_at, taken_at, paid_out_at) VALUES
                    (1, 1, 1, 1, 0, 'Ordered', 'Door', 1.5, false, 0, 15, true, false, now(), now(), NULL),
                    (2, 2, 1, 3, 0, 'PaidOut', 'Door', 1.5, false, 0, 15, true, false, now(), now(), now());
                INSERT INTO periods (id, kind, household_id, starts_at, ends_at, fee, renew, state, created_at) VALUES
                    (1, 'Plus', 1, now() - interval '40 days', now() - interval '10 days', 4, true, 'Ended', now()),
                    (2, 'Plus', 1, now() - interval '10 days', now() + interval '20 days', 4, true, 'Active', now());
                """;
            await command.ExecuteNonQueryAsync();
        }
        await using (var db = _database.NewContext())
        {
            await db.Database.MigrateAsync();
            var groups = await db.Groups.AsNoTracking().OrderBy(g => g.Id).ToListAsync();
            Assert.Equal((2.0m, true), (groups[0].Rules!.PlusReturnPercent, groups[0].Rules!.PlusOn)); // 50 % of the 4 % commission, as paid for
            Assert.True((await db.Orders.SingleAsync(o => o.Id == 1)).Plus);
            Assert.Equal((1.5m, false), (groups[1].Rules!.PlusReturnPercent, groups[1].Rules!.PlusOn));
            Assert.Equal(1.5m, groups[2].Rules!.PlusReturnPercent);
            var periods = await db.Periods.AsNoTracking().OrderBy(p => p.Id).ToListAsync();
            Assert.NotNull(periods[0].ReviewedAt);
            Assert.Null(periods[1].ReviewedAt);
        }
    }
    /// <summary>TECHNICAL.md 0 and 19: a cycle-4 database migrated to cycle 5 keeps its data: one drop per order with a code, held_by and the account of each take,
    /// limit_from from from_shop_price, a version-2 payout counts as paid out, the new rules, and old pickup hours converted once at start.</summary>
    [Fact]
    public async Task A_cycle_4_database_gets_drops_held_accounts_limit_from_and_converted_hours()
    {
        await using (var db = _database.NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261206123749_Version3");
            await db.Database.OpenConnectionAsync();
            await using var command = db.Database.GetDbConnection().CreateCommand();
            // Made up: one supplier with a payout account and a point "Mon to Sat 9:00 to 19:00"; two orders with codes: 1 Ordered, 2 Confirmed and paid out by version 2.
            command.CommandText = """
                INSERT INTO settings (id, clock_offset_seconds, created_at, email, is_demo, phone, rules) VALUES (1, 0, now(), 'help@example.com', false, '555 000 000', '{"decideDays":7}');
                INSERT INTO areas (id, name, first_delivery_day, created_at) VALUES (1, 'Green Hill', '2026-11-01', now());
                INSERT INTO products (id, name, search_words, category, unit, smallest, most, accept, active, created_at) VALUES (1, 'Potatoes', 'potatoes', 'FreshProduce', 'Kg', 1, 100, 'Any', true, now());
                INSERT INTO categories (key, commission_percent, created_at) VALUES ('FreshProduce', 5, now()), ('HomeElectronics', 3, now());
                INSERT INTO users (id, name, role, session_number, created_at) VALUES (1, 'Giorgi', 'Supplier', 0, now());
                INSERT INTO suppliers (id, user_id, name, company_code, contact, categories, area_ids, suspended_by_admin, created_at, door_area_ids, payout_ref) VALUES (1, 1, 'Kartli Fields', '123456789', 'Giorgi', '{FreshProduce}', '{1}', false, now(), '{1}', 'tpm_account');
                INSERT INTO pickup_points (id, supplier_id, name, address, hours, active, created_at) VALUES (1, 1, 'Shop', '5 Market Street', 'Mon to Sat 9:00 to 19:00', true, now());
                INSERT INTO households (id, name, area_id, people, has_baby, has_pets, save_on, prefers, created_at) VALUES (1, 'Nino', 1, 2, false, false, '{}', 'Door', now());
                INSERT INTO groups (id, code, product_id, area_id, day, state, closes_at, created_at, commission_percent, rules) VALUES (1, 'g1', 1, 1, '2026-12-26', 'Ordered', now(), now(), 5, '{"decideDays":7}');
                INSERT INTO bids (id, group_id, supplier_id, state, price, steps, delivery_day, door_from, door_to, commission_percent, seq, first_at, placed_at, created_at) VALUES
                    (1, 1, 1, 'Won', 1.5, '[]', '2026-12-26', '17:00', '20:00', 5, 1, now(), now(), now());
                UPDATE groups SET winning_bid_id = 1 WHERE id = 1;
                INSERT INTO supplier_orders (id, group_id, supplier_id, bid_id, state, quantity, price, placed_at, created_at, told_day_before) VALUES (1, 1, 1, 1, 'Delivering', 20, 1.5, now(), now(), false);
                INSERT INTO wishes (id, household_id, product_id, group_id, amount, auto_buy, max_price, from_shop_price, state, created_at) VALUES
                    (1, 1, 1, 1, 10, true, 1.80, true, 'Ordered', now()), (2, 1, 1, 1, 10, false, null, false, 'Ordered', now());
                INSERT INTO orders (id, wish_id, household_id, group_id, supplier_order_id, code, wrong_codes, state, way, price, late, refunded, total, plus, told_day_before, created_at, taken_at, take_ref, confirmed_at, report_until, commission, payout) VALUES
                    (1, 1, 1, 1, 1, '111111', 1, 'Ordered', 'Door', 1.5, false, 0, 15, false, false, now(), now(), 'tpo_take1', NULL, NULL, NULL, NULL),
                    (2, 2, 1, 1, 1, '222222', 0, 'Confirmed', 'Door', 1.5, false, 0, 15, false, false, now(), now(), 'tpo_take2', now(), now(), 0.75, 14.25);
                INSERT INTO test_provider_ops (key, kind, amount, ref, ok, created_at) VALUES ('take:1', 'Take', 15, 'tpo_take1', true, now()), ('take:2', 'Take', 15, 'tpo_take2', true, now());
                INSERT INTO payments (key, kind, amount, state, tries, order_id, supplier_id, created_at) VALUES ('payout:2', 'Payout', 14.25, 'Succeeded', 1, 2, 1, now());
                """;
            await command.ExecuteNonQueryAsync();
        }
        await using (var db = _database.NewContext())
        {
            await db.Database.MigrateAsync();
            await Start.ConvertHoursAsync(db);
            var drops = await db.Drops.AsNoTracking().OrderBy(d => d.Code).ToListAsync();
            Assert.Equal(["111111", "222222"], drops.Select(d => d.Code));
            Assert.Equal((1, (DateTimeOffset?)null), (drops[0].WrongCodes, drops[0].ClosedAt));
            Assert.NotNull(drops[1].ClosedAt);
            var orders = await db.Orders.AsNoTracking().OrderBy(o => o.Id).ToListAsync();
            Assert.Equal([drops[0].Id, drops[1].Id], orders.Select(o => o.DropId!.Value));
            Assert.All(orders, o => Assert.Equal(1, o.HeldBy));
            Assert.Equal((OrderState.PaidOut, true), (orders[1].State, orders[1].PaidOutAt is not null));
            Assert.Equal(["tpm_account", "tpm_account"], await db.TestProviderOps.OrderBy(o => o.Key).Select(o => o.AccountRef!).ToListAsync());
            Assert.Equal([LimitFrom.ShopPrice, LimitFrom.Typed], await db.Wishes.OrderBy(w => w.Id).Select(w => w.LimitFrom).ToListAsync());
            var rules = (await db.Settings.SingleAsync()).Rules;
            Assert.Equal((3, 50m, 20m, 3.00m), (rules.DecideDays, rules.BidFloorPercent, rules.ConfirmBelowPercent, rules.FreeExtraWinFee));
            Assert.Equal([300m, 3000m], await db.Categories.Where(c => c.Key == "freshProduce" || c.Key == "homeElectronics").OrderBy(c => c.Key).Select(c => c.NewSupplierLimit).ToListAsync());
            var point = await db.PickupPoints.SingleAsync();
            Assert.Equal((Calendar.EveryDay & ~OpenDays.Sun, new TimeOnly(9, 0), new TimeOnly(19, 0), false), (point.OpenDays!.Value, point.Opens!.Value, point.Closes!.Value, point.DaysChecked));
            Assert.Equal("Mon–Sat 9:00–19:00", point.Hours);
            Assert.Empty(await Ertad.Payments.Payments.Unpaid(db).ToListAsync()); // the version-2 payout row is history
        }
    }

    /// <summary>TECHNICAL.md 0 "Migration Version5": a cycle 5 database keeps its data; categories become camelCase rows with names, the new categories and
    /// seasons are added, rates below the take-fee rule rise to the Plus floor of the rules (4.5 % by default), the rules get the renamed and new keys, old groups get no minimum commission,
    /// every test card gets a fingerprint and the orders and households it paid remember it, and the open-group key takes the place key.</summary>
    [Fact]
    public async Task A_cycle_5_database_gets_categories_as_data_new_rules_and_fingerprints()
    {
        await using (var db = _database.NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261207091008_Cycle5");
            await db.Database.OpenConnectionAsync();
            await using var command = db.Database.GetDbConnection().CreateCommand();
            // Made up: a household with a test card, one Ordered order paid by it, a group opened under cycle 5.
            command.CommandText = """
                INSERT INTO settings (id, clock_offset_seconds, created_at, email, is_demo, phone, rules) VALUES (1, 0, now(), 'help@example.com', false, '555 000 000', '{"closeDaysBeforeHomeElectronics":12,"decideDays":7,"plusReturnPercent":2}');
                INSERT INTO areas (id, name, first_delivery_day, created_at) VALUES (1, 'Green Hill', '2026-11-01', now());
                INSERT INTO products (id, name, search_words, category, unit, smallest, most, accept, active, created_at) VALUES (1, 'Potatoes', 'potatoes', 'FreshProduce', 'Kg', 1, 100, 'Any', true, now());
                INSERT INTO categories (key, commission_percent, created_at) VALUES ('FreshProduce', 5, now()), ('FoodBasics', 4, now()), ('HomeElectronics', 3, now()), ('Baby', 3, now());
                INSERT INTO users (id, name, role, session_number, created_at) VALUES (1, 'Giorgi', 'Supplier', 0, now());
                INSERT INTO suppliers (id, user_id, name, company_code, contact, categories, area_ids, suspended_by_admin, created_at, door_area_ids) VALUES (1, 1, 'Kartli Fields', '123456789', 'Giorgi', '{FreshProduce,FoodBasics}', '{1}', false, now(), '{1}');
                INSERT INTO households (id, name, area_id, people, has_baby, has_pets, save_on, prefers, created_at, card_ref) VALUES (1, 'Nino', 1, 2, false, false, '{FreshProduce}', 'Door', now(), 'tpm_card1');
                INSERT INTO test_provider_methods (ref, kind, owner, created_at) VALUES ('tpm_card1', 'Card', 'household:1', now());
                INSERT INTO test_provider_ops (key, kind, amount, ref, ok, created_at, method_ref) VALUES ('hold:1', 'Hold', 15, 'tpo_hold1', true, now(), 'tpm_card1');
                INSERT INTO groups (id, code, product_id, area_id, day, state, closes_at, created_at, commission_percent, rules) VALUES (1, 'g1', 1, 1, '2026-12-26', 'Auction', now(), now(), 5, '{"closeDaysBeforeHomeElectronics":12}');
                INSERT INTO wishes (id, household_id, product_id, group_id, amount, auto_buy, state, created_at) VALUES (1, 1, 1, 1, 10, false, 'Yes', now());
                INSERT INTO orders (id, wish_id, household_id, group_id, state, way, price, late, refunded, total, plus, told_day_before, created_at, hold_ref) VALUES
                    (1, 1, 1, 1, 'Held', 'Door', 1.5, false, 0, 15, false, false, now(), 'tpo_hold1');
                """;
            await command.ExecuteNonQueryAsync();
        }
        await using (var db = _database.NewContext())
        {
            await db.Database.MigrateAsync();
            var categories = await db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Key);
            Assert.Equal(["baby", "feastsSchool", "foodBasics", "freshProduce", "fuelWater", "homeElectronics", "homeServices"], categories.Keys.Order());
            // any category below the Plus floor rises, not only the two seeded ones; the floor comes from the rules: Plus return 2 (changed by the admin) + Pro 1 + take fee 2.0
            Assert.Equal(5m, categories["baby"].CommissionPercent);
            Assert.Equal(("Fresh fruit and vegetables", 5m, false), (categories["freshProduce"].Name, categories["freshProduce"].CommissionPercent, categories["freshProduce"].LongLead));
            Assert.Equal((5m, 5m, true), (categories["foodBasics"].CommissionPercent, categories["homeElectronics"].CommissionPercent, categories["homeElectronics"].LongLead));
            Assert.Equal((CategoryKind.Service, 8m, 1500m), (categories["homeServices"].Kind, categories["homeServices"].CommissionPercent, categories["homeServices"].NewSupplierLimit));
            // the new categories are not born below the floor either (fuelWater would be 4.5 % under a 5 % floor)
            Assert.Equal((5m, 5m), (categories["fuelWater"].CommissionPercent, categories["feastsSchool"].CommissionPercent));
            Assert.Equal(6, await db.Seasons.CountAsync());
            Assert.Equal("freshProduce", (await db.Products.SingleAsync()).Category);
            Assert.Equal(["freshProduce", "foodBasics"], (await db.Suppliers.SingleAsync()).Categories);
            var rules = (await db.Settings.SingleAsync()).Rules;
            Assert.Equal((12, 0.15m, 7, 2.0m), (rules.CloseDaysBeforeLongLead, rules.MinCommission, rules.DecideDays, rules.FeeTakePercent));
            var group = await db.Groups.SingleAsync();
            Assert.Equal((12, 0m), (group.Rules!.CloseDaysBeforeLongLead, group.Rules.MinCommission));
            var card = await db.TestProviderMethods.SingleAsync();
            Assert.StartsWith("tpf_", card.Fingerprint);
            Assert.Equal(card.Fingerprint, (await db.Households.SingleAsync()).CardFingerprint);
            Assert.Equal(card.Fingerprint, (await db.Orders.SingleAsync()).CardFingerprint);
            Assert.Equal(HouseholdKind.Home, (await db.Households.SingleAsync()).Kind);
            // the open-group key now includes the place key: a second open group of the same product, area and day for another building is allowed
            await db.Database.ExecuteSqlRawAsync("INSERT INTO groups (id, code, product_id, area_id, day, state, closes_at, created_at, commission_percent, place_key) VALUES (2, 'g2', 1, 1, '2026-12-26', 'Open', now(), now(), 0, 'b:vine:14')");
            await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlRawAsync("INSERT INTO groups (id, code, product_id, area_id, day, state, closes_at, created_at, commission_percent) VALUES (3, 'g3', 1, 1, '2026-12-26', 'Open', now(), now(), 0)"));
        }
    }
}
