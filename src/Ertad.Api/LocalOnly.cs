using System.Net;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace Ertad;

/// <summary>The app listens on this PC only, and these checks keep pages of other websites that are open in the same browser from using it.</summary>
internal static class LocalOnly
{
    public const int DefaultPort = 5090;
    /// <summary>5090, or the config key "Port" for an own copy (agents, TECHNICAL.md 20).</summary>
    public static int Port { get; set; } = DefaultPort;
    public static string Address => $"http://127.0.0.1:{Port}";

    private static readonly string[] Hosts = ["127.0.0.1", "localhost"];

    public static void Listen(KestrelServerOptions kestrel)
    {
        kestrel.Configure(); // replaces the settings under "Kestrel", which could add other addresses
        kestrel.Listen(IPAddress.Loopback, Port);
    }

    public static void UseLocalOnly(this WebApplication app)
    {
        var origins = Hosts.Select(h => $"http://{h}:{Port}").ToList();
        if (app.Environment.IsDevelopment())
            origins.AddRange(Hosts.Select(h => $"http://{h}:5183")); // npm run dev

        app.Use(async (context, next) =>
        {
            // Another name that points to 127.0.0.1 (DNS rebinding).
            if (!Hosts.Contains(context.Request.Host.Host, StringComparer.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            var origin = context.Request.Headers.Origin.ToString();
            var reads = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);
            if (!reads && origin.Length > 0 && !origins.Contains(origin))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data: blob:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'"; // blob: the receipt photo, shown from the file input on this PC only (8.14)
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "no-referrer"; // links hold secrets
            if (context.Request.Path.StartsWithSegments("/api"))
                headers.CacheControl = "no-store";
            await next();
        });
    }
}
