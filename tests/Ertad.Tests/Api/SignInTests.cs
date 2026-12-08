using System.Net;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Endpoints;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Tests.Api;

/// <summary>An app with one area and one admin, without demo.</summary>
public class AccountApp : ApiFactory
{
    public const string Password = "a long password 1";
    public const string AdminEmail = "admin@example.invalid";
    public int Area { get; private set; }

    protected override async Task PrepareAsync()
    {
        var area = new Area { Name = "Test Hill", FirstDeliveryDay = new DateOnly(2026, 8, 1) };
        await SaveAsync(area, new User { Name = "Admin (test)", Email = AdminEmail, PasswordHash = SignInGuard.Hash(Password), Role = Role.Admin });
        Area = area.Id;
    }

    /// <summary>A new member with a household, signed in in its own browser.</summary>
    public async Task<(string Email, Caller Caller)> Member()
    {
        var email = $"m{Guid.NewGuid():N}@example.invalid";
        var caller = Visitor();
        await caller.Post<SignedUp>("/account/sign-up", new SignUp("Test member", email, Password, new NewHousehold(Area, 2, false, false)));
        return (email, caller);
    }
}

/// <summary>TECHNICAL.md 10 and 19: sign-in, forgot, password links, origin and keys.</summary>
public class SignInTests(AccountApp app) : IClassFixture<AccountApp>
{
    [Fact]
    public async Task An_unknown_email_and_a_wrong_password_look_the_same_and_the_sixth_try_waits()
    {
        var (known, _) = await app.Member();
        foreach (var email in new[] { known, "nobody@example.invalid" })
        {
            var texts = new List<string>();
            for (var i = 0; i < 5; i++)
            {
                var wrong = await app.Visitor().Refused(HttpMethod.Post, "/account/sign-in", new SignIn(email, "not the password"));
                Assert.Equal((HttpStatusCode.Unauthorized, "wrongSignIn"), (wrong.Status, wrong.Code));
                texts.Add(wrong.Body.ToString());
            }
            Assert.Single(texts.Distinct());
            var sixth = await app.Visitor().Refused(HttpMethod.Post, "/account/sign-in", new SignIn(email, AccountApp.Password)); // also with the right one
            Assert.Equal((HttpStatusCode.TooManyRequests, "tooManyTries"), (sixth.Status, sixth.Code));
        }
    }

    /// <summary>Section 10: at most 20 wrong delivery codes per supplier in an hour; the 21st is refused whatever it is.</summary>
    [Fact]
    public async Task The_21st_wrong_code_of_a_supplier_in_an_hour_is_refused()
    {
        var supplier = app.Visitor();
        var code = Random.Shared.Next(100_000_000, 999_999_999).ToString();
        await supplier.Post<SignedUp>("/account/supplier-sign-up", new SupplierSignUp("Code Farm (test)", "Contact Person", "555 300 400", [Categories.FreshProduce], [app.Area],
            null, [new PointInput(null, "Code Farm shop", "5 Market Street", [.. Enum.GetValues<Weekday>()], new TimeOnly(9, 0), new TimeOnly(20, 0))], true, code, $"s{code}@example.invalid", AccountApp.Password, true));
        for (var i = 0; i < 20; i++)
            Assert.Equal("wrongCode", (await supplier.Refused(HttpMethod.Get, $"/supplier/codes/{100000 + i}")).Code);
        var twentyFirst = await supplier.Refused(HttpMethod.Get, "/supplier/codes/999999");
        Assert.Equal((HttpStatusCode.TooManyRequests, "tooManyTries"), (twentyFirst.Status, twentyFirst.Code));
        var other = app.Visitor(); // another supplier is not held back
        var otherCode = Random.Shared.Next(100_000_000, 999_999_999).ToString();
        await other.Post<SignedUp>("/account/supplier-sign-up", new SupplierSignUp("Other Farm (test)", "Contact Person", "555 300 401", [Categories.FreshProduce], [app.Area],
            null, [new PointInput(null, "Other Farm shop", "6 Market Street", [.. Enum.GetValues<Weekday>()], new TimeOnly(9, 0), new TimeOnly(20, 0))], true, otherCode, $"s{otherCode}@example.invalid", AccountApp.Password, true));
        Assert.Equal("wrongCode", (await other.Refused(HttpMethod.Get, "/supplier/codes/999999")).Code);
        app.Clock.Now = app.Clock.Now.AddMinutes(61);
        Assert.Equal("wrongCode", (await supplier.Refused(HttpMethod.Get, "/supplier/codes/999999")).Code);
    }

    [Fact]
    public async Task Forgot_gives_the_same_text_and_makes_one_case_per_email()
    {
        var (known, _) = await app.Member();
        var answers = new List<string>();
        foreach (var email in new[] { known, known, "nobody2@example.invalid" })
            answers.Add((await app.Visitor().Post<TextAnswer>("/account/forgot", new EmailInput(email))).Text);
        Assert.Single(answers.Distinct());
        await using var db = app.Db();
        Assert.Equal(1, await db.PasswordRequests.CountAsync(r => r.Email == known && r.DoneAt == null));
        Assert.Equal(1, await db.PasswordRequests.CountAsync(r => r.Email == "nobody2@example.invalid"));
    }

