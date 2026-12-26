using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.UI;
using FellowshipSim.UI.Services;
using FellowshipSim.Web;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Routes>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddSingleton<BrowserDataFolder>();
builder.Services.AddSingleton<SimWorkerPool>();
builder.Services.AddSingleton<ISimEngine, WorkerSimEngine>();
builder.Services.AddSingleton(CandidateLimits.Browser);
builder.Services.AddSingleton<IReviewPages, BrowserReviewPages>();
builder.Services.AddSingleton<IFightReviewer, WorkerFightReviewer>();
builder.Services.AddSingleton<IFightImporter, WorkerFightImporter>();
builder.Services.AddSingleton<ISignInLauncher, BrowserSignInLauncher>();
builder.Services.AddSingleton(Visitor.DataFolderOwner);
builder.Services.AddSingleton(BuildMetadata.SavedReports);
builder.Services.AddSimFellUI(BrowserDataFolder.Root).AddSimFellWebShell();

var host = builder.Build();
var pool = host.Services.GetRequiredService<SimWorkerPool>();
SimThreads.Available = await pool.SizeAsync();
int cores;
try
{
    cores = await pool.CoresAsync();
}
catch (JSException)
{
    cores = SimThreads.Available + 1;
}
SimThreads.Default = Math.Min(SimThreads.Available, SimThreads.HalfOf(cores));
var data = host.Services.GetRequiredService<BrowserDataFolder>();
await data.RestoreAsync();
data.KeepSaving();
WorkerMeasures.PageEngine = host.Services.GetRequiredService<ISimEngine>();
await host.RunAsync();
