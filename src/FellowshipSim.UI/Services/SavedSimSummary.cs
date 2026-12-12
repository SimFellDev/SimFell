using System.Globalization;

namespace FellowshipSim.UI.Services;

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

    [System.Text.Json.Serialization.JsonIgnore]
    public string? Values
    {
        get
        {
            var parts = new List<string>();
            if (MeanExternalHealingRequired is { } external) parts.Add($"{FormatNumber(external)} external healing required");
            if (MeanDtps is { } dtps) parts.Add($"{FormatNumber(dtps)} DTPS");
            if (MeanHps is { } hps) parts.Add($"{FormatNumber(hps)} HPS");
            if (DeathsAFight is { } deaths) parts.Add($"{deaths.ToString("0.##", CultureInfo.CurrentCulture)} deaths a fight");
            return parts.Count > 0 ? string.Join(" · ", parts) : null;
        }
    }

    private static string FormatNumber(double value) => value.ToString("N0", CultureInfo.CurrentCulture);
}
