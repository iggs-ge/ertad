using System.Data;
using Ertad.Config;
using Ertad.Data;
using Ertad.Payments;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Ertad.Flow;

public sealed record Actor(ActorKind Kind, int? UserId = null, int? SupplierId = null)
{
    public static readonly Actor Time = new(ActorKind.Time);
}

/// <summary>The only way to save (3.1). All writes of the app run one after the other, which orders bids, joins and the worker.</summary>
public sealed class Writer(IServiceScopeFactory scopes, AppClock clock, IOptions<EmailOptions> email, IDataProtectionProvider protection)
{
    public const int Lock = 5090;
    private readonly IDataProtector _protector = protection.CreateProtector("request_log");

    public async Task<T> RunAsync<T>(Actor actor, Func<Work, Task<T>> action, bool keep = true)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var work = await StartAsync(db, actor, scope.ServiceProvider.GetRequiredService<IPaymentProvider>());
        var result = await action(work);
        if (!keep)
            return result; // disposing rolls back
        await work.Save();
        await transaction.CommitAsync();
        return result;
    }

    public Task RunAsync(Actor actor, Func<Work, Task> action) => RunAsync(actor, async work =>
    {
        await action(work);
        return 0;
    });

    /// <summary>Runs an action and takes everything back, to show what it would do.</summary>
    public Task<T> PreviewAsync<T>(Actor actor, Func<Work, Task<T>> action) => RunAsync(actor, action, keep: false);

    /// <summary>The same key again gets the answer of the first time and does nothing (3.2).</summary>
    public Task<StoredAnswer> OnceAsync(Actor actor, string scope, string key, Func<Work, Task<StoredAnswer>> action) => RunAsync(actor, async work =>
    {
        if (await FindAsync(work.Db, scope, key) is { } stored)
            return stored;
        var answer = await action(work);
        await KeepAsync(work, scope, key, answer);
        return answer;
    });

    public async Task<StoredAnswer?> FindAsync(AppDb db, string scope, string key) =>
        await db.RequestLog.AsNoTracking().SingleOrDefaultAsync(r => r.Scope == scope && r.Key == key) is { } row
            ? new StoredAnswer(row.Status, _protector.Unprotect(row.Body)) : null;

    public async Task KeepAsync(Work work, string scope, string key, StoredAnswer answer)
    {
        work.Db.Add(new RequestLog { Scope = scope, Key = key, Status = answer.Status, Body = _protector.Protect(answer.Body) });
        await work.Save();
    }

    private async Task<Work> StartAsync(AppDb db, Actor actor, IPaymentProvider provider)
    {
        await db.Database.ExecuteSqlAsync($"select pg_advisory_xact_lock({Lock})");
        var settings = await db.Settings.SingleAsync();
        return new Work(db, clock.GetUtcNow(), actor, settings, provider, email.Value.IsSetUp && !settings.IsDemo); // the time is read after the lock
    }
}

public sealed record StoredAnswer(int Status, string Body);
