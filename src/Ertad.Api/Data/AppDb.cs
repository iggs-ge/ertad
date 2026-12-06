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
    public DbSet<CategoryRate> Categories => Set<CategoryRate>();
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
        model.Entity<CategoryRate>(e =>
        {
            e.ToTable("categories", t => t.HasCheckConstraint("ck_categories_commission", "commission_percent between 0 and 20"));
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
            e.ToTable("households", t => t.HasCheckConstraint("ck_households_people", "people between 1 and 8"));
            e.HasIndex(x => x.AreaId);
            Names(e.Property(x => x.SaveOn));
        });
        model.Entity<Product>(e =>
        {
            e.ToTable("products", t => t.HasCheckConstraint("ck_products_amounts", "smallest > 0 and most >= smallest"));
            e.HasIndex(x => x.Name).IsUnique();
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
            e.ToTable("subscription_items", t => t.HasCheckConstraint("ck_subscription_items_auto_buy", "not auto_buy or max_price is not null"));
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
        });
        model.Entity<Group>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.ProductId, x.AreaId, x.Day }, "ux_groups_open").IsUnique().HasFilter("state in ('Open', 'Auction')");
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
            Names(e.Property(x => x.Categories));
            e.HasMany(x => x.PickupPoints).WithOne().HasForeignKey(x => x.SupplierId);
        });
        model.Entity<PickupPoint>(e => e.HasIndex(x => new { x.SupplierId, x.Name }).IsUnique());
        model.Entity<Bid>(e =>
        {
            e.ToTable("bids", t =>
            {
                t.HasCheckConstraint("ck_bids_way", "door_from is not null or pickup_point_id is not null");
                t.HasCheckConstraint("ck_bids_price", "price > 0");
            });
            e.HasIndex(x => new { x.GroupId, x.SupplierId }).IsUnique();
            e.HasIndex(x => new { x.GroupId, x.State });
            Json(e.Property(x => x.Steps));
            Amount(e.Property(x => x.Minimum));
            Percent(e.Property(x => x.CommissionPercent));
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
                t.HasCheckConstraint("ck_orders_refunded", "refunded >= 0 and refunded <= total");
                t.HasCheckConstraint("ck_orders_stars", "stars is null or stars between 1 and 5");
            });
            e.Property(x => x.Code).HasColumnType("char(6)");
            e.HasIndex(x => new { x.WishId, x.GroupId }).IsUnique();
            e.HasIndex(x => x.Code, "ux_orders_code").IsUnique().HasFilter("state in ('Ordered', 'ReadyForPickup', 'HandedOver', 'NobodyHome')");
            e.HasIndex(x => new { x.GroupId, x.State });
            e.HasIndex(x => new { x.HouseholdId, x.State });
            e.HasIndex(x => new { x.SupplierOrderId, x.State });
            e.HasIndex(x => new { x.State, x.ReportUntil });
            Amount(e.Property(x => x.Amount));
            Amount(e.Property(x => x.RefundedQuantity));
            Amount(e.Property(x => x.Delivered));
            e.Ignore(x => x.Kept);
            e.Ignore(x => x.IsEnded);
        });
        model.Entity<Problem>(e =>
        {
            e.ToTable("problems", t => t.HasCheckConstraint("ck_problems_quantity", "quantity > 0"));
            e.HasIndex(x => new { x.State, x.AnswerUntil });
            e.HasIndex(x => new { x.State, x.DecideUntil });
            e.HasIndex(x => x.OrderId);
            Amount(e.Property(x => x.Quantity));
            Amount(e.Property(x => x.DecidedQuantity));
            e.HasOne<Household>().WithMany().HasForeignKey(x => x.HouseholdId);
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
            Amount(e.Property(x => x.Quantity));
            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId);
            e.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId);
            e.HasOne<Household>().WithMany().HasForeignKey(x => x.HouseholdId);
            e.HasOne<Period>().WithMany().HasForeignKey(x => x.PeriodId);
            e.HasOne<Problem>().WithMany().HasForeignKey(x => x.ProblemId);
            e.HasOne<Payment>().WithMany().HasForeignKey(x => x.RetryOf);
        });
        model.Entity<Checkout>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.State, x.ExpiresAt });
            Json(e.Property(x => x.Items!));
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        });
        model.Entity<TestProviderMethod>().HasKey(x => x.Ref);
        model.Entity<TestProviderOp>(e =>
        {
            e.HasKey(x => x.Key);
            e.HasIndex(x => x.Ref).IsUnique();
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

        // Nothing is deleted by accident together with something else.
        foreach (var key in model.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
        {
            var (from, to) = (key.DeclaringEntityType.ClrType, key.PrincipalEntityType.ClrType);
            var isPart = (from == typeof(BasketItem) && to == typeof(Basket)) || (from == typeof(SubscriptionItem) && to == typeof(Subscription))
                || (from == typeof(Notification) && to == typeof(User)) || (from == typeof(PickupPoint) && to == typeof(Supplier));
            key.DeleteBehavior = isPart ? DeleteBehavior.Cascade : DeleteBehavior.Restrict;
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

    private static void Names(PropertyBuilder<List<Category>> property) =>
        property.HasColumnType("text[]").HasConversion(
            value => value.Select(c => c.ToString()).ToArray(),
            names => names.Select(Enum.Parse<Category>).ToList(),
            new ValueComparer<List<Category>>((a, b) => a!.SequenceEqual(b!), value => value.Aggregate(0, HashCode.Combine), value => value.ToList()));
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
