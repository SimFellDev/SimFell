using System.Globalization;
using System.Text;
using System.Text.Json;
using FellowshipSim.Logs;

namespace FellowshipSim.Engine.Replay;

public static class ReplayFindingsDocument
{
    public const int Schema = 1;

    private const int RatioDigits = 4;
    private const int SecondsDigits = 3;
    private const int AmountDigits = 1;
    private const int ImpactDigits = 6;
    private const int ResourceDigits = 2;

    public static string ForFight(ReviewedFight fight)
    {
        var findings = ReplayFindings.From(fight.Result);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber(ReplayFindingsFields.Schema, Schema);
            writer.WriteString(ReplayFindingsFields.Hero, fight.Script.Player.Hero);
            writer.WriteString(ReplayFindingsFields.Patch, GamePatch.Current.Name);
            Thresholds(writer, fight.Result.Options);
            Totals(writer, fight.Result, findings);
            Unmodeled(writer, fight.Result);
            Fight(writer, fight);
            writer.WriteStartArray(ReplayFindingsFields.Findings);
            for (var i = 0; i < findings.Count; i++) WriteFinding(writer, findings[i], i + 1, fight.Result);
            writer.WriteEndArray();
            Health(writer, HealthMeasure.From(fight.Result));
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void Health(Utf8JsonWriter writer, HealthMeasure.Tables tables)
    {
        writer.WriteStartObject(ReplayFindingsFields.Health);
        writer.WriteStartArray(ReplayFindingsFields.DamageTaken);
        foreach (var row in tables.TakenOffTarget())
        {
            writer.WriteStartObject();
            writer.WriteNumber(ReplayFindingsFields.Id, row.Id);
            writer.WriteString(ReplayFindingsFields.Name, row.Name);
            writer.WriteNumber(ReplayFindingsFields.Hits, row.Hits);
            writer.WriteNumber(ReplayFindingsFields.Compared, row.Compared);
            writer.WriteNumber(ReplayFindingsFields.LogMitigated, Math.Round(row.LogMitigated, AmountDigits));
            writer.WriteNumber(ReplayFindingsFields.EngineMitigated, Math.Round(row.EngineMitigated, AmountDigits));
            writer.WriteNumber(ReplayFindingsFields.LogAbsorbed, Math.Round(row.LogAbsorbed, AmountDigits));
            writer.WriteNumber(ReplayFindingsFields.EngineAbsorbed, Math.Round(row.EngineAbsorbed, AmountDigits));
            writer.WriteNumber(ReplayFindingsFields.LogAmount, Math.Round(row.LogAmount, AmountDigits));
            writer.WriteNumber(ReplayFindingsFields.EngineAmount, Math.Round(row.EngineAmount, AmountDigits));
            writer.WriteNumber(ReplayFindingsFields.Calibration, Math.Round(row.Calibration, RatioDigits));
            writer.WriteNumber(ReplayFindingsFields.WithinTwoPercent, row.WithinTwoPercent);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteStartArray(ReplayFindingsFields.Healing);
        foreach (var row in tables.HealingOffTarget())
        {
            writer.WriteStartObject();
            writer.WriteNumber(ReplayFindingsFields.Id, row.Id);
            writer.WriteString(ReplayFindingsFields.Name, row.Name);
            writer.WriteNumber(ReplayFindingsFields.LogHeals, row.LogHeals);
            writer.WriteNumber(ReplayFindingsFields.EngineHeals, row.EngineHeals);
            writer.WriteNumber(ReplayFindingsFields.Pairs, row.Paired);
            writer.WriteNumber(ReplayFindingsFields.LogRaw, Math.Round(row.LogRaw, AmountDigits));
            writer.WriteNumber(ReplayFindingsFields.EngineRaw, Math.Round(row.EngineRaw, AmountDigits));
            writer.WriteNumber(ReplayFindingsFields.Calibration, Math.Round(row.Calibration, RatioDigits));
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteStartArray(ReplayFindingsFields.Absorbs);
        foreach (var row in tables.AbsorbsOffTarget())
        {
            writer.WriteStartObject();
            writer.WriteNumber(ReplayFindingsFields.Id, row.Id);
            writer.WriteString(ReplayFindingsFields.Name, row.Name);
            writer.WriteNumber(ReplayFindingsFields.LogApplications, row.LogApplications);
            writer.WriteNumber(ReplayFindingsFields.EngineApplications, row.EngineApplications);
            writer.WriteNumber(ReplayFindingsFields.LogApplied, Math.Round(row.LogApplied, AmountDigits));
            writer.WriteNumber(ReplayFindingsFields.EngineApplied, Math.Round(row.EngineApplied, AmountDigits));
            writer.WriteNumber(ReplayFindingsFields.Calibration, Math.Round(row.Calibration, RatioDigits));
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteNumber(ReplayFindingsFields.Corrections, tables.Health.Corrections);
        writer.WriteNumber(ReplayFindingsFields.HitsTaken, tables.Health.HitsTaken);
        writer.WriteNumber(ReplayFindingsFields.CorrectionShare, Math.Round(tables.Health.CorrectionShare, RatioDigits));
        writer.WriteBoolean(ReplayFindingsFields.HealthOnTarget, tables.HealthOnTarget());
        writer.WriteEndObject();
    }

    private static void Thresholds(Utf8JsonWriter writer, ReplayOptions options)
    {
        writer.WriteStartObject(ReplayFindingsFields.Thresholds);
        writer.WriteNumber(ReplayFindingsFields.CalibrationTolerance, ReplayFindings.CalibrationTolerance);
        writer.WriteNumber(ReplayFindingsFields.TargetDamageShare, ReplayFindings.TargetDamageShare);
        writer.WriteNumber(ReplayFindingsFields.HitCountTolerance, ReplayFindings.HitCountTolerance);
        writer.WriteNumber(ReplayFindingsFields.DamageSpread, options.DamageSpread);
        writer.WriteNumber(ReplayFindingsFields.TickTimeToleranceSeconds, options.TickTimeToleranceSeconds);
        writer.WriteNumber(ReplayFindingsFields.AuraToleranceSeconds, options.AuraToleranceSeconds);
        writer.WriteNumber(ReplayFindingsFields.CastTimeToleranceSeconds, options.CastTimeToleranceSeconds);
        writer.WriteNumber(ReplayFindingsFields.GlobalCooldownToleranceSeconds, options.GlobalCooldownToleranceSeconds);
        writer.WriteEndObject();
    }

    private static void Totals(Utf8JsonWriter writer, ReplayResult result, IReadOnlyList<Finding> findings)
    {
        var (engine, log) = ReplayReportWriter.DamageTotals(result);
        writer.WriteStartObject(ReplayFindingsFields.Totals);
        Number(writer, ReplayFindingsFields.LogDamage, log, AmountDigits);
        Number(writer, ReplayFindingsFields.EngineDamage, engine, AmountDigits);
        writer.WriteNumber(ReplayFindingsFields.LogHits, result.LogHits);
        writer.WriteNumber(ReplayFindingsFields.MatchedLogHits, result.MatchedLogHits);
        writer.WriteNumber(ReplayFindingsFields.Steps, result.Steps.Count);
        writer.WriteNumber(ReplayFindingsFields.PassedSteps, result.PassedSteps);
        writer.WriteNumber(ReplayFindingsFields.ForcedCasts, result.ForcedCasts.Count);
        writer.WriteNumber(ReplayFindingsFields.Issues, ReplayFindings.IssuesOf(result).Count);
        writer.WriteNumber(ReplayFindingsFields.Findings, findings.Count);
        Number(writer, ReplayFindingsFields.Impact, findings.Where(f => f.Group != FindingGroup.WithinTargets).Sum(f => f.Impact ?? 0), RatioDigits);
        writer.WriteStartObject(ReplayFindingsFields.Groups);
        foreach (var group in findings.GroupBy(f => f.Group).OrderBy(g => g.Key)) writer.WriteNumber(group.Key.ToString(), group.Count());
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void Unmodeled(Utf8JsonWriter writer, ReplayResult result)
    {
        void Counts(string name, IEnumerable<KeyValuePair<string, int>> counts)
        {
            writer.WriteStartObject(name);
            foreach (var count in counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key)) writer.WriteNumber(count.Key, count.Value);
            writer.WriteEndObject();
        }

        writer.WriteStartObject(ReplayFindingsFields.Unmodeled);
        Counts(ReplayFindingsFields.Abilities, result.UnmodeledAbilities);
        writer.WriteStartArray(ReplayFindingsFields.Customizations);
        foreach (var customization in result.UnmodeledCustomizations.Distinct().Order()) writer.WriteStringValue(customization);
        writer.WriteEndArray();
        Counts(ReplayFindingsFields.ExternalAuras, result.UnmodeledExternalAuras);
        Counts(ReplayFindingsFields.UntrackedLogAuras, result.UntrackedLogAuras);
        writer.WriteEndObject();
    }

    private static void Fight(Utf8JsonWriter writer, ReviewedFight fight)
    {
        var id = fight.ReviewId;
        writer.WriteStartObject(ReplayFindingsFields.Fight);
        writer.WriteString(ReplayFindingsFields.Review, id);
        writer.WriteString(ReplayFindingsFields.ReportCode, fight.Script.ReportCode);
        writer.WriteNumber(ReplayFindingsFields.FightId, fight.Script.FightId);
        writer.WriteString(ReplayFindingsFields.FightName, fight.Script.FightName);
        if (fight.Script.FightDate is { } date) writer.WriteString(ReplayFindingsFields.FightDate, date);
        writer.WriteString(ReplayFindingsFields.Player, fight.Result.PlayerName);
        writer.WriteNumber(ReplayFindingsFields.PlayerId, fight.PlayerId);
        Number(writer, ReplayFindingsFields.DurationSeconds, fight.Result.DurationSeconds, SecondsDigits);
        writer.WriteStartObject(ReplayFindingsFields.Files);

        writer.WriteString(ReplayFindingsFields.Summary, $"{DataFolderNames.RepositoryDataFolder}/{DataFolderNames.ReviewsFolder}/{id}.summary.txt");
        writer.WriteString(ReplayFindingsFields.Hits, $"{DataFolderNames.RepositoryDataFolder}/{DataFolderNames.ReviewsFolder}/{id}.hits.csv");
        writer.WriteString(ReplayFindingsFields.Page, $"{DataFolderNames.RepositoryDataFolder}/{DataFolderNames.ReviewsFolder}/{id}.html");
        writer.WriteString(ReplayFindingsFields.Script, $"{DataFolderNames.RepositoryDataFolder}/{DataFolderNames.ScriptsFolder}/{id}.replay.json");
        writer.WriteString(ReplayFindingsFields.RawFight, $"{DataFolderNames.RepositoryDataFolder}/{DataFolderNames.FightsFolder}/{id}{DataFolderNames.RawFightSuffix}");
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteFinding(Utf8JsonWriter writer, Finding finding, int rank, ReplayResult result)
    {
        writer.WriteStartObject();
        writer.WriteNumber(ReplayFindingsFields.Rank, rank);
        writer.WriteString(ReplayFindingsFields.Key, finding.Entity.KeyText);
        writer.WriteString(ReplayFindingsFields.Group, finding.Group.ToString());
        writer.WriteString(ReplayFindingsFields.Kind, finding.Entity.Kind.ToString());
        writer.WriteNumber(ReplayFindingsFields.Id, finding.Entity.Id);
        writer.WriteString(ReplayFindingsFields.Name, finding.Name);
        Number(writer, ReplayFindingsFields.Impact, finding.Impact, ImpactDigits);
        writer.WriteNumber(ReplayFindingsFields.Issues, finding.Issues.Count);
        writer.WriteStartObject(ReplayFindingsFields.IssueKinds);
        foreach (var kind in finding.Issues.GroupBy(ReplayFindings.Kind).OrderByDescending(g => g.Count())) writer.WriteNumber(kind.Key, kind.Count());
        writer.WriteEndObject();
        if (finding.Damage is { } damage) Damage(writer, damage);
        if (finding.Drift is { } drift) Drift(writer, drift);
        if (finding.Proc is { } proc)
        {
            writer.WriteStartObject(ReplayFindingsFields.Proc);
            writer.WriteNumber(ReplayFindingsFields.Rolls, proc.Rolls);
            Number(writer, ReplayFindingsFields.ExpectedProcs, proc.ExpectedProcs, AmountDigits);
            writer.WriteNumber(ReplayFindingsFields.Procs, proc.Procs);
            writer.WriteEndObject();
        }
        if (finding.Group != FindingGroup.WithinTargets)
        {
            Splits(writer, finding.Splits);
            writer.WriteStartArray(ReplayFindingsFields.Examples);
            var kinds = new HashSet<string>();
            foreach (var example in finding.Examples) Example(writer, example, result, kinds.Add(ReplayFindings.Kind(example)));
            writer.WriteEndArray();
            writer.WriteStartArray(ReplayFindingsFields.SampleHits);
            foreach (var hit in finding.SampleHits) Hit(writer, hit);
            writer.WriteEndArray();
        }
        writer.WriteEndObject();
    }

    private static void Damage(Utf8JsonWriter writer, DamageMetrics metrics)
    {
        writer.WriteStartObject(ReplayFindingsFields.Damage);
        Number(writer, ReplayFindingsFields.LogDamage, metrics.LogDamage, AmountDigits);
        Number(writer, ReplayFindingsFields.Share, metrics.Share, RatioDigits);
        writer.WriteNumber(ReplayFindingsFields.LogHits, metrics.LogHits);
        writer.WriteNumber(ReplayFindingsFields.Matched, metrics.Matched);
        Ratios(writer, ReplayFindingsFields.Normal, metrics.Normal);
        Ratios(writer, ReplayFindingsFields.Crit, metrics.Crit);
        writer.WriteNumber(ReplayFindingsFields.OutOfRange, metrics.OutOfRange);
        writer.WriteNumber(ReplayFindingsFields.EngineOnly, metrics.EngineOnly);
        writer.WriteNumber(ReplayFindingsFields.EngineOnlyGroups, metrics.EngineOnlyGroups);
        writer.WriteNumber(ReplayFindingsFields.Missing, metrics.Missing);
        writer.WriteNumber(ReplayFindingsFields.MissingGroups, metrics.MissingGroups);
        Number(writer, ReplayFindingsFields.RatioDeviation, metrics.RatioDeviation, RatioDigits);
        Number(writer, ReplayFindingsFields.SpreadDeviation, metrics.SpreadDeviation, RatioDigits);
        writer.WriteNumber(ReplayFindingsFields.ReleaseFits, metrics.ReleaseFits);
        Ratios(writer, ReplayFindingsFields.Releases, metrics.Releases);
        Number(writer, ReplayFindingsFields.LagMedianSeconds, metrics.LagMedian, SecondsDigits);
        Number(writer, ReplayFindingsFields.Lag90Seconds, metrics.Lag90, SecondsDigits);
        if (metrics.Ticks is { } ticks)
        {
            writer.WriteStartObject(ReplayFindingsFields.TickOffsets);
            writer.WriteNumber(ReplayFindingsFields.Count, ticks.Count);
            Number(writer, ReplayFindingsFields.MedianSeconds, ticks.MedianSeconds, SecondsDigits);
            Number(writer, ReplayFindingsFields.LateShare, ticks.LateShare, RatioDigits);
            writer.WriteEndObject();
        }
        writer.WriteStartObject(ReplayFindingsFields.Gates);
        writer.WriteBoolean(ReplayFindingsFields.InScope, metrics.Gates.InScope);
        writer.WriteBoolean(ReplayFindingsFields.NormalOff, metrics.Gates.NormalOff);
        writer.WriteBoolean(ReplayFindingsFields.CritOff, metrics.Gates.CritOff);
        writer.WriteBoolean(ReplayFindingsFields.Scattered, metrics.Gates.Scattered);
        writer.WriteBoolean(ReplayFindingsFields.EngineOnlyOff, metrics.Gates.EngineOnlyOff);
        writer.WriteBoolean(ReplayFindingsFields.MissingOff, metrics.Gates.MissingOff);
        writer.WriteBoolean(ReplayFindingsFields.Mispaired, metrics.Gates.Mispaired);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void Ratios(Utf8JsonWriter writer, string name, RatioStats ratios)
    {
        writer.WriteStartObject(name);
        writer.WriteNumber(ReplayFindingsFields.Count, ratios.Count);
        Number(writer, ReplayFindingsFields.Mean, ratios.Mean, RatioDigits);
        Number(writer, ReplayFindingsFields.Deviation, ratios.Deviation, RatioDigits);
        writer.WriteEndObject();
    }

    private static void Drift(Utf8JsonWriter writer, DriftMetrics drift)
    {
        writer.WriteStartObject(ReplayFindingsFields.Drift);
        writer.WriteNumber(ReplayFindingsFields.Checks, drift.Checks);
        Number(writer, ReplayFindingsFields.Net, drift.Net, ResourceDigits);
        Number(writer, ReplayFindingsFields.Gross, drift.Gross, ResourceDigits);
        writer.WriteNumber(ReplayFindingsFields.Cancelling, drift.Cancelling);
        writer.WriteStartArray(ReplayFindingsFields.AfterAbilities);
        foreach (var ability in drift.Abilities)
        {
            writer.WriteStartObject();
            writer.WriteString(ReplayFindingsFields.Ability, ability.Ability);
            writer.WriteNumber(ReplayFindingsFields.Steps, ability.Steps);
            Number(writer, ReplayFindingsFields.Net, ability.Net, ResourceDigits);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void Splits(Utf8JsonWriter writer, IReadOnlyList<DamageSplit> splits)
    {
        writer.WriteStartArray(ReplayFindingsFields.Splits);
        foreach (var split in splits)
        {
            writer.WriteStartObject();
            writer.WriteString(ReplayFindingsFields.Condition, split.Condition);
            writer.WriteNumber(ReplayFindingsFields.HitsWith, split.HitsWith);
            Number(writer, ReplayFindingsFields.RatioWith, split.RatioWith, RatioDigits);
            writer.WriteNumber(ReplayFindingsFields.HitsWithout, split.HitsWithout);
            Number(writer, ReplayFindingsFields.RatioWithout, split.RatioWithout, RatioDigits);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void Example(Utf8JsonWriter writer, ReplayIssue issue, ReplayResult result, bool withState)
    {
        writer.WriteStartObject();
        Number(writer, ReplayFindingsFields.Time, issue.Time, SecondsDigits);
        writer.WriteNumber(ReplayFindingsFields.Step, issue.Step);
        if (issue.Step >= 1 && issue.Step <= result.Steps.Count) writer.WriteString(ReplayFindingsFields.Ability, result.Steps[issue.Step - 1].AbilityName);
        writer.WriteString(ReplayFindingsFields.IssueKind, ReplayFindings.Kind(issue));
        writer.WriteString(ReplayFindingsFields.Category, issue.Category.ToString());
        writer.WriteString(ReplayFindingsFields.Message, issue.Message);
        if (issue.Expected is { } expected)
        {
            Number(writer, ReplayFindingsFields.ExpectedLow, expected.Low, SecondsDigits);
            Number(writer, ReplayFindingsFields.ExpectedHigh, expected.High, SecondsDigits);
            writer.WriteString(ReplayFindingsFields.Unit, expected.Unit);
        }
        Number(writer, ReplayFindingsFields.Observed, issue.Observed, SecondsDigits);
        Number(writer, ReplayFindingsFields.Deviation, issue.Deviation, SecondsDigits);
        Number(writer, ReplayFindingsFields.RelativeDeviation, issue.RelativeDeviation, RatioDigits);
        if (withState && issue.State is { } state) State(writer, state);
        writer.WriteEndObject();
    }

    private static void Hit(Utf8JsonWriter writer, HitPair hit)
    {
        writer.WriteStartObject();
        Number(writer, ReplayFindingsFields.EngineTime, hit.EngineTime, SecondsDigits);
        Number(writer, ReplayFindingsFields.LogTime, hit.Log?.Time, SecondsDigits);
        if (hit.Target is { } target) writer.WriteString(ReplayFindingsFields.Target, $"{target.Id}.{target.Instance}");
        Number(writer, ReplayFindingsFields.EngineAmount, hit.EngineAmount, AmountDigits);
        Number(writer, ReplayFindingsFields.ExpectedLow, hit.ExpectedLow, AmountDigits);
        Number(writer, ReplayFindingsFields.ExpectedHigh, hit.ExpectedHigh, AmountDigits);
        Number(writer, ReplayFindingsFields.LogAmount, hit.Log?.UnblockedAmount, AmountDigits);
        Number(writer, ReplayFindingsFields.Ratio, hit.Ratio, RatioDigits);
        writer.WriteBoolean(ReplayFindingsFields.Crit, hit.Crit);
        Number(writer, ReplayFindingsFields.CritChance, hit.CritChance, RatioDigits);
        Number(writer, ReplayFindingsFields.TickFraction, hit.TickFraction, RatioDigits);
        Number(writer, ReplayFindingsFields.TargetHealthFraction, hit.TargetHealthFraction, RatioDigits);
        if (hit.State is { } state) State(writer, state);
        writer.WriteEndObject();
    }

    private static void State(Utf8JsonWriter writer, EngineState state)
    {
        writer.WriteStartObject(ReplayFindingsFields.State);
        var hero = state.Hero;
        writer.WriteStartObject(ReplayFindingsFields.Hero);
        Number(writer, ReplayFindingsFields.PrimaryAttribute, hero.PrimaryAttribute, AmountDigits);
        Number(writer, ReplayFindingsFields.CritChance, hero.CritChance, RatioDigits);
        Number(writer, ReplayFindingsFields.CritMultiplier, hero.CritMultiplier, RatioDigits);
        Number(writer, ReplayFindingsFields.Haste, hero.Haste, RatioDigits);
        Number(writer, ReplayFindingsFields.Expertise, hero.Expertise, RatioDigits);
        Number(writer, ReplayFindingsFields.Spirit, hero.Spirit, RatioDigits);
        Number(writer, ReplayFindingsFields.DamageScale, hero.DamageScale, RatioDigits);
        writer.WriteNumber(ReplayFindingsFields.ActiveEnemies, hero.ActiveEnemies);
        writer.WriteStartObject(ReplayFindingsFields.Resources);
        foreach (var resource in hero.Resources) Number(writer, resource.Name, resource.Current, ResourceDigits);
        writer.WriteEndObject();
        Auras(writer, hero.Auras);
        writer.WriteEndObject();
        if (state.Target is { } target)
        {
            writer.WriteStartObject(ReplayFindingsFields.Target);
            writer.WriteString(ReplayFindingsFields.Name, target.Name);
            writer.WriteString(ReplayFindingsFields.Unit, $"{target.Id}.{target.InstanceId}");
            Number(writer, ReplayFindingsFields.HealthFraction, target.HealthFraction, RatioDigits);
            Number(writer, ReplayFindingsFields.IncomingDamageMultiplier, target.IncomingDamageMultiplier, RatioDigits);
            Auras(writer, target.Auras);
            writer.WriteEndObject();
        }
        if (state.Hit is { } hit)
        {
            writer.WriteStartObject(ReplayFindingsFields.Hit);
            Number(writer, ReplayFindingsFields.BaseDamage, hit.BaseDamage, AmountDigits);
            Number(writer, ReplayFindingsFields.HitDamageMultiplier, hit.HitDamageMultiplier, RatioDigits);
            Number(writer, ReplayFindingsFields.AbilityDamageMultiplier, hit.AbilityDamageMultiplier, RatioDigits);
            Number(writer, ReplayFindingsFields.TargetDamageMultiplier, hit.TargetDamageMultiplier, RatioDigits);
            Number(writer, ReplayFindingsFields.CritChance, hit.CritChance, RatioDigits);
            Number(writer, ReplayFindingsFields.CastCritChance, hit.CastCritChance, RatioDigits);
            Number(writer, ReplayFindingsFields.ExtraCritChance, hit.ExtraCritChance, RatioDigits);
            Number(writer, ReplayFindingsFields.CritMultiplier, hit.CritMultiplier, RatioDigits);
            Number(writer, ReplayFindingsFields.TickFraction, hit.TickFraction, RatioDigits);
            if (hit.Snapshot is { } snapshot) writer.WriteBoolean(ReplayFindingsFields.Snapshot, snapshot);
            Number(writer, ReplayFindingsFields.ReleaseTime, hit.ReleaseTime, SecondsDigits);
            Number(writer, ReplayFindingsFields.LandingTime, hit.LandingTime, SecondsDigits);
            writer.WriteEndObject();
        }
        if (state.Cast is { } cast)
        {
            writer.WriteStartObject(ReplayFindingsFields.Cast);
            writer.WriteString(ReplayFindingsFields.Ability, cast.Ability);
            Number(writer, ReplayFindingsFields.CastTime, cast.CastTime, SecondsDigits);
            Number(writer, ReplayFindingsFields.GlobalCooldown, cast.GlobalCooldown, SecondsDigits);
            writer.WriteBoolean(ReplayFindingsFields.GlobalCooldownScalesWithHaste, cast.GlobalCooldownScalesWithHaste);
            Number(writer, ReplayFindingsFields.CooldownLeft, cast.CooldownLeft, SecondsDigits);
            writer.WriteNumber(ReplayFindingsFields.Charges, cast.Charges);
            Number(writer, ReplayFindingsFields.CooldownRate, cast.CooldownRate, RatioDigits);
            if (cast.Refusal != null) writer.WriteString(ReplayFindingsFields.Refusal, cast.Refusal);
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }

    private static void Auras(Utf8JsonWriter writer, IReadOnlyList<EngineAura> auras)
    {
        writer.WriteStartArray(ReplayFindingsFields.Auras);
        foreach (var aura in auras) writer.WriteStringValue(AuraText(aura));
        writer.WriteEndArray();
    }

    private static string AuraText(EngineAura aura)
    {
        var text = new StringBuilder(aura.Name);
        if (aura.LogId > 0) text.Append(CultureInfo.InvariantCulture, $" ({aura.LogId})");
        text.Append(CultureInfo.InvariantCulture, $" x{aura.Stacks}");
        if (aura.SecondsLeft is { } left) text.Append(CultureInfo.InvariantCulture, $" {left:0.0}s");
        if (aura.Modifiers.Count > 0)
        {
            text.Append(": ").AppendJoin(", ", aura.Modifiers.Select(m => string.Create(CultureInfo.InvariantCulture, $"{m.Type} {m.Operation} {m.Value:0.####}")));
        }
        return text.ToString();
    }

    private static void Number(Utf8JsonWriter writer, string name, double? value, int digits)
    {
        if (value is { } number && double.IsFinite(number)) writer.WriteNumber(name, Math.Round(number, digits));
    }
}