    [Fact]
    public async Task A_password_link_works_once_and_signs_out_the_old_browsers()
    {
        var (email, member) = await app.Member();
        var admin = app.Visitor();
        await admin.Post<Session>("/account/sign-in", new SignIn(AccountApp.AdminEmail, AccountApp.Password));
        var link = await admin.Post<LinkAnswer>("/admin/password-link", new EmailInput(email));
        var token = link.Path[(link.Path.LastIndexOf('/') + 1)..];
        Assert.Equal("Test member", (await app.Visitor().Get<PersonName>($"/password-links/{token}")).Name);

        var browser = app.Visitor();
        await browser.Post<Session>("/account/password", new NewPassword(token, "another long password"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.Refused(HttpMethod.Get, "/member/home")).Status);
        Assert.Equal("linkNotFound", (await app.Visitor().Refused(HttpMethod.Post, "/account/password", new NewPassword(token, "a third long password"))).Code);
        Assert.Equal("wrongSignIn", (await app.Visitor().Refused(HttpMethod.Post, "/account/sign-in", new SignIn(email, AccountApp.Password))).Code);
        await app.Visitor().Post<Session>("/account/sign-in", new SignIn(email, "another long password"));
    }

    /// <summary>Decision 12 (M-1): the recovery code is shown once at sign-up; email and code give a new password, sign out the old browsers and give a new code.</summary>
    [Fact]
    public async Task A_recovery_code_sets_a_new_password_once_and_a_wrong_one_looks_like_an_unknown_email()
    {
        var email = $"r{Guid.NewGuid():N}@example.invalid";
        var member = app.Visitor();
        var signedUp = await member.Post<SignedUp>("/account/sign-up", new SignUp("Test member", email, AccountApp.Password, new NewHousehold(app.Area, 2, false, false)));
        Assert.Matches("^[A-Za-z2-9]{4}-[A-Za-z2-9]{4}-[A-Za-z2-9]{4}$", signedUp.RecoveryCode);
        Assert.NotNull((await member.Get<HouseholdPage>("/member/household")).RecoveryCodeAt);

        var wrong = await app.Visitor().Refused(HttpMethod.Post, "/account/recover", new RecoverInput(email, "aaaa-bbbb-cccc", "another long password"));
        var unknown = await app.Visitor().Refused(HttpMethod.Post, "/account/recover", new RecoverInput("nobody3@example.invalid", signedUp.RecoveryCode, "another long password"));
        Assert.Equal((HttpStatusCode.Unauthorized, "wrongSignIn"), (wrong.Status, wrong.Code));
        Assert.Equal(wrong.Body.ToString(), unknown.Body.ToString());
        Assert.Contains("Email or recovery code is not right.", wrong.Body.ToString());

        var browser = app.Visitor();
        var recovered = await browser.Post<SignedUp>("/account/recover", new RecoverInput(email.ToUpperInvariant(), signedUp.RecoveryCode.Replace("-", " "), "another long password"));
        Assert.NotEqual(signedUp.RecoveryCode, recovered.RecoveryCode);
        Assert.Equal("Test member", recovered.Session.User!.Name);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.Refused(HttpMethod.Get, "/member/home")).Status);
        Assert.Equal("wrongSignIn", (await app.Visitor().Refused(HttpMethod.Post, "/account/recover", new RecoverInput(email, signedUp.RecoveryCode, "a third long password"))).Code); // used
        await app.Visitor().Post<Session>("/account/sign-in", new SignIn(email, "another long password"));

        // A new code stops the old one.
        var fresh = await browser.Post<CodeAnswer>("/account/recovery-code");
        Assert.Equal("wrongSignIn", (await app.Visitor().Refused(HttpMethod.Post, "/account/recover", new RecoverInput(email, recovered.RecoveryCode, "a third long password"))).Code);
        await app.Visitor().Post<SignedUp>("/account/recover", new RecoverInput(email, fresh.Code, "a third long password"));
    }

    [Fact]
    public async Task A_member_makes_a_password_link_for_another_member_of_the_household_only()
    {
        var (_, owner) = await app.Member();
        var invitation = await owner.Post<LinkAnswer>("/member/household/invitation");
        var token = invitation.Path[(invitation.Path.LastIndexOf('/') + 1)..];
        var second = app.Visitor();
        await second.Post<SignedUp>("/account/join", new JoinAccount(token, "Second person", $"j{Guid.NewGuid():N}@example.invalid", AccountApp.Password));
        var page = await owner.Get<HouseholdPage>("/member/household");
        var other = page.Persons.Single(p => !p.IsMe);
        Assert.True(other.CanMakeLink);
        var link = await owner.Post<LinkAnswer>($"/member/household/people/{other.Id}/password-link");
        Assert.Equal("Second person", (await app.Visitor().Get<PersonName>($"/password-links/{link.Path[(link.Path.LastIndexOf('/') + 1)..]}")).Name);

        var (_, stranger) = await app.Member();
        Assert.Equal("notFound", (await stranger.Refused(HttpMethod.Post, $"/member/household/people/{other.Id}/password-link")).Code);
        Assert.Equal("notFound", (await owner.Refused(HttpMethod.Post, $"/member/household/people/{page.Persons.Single(p => p.IsMe).Id}/password-link")).Code);
    }

    [Fact]
    public async Task Other_websites_and_changes_without_a_key_are_refused()
    {
        var (_, member) = await app.Member();
        var body = new EmailInput("x@example.invalid");
        Assert.Equal(HttpStatusCode.Forbidden, (await member.SendAsync(HttpMethod.Post, "/account/forgot", body, origin: "http://evil.example")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.SendAsync(HttpMethod.Post, "/account/forgot", body, origin: "http://127.0.0.1:5080")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await member.SendAsync(HttpMethod.Post, "/account/forgot", body, origin: "http://127.0.0.1:5090")).StatusCode);
        var missing = await member.Refused(HttpMethod.Post, "/account/forgot", body, key: null);
        Assert.Equal((HttpStatusCode.BadRequest, "missingKey"), (missing.Status, missing.Code));
        Assert.Equal("notFound", (await app.Visitor().Refused(HttpMethod.Post, "/account/demo", new { @as = "nino" })).Code); // no one-tap sign-in without demo
    }
}
