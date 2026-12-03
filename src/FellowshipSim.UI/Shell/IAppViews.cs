using FellowshipSim.Engine.Jobs;
using FellowshipSim.UI.Services;

namespace FellowshipSim.UI.Shell;

public interface IAppViews
{
    void ShowPage(AppPage page);

    void ShowDebugger();

    void ShowDebuggerOpener();

    void ShowJob(SimJob job);

    void ShowSavedSim(SavedSim sim);

    void ShowReview(string htmlFile, string title);
}
