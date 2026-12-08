using System.Text.Json;
using Ertad.Config;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ertad.Data;

public class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public const string BidSequence = "bid_seq";

    /// <summary>Set by the writer: the time of the app for created_at.</summary>
    public DateTimeOffset? Now { get; set; }

    public DbSet<Settings> Settings => Set<Settings>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Season> Seasons => Set<Season>();
    public DbSet<Payer> Payers => Set<Payer>();
    public DbSet<PayerLink> PayerLinks => Set<PayerLink>();
    public DbSet<Captain> Captains => Set<Captain>();
    public DbSet<PriceReport> PriceReports => Set<PriceReport>();
    public DbSet<Area> Areas => Set<Area>();
    public DbSet<User> Users => Set<User>();
    public DbSet<PasswordLink> PasswordLinks => Set<PasswordLink>();
    public DbSet<PasswordRequest> PasswordRequests => Set<PasswordRequest>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<Household> Households => Set<Household>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ShopPrice> ShopPrices => Set<ShopPrice>();
    public DbSet<Basket> Baskets => Set<Basket>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<SubscriptionDay> SubscriptionDays => Set<SubscriptionDay>();
    public DbSet<Wish> Wishes => Set<Wish>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<PickupPoint> PickupPoints => Set<PickupPoint>();
    public DbSet<Bid> Bids => Set<Bid>();
    public DbSet<BidVersion> BidVersions => Set<BidVersion>();
    public DbSet<SupplierOrder> SupplierOrders => Set<SupplierOrder>();
    public DbSet<PassOn> PassOns => Set<PassOn>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Problem> Problems => Set<Problem>();
    public DbSet<RecordEvent> RecordEvents => Set<RecordEvent>();
    public DbSet<Period> Periods => Set<Period>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Checkout> Checkouts => Set<Checkout>();
    public DbSet<TestProviderMethod> TestProviderMethods => Set<TestProviderMethod>();
    public DbSet<TestProviderOp> TestProviderOps => Set<TestProviderOp>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<History> History => Set<History>();
    public DbSet<RequestLog> RequestLog => Set<RequestLog>();
    public DbSet<JobError> JobErrors => Set<JobError>();
    public DbSet<DemoBid> DemoBids => Set<DemoBid>();
    public DbSet<Drop> Drops => Set<Drop>();
    public DbSet<PriceRow> PriceRows => Set<PriceRow>();
    public DbSet<Payout> Payouts => Set<Payout>();
    public DbSet<SupplierCharge> SupplierCharges => Set<SupplierCharge>();
    public DbSet<CardDispute> CardDisputes => Set<CardDispute>();
    public DbSet<ReconcileMismatch> ReconcileMismatches => Set<ReconcileMismatch>();

    public static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        Common(options.UseNpgsql(connectionString, npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

    /// <summary>On an open connection, for the seed, which is one transaction.</summary>
    public static void Configure(DbContextOptionsBuilder options, System.Data.Common.DbConnection connection) =>
        Common(options.UseNpgsql(connection, npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

    private static void Common(DbContextOptionsBuilder options) => options.UseSnakeCaseNamingConvention();

    /// <summary>The next number of the bid order (3.3).</summary>
    public async Task<long> NextSeqAsync() => (await Database.SqlQueryRaw<long>($"select nextval('{BidSequence}') as \"Value\"").ToListAsync()).Single();

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        foreach (var entry in ChangeTracker.Entries<Row>())
            if (entry.State == EntityState.Added && entry.Entity.CreatedAt == default)
                entry.Entity.CreatedAt = Now ?? DateTimeOffset.UtcNow;
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<Enum>().HaveConversion<string>();
        builder.Properties<decimal>().HavePrecision(12, 2);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasSequence<long>(BidSequence);
        model.Entity<Settings>(e =>
        {
            e.ToTable("settings", t => t.HasCheckConstraint("ck_settings_one_row", "id = 1"));
            e.Property(x => x.Id).ValueGeneratedNever();
            Json(e.Property(x => x.Rules));
        });
        // version 5: the key check and unique lower(name) are raw SQL of the Version5 migration (made after its data SQL)
        model.Entity<Category>(e =>
        {
            e.ToTable("categories", t =>
            {
                t.HasCheckConstraint("ck_categories_commission", "commission_percent between 0 and 20");
                t.HasCheckConstraint("ck_categories_new_supplier_limit", "new_supplier_limit > 0");
            });
            e.Property(x => x.NewSupplierLimit).HasDefaultValue(300m);
            e.Property(x => x.Kind).HasDefaultValue(CategoryKind.Goods);
            e.Property(x => x.LongLead).HasDefaultValue(false);
            e.Property(x => x.Drawing).HasDefaultValue("letter");
            e.Property(x => x.Georgian).HasDefaultValue("");
            e.HasKey(x => x.Key);
            Percent(e.Property(x => x.CommissionPercent));
        });
        model.Entity<Area>().HasIndex(x => x.Name).IsUnique();
        model.Entity<User>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.HouseholdId);
            e.HasOne(x => x.Household).WithMany(h => h.Members).HasForeignKey(x => x.HouseholdId);
        });
        model.Entity<PasswordLink>().HasIndex(x => x.TokenHash).IsUnique();
        model.Entity<PasswordRequest>().HasIndex(x => x.DoneAt);
        model.Entity<Invitation>(e =>
        {
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne(x => x.InvitedByUser).WithMany().HasForeignKey(x => x.InvitedBy);
        });
        model.Entity<Household>(e =>
        {
            e.ToTable("households", t =>
            {
                t.HasCheckConstraint("ck_households_people", "people between 1 and 8");
                t.HasCheckConstraint("ck_households_company", "(kind = 'Business' and company_name is not null and company_code ~ '^[0-9]{9}$') or (kind = 'Home' and company_name is null and company_code is null)");
            });
            e.HasIndex(x => x.AreaId);
            e.Property(x => x.Kind).HasDefaultValue(HouseholdKind.Home);
            e.Property(x => x.CompanyCode).HasColumnType("char(9)");
            e.HasIndex(x => x.CompanyCode).IsUnique().HasFilter("company_code is not null");
            e.HasIndex(x => x.BuildingKey);
            e.HasIndex(x => x.StreetKey);
            e.HasIndex(x => x.CardFingerprint);
            Names(e.Property(x => x.SaveOn));
        });
        model.Entity<Product>(e =>
        {
            e.ToTable("products", t => t.HasCheckConstraint("ck_products_amounts", "smallest > 0 and most >= smallest"));
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.GroupsBy).HasDefaultValue(GroupsBy.Area);
            e.HasOne(x => x.Season).WithMany().HasForeignKey(x => x.SeasonId);
            Amount(e.Property(x => x.Smallest));
            Amount(e.Property(x => x.Most));
        });
        model.Entity<ShopPrice>(e =>
        {
            e.ToTable("shop_prices", t => t.HasCheckConstraint("ck_shop_prices_price", "price > 0"));
            e.HasIndex(x => new { x.ProductId, x.SeenOn, x.Id }).IsDescending(false, true, true);
        });
        model.Entity<Basket>().HasMany(x => x.Items).WithOne().HasForeignKey(x => x.BasketId);
        model.Entity<BasketItem>(e =>
        {
            e.ToTable("basket_items");
            e.HasIndex(x => new { x.BasketId, x.ProductId }).IsUnique();
            Amount(e.Property(x => x.Amount));
        });
        model.Entity<Subscription>(e =>
        {
            e.HasIndex(x => new { x.HouseholdId, x.State });
            e.HasIndex(x => new { x.HouseholdId, x.Rhythm }, "ux_subscriptions_own_list").IsUnique().HasFilter("is_own_list and state <> 'Cancelled'");
            e.HasOne<Basket>().WithMany().HasForeignKey(x => x.BasketId);
            e.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.SubscriptionId);
            e.HasMany(x => x.Days).WithOne().HasForeignKey(x => x.SubscriptionId);
        });
        model.Entity<SubscriptionItem>(e =>
        {
            e.ToTable("subscription_items", t =>
            {
                t.HasCheckConstraint("ck_subscription_items_auto_buy", "not auto_buy or max_price is not null");
                t.HasCheckConstraint("ck_subscription_items_limit_from", "limit_from = 'Typed' or auto_buy");
            });
            e.Property(x => x.LimitFrom).HasDefaultValue(LimitFrom.Typed).HasSentinel((LimitFrom)(-1));
            e.HasIndex(x => new { x.SubscriptionId, x.ProductId }).IsUnique();
            Amount(e.Property(x => x.Amount));
        });
        model.Entity<SubscriptionDay>().HasKey(x => new { x.SubscriptionId, x.Day });
        model.Entity<Wish>(e =>
        {
            e.ToTable("wishes", t =>
            {
                t.HasCheckConstraint("ck_wishes_what", "product_id is not null or free_text is not null");
                t.HasCheckConstraint("ck_wishes_auto_buy", "not auto_buy or max_price is not null");
                t.HasCheckConstraint("ck_wishes_limit_from", "limit_from = 'Typed' or auto_buy");
                t.HasCheckConstraint("ck_wishes_group", "group_id is not null or state not in ('InGroup', 'Asked', 'Yes', 'No', 'Ordered')");
            });
            Amount(e.Property(x => x.Amount));
            e.HasIndex(x => new { x.HouseholdId, x.ProductId }, "ux_wishes_one_time").IsUnique()
                .HasFilter("subscription_id is null and state in ('Waiting', 'InGroup')");
            e.HasIndex(x => new { x.SubscriptionId, x.ProductId, x.Day }, "ux_wishes_subscription_day").IsUnique().HasFilter("state <> 'Ended'");
            e.HasIndex(x => new { x.GroupId, x.State });
            e.HasIndex(x => new { x.HouseholdId, x.State });
            e.HasIndex(x => new { x.State, x.LastsUntil });
            e.HasOne<User>().WithMany().HasForeignKey(x => x.MadeBy);
            e.Property(x => x.LimitFrom).HasDefaultValue(LimitFrom.Typed).HasSentinel((LimitFrom)(-1));
        });
        model.Entity<Group>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            // ux_groups_open (product_id, area_id, day, coalesce(place_key, '')) where state in (Open, Auction): raw SQL of the Version5 migration
            e.HasOne<Season>().WithMany().HasForeignKey(x => x.SeasonId);
            e.HasIndex(x => new { x.State, x.OpensAt });
            e.HasIndex(x => new { x.State, x.EndsAt });
            e.HasIndex(x => new { x.State, x.AnswerUntil });
            Json(e.Property(x => x.Rules!));
            Percent(e.Property(x => x.CommissionPercent));
            Amount(e.Property(x => x.QuantityAtEnd));
            e.HasOne(x => x.WinningBid).WithMany().HasForeignKey(x => x.WinningBidId);
            e.Ignore(x => x.JoinUntil);
        });
        model.Entity<Supplier>(e =>
        {
            e.ToTable("suppliers", t =>
            {
                t.HasCheckConstraint("ck_suppliers_company_code", "company_code ~ '^[0-9]{9}$'");
                t.HasCheckConstraint("ck_suppliers_door", "door_from is null or door_from < door_to");
            });
            e.Property(x => x.CompanyCode).HasColumnType("char(9)");
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasIndex(x => x.Name).IsUnique();
            e.HasIndex(x => x.CompanyCode).IsUnique();
            e.HasIndex(x => x.State);
            e.HasIndex(x => x.PayoutRef).IsUnique().HasFilter("payout_ref is not null");
            Names(e.Property(x => x.Categories));
            e.HasMany(x => x.PickupPoints).WithOne().HasForeignKey(x => x.SupplierId);
        });
        model.Entity<PickupPoint>(e =>
        {
            e.ToTable("pickup_points", t =>
            {
                t.HasCheckConstraint("ck_pickup_points_open_days", "open_days is null or open_days between 1 and 127");
                t.HasCheckConstraint("ck_pickup_points_hours", "opens is null or closes is null or opens < closes");
            });
            e.HasIndex(x => new { x.SupplierId, x.Name }).IsUnique();
            e.Property(x => x.OpenDays).HasConversion<short?>();
        });
        model.Entity<Bid>(e =>
        {
            e.ToTable("bids", t =>
            {
                t.HasCheckConstraint("ck_bids_way", "door_from is not null or pickup_point_id is not null or windows is not null");
                t.HasCheckConstraint("ck_bids_price", "price > 0");
            });
            e.HasIndex(x => new { x.GroupId, x.SupplierId }).IsUnique();
            e.HasIndex(x => new { x.GroupId, x.State });
            e.HasIndex(x => new { x.SupplierId, x.State, x.WonAt });
            Json(e.Property(x => x.Steps));
            Json(e.Property(x => x.Windows!));
            Amount(e.Property(x => x.Minimum));
            Percent(e.Property(x => x.CommissionPercent));
            e.HasOne<PriceRow>().WithMany().HasForeignKey(x => x.PriceRowId).OnDelete(DeleteBehavior.SetNull);
        });
        model.Entity<BidVersion>(e =>
        {
            e.HasIndex(x => new { x.BidId, x.At });
            e.HasOne<Bid>().WithMany().HasForeignKey(x => x.BidId);
            Json(e.Property(x => x.Steps));
        });
        model.Entity<SupplierOrder>(e =>
        {
            e.HasIndex(x => x.GroupId).IsUnique();
            e.HasIndex(x => new { x.State, x.AcceptUntil });
            e.HasIndex(x => new { x.SupplierId, x.State });
            Amount(e.Property(x => x.Quantity));
        });
        model.Entity<PassOn>(e =>
        {
            e.HasIndex(x => x.SupplierOrderId);
            e.HasOne<SupplierOrder>().WithMany().HasForeignKey(x => x.SupplierOrderId);
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
            e.HasOne<Bid>().WithMany().HasForeignKey(x => x.BidId);
        });
        model.Entity<Order>(e =>
        {
            e.ToTable("orders", t =>
            {
                t.HasCheckConstraint("ck_orders_refunded", "refunded >= 0 and refunded + disputed <= total");
                t.HasCheckConstraint("ck_orders_disputed", "disputed >= 0");
                t.HasCheckConstraint("ck_orders_stars", "stars is null or stars between 1 and 5");
                t.HasCheckConstraint("ck_orders_new_way", "new_way is null or state = 'Ordered'");
                t.HasCheckConstraint("ck_orders_hand_on_code", "hand_on_code is null or way = 'Captain'");
            });
            e.Property(x => x.HandOnCode).HasColumnType("char(6)");
            e.HasOne<Payer>().WithMany().HasForeignKey(x => x.PayerId);
            e.HasOne<Captain>().WithMany().HasForeignKey(x => x.CaptainId);
            e.HasOne<Payout>().WithMany().HasForeignKey(x => x.EarlyPayoutId);
            e.HasIndex(x => new { x.WishId, x.GroupId }).IsUnique();
            e.HasIndex(x => x.DropId);
            e.HasOne(x => x.Drop).WithMany().HasForeignKey(x => x.DropId);
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.HeldBy);
            e.HasOne<Payout>().WithMany().HasForeignKey(x => x.PayoutId);
            e.HasIndex(x => new { x.GroupId, x.State });
            e.HasIndex(x => new { x.HouseholdId, x.State });
            e.HasIndex(x => new { x.SupplierOrderId, x.State });
            e.HasIndex(x => new { x.State, x.ReportUntil });
            e.HasIndex(x => x.CancelUntil, "ix_orders_new_way").HasFilter("new_way is not null");
            Amount(e.Property(x => x.Amount));
            Amount(e.Property(x => x.RefundedQuantity));
            Amount(e.Property(x => x.Delivered));
            e.Ignore(x => x.Kept);
            e.Ignore(x => x.IsEnded);
        });
        model.Entity<Problem>(e =>
        {
            e.ToTable("problems", t =>
            {
                t.HasCheckConstraint("ck_problems_quantity", "quantity > 0");
                t.HasCheckConstraint("ck_problems_part", "part_quantity is null or (part_quantity > 0 and part_quantity < quantity)");
            });
            e.HasIndex(x => new { x.State, x.AnswerUntil });
            e.HasIndex(x => new { x.State, x.PartUntil });
            e.HasIndex(x => new { x.HouseholdId, x.DecidedAt });
            Amount(e.Property(x => x.PartQuantity));
            e.HasIndex(x => new { x.State, x.DecideUntil });
            e.HasIndex(x => x.OrderId);
            Amount(e.Property(x => x.Quantity));
            Amount(e.Property(x => x.DecidedQuantity));
            e.HasOne<Household>().WithMany().HasForeignKey(x => x.HouseholdId);
            e.HasOne<Captain>().WithMany().HasForeignKey(x => x.CaptainId);
        });
        model.Entity<RecordEvent>(e =>
        {
            e.HasIndex(x => new { x.SupplierId, x.SupplierOrderId }).IsUnique();
            e.HasIndex(x => new { x.SupplierId, x.At });
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
            e.HasOne<SupplierOrder>().WithMany().HasForeignKey(x => x.SupplierOrderId);
        });
        model.Entity<Period>(e =>
        {
            e.ToTable("periods", t => t.HasCheckConstraint("ck_periods_owner", "(supplier_id is null) <> (household_id is null)"));
            e.HasIndex(x => new { x.Kind, x.SupplierId }, "ux_periods_supplier").IsUnique().HasFilter("state = 'Active' and supplier_id is not null");
            e.HasIndex(x => new { x.Kind, x.HouseholdId }, "ux_periods_household").IsUnique().HasFilter("state = 'Active' and household_id is not null");
            e.HasIndex(x => new { x.State, x.EndsAt });
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
            e.HasOne<Household>().WithMany().HasForeignKey(x => x.HouseholdId);
        });
        model.Entity<Payment>(e =>
        {
            e.HasIndex(x => x.Key).IsUnique();
            e.HasIndex(x => new { x.State, x.CreatedAt });
            e.HasIndex(x => x.OrderId);
            e.HasIndex(x => x.NextTryAt).HasFilter("next_try_at is not null");
            e.HasIndex(x => new { x.State, x.NextTryAt });
            e.HasIndex(x => x.PayoutId);
            e.HasOne<Payout>().WithMany().HasForeignKey(x => x.PayoutId);
            e.HasOne<CardDispute>().WithMany().HasForeignKey(x => x.CardDisputeId);
            e.HasOne<SupplierCharge>().WithMany().HasForeignKey(x => x.ChargeId);
            e.HasOne<Payment>().WithMany().HasForeignKey(x => x.AfterId);
            Amount(e.Property(x => x.Quantity));
            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId);
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
            e.HasOne<Household>().WithMany().HasForeignKey(x => x.HouseholdId);
            e.HasOne<Period>().WithMany().HasForeignKey(x => x.PeriodId);
            e.HasOne<Problem>().WithMany().HasForeignKey(x => x.ProblemId);
            e.HasOne<Payment>().WithMany().HasForeignKey(x => x.RetryOf);
            e.HasIndex(x => x.RetryOf);
        });
        model.Entity<Checkout>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.State, x.ExpiresAt });
            Json(e.Property(x => x.Items!));
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            e.HasOne<Payer>().WithMany().HasForeignKey(x => x.PayerId);
        });
        model.Entity<TestProviderMethod>(e =>
        {
            e.HasKey(x => x.Ref);
            e.HasIndex(x => x.Fingerprint);
        });
        model.Entity<TestProviderOp>(e =>
        {
            e.HasKey(x => x.Key);
            e.HasIndex(x => x.Ref).IsUnique();
            Json(e.Property(x => x.Split!));
        });
        model.Entity<Notification>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.CreatedAt }).IsDescending(false, true);
            Json(e.Property(x => x.Lines));
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
            e.HasOne<Household>().WithMany().HasForeignKey(x => x.HouseholdId);
        });
        model.Entity<Message>(e =>
        {
            e.HasIndex(x => new { x.State, x.NextTryAt });
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
        });
        model.Entity<History>(e =>
        {
            e.ToTable("history");
            e.HasIndex(x => new { x.GroupId, x.Id });
            e.HasIndex(x => new { x.HouseholdId, x.Id });
            e.HasIndex(x => new { x.SupplierId, x.Id });
            e.HasOne<Group>().WithMany().HasForeignKey(x => x.GroupId);
            e.HasOne<Household>().WithMany().HasForeignKey(x => x.HouseholdId);
            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId);
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
        });
        model.Entity<RequestLog>(e =>
        {
            e.ToTable("request_log");
            e.HasKey(x => new { x.Scope, x.Key });
            e.HasIndex(x => x.CreatedAt);
        });
        model.Entity<JobError>().HasKey(x => x.Key);
        model.Entity<DemoBid>(e =>
        {
            e.HasIndex(x => new { x.DoneAt, x.At });
            Json(e.Property(x => x.Steps));
            Amount(e.Property(x => x.Minimum));
            e.HasOne<Group>().WithMany().HasForeignKey(x => x.GroupId);
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
        });

        model.Entity<Drop>(e =>
        {
            e.Property(x => x.Code).HasColumnType("char(6)");
            e.HasIndex(x => x.Code, "ux_drops_code").IsUnique().HasFilter("closed_at is null");
            e.HasIndex(x => new { x.HouseholdId, x.DeliveryDay });
            e.HasIndex(x => new { x.SupplierId, x.DeliveryDay });
            e.HasOne<Household>().WithMany().HasForeignKey(x => x.HouseholdId);
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
            e.HasOne<PickupPoint>().WithMany().HasForeignKey(x => x.PickupPointId);
            e.HasOne<Drop>().WithMany().HasForeignKey(x => x.NextDropId);
            e.HasOne<Captain>().WithMany().HasForeignKey(x => x.CaptainId);
        });
        model.Entity<PriceRow>(e =>
        {
            e.ToTable("price_rows", t =>
            {
                t.HasCheckConstraint("ck_price_rows_way", "door or pickup_point_id is not null or windows is not null");
                t.HasCheckConstraint("ck_price_rows_limit", "limit_price > 0");
                t.HasCheckConstraint("ck_price_rows_day_offset", "day_offset between 0 and 2");
            });
            e.HasIndex(x => x.ProductId).HasFilter("\"on\"");
            Amount(e.Property(x => x.Minimum));
            Json(e.Property(x => x.Windows!));
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
            e.HasOne<PickupPoint>().WithMany().HasForeignKey(x => x.PickupPointId);
        });
        model.Entity<Payout>(e =>
        {
            e.HasIndex(x => new { x.SupplierId, x.Day }).IsUnique();
            Json(e.Property(x => x.Covered));
            Json(e.Property(x => x.GivenBack));
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
        });
        model.Entity<SupplierCharge>(e =>
        {
            e.HasIndex(x => x.SupplierOrderId, "ux_supplier_charges_fee").IsUnique().HasFilter("kind = 'ExtraWinFee'");
            e.HasIndex(x => new { x.SupplierId, x.EndedAt });
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
            e.HasOne<SupplierOrder>().WithMany().HasForeignKey(x => x.SupplierOrderId);
            e.HasOne<CardDispute>().WithMany().HasForeignKey(x => x.CardDisputeId);
            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId);
            e.Ignore(x => x.Owed);
        });
        model.Entity<CardDispute>(e =>
        {
            e.HasIndex(x => x.OrderId, "ux_card_disputes_open").IsUnique().HasFilter("state = 'Open'");
            e.HasIndex(x => new { x.HouseholdId, x.DecidedAt });
            e.HasIndex(x => new { x.SupplierId, x.State });
            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId);
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
            e.HasOne<Household>().WithMany().HasForeignKey(x => x.HouseholdId);
            e.HasOne<Payer>().WithMany().HasForeignKey(x => x.PayerId);
            e.Property(x => x.Kind).HasDefaultValue(DisputeKind.NotReceived).HasSentinel((DisputeKind)(-1));
        });
        // ---- version 5 ----
        model.Entity<Season>(e =>
        {
            e.ToTable("seasons", t =>
            {
                t.HasCheckConstraint("ck_seasons_rule", "(rule = 'Fixed' and from_month is not null and from_day is not null and to_month is not null and to_day is not null) or (rule = 'Easter' and from_offset is not null and to_offset is not null and from_offset <= to_offset)");
            });
        });
        model.Entity<Payer>(e =>
        {
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
        });
        model.Entity<PayerLink>(e =>
        {
            e.ToTable("payer_links", t => t.HasCheckConstraint("ck_payer_links_limit", "monthly_limit > 0"));
            e.HasIndex(x => x.HouseholdId, "ux_payer_links_active").IsUnique().HasFilter("state = 'Active'");
            e.HasIndex(x => new { x.PayerId, x.HouseholdId }, "ux_payer_links_open").IsUnique().HasFilter("state in ('Invited','Active') and payer_id is not null");
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne(x => x.Payer).WithMany().HasForeignKey(x => x.PayerId);
            e.HasOne(x => x.Household).WithMany().HasForeignKey(x => x.HouseholdId);
        });
        model.Entity<Captain>(e =>
        {
            e.HasIndex(x => x.BuildingKey, "ux_captains_building").IsUnique().HasFilter("ended_at is null");
            e.HasIndex(x => x.HouseholdId, "ux_captains_household").IsUnique().HasFilter("ended_at is null");
            e.HasIndex(x => x.HouseholdId);
            e.HasOne(x => x.Household).WithMany().HasForeignKey(x => x.HouseholdId);
            e.HasOne<Area>().WithMany().HasForeignKey(x => x.AreaId);
        });
        model.Entity<PriceReport>(e =>
        {
            e.HasIndex(x => new { x.HouseholdId, x.ProductId, x.SeenOn }).IsUnique();
            e.HasIndex(x => new { x.ProductId, x.SeenOn });
            Amount(e.Property(x => x.Amount));
            e.HasOne<Household>().WithMany().HasForeignKey(x => x.HouseholdId);
            e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId);
            e.HasOne<Area>().WithMany().HasForeignKey(x => x.AreaId);
        });
        model.Entity<ReconcileMismatch>().HasIndex(x => x.Key).IsUnique();
        model.Entity<Checkout>().HasOne<SupplierCharge>().WithMany().HasForeignKey(x => x.ChargeId);

        // Nothing is deleted by accident together with something else.
        foreach (var key in model.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
        {
            var (from, to) = (key.DeclaringEntityType.ClrType, key.PrincipalEntityType.ClrType);
            var isPart = (from == typeof(BasketItem) && to == typeof(Basket)) || (from == typeof(SubscriptionItem) && to == typeof(Subscription))
                || (from == typeof(Notification) && to == typeof(User)) || (from == typeof(PickupPoint) && to == typeof(Supplier));
            var isPart2 = from == typeof(PriceRow) && to == typeof(Supplier);
            if (from == typeof(Bid) && to == typeof(PriceRow))
                continue; // SET NULL
            key.DeleteBehavior = isPart || isPart2 ? DeleteBehavior.Cascade : DeleteBehavior.Restrict;
        }
    }

    private static void Amount<T>(PropertyBuilder<T> property) => property.HasPrecision(12, 3);
    private static void Percent<T>(PropertyBuilder<T> property) => property.HasPrecision(5, 2);

    private static void Json<T>(PropertyBuilder<T> property) where T : class =>
        property.HasColumnType("jsonb").HasConversion(
            value => JsonSerializer.Serialize(value, JsonDefaults.Api),
            text => JsonSerializer.Deserialize<T>(text, JsonDefaults.Api)!,
            new ValueComparer<T>(
                (a, b) => JsonSerializer.Serialize(a, JsonDefaults.Api) == JsonSerializer.Serialize(b, JsonDefaults.Api),
                value => JsonSerializer.Serialize(value, JsonDefaults.Api).GetHashCode(),
                value => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, JsonDefaults.Api), JsonDefaults.Api)!));

    /// <summary>Category keys (camelCase, version 5).</summary>
    private static void Names(PropertyBuilder<List<string>> property) => property.HasColumnType("text[]");
}

/// <summary>For "dotnet ef migrations add".</summary>
public class AppDbFactory : IDesignTimeDbContextFactory<AppDb>
{
    public AppDb CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDb>();
        AppDb.Configure(options, ProjectPaths.ConnectionString());
        return new AppDb(options.Options);
    }
}
