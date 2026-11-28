using System.Globalization;
using System.Text;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;

namespace FellowshipSim.Cli;

/// <summary>
/// A sim result as text: mean, lowest and highest fight DPS, standard deviation, fights, then the damage taken, healing
/// and deaths lines of a result with them, a tank's external healing required, its share of max health and its interval,
/// then each ability's DPS and each enemy ability's damage taken, a damage pattern kind's in one row of its name.
/// </summary>
public static class TextSummary
{
    public static string Format(SimResult result)
    {
        var culture = CultureInfo.InvariantCulture;
        var rows = new List<(string Label, string Value)>
        {
            ("Mean DPS", result.MeanDps.ToString("N1", culture)),
            ("Min DPS", result.MinDps.ToString("N1", culture)),
            ("Max DPS", result.MaxDps.ToString("N1", culture)),
            ("Std dev", result.StandardDeviation.ToString("N1", culture)),
            ("Iterations", result.Iterations.ToString("N0", culture)),
            ("Duration", result.DurationSeconds.ToString("0.###", culture) + " s"),
        };
        if (result.MeanDtps is { } dtps) rows.Add(("DTPS", dtps.ToString("N1", culture)));
        if (result.MeanUnmitigatedDtps is { } unmitigated) rows.Add(("Unmitigated DTPS", unmitigated.ToString("N1", culture)));
        if (result.MeanHps is { } hps) rows.Add(("HPS", hps.ToString("N1", culture)));
        if (result.MeanRawHps is { } rawHps) rows.Add(("Raw HPS", rawHps.ToString("N1", culture)));
        if (result.OverhealShare is { } overheal) rows.Add(("Overheal", (overheal * 100).ToString("N1", culture) + "%"));
        if (result.Deaths is { } deaths)
        {
            rows.Add(("Deaths a fight", deaths.Deaths.ToString("N2", culture)));
            rows.Add(("Fights with a death", (deaths.FightsWithDeath * 100).ToString("N1", culture) + "%"));
            if (deaths.FirstDeathTime is { } first) rows.Add(("First death", first.ToString("N1", culture) + " s"));
        }
        if (result.MeanPartyDtps is { } partyDtps) rows.Add(("Party DTPS", partyDtps.ToString("N1", culture)));
        if (result.MeanExternalHealingRequired is { } external)
        {
            rows.Add(("External healing required", external.ToString("N1", culture)));
            if (result.MeanExternalHealingRequiredShare is { } share) rows.Add(("External healing of max health", (share * 100).ToString("N2", culture) + "% a second"));
            if (result.ExternalHealingInterval is { } interval) rows.Add(("External healing interval", interval.ToString("0.###", culture) + " s"));
        }
        var abilities = result.AbilityDps.OrderByDescending(a => a.Value)
            .Select(a => (Label: a.Key, Value: a.Value.ToString("N1", culture)))
            .ToList();
        double seconds = Math.Max(1.0, result.DurationSeconds);
        // A damage pattern kind's rows of several enemies are one row of its name: the text has no creature column.
        var taken = (result.DamageTaken ?? [])
            .GroupBy(t => t.Id == DamagePattern.AbilityId ? $"{DamagePattern.AbilityId}/{t.Name}" : $"{t.Id}/{t.Name}/{t.Creature}")
            .Select(g => (Name: g.First().Name, Amount: g.Sum(t => t.Amount)))
            .OrderByDescending(t => t.Amount)
            .Select(t => (Label: t.Name, Value: (t.Amount / seconds).ToString("N1", culture)))
            .ToList();
        var all = rows.Concat(abilities).Concat(taken).ToList();
        int labelWidth = all.Max(r => r.Label.Length);
        int valueWidth = all.Max(r => r.Value.Length);

        var s = new StringBuilder();
        foreach (var (label, value) in rows) s.AppendLine($"{label.PadRight(labelWidth)}  {value.PadLeft(valueWidth)}");
        if (abilities.Count > 0)
        {
            s.AppendLine();
            s.AppendLine("DPS by ability");
            foreach (var (label, value) in abilities) s.AppendLine($"{label.PadRight(labelWidth)}  {value.PadLeft(valueWidth)}");
        }
        if (taken.Count > 0)
        {
            s.AppendLine();
            s.AppendLine("DTPS by enemy ability");
            foreach (var (label, value) in taken) s.AppendLine($"{label.PadRight(labelWidth)}  {value.PadLeft(valueWidth)}");
        }
        return s.ToString();
    }
}
