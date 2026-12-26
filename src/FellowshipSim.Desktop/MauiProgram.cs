using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;
using FellowshipSim.UI;
using FellowshipSim.UI.Services;
using Microsoft.Extensions.Configuration;

namespace FellowshipSim.Desktop;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddMauiBlazorWebView();
#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
#endif
        builder.Configuration.AddUserSecrets(typeof(MauiProgram).Assembly);
        builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, DataFolderNames.SettingsFile), optional: true);
        builder.Configuration.AddEnvironmentVariables();

        var dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), DataFolderNames.ProductFolder);
        builder.Services.AddSimFellUI(dataDirectory).AddSimFellDesktopShell();
        builder.Services.AddSingleton<IDataFolder>(new DesktopDataFolder(dataDirectory));
        builder.Services.AddSingleton<ISignInLauncher>(new LoopbackSignInLauncher(url => Launcher.Default.OpenAsync(new Uri(url))));
        builder.Services.AddSingleton<ISimEngine, LocalSimEngine>();
        builder.Services.AddSingleton(CandidateLimits.Desktop);
        builder.Services.AddSingleton<ReviewPages>();
        builder.Services.AddSingleton<IReviewPages>(s => s.GetRequiredService<ReviewPages>());
        builder.Services.AddSingleton<MainPage>();

        return builder.Build();
    }
}
