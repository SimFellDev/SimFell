using FellowshipSim.Engine.Jobs;
using FellowshipSim.Logs;
using FellowshipSim.UI.Apl;
using FellowshipSim.UI.Pages;
using FellowshipSim.UI.Replay;
using FellowshipSim.UI.Services;
using FellowshipSim.UI.Shell;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FellowshipSim.UI;

public static class SimFellUIServiceCollectionExtensions
{
    private const int LogsRequestTimeoutMinutes = 2;

    private const int SavedReportsTimeoutMinutes = 1;

    public static IServiceCollection AddSimFellUI(this IServiceCollection services, string dataDirectory, SimJobQueueOptions? jobs = null)
    {
        var library = new ReplayLibrary(dataDirectory);
        services.AddHttpClient(LogsSettingsStore.HttpClientName, c => c.Timeout = TimeSpan.FromMinutes(LogsRequestTimeoutMinutes));
        services.AddHttpClient(SavedReports.HttpClientName, c => c.Timeout = TimeSpan.FromMinutes(SavedReportsTimeoutMinutes));
        services.AddSingleton(library);
        services.TryAddSingleton<IBlobStore>(new DiskBlobStore(library.DataDirectory));
        services.AddSingleton<LogsSignIn>();
        services.TryAddSingleton<LogsSettingsStore>();
        services.AddSingleton<ActionListStore>();
        services.AddSingleton(new SimJobQueue(jobs));
        services.TryAddSingleton<IFightReviewer, DiskFightReviewer>();
        services.TryAddSingleton<DungeonImport>();
        services.TryAddSingleton<IFightImporter, DiskFightImporter>();
        services.AddSingleton<FightLinkImport>();
        services.AddSingleton<ReviewJobs>();
        services.AddSingleton<ReportLookup>();
        services.AddSingleton<CharacterImport>();
        services.AddSingleton<LogPlayerLookup>();
        services.AddSingleton<ProfileStore>();
        services.AddSingleton<DungeonStore>();
        services.TryAddSingleton<SimResultLibrary>();
        services.TryAddSingleton<ModifierValueLibrary>();
        services.TryAddSingleton(new SavedReportsOptions());
        services.AddSingleton<SavedReports>();
        services.AddSingleton<VisitorReviews>();
        services.AddScoped<VisitorJobs>();
        services.AddScoped<FollowedReviews>();
        services.AddScoped<SimPageState>();
        services.AddScoped<ImportPageState>();
        services.AddScoped<LogReplayState>();
        services.AddScoped<ActionListsState>();
        services.AddScoped<Debugger.AplDebuggerState>();
        return services;
    }

    public static IServiceCollection AddSimFellWebShell(this IServiceCollection services) =>
        services.AddScoped<IAppViews, WebViews>();

    public static IServiceCollection AddSimFellDesktopShell(this IServiceCollection services) =>
        services.AddSingleton(Visitor.DataFolderOwner)
            .AddScoped<DesktopTabs>().AddScoped<IAppViews>(s => s.GetRequiredService<DesktopTabs>());
}
