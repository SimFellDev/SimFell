using System.Globalization;
using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;

namespace FellowshipSim.Cli;

public static class TextSummary
{
    public const string Empty = "-";

    private const int ColumnCount = 7;
    private const int FirstNumberColumn = 2;

    private readonly record struct SummaryRow(string Label, string Value);

    private readonly record struct TakenTotal(string Name, double Amount);

    private readonly record struct MitigationPart(string Label, double Amount);

    public static string Format(SimResult result)
    {
        var culture = CultureInfo.InvariantCulture;
        var rows = new List<SummaryRow>
        {
            new("Mean DPS", result.MeanDps.ToString("N1", culture)),
            new("Min DPS", result.MinDps.ToString("N1", culture)),
            new("Max DPS", result.MaxDps.ToString("N1", culture)),
            new("Std dev", result.StandardDeviation.ToString("N1", culture)),
            new("Iterations", result.Iterations.ToString("N0", culture)),
            new("Duration", result.DurationSeconds.ToString("0.###", culture) + " s"),
        };
        if (result.Dtps is { } dtps)
        {
            rows.Add(new SummaryRow("DTPS", dtps.Dtps.ToString("N1", culture)));
            rows.Add(new SummaryRow("Normal", dtps.Normal.ToString("N1", culture)));
            rows.Add(new SummaryRow("Absorbed", dtps.Absorbed.ToString("N1", culture)));
            rows.Add(new SummaryRow("Blocked or Staggered", dtps.Staggered.ToString("N1", culture)));
            rows.Add(new SummaryRow("Mitigated", dtps.MitigatedShare is { } mitigated ? Percent(mitigated, culture) : Empty));
            rows.Add(new SummaryRow("Active", Percent(dtps.ActiveShare, culture)));
        }
        if (result.MeanUnmitigatedDtps is { } unmitigated) rows.Add(new SummaryRow("Unmitigated DTPS", unmitigated.ToString("N1", culture)));
        if (result.MeanHps is { } hps) rows.Add(new SummaryRow("HPS", hps.ToString("N1", culture)));
        if (result.MeanRawHps is { } rawHps) rows.Add(new SummaryRow("Raw HPS", rawHps.ToString("N1", culture)));
        if (result.OverhealShare is { } overheal) rows.Add(new SummaryRow("Overheal of raw HPS", Percent(overheal, culture)));
        if (result.HealingByTarget is { } byTarget)
        {
            rows.Add(new SummaryRow("HPS on self", (byTarget.SelfHealing + byTarget.SelfAbsorbed).ToString("N1", culture)));
            rows.Add(new SummaryRow("Overheal on self", byTarget.SelfOverheal.ToString("N1", culture)));
            rows.Add(new SummaryRow("HPS on others", (byTarget.OtherHealing + byTarget.OtherAbsorbed).ToString("N1", culture)));
            rows.Add(new SummaryRow("Overheal on others", byTarget.OtherOverheal.ToString("N1", culture)));
            rows.Add(new SummaryRow("Absorbs consumed", (byTarget.SelfAbsorbed + byTarget.OtherAbsorbed).ToString("N1", culture)));
            rows.Add(new SummaryRow("Absorbs applied (pool)", byTarget.AbsorbApplied.ToString("N1", culture)));
            if (byTarget.UndamagedHealing + byTarget.UndamagedOverheal + byTarget.UndamagedAbsorbApplied > 0)
                rows.Add(new SummaryRow("Heals on undamaged allies", (byTarget.UndamagedHealing + byTarget.UndamagedOverheal).ToString("N1", culture)));
        }
        if (result.Deaths is { } deaths)
        {
            rows.Add(new SummaryRow("Deaths a fight", deaths.Deaths.ToString("N2", culture)));
            rows.Add(new SummaryRow("Fights with a death", (deaths.FightsWithDeath * Percentage.PerFraction).ToString("N1", culture) + "%"));
            if (deaths.FirstDeathTime is { } first) rows.Add(new SummaryRow("First death", first.ToString("N1", culture) + " s"));
            if (result.HealingDeficit != null)
            {
                foreach (var death in deaths.ByAbility)
                    rows.Add(new SummaryRow($"  by {death.Name}", death.Deaths.ToString("N2", culture)));
            }
        }
        if (result.MeanPartyDtps is { } partyDtps) rows.Add(new SummaryRow("Party DTPS", partyDtps.ToString("N1", culture)));
        if (result.MeanExternalHealingRequired is { } external)
        {
            if (result.Dtps is { } required)
            {
                rows.Add(new SummaryRow("EHRPS", required.Ehrps.ToString("N1", culture)));
                rows.Add(new SummaryRow("EHRPS mitigated", required.EhrpsMitigatedShare is { } share ? Percent(share, culture) : Empty));
            }
            rows.Add(new SummaryRow("Death-prevention healing", external.ToString("N1", culture)));
        }
        if (result.HealingDeficit is { } deficit)
        {
            foreach (var member in result.PartyDeaths?.Members ?? [])
            {
                rows.Add(new SummaryRow($"Deaths of {member.Name} a fight", member.Deaths.ToString("N2", culture)));
                foreach (var death in member.ByAbility ?? [])
                    rows.Add(new SummaryRow($"  by {death.Name}", death.Deaths.ToString("N2", culture)));
            }
            rows.Add(new SummaryRow("Healing deficit", deficit.PerSecond.ToString("N1", culture)));
            rows.Add(new SummaryRow("  hero", deficit.HeroPerSecond.ToString("N1", culture)));
            foreach (var member in deficit.Members)
                rows.Add(new SummaryRow($"  {member.Name}", member.PerSecond.ToString("N1", culture)));
        }
        if (result.Tank is { } tank)
        {
            if (tank.SelfSustainShare is { } sustain) rows.Add(new SummaryRow("Self-sustain share", Percent(sustain, culture)));
            rows.Add(new SummaryRow("Effective self-healing", tank.SelfHealing.ToString("N1", culture)));
            rows.Add(new SummaryRow("Lethal tank busters a fight", tank.LethalTankBusters.ToString("N2", culture)));
            foreach (var lethal in tank.LethalTankBustersByAbility ?? [])
                rows.Add(new SummaryRow($"  {lethal.Name}", lethal.Deaths.ToString("N2", culture)));
            foreach (var death in result.Deaths?.ByAbility ?? [])
                rows.Add(new SummaryRow($"Deaths by {death.Name} a fight", death.Deaths.ToString("N2", culture)));
            foreach (var missed in tank.MissedDefensives ?? [])
                rows.Add(new SummaryRow($"Deaths with {missed.Name} ready", missed.Deaths.ToString("N2", culture)));
            var mitigation = tank.Mitigation;
            foreach (var (label, amount) in MitigationRows(mitigation))
                rows.Add(new SummaryRow(label, mitigation.Unmitigated > 0 ? Percent(amount / mitigation.Unmitigated, culture) : Empty));
        }
        var abilities = result.AbilityDps.OrderByDescending(a => a.Value)
            .Select(a => new SummaryRow(a.Key, a.Value.ToString("N1", culture)))
            .ToList();
        var seconds = Math.Max(1.0, result.DurationSeconds);
        var taken = (result.DamageTaken ?? [])
            .GroupBy(t => t.Id == DamagePattern.AbilityId ? $"{DamagePattern.AbilityId}/{t.Name}" : $"{t.Id}/{t.Name}/{t.Creature}")
            .Select(g => new TakenTotal(g.First().Name, g.Sum(t => t.Amount)))
            .OrderByDescending(t => t.Amount)
            .Select(t => new SummaryRow(t.Name, (t.Amount / seconds).ToString("N1", culture)))
            .ToList();
        var all = rows.Concat(abilities).Concat(taken).ToList();
        var labelWidth = all.Max(r => r.Label.Length);
        var valueWidth = all.Max(r => r.Value.Length);

        var builder = new StringBuilder();
        foreach (var (label, value) in rows) builder.AppendLine($"{label.PadRight(labelWidth)}  {value.PadLeft(valueWidth)}");
        if (abilities.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("DPS by ability");
            foreach (var (label, value) in abilities) builder.AppendLine($"{label.PadRight(labelWidth)}  {value.PadLeft(valueWidth)}");
        }
        if (taken.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("DTPS by enemy ability");
            foreach (var (label, value) in taken) builder.AppendLine($"{label.PadRight(labelWidth)}  {value.PadLeft(valueWidth)}");
        }
        if (result.Seeds is { } seeds) builder.AppendLine().AppendLine(SeedLine(seeds.Run));
        return builder.ToString();
    }

