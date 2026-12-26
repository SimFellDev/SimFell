using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.UI.Pages;
using FellowshipSim.UI.Services;
using FellowshipSim.UI.Shared;

namespace FellowshipSim.UI.Debugger;

public enum AplDebuggerSource { None, SimFight, ActionList }

public sealed class AplDebuggerState
{
    public AplDebuggerSource Source { get; private set; }

    public event Action? Opened;

    public string SimTitle { get; private set; } = "";

    public SimcProfile? SimProfile { get; private set; }

    public SimSettings? SimSettings { get; private set; }

    public SimResult? SimResult { get; private set; }

    public string Hero { get; private set; } = "";

    public string ListName { get; private set; } = "";

    public string ListText { get; private set; } = "";

    public SimPageState Fight { get; } = new();

    public string BuildValue { get; set; } = "";

    public CharacterBuild? SavedBuild { get; set; }

    public IReadOnlyList<ProfileEntry> Builds { get; set; } = [];

    public int Seed { get; set; } = 1;

    public bool RunPending { get; set; }

    public MessageState Status { get; set; } = MessageState.None;

    public void OpenSimFight(string title, string profile, SimSettings settings, SimResult result)
    {
        Source = AplDebuggerSource.SimFight;
        SimTitle = title;
        var sim = FellowshipSim.Engine.SimProfile.Parse(profile);
        SimProfile = sim.Profile;
        SimSettings = settings with { Iterations = 1, FirstSeed = settings.FirstSeed + result.TypicalFight!.Value, Overrides = sim.Settings.Overrides };
        SimResult = result;
        Open(runs: true);
    }

    public void OpenActionList(string hero, string name, string text)
    {
        if (!hero.Equals(Hero, StringComparison.OrdinalIgnoreCase))
        {
            BuildValue = "";
            SavedBuild = null;
        }
        Source = AplDebuggerSource.ActionList;
        Hero = hero;
        ListName = name;
        ListText = text;
        Open(runs: false);
    }

    private void Open(bool runs)
    {
        Trace = null;
        Status = MessageState.None;
        RunPending = runs;
        Opened?.Invoke();
    }

    public AplFightTrace? Trace { get; private set; }

    public string TraceBuild { get; private set; } = "";

    public int Index { get; private set; }

    private readonly HashSet<int> _toggled = [];

    public AplDecision? Decision => Trace is { Decisions.Count: > 0 } trace ? trace.Decisions[Index] : null;

    public void Show(AplFightTrace trace, string build)
    {
        Trace = trace;
        TraceBuild = build;
        Index = 0;
        _toggled.Clear();
    }

    public void Go(int index)
    {
        if (Trace == null) return;
        Index = Math.Clamp(index, 0, Trace.Decisions.Count - 1);
    }

    public void GoToTime(double seconds)
    {
        if (Trace == null) return;
        var index = 0;
        for (var i = 0; i < Trace.Decisions.Count && Trace.Decisions[i].Time <= seconds; i++) index = i;
        Go(index);
    }

    public int? NextCast(int direction)
    {
        if (Trace == null) return null;
        for (var i = Index + direction; i >= 0 && i < Trace.Decisions.Count; i += direction)
        {
            if (Trace.Decisions[i].Cast != null) return i;
        }
        return null;
    }

    public bool IsOpen(int line) => _toggled.Contains(line) != (line == Decision?.CastLine);

    public void Toggle(int line)
    {
        if (!_toggled.Remove(line)) _toggled.Add(line);
    }
}
