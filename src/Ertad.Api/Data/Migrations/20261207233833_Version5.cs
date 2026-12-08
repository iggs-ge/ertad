using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Ertad.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version5 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_price_rows_way",
                table: "price_rows");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bids_way",
                table: "bids");

            migrationBuilder.AddColumn<int>(
                name: "added_by_payer_id",
                table: "wishes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "bound",
                table: "wishes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "counted_at_end",
                table: "wishes",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "window_index",
                table: "wishes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "dispute_kind",
                table: "test_provider_ops",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "from_ertad",
                table: "test_provider_ops",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "fingerprint",
                table: "test_provider_methods",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "foreign",
                table: "test_provider_methods",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "three_ds",
                table: "test_provider_methods",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "card_fingerprint",
                table: "suppliers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "early_payout",
                table: "suppliers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "order_id",
                table: "supplier_charges",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "added_by_payer_id",
                table: "subscriptions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "drawing",
                table: "products",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "groups_by",
                table: "products",
                type: "text",
                nullable: false,
                defaultValue: "Area");

            migrationBuilder.AddColumn<int>(
                name: "season_id",
                table: "products",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "captain_claim",
                table: "problems",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "captain_id",
                table: "problems",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "windows",
                table: "price_rows",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "waived",
                table: "periods",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "captain_id",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "captain_miss",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "card_fingerprint",
                table: "orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "early_amount",
                table: "orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "early_fee",
                table: "orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "early_payout_id",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "early_settled_at",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ertad_refunded",
                table: "orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "foreign",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "hand_on",
                table: "orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "hand_on_code",
                table: "orders",
                type: "char(6)",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "hand_on_until",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "hand_on_wrong_codes",
                table: "orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "handed_on_at",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "payer_id",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "three_ds",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "window_index",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "worker_name",
                table: "orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "building_key",
                table: "households",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "card_fingerprint",
                table: "households",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "company_code",
                table: "households",
                type: "char(9)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "company_name",
                table: "households",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "demo_by_hand_day",
                table: "households",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "flat",
                table: "households",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "households",
                type: "text",
                nullable: false,
                defaultValue: "Home");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "maybe_until",
                table: "households",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "number",
                table: "households",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "street",
                table: "households",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "street_key",
                table: "households",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "usual_order",
                table: "households",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "place_key",
                table: "groups",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "season_id",
                table: "groups",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "captain_id",
                table: "drops",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "payer_id",
                table: "checkouts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "drawing",
                table: "categories",
                type: "text",
                nullable: false,
                defaultValue: "letter");

            migrationBuilder.AddColumn<string>(
                name: "georgian",
                table: "categories",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "categories",
                type: "text",
                nullable: false,
                defaultValue: "Goods");

            migrationBuilder.AddColumn<bool>(
                name: "long_lead",
                table: "categories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "name",
                table: "categories",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "counts_payer",
                table: "card_disputes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "from_ertad",
                table: "card_disputes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "card_disputes",
                type: "text",
                nullable: false,
                defaultValue: "NotReceived");

            migrationBuilder.AddColumn<int>(
                name: "payer_id",
                table: "card_disputes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "shifted",
                table: "card_disputes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "windows",
                table: "bids",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "captains",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    household_id = table.Column<int>(type: "integer", nullable: false),
                    area_id = table.Column<int>(type: "integer", nullable: false),
                    building_key = table.Column<string>(type: "text", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    period_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    free_periods = table.Column<int>(type: "integer", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    end_reason = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_captains", x => x.id);
                    table.ForeignKey(
                        name: "fk_captains_areas_area_id",
                        column: x => x.area_id,
                        principalTable: "areas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_captains_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payers",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    card_ref = table.Column<string>(type: "text", nullable: true),
                    card_fingerprint = table.Column<string>(type: "text", nullable: true),
                    card_saved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payers", x => x.id);
                    table.ForeignKey(
                        name: "fk_payers_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "price_reports",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    household_id = table.Column<int>(type: "integer", nullable: false),
                    product_id = table.Column<int>(type: "integer", nullable: false),
                    area_id = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    paid = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    shop = table.Column<string>(type: "text", nullable: true),
                    seen_on = table.Column<DateOnly>(type: "date", nullable: false),
                    card_fingerprint = table.Column<string>(type: "text", nullable: true),
                    address_key = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_price_reports", x => x.id);
                    table.ForeignKey(
                        name: "fk_price_reports_areas_area_id",
                        column: x => x.area_id,
                        principalTable: "areas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_price_reports_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_price_reports_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "seasons",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "text", nullable: false),
                    rule = table.Column<string>(type: "text", nullable: false),
                    from_month = table.Column<int>(type: "integer", nullable: true),
                    from_day = table.Column<int>(type: "integer", nullable: true),
                    to_month = table.Column<int>(type: "integer", nullable: true),
                    to_day = table.Column<int>(type: "integer", nullable: true),
                    from_offset = table.Column<int>(type: "integer", nullable: true),
                    to_offset = table.Column<int>(type: "integer", nullable: true),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_seasons", x => x.id);
                    table.CheckConstraint("ck_seasons_rule", "(rule = 'Fixed' and from_month is not null and from_day is not null and to_month is not null and to_day is not null) or (rule = 'Easter' and from_offset is not null and to_offset is not null and from_offset <= to_offset)");
                });

            migrationBuilder.CreateTable(
                name: "payer_links",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    payer_id = table.Column<int>(type: "integer", nullable: true),
                    household_id = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    invited_by = table.Column<string>(type: "text", nullable: false),
                    token_hash = table.Column<string>(type: "text", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    monthly_limit = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ended_by = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payer_links", x => x.id);
                    table.CheckConstraint("ck_payer_links_limit", "monthly_limit > 0");
                    table.ForeignKey(
                        name: "fk_payer_links_households_household_id",
                        column: x => x.household_id,
                        principalTable: "households",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payer_links_payers_payer_id",
                        column: x => x.payer_id,
                        principalTable: "payers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            // ---- (2) the data of TECHNICAL.md 0, after the new tables and columns, before the keys, checks and indexes ----
            migrationBuilder.Sql("""
                -- categories become data; one spelling of the keys everywhere (the JSON one)
                UPDATE categories SET key = lower(left(key, 1)) || substr(key, 2);
                UPDATE products SET category = lower(left(category, 1)) || substr(category, 2);
                UPDATE suppliers SET categories = ARRAY(SELECT lower(left(c, 1)) || substr(c, 2) FROM unnest(categories) c);
                UPDATE households SET save_on = ARRAY(SELECT lower(left(c, 1)) || substr(c, 2) FROM unnest(save_on) c);
                UPDATE categories SET name = CASE key WHEN 'foodBasics' THEN 'Food basics' WHEN 'freshProduce' THEN 'Fresh fruit and vegetables'
                    WHEN 'dairyBreakfast' THEN 'Dairy and breakfast' WHEN 'cleaning' THEN 'Cleaning' WHEN 'baby' THEN 'Baby' WHEN 'pets' THEN 'Pets'
                    ELSE 'Home and electronics' END,
                  long_lead = (key = 'homeElectronics'),
                  drawing = CASE key WHEN 'foodBasics' THEN 'grains' WHEN 'freshProduce' THEN 'rootVeg' WHEN 'dairyBreakfast' THEN 'dairy'
                    WHEN 'cleaning' THEN 'cleaning' WHEN 'baby' THEN 'baby' WHEN 'pets' THEN 'pets' ELSE 'electronics' END;
                -- an existing database only (a new one gets them from Seed/Catalogue.cs at its first start)
                INSERT INTO categories (key, name, georgian, kind, commission_percent, new_supplier_limit, long_lead, drawing, created_at)
                  SELECT * FROM (VALUES
                  ('homeServices', 'Home services', 'მომსახურება', 'Service', 8, 1500, false, 'service', now()),
                  ('fuelWater', 'Fuel and water', 'შეშა გაზი წყალი', 'Goods', 4.5, 3000, false, 'fuel', now()),
                  ('feastsSchool', 'Feasts and school', 'სუფრა სკოლა', 'Goods', 5, 1000, false, 'feast', now())) v
                  WHERE EXISTS (SELECT 1 FROM categories)
                  ON CONFLICT (key) DO NOTHING;
                -- every category below the new Plus floor (decision 17: plusReturnPercent + proReduction + feeTakePercent, as CatalogueFlow.PlusRefusal;
                -- 1.5 + 1 + 2.0 with the default rules), while Plus is on; else each later settings or category save is refused.
                -- After the INSERT above, so the three new categories are not born below a floor raised by an admin's rules.
                UPDATE categories SET commission_percent = f.fl FROM (SELECT coalesce((SELECT (rules ->> 'plusReturnPercent')::numeric FROM settings ORDER BY id LIMIT 1), 1.5)
                    + coalesce((SELECT (rules ->> 'proReduction')::numeric FROM settings ORDER BY id LIMIT 1), 1)
                    + coalesce((SELECT (rules ->> 'feeTakePercent')::numeric FROM settings ORDER BY id LIMIT 1), 2.0) AS fl) f
                  WHERE commission_percent < f.fl
                  AND coalesce((SELECT (rules ->> 'plusOn')::boolean FROM settings ORDER BY id LIMIT 1), true);
                -- seasonal events (DECISIONS v5, 3), an existing database only
                INSERT INTO seasons (name, rule, from_month, from_day, to_month, to_day, from_offset, to_offset, active, created_at)
                  SELECT * FROM (VALUES
                  ('Firewood and gas', 'Fixed', 9, 1, 12, 31, null::int, null::int, true, now()),
                  ('Bottled water', 'Fixed', 6, 1, 8, 31, null, null, true, now()),
                  ('Back to school', 'Fixed', 8, 15, 9, 15, null, null, true, now()),
                  ('Easter feast', 'Easter', null, null, null, null, -21, -1, true, now()),
                  ('New Year feast', 'Fixed', 12, 1, 12, 31, null, null, true, now()),
                  ('Grape harvest', 'Fixed', 9, 1, 10, 31, null, null, true, now())) v
                  WHERE EXISTS (SELECT 1 FROM categories);
                -- rules: one renamed key, new keys (A-7)
                UPDATE settings SET rules = (rules - 'closeDaysBeforeHomeElectronics')
                  || jsonb_build_object('closeDaysBeforeLongLead', coalesce(rules -> 'closeDaysBeforeHomeElectronics', '13'::jsonb))
                  || '{"minCommission":0.15,"earlyPayoutPercent":80,"earlyFeePercent":1.5,"earlyFeeProPercent":1.0,"earlyMinDone":5,
                       "businessMostTimes":10,"businessPlusFee":10.00,"newPayerLimit":150.00,"newPayerConfirmed":2,"payerDisputesStop":2,
                       "captainMinNeighbours":4,"captainMinOrders":300.00,"handOnHours":48,"serviceMinHouseholds":3,"publicMinHouseholds":3,
                       "referenceDays":180,"receiptDays":45,"receiptMinHouseholds":3,"receiptOutlierPercent":40,"receiptBandPercent":25,
                       "suspendMissedFrom":20,"suspendMissedPercent":5,"suspendMinRatedOrders":2,
                       "feeTakePercent":2.0,"feeForeignPercent":1.0,"feeOperation":0.05}'::jsonb;
                -- groups opened before version 5 keep their copy; they get no minimum commission (their opening rules had none)
                UPDATE groups SET rules = (rules - 'closeDaysBeforeHomeElectronics')
                  || jsonb_build_object('closeDaysBeforeLongLead', coalesce(rules -> 'closeDaysBeforeHomeElectronics', '13'::jsonb))
                  || '{"minCommission":0,"publicMinHouseholds":3}'::jsonb WHERE rules IS NOT NULL;
                -- every existing test card is its own card; orders and households remember the fingerprint of the card that paid
                UPDATE test_provider_methods SET fingerprint = 'tpf_' || substr(md5(ref), 1, 20);
                UPDATE households h SET card_fingerprint = m.fingerprint FROM test_provider_methods m WHERE m.ref = h.card_ref;
                UPDATE suppliers s SET card_fingerprint = m.fingerprint FROM test_provider_methods m WHERE m.ref = s.card_ref;
                UPDATE orders o SET card_fingerprint = m.fingerprint
                  FROM test_provider_ops t JOIN test_provider_methods m ON m.ref = t.method_ref WHERE t.ref = o.hold_ref;
                """);

            // ---- (4) the keys, checks and indexes that need the data above ----
            migrationBuilder.Sql("""
                ALTER TABLE categories ADD CONSTRAINT ck_categories_key CHECK (key ~ '^[a-z][A-Za-z]{1,39}$');
                CREATE UNIQUE INDEX ux_categories_name ON categories (lower(name));
                CREATE UNIQUE INDEX ux_seasons_name ON seasons (lower(name));
                DROP INDEX ix_groups_product_id_area_id_day;
                CREATE UNIQUE INDEX ux_groups_open ON groups (product_id, area_id, day, coalesce(place_key, '')) WHERE state IN ('Open', 'Auction');
                """);

            migrationBuilder.CreateIndex(
                name: "ix_test_provider_methods_fingerprint",
                table: "test_provider_methods",
                column: "fingerprint");

            migrationBuilder.CreateIndex(
                name: "ix_supplier_charges_order_id",
                table: "supplier_charges",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_products_season_id",
                table: "products",
                column: "season_id");

            migrationBuilder.CreateIndex(
                name: "ix_problems_captain_id",
                table: "problems",
                column: "captain_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_price_rows_way",
                table: "price_rows",
                sql: "door or pickup_point_id is not null or windows is not null");

            migrationBuilder.CreateIndex(
                name: "ix_orders_captain_id",
                table: "orders",
                column: "captain_id");

            migrationBuilder.CreateIndex(
                name: "ix_orders_early_payout_id",
                table: "orders",
                column: "early_payout_id");

            migrationBuilder.CreateIndex(
                name: "ix_orders_payer_id",
                table: "orders",
                column: "payer_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_hand_on_code",
                table: "orders",
                sql: "hand_on_code is null or way = 'Captain'");

            migrationBuilder.CreateIndex(
                name: "ix_households_building_key",
                table: "households",
                column: "building_key");

            migrationBuilder.CreateIndex(
                name: "ix_households_card_fingerprint",
                table: "households",
                column: "card_fingerprint");

            migrationBuilder.CreateIndex(
                name: "ix_households_company_code",
                table: "households",
                column: "company_code",
                unique: true,
                filter: "company_code is not null");

            migrationBuilder.CreateIndex(
                name: "ix_households_street_key",
                table: "households",
                column: "street_key");

            migrationBuilder.AddCheckConstraint(
                name: "ck_households_company",
                table: "households",
                sql: "(kind = 'Business' and company_name is not null and company_code ~ '^[0-9]{9}$') or (kind = 'Home' and company_name is null and company_code is null)");

            migrationBuilder.CreateIndex(
                name: "ix_groups_product_id",
                table: "groups",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_groups_season_id",
                table: "groups",
                column: "season_id");

            migrationBuilder.CreateIndex(
                name: "ix_drops_captain_id",
                table: "drops",
                column: "captain_id");

            migrationBuilder.CreateIndex(
                name: "ix_checkouts_payer_id",
                table: "checkouts",
                column: "payer_id");

            migrationBuilder.CreateIndex(
                name: "ix_card_disputes_payer_id",
                table: "card_disputes",
                column: "payer_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bids_way",
                table: "bids",
                sql: "door_from is not null or pickup_point_id is not null or windows is not null");

            migrationBuilder.CreateIndex(
                name: "ix_captains_area_id",
                table: "captains",
                column: "area_id");

            migrationBuilder.CreateIndex(
                name: "ix_captains_building_key",
                table: "captains",
                column: "building_key",
                unique: true,
                filter: "ended_at is null");

            migrationBuilder.CreateIndex(
                name: "ix_captains_household_id",
                table: "captains",
                column: "household_id");

            migrationBuilder.CreateIndex(
                name: "ix_captains_household_id1",
                table: "captains",
                column: "household_id",
                unique: true,
                filter: "ended_at is null");

            migrationBuilder.CreateIndex(
                name: "ix_payer_links_household_id",
                table: "payer_links",
                column: "household_id",
                unique: true,
                filter: "state = 'Active'");

            migrationBuilder.CreateIndex(
                name: "ix_payer_links_payer_id_household_id",
                table: "payer_links",
                columns: new[] { "payer_id", "household_id" },
                unique: true,
                filter: "state in ('Invited','Active') and payer_id is not null");

            migrationBuilder.CreateIndex(
                name: "ix_payer_links_token_hash",
                table: "payer_links",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_payers_user_id",
                table: "payers",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_price_reports_area_id",
                table: "price_reports",
                column: "area_id");

            migrationBuilder.CreateIndex(
                name: "ix_price_reports_household_id_product_id_seen_on",
                table: "price_reports",
                columns: new[] { "household_id", "product_id", "seen_on" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_price_reports_product_id_seen_on",
                table: "price_reports",
                columns: new[] { "product_id", "seen_on" });

            migrationBuilder.AddForeignKey(
                name: "fk_card_disputes_payers_payer_id",
                table: "card_disputes",
                column: "payer_id",
                principalTable: "payers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_checkouts_payers_payer_id",
                table: "checkouts",
                column: "payer_id",
                principalTable: "payers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_drops_captains_captain_id",
                table: "drops",
                column: "captain_id",
                principalTable: "captains",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_groups_seasons_season_id",
                table: "groups",
                column: "season_id",
                principalTable: "seasons",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_captains_captain_id",
                table: "orders",
                column: "captain_id",
                principalTable: "captains",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_payers_payer_id",
                table: "orders",
                column: "payer_id",
                principalTable: "payers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_payouts_early_payout_id",
                table: "orders",
                column: "early_payout_id",
                principalTable: "payouts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_problems_captains_captain_id",
                table: "problems",
                column: "captain_id",
                principalTable: "captains",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_products_seasons_season_id",
                table: "products",
                column: "season_id",
                principalTable: "seasons",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_supplier_charges_orders_order_id",
                table: "supplier_charges",
                column: "order_id",
                principalTable: "orders",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ux_groups_open; DROP INDEX IF EXISTS ux_categories_name; DROP INDEX IF EXISTS ux_seasons_name; ALTER TABLE categories DROP CONSTRAINT IF EXISTS ck_categories_key;");

            migrationBuilder.DropForeignKey(
                name: "fk_card_disputes_payers_payer_id",
                table: "card_disputes");

            migrationBuilder.DropForeignKey(
                name: "fk_checkouts_payers_payer_id",
                table: "checkouts");

            migrationBuilder.DropForeignKey(
                name: "fk_drops_captains_captain_id",
                table: "drops");

            migrationBuilder.DropForeignKey(
                name: "fk_groups_seasons_season_id",
                table: "groups");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_captains_captain_id",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_payers_payer_id",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_payouts_early_payout_id",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_problems_captains_captain_id",
                table: "problems");

            migrationBuilder.DropForeignKey(
                name: "fk_products_seasons_season_id",
                table: "products");

            migrationBuilder.DropForeignKey(
                name: "fk_supplier_charges_orders_order_id",
                table: "supplier_charges");

            migrationBuilder.DropTable(
                name: "captains");

            migrationBuilder.DropTable(
                name: "payer_links");

            migrationBuilder.DropTable(
                name: "price_reports");

            migrationBuilder.DropTable(
                name: "seasons");

            migrationBuilder.DropTable(
                name: "payers");

            migrationBuilder.DropIndex(
                name: "ix_test_provider_methods_fingerprint",
                table: "test_provider_methods");

            migrationBuilder.DropIndex(
                name: "ix_supplier_charges_order_id",
                table: "supplier_charges");

            migrationBuilder.DropIndex(
                name: "ix_products_season_id",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_problems_captain_id",
                table: "problems");

            migrationBuilder.DropCheckConstraint(
                name: "ck_price_rows_way",
                table: "price_rows");

            migrationBuilder.DropIndex(
                name: "ix_orders_captain_id",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_early_payout_id",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_payer_id",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_hand_on_code",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_households_building_key",
                table: "households");

            migrationBuilder.DropIndex(
                name: "ix_households_card_fingerprint",
                table: "households");

            migrationBuilder.DropIndex(
                name: "ix_households_company_code",
                table: "households");

            migrationBuilder.DropIndex(
                name: "ix_households_street_key",
                table: "households");

            migrationBuilder.DropCheckConstraint(
                name: "ck_households_company",
                table: "households");

            migrationBuilder.DropIndex(
                name: "ix_groups_product_id",
                table: "groups");

            migrationBuilder.DropIndex(
                name: "ix_groups_season_id",
                table: "groups");

            migrationBuilder.DropIndex(
                name: "ix_drops_captain_id",
                table: "drops");

            migrationBuilder.DropIndex(
                name: "ix_checkouts_payer_id",
                table: "checkouts");

            migrationBuilder.DropIndex(
                name: "ix_card_disputes_payer_id",
                table: "card_disputes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bids_way",
                table: "bids");

            migrationBuilder.DropColumn(
                name: "added_by_payer_id",
                table: "wishes");

            migrationBuilder.DropColumn(
                name: "bound",
                table: "wishes");

            migrationBuilder.DropColumn(
                name: "counted_at_end",
                table: "wishes");

            migrationBuilder.DropColumn(
                name: "window_index",
                table: "wishes");

            migrationBuilder.DropColumn(
                name: "dispute_kind",
                table: "test_provider_ops");

            migrationBuilder.DropColumn(
                name: "from_ertad",
                table: "test_provider_ops");

            migrationBuilder.DropColumn(
                name: "fingerprint",
                table: "test_provider_methods");

            migrationBuilder.DropColumn(
                name: "foreign",
                table: "test_provider_methods");

            migrationBuilder.DropColumn(
                name: "three_ds",
                table: "test_provider_methods");

            migrationBuilder.DropColumn(
                name: "card_fingerprint",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "early_payout",
                table: "suppliers");

            migrationBuilder.DropColumn(
                name: "order_id",
                table: "supplier_charges");

            migrationBuilder.DropColumn(
                name: "added_by_payer_id",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "drawing",
                table: "products");

            migrationBuilder.DropColumn(
                name: "groups_by",
                table: "products");

            migrationBuilder.DropColumn(
                name: "season_id",
                table: "products");

            migrationBuilder.DropColumn(
                name: "captain_claim",
                table: "problems");

            migrationBuilder.DropColumn(
                name: "captain_id",
                table: "problems");

            migrationBuilder.DropColumn(
                name: "windows",
                table: "price_rows");

            migrationBuilder.DropColumn(
                name: "waived",
                table: "periods");

            migrationBuilder.DropColumn(
                name: "captain_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "captain_miss",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "card_fingerprint",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "early_amount",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "early_fee",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "early_payout_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "early_settled_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "ertad_refunded",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "foreign",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "hand_on",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "hand_on_code",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "hand_on_until",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "hand_on_wrong_codes",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "handed_on_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "payer_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "three_ds",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "window_index",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "worker_name",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "building_key",
                table: "households");

            migrationBuilder.DropColumn(
                name: "card_fingerprint",
                table: "households");

            migrationBuilder.DropColumn(
                name: "company_code",
                table: "households");

            migrationBuilder.DropColumn(
                name: "company_name",
                table: "households");

            migrationBuilder.DropColumn(
                name: "demo_by_hand_day",
                table: "households");

            migrationBuilder.DropColumn(
                name: "flat",
                table: "households");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "households");

            migrationBuilder.DropColumn(
                name: "maybe_until",
                table: "households");

            migrationBuilder.DropColumn(
                name: "number",
                table: "households");

            migrationBuilder.DropColumn(
                name: "street",
                table: "households");

            migrationBuilder.DropColumn(
                name: "street_key",
                table: "households");

            migrationBuilder.DropColumn(
                name: "usual_order",
                table: "households");

            migrationBuilder.DropColumn(
                name: "place_key",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "season_id",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "captain_id",
                table: "drops");

            migrationBuilder.DropColumn(
                name: "payer_id",
                table: "checkouts");

            migrationBuilder.DropColumn(
                name: "drawing",
                table: "categories");

            migrationBuilder.DropColumn(
                name: "georgian",
                table: "categories");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "categories");

            migrationBuilder.DropColumn(
                name: "long_lead",
                table: "categories");

            migrationBuilder.DropColumn(
                name: "name",
                table: "categories");

            migrationBuilder.DropColumn(
                name: "counts_payer",
                table: "card_disputes");

            migrationBuilder.DropColumn(
                name: "from_ertad",
                table: "card_disputes");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "card_disputes");

            migrationBuilder.DropColumn(
                name: "payer_id",
                table: "card_disputes");

            migrationBuilder.DropColumn(
                name: "shifted",
                table: "card_disputes");

            migrationBuilder.DropColumn(
                name: "windows",
                table: "bids");

            migrationBuilder.AddCheckConstraint(
                name: "ck_price_rows_way",
                table: "price_rows",
                sql: "door or pickup_point_id is not null");

            migrationBuilder.CreateIndex(
                name: "ix_groups_product_id_area_id_day",
                table: "groups",
                columns: new[] { "product_id", "area_id", "day" },
                unique: true,
                filter: "state in ('Open', 'Auction')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bids_way",
                table: "bids",
                sql: "door_from is not null or pickup_point_id is not null");
        }
    }
}
