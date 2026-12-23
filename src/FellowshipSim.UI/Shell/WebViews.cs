using FellowshipSim.Engine.Jobs;
using FellowshipSim.UI.Services;
using Microsoft.AspNetCore.Components;

namespace FellowshipSim.UI.Shell;

public sealed class WebViews(NavigationManager navigation) : IAppViews
{
    public void ShowPage(AppPage page) => navigation.NavigateTo(page.Route);

    private string? _debuggerOpener;

    public void ShowDebugger()
    {
        _debuggerOpener = navigation.Uri;
        navigation.NavigateTo(AppPage.AplDebugger.Route);
    }

    public void ShowDebuggerOpener() => navigation.NavigateTo(_debuggerOpener ?? AppPage.All[0].Route);

    public void ShowJob(SimJob job) => navigation.NavigateTo(job.Kind == SimJobKind.Sim ? Pages.SimReport.Href(job.Id) : Pages.Job.Href(job.Id));

    public void ShowSavedSim(SavedSim sim) => navigation.NavigateTo(Pages.SimReport.Href(sim.Id));

    public void ShowReview(string htmlFile, string title) => navigation.NavigateTo(Pages.LogReplay.Href(htmlFile));
}
