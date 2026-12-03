using System.Reflection;
using Microsoft.AspNetCore.Components;

namespace FellowshipSim.UI.Shell;

public sealed record AppPage(string Title, Type Component)
{
    public static readonly AppPage Sim = new("Sim", typeof(Pages.Sim));
    public static readonly AppPage LogReplay = new("Log Replay", typeof(Pages.LogReplay));
    public static readonly AppPage AplEditor = new("APL Editor", typeof(Pages.ActionLists));
    public static readonly AppPage Setup = new("Settings", typeof(Pages.Setup));

    public static readonly AppPage AplDebugger = new("APL Debugger", typeof(Debugger.AplDebuggerPage));

    public static IReadOnlyList<AppPage> All { get; } = [Sim, LogReplay, AplEditor];

    public static IReadOnlyList<AppPage> Sections { get; } = [Sim, LogReplay, AplEditor];

    public string Route { get; } = Component.GetCustomAttribute<RouteAttribute>()!.Template.TrimStart('/');
}
