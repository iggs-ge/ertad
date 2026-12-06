using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Endpoints;
using Ertad.Flow;
using Ertad.Worker;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Ertad.Tests.Api;

/// <summary>The real app on its own test database, without its background services: the tests call the <see cref="Ticker"/> themselves.
/// The clock only moves when a test moves it. Nothing can be sent.</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ertad-tests", Guid.NewGuid().ToString("N"));

    /// <summary>Friday 18 December 2026, 12:00 in Tbilisi: the Friday of product chapter 6.</summary>
    public static readonly DateTimeOffset Start = Calendar.At(new DateOnly(2026, 12, 18), new TimeOnly(12, 0));

    protected virtual bool Demo => false;
    protected virtual string ConnectionString => Database.ConnectionString;
    public Dictionary<string, string> MoreSettings { get; } = [];
    public TestDatabase Database { get; } = new();
    public TestClock Clock { get; } = new(Start);
    public Ticker Ticker => Services.GetRequiredService<Ticker>();
    public Writer Writer => Services.GetRequiredService<Writer>();
    public DateTimeOffset Now => Services.GetRequiredService<AppClock>().GetUtcNow();

    // The connection is set twice: the file in .secrets is read after the settings and would win.
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var web = Directory.CreateDirectory(Path.Combine(_folder, "web")).FullName;
        File.WriteAllText(Path.Combine(web, "index.html"), "<!doctype html><title>test page</title>");
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("SecretsFolder", Path.Combine(_folder, "secrets"));
        builder.UseSetting("WebDist", web);
        builder.UseSetting("Demo:Enabled", Demo ? "true" : "false");
        builder.UseSetting("Limits:PerMinute", "100000");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(MoreSettings.Append(new("ConnectionStrings:Default", ConnectionString)).ToDictionary(x => x.Key, x => (string?)x.Value)));
        builder.ConfigureTestServices(services =>
        {
            foreach (var service in services.Where(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType?.Namespace == typeof(Ticker).Namespace).ToList())
                services.Remove(service);
            services.AddSingleton(new AppClock(Clock));
        });
    }

    public AppDb Db() => Database.NewContext();

    public async Task SaveAsync(params object[] rows)
    {
        await using var db = Db();
        db.Now = Clock.Now;
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }

    /// <summary>A new browser.</summary>
    public Caller Visitor() => new(CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(LocalAddress), AllowAutoRedirect = false }));
    private const string LocalAddress = "http://127.0.0.1:5090";

    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        _ = Services; // starts the app
        await PrepareAsync();
    }

    protected virtual Task PrepareAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await Database.DisposeAsync();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }
}

public sealed record Refusal(HttpStatusCode Status, string Code, string Title, JsonElement Body);

/// <summary>One browser. Reads answers as strictly as the contract: every member must be there, and null only where it says so.</summary>
public sealed class Caller(HttpClient http)
{
    public static readonly JsonSerializerOptions Strict = new(JsonDefaults.Api)
    {
        RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    public HttpClient Http => http;

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null, string? key = "", string? origin = null)
    {
        var request = new HttpRequestMessage(method, "/api" + path) { Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: JsonDefaults.Api) };
        if (method != HttpMethod.Get && key is not null)
            request.Headers.Add(Call.KeyHeader, key.Length > 0 ? key : Guid.NewGuid().ToString());
        if (origin is not null)
            request.Headers.Add("Origin", origin);
        return await http.SendAsync(request);
    }

    public Task<T> Get<T>(string path) => Read<T>(HttpMethod.Get, path, null, "");
    public Task<T> Post<T>(string path, object? body = null, string key = "") => Read<T>(HttpMethod.Post, path, body ?? (object?)null, key);
    public Task<T> Put<T>(string path, object body) => Read<T>(HttpMethod.Put, path, body, "");

    public async Task Post(string path, object? body = null)
    {
        var response = await SendAsync(HttpMethod.Post, path, body);
        Assert.True(response.StatusCode == HttpStatusCode.NoContent, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    private async Task<T> Read<T>(HttpMethod method, string path, object? body, string key)
    {
        var response = await SendAsync(method, path, body, key);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{method} {path}: {(int)response.StatusCode} {text}");
        LastJson = text;
        return JsonSerializer.Deserialize<T>(text, Strict)!;
    }

    /// <summary>The last answer as it was sent.</summary>
    public string LastJson { get; private set; } = "";

    /// <summary>Expects a problem document.</summary>
    public async Task<Refusal> Refused(HttpMethod method, string path, object? body = null, string? key = "", string? origin = null)
    {
        var response = await SendAsync(method, path, body, key, origin);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True((int)response.StatusCode >= 400, $"{method} {path}: {(int)response.StatusCode} {text}");
        var json = JsonSerializer.Deserialize<JsonElement>(text);
        return new Refusal(response.StatusCode, json.GetProperty("code").GetString()!, json.GetProperty("title").GetString()!, json);
    }
}
