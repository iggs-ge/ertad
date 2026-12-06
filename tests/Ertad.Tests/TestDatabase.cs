using Ertad.Config;
using Ertad.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ertad.Tests;

/// <summary>A migrated, empty PostgreSQL database named ertad_test_*, dropped on dispose. The ertad database is never touched.</summary>
public sealed class TestDatabase : IAsyncLifetime
{
    public string Name { get; } = "ertad_test_" + Guid.NewGuid().ToString("N");
    public string ConnectionString { get; }

    // Dropping a database waits for a checkpoint, which can take more than the normal 30 s while many tests start.
    public TestDatabase() =>
        ConnectionString = new NpgsqlConnectionStringBuilder(ProjectPaths.ConnectionString()) { Database = Name, CommandTimeout = 180, MaxPoolSize = 40 }.ConnectionString;

    public AppDb NewContext()
    {
        var options = new DbContextOptionsBuilder<AppDb>();
        AppDb.Configure(options, ConnectionString);
        return new AppDb(options.Options);
    }

    public async Task InitializeAsync()
    {
        await using var db = NewContext();
        await db.Database.MigrateAsync();
    }

    /// <summary>All rows away, ids from 1 again.</summary>
    public async Task EmptyAsync()
    {
        await using var db = NewContext();
        var tables = db.Model.GetEntityTypes().Select(t => t.GetTableName()!).Distinct();
#pragma warning disable EF1002 // the names come from the model
        await db.Database.ExecuteSqlRawAsync($"truncate {string.Join(", ", tables)} restart identity cascade");
#pragma warning restore EF1002
    }

    public async Task DisposeAsync()
    {
        await using var db = NewContext();
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await db.Database.EnsureDeletedAsync();
                return;
            }
            // PostgreSQL's own autovacuum can be in the database for a moment, and the app role may not end it.
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.InsufficientPrivilege && attempt < 20)
            {
                await Task.Delay(500);
            }
        }
    }
}
