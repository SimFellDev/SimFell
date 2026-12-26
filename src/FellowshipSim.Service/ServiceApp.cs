using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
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
    private const string VersionMetadataKey = "SimFellVersion";
    private const string DataDirectorySetting = "DataDirectory";
    private const string UrlsSetting = "urls";
    private const string PretendLatestVersionSetting = "PretendLatestVersion";
    private const string DataProtectionCategory = "Microsoft.AspNetCore.DataProtection";
    private const int MaximumReceiveMessageBytes = 1024 * 1024;
    private const int AppUpdateTimeoutSeconds = 10;
    private const string ReviewFileRoute = "/reviews/{file}";
    private const string SolutionFileName = "FellowshipSim.slnx";

    public static Version? AppVersion { get; } = AppUpdates.Parse(typeof(ServiceApp).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
        .Cast<System.Reflection.AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == VersionMetadataKey)?.Value);

    public static bool IsLocal(IConfiguration configuration) => configuration.GetValue<bool>(LocalKey);

    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var localArgs = new ConfigurationBuilder().AddCommandLine(args).Build().GetValue<bool>(LocalKey);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(ServiceApp).Assembly.GetName().Name,
            ContentRootPath = localArgs ? AppContext.BaseDirectory : null,
        });
        builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, DataFolderNames.SettingsFile), optional: true);
        configure?.Invoke(builder);
        var local = IsLocal(builder.Configuration);

        var dataDirectory = builder.Configuration[DataDirectorySetting]
            ?? (local ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), DataFolderNames.ProductFolder)
                : DefaultDataDirectory(builder.Environment.ContentRootPath));
        if (local && string.IsNullOrEmpty(builder.Configuration[UrlsSetting])) builder.WebHost.UseUrls("http://127.0.0.1:0");
        if (local)
        {
            builder.Logging.AddFilter((category, level) => level >= LogLevel.Warning
                && (level >= LogLevel.Error || category?.StartsWith(DataProtectionCategory, StringComparison.Ordinal) != true));
        }

        builder.AddServiceDefaults();
        builder.Services.AddRazorComponents().AddInteractiveServerComponents()
            .AddHubOptions(o => o.MaximumReceiveMessageSize = MaximumReceiveMessageBytes);
        if (local) builder.Services.AddSingleton<ISimEngine, LocalSimEngine>();
        else builder.Services.AddHttpClient<ISimEngine, RemoteSimEngine>(c => c.Timeout = Timeout.InfiniteTimeSpan);
        builder.Services.AddSingleton(local ? CandidateLimits.Desktop : CandidateLimits.Server);
        builder.Services.AddSingleton<IReviewPages, ReviewPages>();
        builder.Services.AddSimFellUI(dataDirectory).AddSimFellWebShell();

        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, DataFolderNames.KeysFolder)));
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
            builder.Services.AddHttpClient(nameof(AppUpdates), c => c.Timeout = TimeSpan.FromSeconds(AppUpdateTimeoutSeconds));
            var pretend = AppUpdates.Parse(builder.Configuration[PretendLatestVersionSetting]) is { } version
                ? new AppRelease(version, AppUpdates.TagOf(version), AppUpdates.LatestReleasePage) : null;
            builder.Services.AddSingleton(s => new AppUpdates(s.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(AppUpdates)), AppVersion, pretend));
        }
        else builder.Services.AddScoped(s => VisitorIdentity.Of(s.GetRequiredService<AuthenticationStateProvider>()));

        var app = builder.Build();

        var library = app.Services.GetRequiredService<ReplayLibrary>();
        app.MapDefaultEndpoints();
        app.UseAuthentication();
        app.Use(VisitorIdentity.IssueAsync);
        if (local) app.MapGet(ReviewFileRoute, OwnReviewFile);
        else app.MapGet(ReviewFileRoute, ReviewFileAsync);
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
        var name = Path.GetFileName(file);
        var reviewId = name.Split('.')[0];
        var path = Path.Combine(library.ReviewsDirectory, name);
        if (VisitorIdentity.IdOf(context.User) is not { } id || !await reviews.HasAsync(new Visitor(id, OwnsDataFolder: false), reviewId, context.RequestAborted)
            || !File.Exists(path))
        {
            return Results.NotFound();
        }
        if (!ContentTypes.TryGetContentType(name, out var contentType)) contentType = "application/octet-stream";
        context.Response.Headers.CacheControl = "no-cache";
        return Results.File(path, contentType);
    }

    private static IResult OwnReviewFile(string file, HttpContext context, ReplayLibrary library)
    {
        var name = Path.GetFileName(file);
        var path = Path.Combine(library.ReviewsDirectory, name);
        if (!File.Exists(path)) return Results.NotFound();
        if (!ContentTypes.TryGetContentType(name, out var contentType)) contentType = "application/octet-stream";
        context.Response.Headers.CacheControl = "no-cache";
        return Results.File(path, contentType);
    }

    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    private static string DefaultDataDirectory(string contentRoot)
    {
        for (var dir = new DirectoryInfo(contentRoot); dir != null; dir = dir.Parent)
        {
            if (dir.GetFiles(SolutionFileName).Length > 0) return Path.Combine(dir.FullName, DataFolderNames.RepositoryDataFolder);
        }
        return Path.Combine(contentRoot, DataFolderNames.RepositoryDataFolder);
    }
}
