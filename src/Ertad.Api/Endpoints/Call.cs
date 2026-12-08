using System.Data;
using System.Text.Json;
using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Supplier = Ertad.Data.Supplier;

namespace Ertad.Endpoints;

/// <summary>A refusal whose changes are kept, such as a counted wrong code. The same key gets it again.</summary>
public sealed record Refused(DomainException Refusal);

/// <summary>One request: who asks, reading from one snapshot, and saving once per key.</summary>
public sealed class Call(HttpContext http)
{
    public const string KeyHeader = "Idempotency-Key";
    private const int MaxKey = 100;

    /// <summary>Shows what the database is after the action, inside the same writer run.</summary>
    public delegate Task<View> Look();

    public static ValueTask<Call> BindAsync(HttpContext http) => ValueTask.FromResult(new Call(http));

    public User? User => Access.UserOf(http);
    public string Key => http.Request.Headers[KeyHeader].ToString();
    /// <summary>"http://127.0.0.1:5090": the share link (M-15) points to the address the page was opened at.</summary>
    public string Origin => $"{http.Request.Scheme}://{http.Request.Host}";
    public string UserScope => $"u{User!.Id}";
    public Actor Actor => User is { } user ? new Actor(user.Role switch { Role.Admin => ActorKind.Admin, Role.Supplier => ActorKind.Supplier, Role.Payer => ActorKind.Payer, _ => ActorKind.Member }, user.Id) : Actor.Time;

    private T Service<T>() where T : notnull => http.RequestServices.GetRequiredService<T>();
    private Writer Writer => Service<Writer>();

    public Task<View> LookAsync(AppDb db, DateTimeOffset now, int? userId) => View.LoadAsync(db, now, Service<IOptions<EmailOptions>>().Value.IsSetUp, userId);

    // ---- Reading ----

    public async Task<IResult> Read<T>(Func<View, Task<T>> page) => Answer(await ReadAsync(page));

    public async Task<T> ReadAsync<T>(Func<View, Task<T>> page)
    {
        var db = Service<AppDb>();
        db.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTrackingWithIdentityResolution; // rows that point at each other, as in the flows
        // All queries of one answer see the same moment.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        await db.Database.ExecuteSqlRawAsync("set transaction read only");
        return await page(await LookAsync(db, Service<AppClock>().GetUtcNow(), User?.Id));
    }

    // ---- Saving ----

    /// <summary>The same key again gets the answer of the first time (G-5).</summary>
    public Task<IResult> Save<T>(Func<Work, Look, Task<T>> action) => Save(UserScope, Actor, action);

    public async Task<IResult> Save<T>(string scope, Actor actor, Func<Work, Look, Task<T>> action)
    {
        var stored = await Writer.OnceAsync(actor, scope, Key, async work => Store(await Act(work, action)));
        return stored.Status switch
        {
            StatusCodes.Status204NoContent => Results.NoContent(),
            >= 400 => Results.Text(stored.Body, "application/problem+json", null, stored.Status),
            _ => Results.Text(stored.Body, "application/json"),
        };
    }

    /// <summary>The steps of a member, for the household that the member is in after the lock.</summary>
    public Task<IResult> SaveOwn<T>(Func<Work, Data.Household, Look, Task<T>> action) => Save((work, look) => Own(work, look, action));

    /// <summary>Does it, shows the result and takes everything back.</summary>
    public async Task<IResult> Preview<T>(Func<Work, Look, Task<T>> action) => Answer(await Writer.PreviewAsync(Actor, work => Act(work, action)));
    public Task<IResult> PreviewOwn<T>(Func<Work, Data.Household, Look, Task<T>> action) => Preview((work, look) => Own(work, look, action));

    private async Task<T> Act<T>(Work work, Func<Work, Look, Task<T>> action)
    {
        if (User is { } user && !await work.Db.Users.AnyAsync(u => u.Id == user.Id && u.DeletedAt == null && u.SessionNumber == user.SessionNumber))
            throw new DomainException(ErrorCode.NotSignedIn, "Please sign in."); // while this request waited for the lock
        if (User is { Role: Role.Supplier } supplierUser)
            work.Actor = work.Actor with { SupplierId = await work.Db.Suppliers.Where(s => s.UserId == supplierUser.Id).Select(s => (int?)s.Id).SingleOrDefaultAsync() };
        return await action(work, async () =>
        {
            await work.Save();
            return await LookAsync(work.Db, work.Now, User?.Id);
        });
    }

    private async Task<T> Own<T>(Work work, Look look, Func<Work, Data.Household, Look, Task<T>> action)
    {
        var home = await work.Db.Users.Where(u => u.Id == User!.Id).Select(u => u.HouseholdId).SingleAsync();
        // A person who moved to another household meanwhile did not mean that one.
        if (home is null || home != User!.HouseholdId)
            throw Access.NoHousehold();
        return await action(work, await work.Household(home.Value), look);
    }

    /// <summary>The steps of a supplier, for the supplier of the user.</summary>
    public Task<IResult> SaveSupplier<T>(Func<Work, Supplier, Look, Task<T>> action) => Save(async (work, look) =>
        await action(work, await work.SupplierRow(work.Actor.SupplierId ?? throw DomainException.NotFound()), look));
    public Task<IResult> PreviewSupplier<T>(Func<Work, Supplier, Look, Task<T>> action) => Preview(async (work, look) =>
        await action(work, await work.SupplierRow(work.Actor.SupplierId ?? throw DomainException.NotFound()), look));

    // ---- Answers ----

    private static StoredAnswer Store<T>(T answer) => answer is Refused refused ? new StoredAnswer(refused.Refusal.Status, ProblemDocument.Json(refused.Refusal)) : answer is Nothing ? new StoredAnswer(StatusCodes.Status204NoContent, "") : new StoredAnswer(StatusCodes.Status200OK, JsonSerializer.Serialize(answer, JsonDefaults.Api));

    public static IResult Answer<T>(T answer) => answer is Nothing ? Results.NoContent() : Results.Text(JsonSerializer.Serialize(answer, JsonDefaults.Api), "application/json");

    // ---- All endpoints ----

    /// <summary>Refusals of the rules become problem documents, and each change needs a key.</summary>
    public static async ValueTask<object?> Filter(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            var request = context.HttpContext.Request;
            if (!HttpMethods.IsGet(request.Method) && request.Headers[KeyHeader].ToString() is not { Length: > 0 and <= MaxKey })
                throw new DomainException(ErrorCode.MissingKey, $"The header {KeyHeader} is missing.");
            if (context.Arguments.Any(a => (a is DateOnly day && !JsonDefaults.IsPossible(day)) || (a is string text && text.Contains('\0'))))
                throw new DomainException(ErrorCode.Invalid, "Something in this address is wrong.");
            return await next(context);
        }
        catch (DomainException refusal)
        {
            return ProblemDocument.From(refusal);
        }
    }
}
