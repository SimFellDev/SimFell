using System.Globalization;
using FellowshipSim.Engine.Ranking;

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
    double? DeathsAFight = null,
    double? Dtps = null,
    double? Ehrps = null,
    RankingKind? Ranking = null,
    double? PartyDeathsAFight = null,
    double? HealingDeficit = null,
    bool HasOverrides = false)
{
    public static SavedSimSummary Of(SavedSim sim) => new(sim.Id, sim.Title, sim.Hero,
        sim.Ranking is { Measure: RankMeasure.Dps } ranking ? ranking.Result.Base.Mean : sim.Result.MeanDps, sim.CreatedAt, sim.Favorite,
        sim.Result.MeanExternalHealingRequired, sim.Result.MeanDtps, sim.Result.MeanHps, sim.Result.Deaths?.Deaths, sim.Result.Dtps?.Dtps,
        sim.Result.MeanExternalHealingRequired != null ? sim.Result.Dtps?.Ehrps : null, sim.Ranking?.Kind,
        sim.Result.PartyDeathsAFight, sim.Result.HealingDeficit?.PerSecond,
        (sim.Runs?.Select(r => r.Result) ?? [sim.Result]).Any(r => r.Overrides is { Count: > 0 }));

    [System.Text.Json.Serialization.JsonIgnore]
    public string? Values
    {
        get
        {
            var parts = new List<string>();
            if (Ehrps is { } required) parts.Add($"{FormatNumber(required)} EHRPS");
            else if (MeanExternalHealingRequired is { } external) parts.Add($"{FormatNumber(external)} death-prevention healing");
            if (Dtps is { } dtps) parts.Add($"{FormatNumber(dtps)} DTPS");
            else if (MeanDtps is { } normal) parts.Add($"{FormatNumber(normal)} normal DTPS");
            if (MeanHps is { } hps) parts.Add($"{FormatNumber(hps)} HPS");
            if (DeathsAFight is { } deaths) parts.Add($"{deaths.ToString("0.##", CultureInfo.CurrentCulture)} deaths a fight");
            if (PartyDeathsAFight is { } partyDeaths) parts.Add($"{partyDeaths.ToString("0.##", CultureInfo.CurrentCulture)} party deaths a fight");
            if (HealingDeficit is { } deficit) parts.Add($"{FormatNumber(deficit)} healing deficit");
            return parts.Count > 0 ? string.Join(" · ", parts) : null;
        }
    }

    private static string FormatNumber(double value) => value.ToString("N0", CultureInfo.CurrentCulture);
}
