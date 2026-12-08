using Ertad.Config;
using Ertad.Data;
using Ertad.Flow;
using Ertad.Seed;
using Microsoft.EntityFrameworkCore;

namespace Ertad;

/// <summary>What happens before the port opens, and the commands (TECHNICAL.md 16 and 19).</summary>
public static class Start
{
    /// <summary>Brings the tables up to date, fills an empty database, and sets the clock.</summary>
    public static async Task DatabaseAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        await db.Database.MigrateAsync();
        await ConvertHoursAsync(db);
        var demo = services.GetRequiredService<IConfiguration>().GetValue<bool>("Demo:Enabled");
        if (!await db.Settings.AnyAsync())
            await FillAsync(services, db, demo);
        var settings = await db.Settings.AsNoTracking().SingleAsync();
        if (settings.IsDemo != demo)
            throw new InvalidOperationException(settings.IsDemo
                ? "The database holds demo data, but Demo:Enabled is false. Use an empty database for real data, or set Demo:Enabled to true again."
                : "The database holds real data, but Demo:Enabled is true. Set Demo:Enabled to false, or use another database for the demo.");
        services.GetRequiredService<AppClock>().Offset = TimeSpan.FromSeconds(settings.ClockOffsetSeconds);
    }

    /// <summary>8.7, once: pickup points without open days get them from their old free-text hours; "Check your open days" until saved.</summary>
    public static async Task ConvertHoursAsync(AppDb db)
    {
        var points = await db.PickupPoints.Where(p => p.OpenDays == null).ToListAsync();
        if (points.Count == 0)
            return;
        db.Now = DateTimeOffset.UtcNow;
        foreach (var p in points)
        {
            var (days, opens, closes) = Domain.Calendar.ReadOldHours(p.Hours);
            (p.OpenDays, p.Opens, p.Closes, p.DaysChecked) = (days, opens, closes, false);
            p.Hours = Domain.Calendar.HoursText(days, opens, closes);
        }
        await db.SaveChangesAsync();
    }

    private static async Task FillAsync(IServiceProvider services, AppDb db, bool demo)
    {
        var clock = services.GetRequiredService<AppClock>();
        if (demo)
        {
            await Demo.SeedAsync(services);
            return;
        }
        db.Now = clock.RealNow;
        await using var transaction = await db.Database.BeginTransactionAsync(); // all or nothing
        await Catalogue.AddAsync(db);
        // The operator fills in how to reach them on the page Settings.
        db.Add(new Settings { Id = 1, Phone = "-", Email = "-" });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    /// <returns>The exit code of a command, or null to run the app.</returns>
    public static async Task<int?> CommandAsync(IServiceProvider services, string[] args)
    {
        switch (args.FirstOrDefault())
        {
            case "reset-demo": return await ResetDemoAsync(services);
            case "create-admin": return await CreateAdminAsync(services, args);
            case { } other when !other.StartsWith('-'):
                Console.Error.WriteLine($"Unknown command: {other}. There are reset-demo and create-admin.");
                return 2;
            default: return null;
        }
    }

    private static async Task<int> ResetDemoAsync(IServiceProvider services)
    {
        if (!services.GetRequiredService<IConfiguration>().GetValue<bool>("Demo:Enabled"))
        {
            Console.Error.WriteLine("Demo:Enabled is false. Nothing was changed.");
            return 1;
        }
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        await db.Database.MigrateAsync();
        if (await db.Settings.AnyAsync(s => !s.IsDemo))
        {
            Console.Error.WriteLine("The database holds real data. Nothing was changed.");
            return 1;
        }
        await Demo.SeedAsync(services);
        Console.WriteLine("The demo is as on the first day.");
        return 0;
    }

    private static async Task<int> CreateAdminAsync(IServiceProvider services, string[] args)
    {
        string? Value(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        var (name, email) = (Value("--name"), Value("--email"));
        if (name is null || email is null)
        {
            Console.Error.WriteLine("Use: create-admin --name \"...\" --email \"...\"");
            return 2;
        }
        await DatabaseAsync(services);
        try
        {
            Validation.Run(v =>
            {
                v.Text(name, "name");
                v.Email(email);
            });
            var (path, until) = await services.GetRequiredService<Writer>().RunAsync(Actor.Time, async work =>
                await HouseholdFlow.PasswordLink(work, await HouseholdFlow.AddUser(work, name, email, Endpoints.SignInGuard.Hash(Tokens.New()), Role.Admin)));
            Console.WriteLine($"Open this link once to set the password, until {Domain.Texts.Time(until)}:");
            Console.WriteLine(LocalOnly.Address + path);
            return 0;
        }
        catch (DomainException e)
        {
            Console.Error.WriteLine(string.Join(" ", e.Errors?.SelectMany(x => x.Value) ?? [e.Message]));
            return 1;
        }
    }
}