    public static string SeedLine(RunSeed seed) => $"Seed: {seed}";

    private static string Percent(double share, CultureInfo culture) => (share * Percentage.PerFraction).ToString("N1", culture) + "%";

    private static MitigationPart[] MitigationRows(MitigationReport mitigation) =>
    [
        new("Mitigation: avoided hits", mitigation.Avoided),
        new("Mitigation: armor", mitigation.Armor),
        new("Mitigation: avoidance", mitigation.Avoidance),
        new("Mitigation: block", mitigation.Blocked),
        new("Mitigation: damage reduction", mitigation.DamageReduction),
        new("Mitigation: enemy debuffs", mitigation.Debuffed),
        new("Mitigation: absorbs", mitigation.Absorbed),
    ];

    public static string Format(SimProfileReport report)
    {
        var culture = CultureInfo.InvariantCulture;
        var cells = new List<string[]> { new[] { "Hero", "Role", "DPS", "HPS", "DTPS", "Mitigated", "EHRPS" } };
        cells.AddRange(report.Rows.OrderByDescending(r => r.Dps).Select(r => new[]
        {
            report.LabelOf(r), r.Role.ToString(), r.Dps.ToString("N0", culture), r.Hps?.ToString("N0", culture) ?? Empty, r.Dtps?.ToString("N0", culture) ?? Empty,
            r.MitigatedShare is { } mitigated ? Percent(mitigated, culture) : Empty, r.Ehrps?.ToString("N0", culture) ?? Empty,
        }));
        int[] widths = [.. Enumerable.Range(0, ColumnCount).Select(c => cells.Max(row => row[c].Length))];
        var text = new StringBuilder();
        foreach (var row in cells)
        {
            text.Append(row[0].PadRight(widths[0])).Append("  ").Append(row[1].PadRight(widths[1]));
            for (var c = FirstNumberColumn; c < ColumnCount; c++) text.Append("  ").Append(row[c].PadLeft(widths[c]));
            text.AppendLine();
        }
        if (SimProfileReportHead.Of(report).Seed is { } seed) text.AppendLine().AppendLine(SeedLine(seed));
        return text.ToString();
    }
}
