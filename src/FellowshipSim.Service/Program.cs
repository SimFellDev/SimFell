using System.Diagnostics;
using FellowshipSim.Service;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

const int AppVersionFieldCount = 3;

var app = ServiceApp.Build(args);
if (!ServiceApp.IsLocal(app.Configuration))
{
    app.Run();
    return;
}

await app.StartAsync();
var url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
Console.WriteLine($"SimFell {(ServiceApp.AppVersion is { } version ? $"{version.ToString(AppVersionFieldCount)} " : "")}is running at {url}");
Console.WriteLine("Close this window to stop it.");
if (!app.Configuration.GetValue<bool>("NoBrowser"))
{
    try
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
    catch (Exception exception)
    {
        Console.WriteLine($"Open {url} in your browser ({exception.Message}).");
    }
}
await app.WaitForShutdownAsync();
