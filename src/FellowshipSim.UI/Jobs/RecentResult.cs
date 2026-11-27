using FellowshipSim.UI.Services;

namespace FellowshipSim.UI.Jobs;

/// <summary>A saved sim in the Sim results sidebar's recent list. <see cref="Values"/> are its values after DPS, null when it has none.</summary>
public sealed record RecentResult(string Key, string Kind, string Title, string Value, DateTime CreatedAt, SavedSimSummary Sim, string? Values = null)
{
    public static RecentResult Of(SavedSimSummary sim) =>
        new($"sim:{sim.Id}", "Sim", sim.Title, $"{sim.MeanDps:N0} DPS", sim.CreatedAt, sim, sim.Values);
}
