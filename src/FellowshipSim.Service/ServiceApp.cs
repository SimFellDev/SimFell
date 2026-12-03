using FellowshipSim.Engine;
using FellowshipSim.Logs;
using FellowshipSim.Service.Components;
using FellowshipSim.Service.Services;
using FellowshipSim.UI;
using FellowshipSim.UI.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.StaticFiles;

namespace FellowshipSim.Service;

public static class ServiceApp
{
    public const string LocalKey = "Local";

    public static Version? AppVersion { get; } = AppUpdates.Parse(typeof(ServiceApp).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
        .Cast<System.Reflection.AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "SimFellVersion")?.Value);

    public static bool IsLocal(IConfiguration configuration) => configuration.GetValue<bool>(LocalKey);

    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        bool localArgs = new ConfigurationBuilder().AddCommandLine(args).Build().GetValue<bool>(LocalKey);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(ServiceApp).Assembly.GetName().Name,
            ContentRootPath = localArgs ? AppContext.BaseDirectory : null,
        });
        builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "settings.json"), optional: true);
        configure?.Invoke(builder);
        bool local = IsLocal(builder.Configuration);

        string dataDirectory = builder.Configuration["DataDirectory"]
            ?? (local ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FellowshipSim")
                : DefaultDataDirectory(builder.Environment.ContentRootPath));
        if (local && string.IsNullOrEmpty(builder.Configuration["urls"])) builder.WebHost.UseUrls("http://127.0.0.1:0");
        if (local)
        {
            builder.Logging.AddFilter((category, level) => level >= LogLevel.Warning
                && (level >= LogLevel.Error || category?.StartsWith("Microsoft.AspNetCore.DataProtection", StringComparison.Ordinal) != true));
        }

        builder.AddServiceDefaults();
        builder.Services.AddRazorComponents().AddInteractiveServerComponents()
            .AddHubOptions(o => o.MaximumReceiveMessageSize = 1024 * 1024);
        if (local) builder.Services.AddSingleton<ISimEngine, LocalSimEngine>();
        else builder.Services.AddHttpClient<ISimEngine, RemoteSimEngine>(c => c.Timeout = Timeout.InfiniteTimeSpan);
        builder.Services.AddSingleton<IReviewPages, ReviewPages>();
        builder.Services.AddSimFellUI(dataDirectory).AddSimFellWebShell();

        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "keys")));
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(VisitorIdentity.ConfigureCookie);
        if (local)
        {
            builder.Services.AddSingleton(Visitor.DataFolderOwner);
            builder.Services.AddSingleton<IDataFolder>(new FileManagerDataFolder(dataDirectory));
            builder.Services.AddSingleton<ISignInLauncher>(new LoopbackSignInLauncher(url =>
            {
                using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
                return Task.CompletedTask;
            }));
            builder.Services.AddHttpClient(nameof(AppUpdates), c => c.Timeout = TimeSpan.FromSeconds(10));
            var pretend = AppUpdates.Parse(builder.Configuration["PretendLatestVersion"]) is { } v
                ? new AppRelease(v, AppUpdates.TagOf(v), AppUpdates.LatestReleasePage) : null;
            builder.Services.AddSingleton(s => new AppUpdates(s.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(AppUpdates)), AppVersion, pretend));
        }
        else builder.Services.AddScoped(s => VisitorIdentity.Of(s.GetRequiredService<AuthenticationStateProvider>()));

        var app = builder.Build();

        var library = app.Services.GetRequiredService<ReplayLibrary>();
        app.MapDefaultEndpoints();
        app.UseAuthentication();
        app.Use(VisitorIdentity.IssueAsync);
        if (local) app.MapGet("/reviews/{file}", OwnReviewFile);
        else app.MapGet("/reviews/{file}", ReviewFileAsync);
        app.UseAntiforgery();
        app.MapStaticAssets();
        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode()
            .AddAdditionalAssemblies(typeof(Routes).Assembly);

        app.Logger.LogInformation("Data folder: {Data}", library.DataDirectory);
        return app;
    }

    private static async Task<IResult> ReviewFileAsync(string file, HttpContext context, ReplayLibrary library, VisitorReviews reviews)
    {
        string name = Path.GetFileName(file);
        string reviewId = name.Split('.')[0];
        string path = Path.Combine(library.ReviewsDirectory, name);
        if (VisitorIdentity.IdOf(context.User) is not { } id || !await reviews.HasAsync(new Visitor(id, OwnsDataFolder: false), reviewId, context.RequestAborted)
            || !File.Exists(path))
        {
            return Results.NotFound();
        }
        if (!ContentTypes.TryGetContentType(name, out string? contentType)) contentType = "application/octet-stream";
        context.Response.Headers.CacheControl = "no-cache";
        return Results.File(path, contentType);
    }

    private static IResult OwnReviewFile(string file, HttpContext context, ReplayLibrary library)
    {
        string name = Path.GetFileName(file);
        string path = Path.Combine(library.ReviewsDirectory, name);
        if (!File.Exists(path)) return Results.NotFound();
        if (!ContentTypes.TryGetContentType(name, out string? contentType)) contentType = "application/octet-stream";
        context.Response.Headers.CacheControl = "no-cache";
        return Results.File(path, contentType);
    }

    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    private static string DefaultDataDirectory(string contentRoot)
    {
        for (var dir = new DirectoryInfo(contentRoot); dir != null; dir = dir.Parent)
        {
            if (dir.GetFiles("FellowshipSim.slnx").Length > 0) return Path.Combine(dir.FullName, "data");
        }
        return Path.Combine(contentRoot, "data");
    }
}
