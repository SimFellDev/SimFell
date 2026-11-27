using System.Globalization;

namespace FellowshipSim.UI.Services;

/// <summary>
/// What a list of saved sims shows of one: kept beside it (<see cref="SimResultLibrary"/>), so the list never reads a sim's
/// result. Its <see cref="Title"/> and <see cref="Favorite"/> are the sim's own: renaming or favoriting writes this alone.
/// <see cref="MeanExternalHealingRequired"/>, <see cref="MeanDtps"/>, <see cref="MeanHps"/> and <see cref="DeathsAFight"/> are
/// the result's own values, each null in a result with none of them (a DPS hero's sim, or a sim saved before they were recorded).
/// </summary>
public sealed record SavedSimSummary(
    string Id,
    string Title,
    string Hero,
    double MeanDps,
    DateTime CreatedAt,
    bool Favorite = false,
    double? MeanExternalHealingRequired = null,
    double? MeanDtps = null,
    double? MeanHps = null,
    double? DeathsAFight = null)
{
    public static SavedSimSummary Of(SavedSim sim) => new(sim.Id, sim.Title, sim.Hero, sim.Result.MeanDps, sim.CreatedAt, sim.Favorite,
        sim.Result.MeanExternalHealingRequired, sim.Result.MeanDtps, sim.Result.MeanHps, sim.Result.Deaths?.Deaths);

    /// <summary>
    /// The values after DPS in a list line, in the result page's order: external healing required, DTPS, HPS and deaths a
    /// fight, each as its tile names it; null when the sim has none.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Values
    {
        get
        {
            var parts = new List<string>();
            if (MeanExternalHealingRequired is { } external) parts.Add($"{N(external)} external healing required");
            if (MeanDtps is { } dtps) parts.Add($"{N(dtps)} DTPS");
            if (MeanHps is { } hps) parts.Add($"{N(hps)} HPS");
            if (DeathsAFight is { } deaths) parts.Add($"{deaths.ToString("0.##", CultureInfo.CurrentCulture)} deaths a fight");
            return parts.Count > 0 ? string.Join(" · ", parts) : null;
        }
    }

    private static string N(double value) => value.ToString("N0", CultureInfo.CurrentCulture);
}
