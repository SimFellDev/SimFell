using FellowshipSim.Engine.Jobs;
using FellowshipSim.UI.Services;

namespace FellowshipSim.UI.Shell;

public sealed record DesktopTab(string Key, DesktopTabKind Kind, string Title, AppPage? Page = null, SimJob? Job = null,
    SavedSim? SavedSim = null, string? ReviewFile = null)
{
    public bool Closable => Kind != DesktopTabKind.Page;
}
