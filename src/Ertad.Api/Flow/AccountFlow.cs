using System.Security.Cryptography;
using Ertad.Config;
using Ertad.Data;
using Ertad.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Flow;

/// <summary>Recovery codes and password links between members of one household (8.7, M-1).</summary>
public static class AccountFlow
{
    /// <summary>The token alphabet without look-alike letters (0/O, 1/l/I).</summary>
    private const string Alphabet = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 12;

    /// <summary>A new code for the person; the old one stops working. The code is shown once and only its hash is kept.</summary>
    public static string NewRecoveryCode(Work work, User user)
    {
        var code = RandomNumberGenerator.GetString(Alphabet, CodeLength);
        user.RecoveryHash = Tokens.Hash(code);
        user.RecoveryAt = work.Now;
        return Texts.RecoveryCode(code);
    }

    /// <summary>The code as typed: dashes and spaces left out.</summary>
    public static string Plain(string code) => new([.. code.Where(c => c != '-' && !char.IsWhiteSpace(c))]);

    /// <summary>Compares in constant time; a person without a code compares against nothing that can fit.</summary>
    public static bool Fits(User? user, string code)
    {
        var given = Convert.FromHexString(Tokens.Hash(Plain(code)));
        var kept = user?.RecoveryHash is { } hash ? Convert.FromHexString(hash) : new byte[given.Length];
        return CryptographicOperations.FixedTimeEquals(given, kept) && user?.RecoveryHash is not null;
    }

    /// <summary>The right email and code: new password, other browsers signed out, a new code (the used one is replaced).</summary>
    public static async Task<(User User, string Code)> Recover(Work work, int userId, string code, string passwordHash)
    {
        var user = await work.Db.Users.SingleOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);
        if (user is null || !Fits(user, code)) // changed while this request waited for the lock
            throw WrongCode();
        user.PasswordHash = passwordHash;
        user.SessionNumber++;
        await work.Db.PasswordLinks.Where(l => l.UserId == user.Id && l.UsedAt == null).ExecuteUpdateAsync(s => s.SetProperty(l => l.UsedAt, work.Now));
        var next = NewRecoveryCode(work, user);
        work.History("set a new password with the recovery code", household: user.HouseholdId);
        await work.Save();
        return (user, next);
    }

    public static DomainException WrongCode() => new(ErrorCode.WrongSignIn, "Email or recovery code is not right.");

    /// <summary>A member makes a password link for another member of the same household; anyone else is not found.</summary>
    public static async Task<(string Path, DateTimeOffset ExpiresAt)> HouseholdLink(Work work, Household household, int memberId, int otherId)
    {
        var other = await work.Db.Users.SingleOrDefaultAsync(u => u.Id == otherId && u.Id != memberId && u.HouseholdId == household.Id && u.DeletedAt == null)
            ?? throw DomainException.NotFound();
        return await HouseholdFlow.PasswordLink(work, other);
    }
}
