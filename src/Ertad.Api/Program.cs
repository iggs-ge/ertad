using Ertad;
using Ertad.Config;
using Ertad.Data;
using Ertad.Endpoints;
using Ertad.Flow;
using Ertad.Worker;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile(ProjectPaths.SecretsFile, optional: false);
builder.Configuration.AddCommandLine(args); // an own copy can name its own database and port
// Set in code, so that no setting or environment variable can open the app to the network.
LocalOnly.Port = builder.Configuration.GetValue("Port", LocalOnly.DefaultPort);
builder.WebHost.ConfigureKestrel(kestrel => LocalOnly.Listen(kestrel));

var secrets = builder.Configuration["SecretsFolder"] ?? ProjectPaths.Secrets;
builder.Services.AddDbContext<AppDb>((services, options) => AppDb.Configure(options, services.GetRequiredService<IConfiguration>().GetConnectionString("Default")!));
builder.Services.AddSingleton(new AppClock(TimeProvider.System));
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.AddScoped<Ertad.Payments.IPaymentProvider, Ertad.Payments.TestProvider>(); // the only provider in this version (6.2)
builder.Services.AddSingleton<Writer>();
builder.Services.AddSingleton<Ticker>();
builder.Services.AddHostedService<WorkerService>();
builder.Services.AddHostedService<MailService>();
builder.Services.AddAccess(secrets);
builder.Services.ConfigureHttpJsonOptions(options => JsonDefaults.Apply(options.SerializerOptions));
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false); // 400 in every environment
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDocument.Complete);

var app = builder.Build();

if (await Start.CommandAsync(app.Services, args) is { } exitCode)
    return exitCode;
await Start.DatabaseAsync(app.Services);

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseLocalOnly();

var webFolder = app.Configuration["WebDist"] ?? ProjectPaths.WebDist;
if (Directory.Exists(webFolder))
{
    var files = new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(webFolder),
        // The other files have a hash in their name. The page itself must be asked for again after an update.
        OnPrepareResponse = file =>
        {
            if (file.File.Name == "index.html")
                file.Context.Response.Headers.CacheControl = "no-cache";
        },
    };
    app.UseStaticFiles(files);
    app.MapFallbackToFile("index.html", files);
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

var api = app.MapGroup("/api").AddEndpointFilter(Call.Filter);
api.MapAccount();
api.MapMember();
api.MapSupplier();
api.MapAdmin();
api.MapPayer();
api.MapTestProvider();
app.Map("/api/{**path}", () => Results.NotFound());

app.Run();
return 0;

public partial class Program;
