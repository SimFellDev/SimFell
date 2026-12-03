using FellowshipSim.Engine.Jobs;
using FellowshipSim.UI.Services;

namespace FellowshipSim.UI.Shell;

public sealed class DesktopTabs : IAppViews
{
    private readonly List<DesktopTab> _tabs = AppPage.All
        .Select(p => new DesktopTab(p.Component.FullName!, DesktopTabKind.Page, p.Title, Page: p))
        .ToList();

    private readonly HashSet<string> _shown = [];

    public DesktopTabs()
    {
        Selected = _tabs[0];
        _shown.Add(Selected.Key);
    }

    public event Action? Changed;

    public IReadOnlyList<DesktopTab> Tabs => _tabs;

    public DesktopTab Selected { get; private set; }

    public bool IsShown(DesktopTab tab) => _shown.Contains(tab.Key);

    public void Select(DesktopTab tab)
    {
        Selected = tab;
        _shown.Add(tab.Key);
        Changed?.Invoke();
    }

    public void Close(DesktopTab tab)
    {
        int index = _tabs.IndexOf(tab);
        if (!tab.Closable || index < 0) return;
        _tabs.RemoveAt(index);
        _shown.Remove(tab.Key);
        if (Selected == tab)
        {
            Selected = _tabs[Math.Min(index, _tabs.Count - 1)];
            _shown.Add(Selected.Key);
        }
        Changed?.Invoke();
    }

    public void ShowPage(AppPage page) => Select(_tabs.First(t => t.Page == page));

    public void ShowDebugger()
    {
        if (Selected.Kind != DesktopTabKind.Debugger) _debuggerOpener = Selected;
        Open(new DesktopTab(DebuggerKey, DesktopTabKind.Debugger, AppPage.AplDebugger.Title));
    }

    public void ShowDebuggerOpener() => Open(_debuggerOpener ?? _tabs[0]);

    private const string DebuggerKey = "debugger";

    private DesktopTab? _debuggerOpener;

    public void ShowJob(SimJob job) => Open(new DesktopTab(JobKey(job.Id), DesktopTabKind.Job, job.Title, Job: job));

    public void ShowSavedSim(SavedSim sim) => Open(new DesktopTab(JobKey(sim.Id), DesktopTabKind.Job, sim.Title, SavedSim: sim));

    public void ShowReview(string htmlFile, string title) =>
        Open(new DesktopTab($"review:{htmlFile}", DesktopTabKind.Review, title, ReviewFile: htmlFile));

    public void CloseResults()
    {
        _tabs.RemoveAll(t => t.Closable);
        _shown.RemoveWhere(key => _tabs.All(t => t.Key != key));
        if (!_tabs.Contains(Selected)) Selected = _tabs[0];
        Changed?.Invoke();
    }

    private static string JobKey(string id) => $"job:{id}";

    private void Open(DesktopTab tab)
    {
        var open = _tabs.FirstOrDefault(t => t.Key == tab.Key);
        if (open == null)
        {
            open = tab;
            _tabs.Add(tab);
        }
        Select(open);
    }
}
