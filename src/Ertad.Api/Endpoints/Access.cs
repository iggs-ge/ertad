using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Ertad.Config;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Endpoints;

/// <summary>Who may call what (TECHNICAL.md 3.4, 10). The cookie holds only the user and the session number, everything else comes from the database at each request.</summary>
public static class Access
{
    public const string SignedIn = "SignedIn", SignedInMember = "SignedInMember", Member = "Member", Supplier = "Supplier", Admin = "Admin", Payer = "Payer";
    /// <summary>Rate limit of the endpoints that take passwords or secret links.</summary>
    public const string Guarded = "Guarded";
    private const string UserItem = "ertad.user", SessionNumber = "session";

    public static User? UserOf(HttpContext http) => http.Items[UserItem] as User;

    public static void AddAccess(this IServiceCollection services, string secretsFolder)
    {
        services.AddDataProtection().SetApplicationName("Ertad").PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(secretsFolder, "keys")));
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
        {
            o.Cookie.Name = "ertad";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // plain http on this PC
            o.ExpireTimeSpan = TimeSpan.FromDays(30);
            o.SlidingExpiration = true;
            o.Events.OnValidatePrincipal = ValidateAsync;
        });
        services.AddAuthorizationBuilder()
            .AddPolicy(SignedIn, p => Allow(p, _ => true))
            .AddPolicy(SignedInMember, p => Allow(p, u => u.Role == Role.Member))
            .AddPolicy(Member, p => Allow(p, u => u is { Role: Role.Member, HouseholdId: not null }))
            .AddPolicy(Supplier, p => Allow(p, u => u.Role == Role.Supplier))
            .AddPolicy(Admin, p => Allow(p, u => u.Role == Role.Admin))
            .AddPolicy(Payer, p => Allow(p, u => u.Role == Role.Payer));
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, Refusal>();
        services.AddSingleton<SignInGuard>();
        services.AddSingleton<CodeGuard>();
        services.AddRateLimiter(o =>
        {
            o.AddPolicy(Guarded, http => RateLimitPartition.GetFixedWindowLimiter("all", _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = http.RequestServices.GetRequiredService<IConfiguration>().GetValue("Limits:PerMinute", 120), Window = TimeSpan.FromMinutes(1),
            }));
            o.OnRejected = async (context, _) =>
            {
                var wait = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var after) ? after : TimeSpan.FromMinutes(1);
                var clock = context.HttpContext.RequestServices.GetRequiredService<AppClock>();
                await ProblemDocument.From(new DomainException(ErrorCode.TooManyRequests, "Too many requests. Please wait a minute.") { RetryAt = clock.GetUtcNow() + wait }).ExecuteAsync(context.HttpContext);
            };
        });
    }

    private static void Allow(AuthorizationPolicyBuilder policy, Func<User, bool> may) =>
        policy.RequireAssertion(context => context.Resource is HttpContext http && UserOf(http) is { } user && may(user));

    public static Task SignInAsync(HttpContext http, User user)
    {
        http.Items[UserItem] = user;
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)), new Claim(SessionNumber, user.SessionNumber.ToString(CultureInfo.InvariantCulture))],
            CookieAuthenticationDefaults.AuthenticationScheme);
        return http.SignInAsync(new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = true });
    }

    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var claims = context.Principal!;
        if (int.TryParse(claims.FindFirstValue(ClaimTypes.NameIdentifier), CultureInfo.InvariantCulture, out var id) && int.TryParse(claims.FindFirstValue(SessionNumber), CultureInfo.InvariantCulture, out var number))
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDb>();
            if (await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id && u.SessionNumber == number && u.DeletedAt == null) is { } user)
            {
                context.HttpContext.Items[UserItem] = user;
                return;
            }
        }
        context.RejectPrincipal();
    }

    /// <summary>401 and 403 as a problem with a code, never a redirect.</summary>
    private sealed class Refusal : IAuthorizationMiddlewareResultHandler
    {
        public Task HandleAsync(RequestDelegate next, HttpContext http, AuthorizationPolicy policy, PolicyAuthorizationResult result)
        {
            if (result.Succeeded)
                return next(http);
            var user = UserOf(http);
            var memberPath = http.Request.Path.StartsWithSegments("/api/member");
            var refusal = user is null ? new DomainException(ErrorCode.NotSignedIn, "Please sign in.")
                : user.Role == Role.Member && memberPath ? NoHousehold()
                : new DomainException(ErrorCode.WrongRole, "This is not for your account.");
            return ProblemDocument.From(refusal).ExecuteAsync(http);
        }
    }

    public static DomainException NoHousehold() => new(ErrorCode.NoHousehold, "You are not in a household. Make a new one first.");
}

