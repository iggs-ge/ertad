namespace Ertad.Config;

/// <summary>Finds the project folder, so the app and the tests read the same git-ignored files.</summary>
public static class ProjectPaths
{
    public static string Root { get; } = FindRoot();
    public static string Secrets => Path.Combine(Root, ".secrets");
    public static string SecretsFile => Path.Combine(Secrets, "appsettings.Local.json");
    public static string WebDist => Path.Combine(Root, "web", "dist");

    /// <summary>Connection string from .secrets/appsettings.Local.json. Never log the returned value.</summary>
    public static string ConnectionString() =>
        new ConfigurationBuilder().AddJsonFile(SecretsFile).Build().GetConnectionString("Default")
        ?? throw new InvalidOperationException("ConnectionStrings:Default is missing in .secrets/appsettings.Local.json.");

    private static string FindRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "Ertad.sln")))
                    return dir.FullName;
        throw new InvalidOperationException("Ertad.sln was not found above the app folder or the current folder.");
    }
}
