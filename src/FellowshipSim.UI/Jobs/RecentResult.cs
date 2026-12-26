using FellowshipSim.UI.Services;

namespace FellowshipSim.UI.Jobs;

public sealed record RecentResult(string Key, string Kind, string Title, string Value, DateTime CreatedAt, SavedSimSummary Sim, string? Values = null)
{
    public static RecentResult Of(SavedSimSummary sim) =>
        new($"sim:{sim.Id}", SavedSim.TitleOf(sim.Ranking), sim.Title, $"{sim.MeanDps:N0} DPS", sim.CreatedAt, sim, sim.Values);
}
