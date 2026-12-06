using Ertad.Contract;
using Ertad.Data;
using Ertad.Flow;
using Ertad.Views;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Endpoints;

/// <summary>TECHNICAL.md chapter 13: visitors, sign-up, sign-in, links for people. Answers of this file are not stored by key.</summary>
public static class AccountEndpoints
{
    public static void MapAccount(this RouteGroupBuilder api)
    {
        api.MapGet("/health", () => Call.Answer(new Health("ok")));
        api.MapGet("/session", (Call call) => call.Read(HouseholdViews.Session));
        api.MapGet("/start", (Call call) => call.Read(GroupViews.Start));
        api.MapGet("/areas", (Call call) => call.Read(GroupViews.Areas));
        api.MapGet("/groups/{code}", (Call call, string code) => call.Read(v => GroupViews.Page(v, code)));
        api.MapGet("/products", (Call call, string? q, Pick<Category>? category, int limit = 20) => call.Read(v => GroupViews.Products(v, q, category?.Value, Math.Clamp(limit, 1, 200))));
        api.MapGet("/suppliers/{id:int}", (Call call, int id) => call.Read(v => SupplierViews.Profile(v, id)));
        api.MapGet("/sell/terms", (Call call) => call.Read(SupplierViews.Terms));

        var guarded = api.MapGroup("").RequireRateLimiting(Access.Guarded);
        guarded.MapPost("/account/sign-up", SignUpAsync);
        guarded.MapPost("/account/supplier-sign-up", SupplierSignUpAsync);
        guarded.MapPost("/account/sign-in", SignInAsync);
        guarded.MapPost("/account/forgot", (Call call, Writer writer, EmailInput input) =>
        {
            Validation.Run(v => v.Email(input.Email));
            return ForgotAsync(call, writer, input.Email.Trim().ToLowerInvariant());
        });
        guarded.MapPost("/account/demo", DemoAsync);
        guarded.MapGet("/invitations/{token}", (Call call, string token) => call.Read(v => HouseholdViews.Invitation(v, token)));
        guarded.MapPost("/account/join", JoinAsync);
        guarded.MapPost("/account/accept-invitation", AcceptAsync).RequireAuthorization(Access.SignedInMember);
        guarded.MapGet("/password-links/{token}", (Call call, string token) => call.Read(async v => new PersonName((await HouseholdFlow.FindPasswordLink(v.Db, token, v.Now)).User.Name)));
        guarded.MapPost("/account/password", PasswordAsync);
        api.MapPost("/account/sign-out", async (HttpContext http) =>
        {
            await http.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization(Access.SignedIn);
    }

    private static void CheckPerson(Validation v, string name, string email, string password)
    {
        v.Text(name, "name");
        v.Email(email);
        v.Password(password);
    }

    private static async Task<User> NewMember(Work work, string name, string email, string hash)
    {
        var user = await HouseholdFlow.AddUser(work, name, email, hash, Role.Member);
        work.Actor = new Actor(ActorKind.Member, user.Id); // the history names the person
        return user;
    }

    private static Task<IResult> SignUpAsync(HttpContext http, Call call, Writer writer, SignUp input)
    {
        Validation.Run(v => CheckPerson(v, input.Name, input.Email, input.Password));
        var hash = SignInGuard.Hash(input.Password); // slow on purpose, so not inside the lock
        return Enter(http, call, writer, async work =>
        {
            // Account and household are saved together (M-1.5).
            var user = await NewMember(work, input.Name, input.Email, hash);
            await HouseholdFlow.Create(work, user, input.Household, "household.");
            return user;
        });
    }

    private static Task<IResult> SupplierSignUpAsync(HttpContext http, Call call, Writer writer, SupplierSignUp input)
    {
        Validation.Run(v =>
        {
            v.Email(input.Email);
            v.Password(input.Password);
        });
        var hash = SignInGuard.Hash(input.Password);
        return Enter(http, call, writer, async work => (await SupplierFlow.SignUp(work, input, hash)).User);
    }

    /// <summary>Always the same answer, so nobody learns whether an email has an account (M-1).</summary>
    private static async Task<IResult> ForgotAsync(Call call, Writer writer, string email)
    {
        var help = await writer.RunAsync(call.Actor, async work =>
        {
            await HouseholdFlow.Forgot(work, email);
            return ForgotText(work.Settings.Phone, work.Settings.Email);
        });
        return Call.Answer(new TextAnswer(help));
    }

    /// <summary>M-1: the same for any email, with the contact of Help.</summary>
    public static string ForgotText(string phone, string email) => $"We will make you a new link; ask at {phone} or {email}.";

    private static async Task<IResult> SignInAsync(HttpContext http, Call call, AppDb db, SignInGuard guard, SignIn input)
    {
        var email = input.Email.Trim().ToLowerInvariant();
        Validation.Run(v => v.Check(email.Length <= Validation.MaxEmail && input.Password.Length <= 200, "email", "Enter your email and password."));
        var user = guard.Check(email, await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email && u.DeletedAt == null), input.Password);
        await Access.SignInAsync(http, user);
        return await call.Read(HouseholdViews.Session);
    }

    private static async Task<IResult> DemoAsync(HttpContext http, Call call, AppDb db, DemoSignIn input)
    {
        var email = Seed.Demo.EmailOf(input.As);
        var user = await db.Settings.AnyAsync(s => s.IsDemo) ? await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email && u.DeletedAt == null) : null;
        if (user is null)
            throw DomainException.NotFound();
        await Access.SignInAsync(http, user);
        return await call.Read(HouseholdViews.Session);
    }

    private static Task<IResult> JoinAsync(HttpContext http, Call call, Writer writer, JoinAccount input)
    {
        Validation.Run(v => CheckPerson(v, input.Name, input.Email, input.Password));
        var hash = SignInGuard.Hash(input.Password);
        return Enter(http, call, writer, async work =>
        {
            await HouseholdFlow.FindInvitation(work.Db, input.Token, work.Now);
            var user = await NewMember(work, input.Name, input.Email, hash);
            await HouseholdFlow.AcceptInvitation(work, user, input.Token);
            return user;
        });
    }

    private static Task<IResult> AcceptAsync(HttpContext http, Call call, Writer writer, TokenInput input) => Enter(http, call, writer, async work =>
    {
        var user = await work.Db.Users.SingleAsync(u => u.Id == call.User!.Id);
        await HouseholdFlow.AcceptInvitation(work, user, input.Token);
        return user;
    });

    private static Task<IResult> PasswordAsync(HttpContext http, Call call, Writer writer, NewPassword input)
    {
        Validation.Run(v => v.Password(input.Password));
        var hash = SignInGuard.Hash(input.Password);
        return Enter(http, call, writer, work => HouseholdFlow.SetPassword(work, input.Token, hash));
    }

    private static async Task<IResult> Enter(HttpContext http, Call call, Writer writer, Func<Work, Task<User>> action)
    {
        var user = await writer.RunAsync(call.Actor, action);
        await Access.SignInAsync(http, user);
        return await call.Read(HouseholdViews.Session);
    }
}