/// <summary>Five wrong passwords for one email in 15 minutes, then 15 minutes wait. The same for emails that nobody has. In memory and in real time.</summary>
public sealed class SignInGuard(AppClock clock)
{
    private const int Tries = 5;
    private static readonly TimeSpan Wait = TimeSpan.FromMinutes(15);
    private static readonly PasswordHasher<User> Hasher = new();
    private static readonly User Nobody = new();
    private static readonly string NobodysHash = Hasher.HashPassword(Nobody, Tokens.New());

    private sealed class Entry
    {
        public readonly List<DateTimeOffset> Wrong = [];
        public DateTimeOffset? Until;
    }

    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    public static string Hash(string password) => Hasher.HashPassword(Nobody, password);

    /// <summary>Throws with the same text whether the email or the password is wrong.</summary>
    public User Check(string email, User? user, string password)
    {
        Count(email, () => Hasher.VerifyHashedPassword(Nobody, user?.PasswordHash ?? NobodysHash, password) != PasswordVerificationResult.Failed && user?.PasswordHash is not null,
            () => new DomainException(ErrorCode.WrongSignIn, "This email and password do not fit together."));
        return user!;
    }

    /// <summary>"Forgot password" with the recovery code (M-1): the same text for an unknown email, a person without a code and a wrong code;
    /// counts in the same five tries of the email.</summary>
    public void CheckCode(string email, User? user, string code) => Count(email, () => Flow.AccountFlow.Fits(user, code), Flow.AccountFlow.WrongCode);

    /// <summary>Returns when it fits; else counts the wrong try and throws.</summary>
    private void Count(string email, Func<bool> fits, Func<DomainException> wrong)
    {
        var now = clock.RealNow;
        foreach (var (old, entry) in _entries)
            lock (entry)
                if ((entry.Until ?? (entry.Wrong.Count > 0 ? entry.Wrong[^1] + Wait : now)) <= now && old != email)
                    _entries.TryRemove(old, out _);

        var own = _entries.GetOrAdd(email, _ => new Entry());
        lock (own) // also keeps many tries at once from being more than five
        {
            if (own.Until is { } until && until > now)
                throw new DomainException(ErrorCode.TooManyTries, $"Too many wrong tries. Please try again after {Texts.Time(clock.GetUtcNow() + (until - now))}.") { RetryAt = clock.GetUtcNow() + (until - now) };
            own.Until = null;
            if (fits())
            {
                _entries.TryRemove(email, out _);
                return;
            }
            own.Wrong.RemoveAll(at => at <= now - Wait);
            own.Wrong.Add(now);
            if (own.Wrong.Count >= Tries)
            {
                own.Until = now + Wait;
                own.Wrong.Clear();
            }
            throw wrong();
        }
    }
}

/// <summary>At most 20 wrong delivery codes per supplier in an hour, over both code calls (section 10). In memory and in real time.</summary>
public sealed class CodeGuard(AppClock clock)
{
    private const int Most = 20;
    private readonly ConcurrentDictionary<int, List<DateTimeOffset>> _wrong = new();

    public void Check(int supplierId)
    {
        var list = _wrong.GetOrAdd(supplierId, _ => []);
        lock (list)
        {
            list.RemoveAll(at => at <= clock.RealNow.AddHours(-1));
            if (list.Count >= Most)
                throw new DomainException(ErrorCode.TooManyTries, "Too many wrong codes. Please wait an hour or use \"Handed over without code\".") { RetryAt = clock.GetUtcNow() + (list[0].AddHours(1) - clock.RealNow) };
        }
    }

    public void Wrong(int supplierId)
    {
        var list = _wrong.GetOrAdd(supplierId, _ => []);
        lock (list)
            list.Add(clock.RealNow);
    }
}
