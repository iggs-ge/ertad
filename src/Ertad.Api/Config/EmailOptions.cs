namespace Ertad.Config;

/// <summary>Section "Email" in .secrets/appsettings.Local.json. No host = email is not set up.</summary>
public sealed class EmailOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? User { get; set; }
    public string? Password { get; set; }
    public string? From { get; set; }
    /// <summary>Only the tests with a local listener turn it off.</summary>
    public bool Tls { get; set; } = true;

    public bool IsSetUp => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(From);
}
