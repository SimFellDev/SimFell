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
            writer.WriteNumber("schema", Schema);
            writer.WriteString("hero", fight.Script.Player.Hero);
            writer.WriteString("patch", GamePatch.Current.Name);
            Thresholds(writer, fight.Result.Options);
            Totals(writer, fight.Result, findings);
            Unmodeled(writer, fight.Result);
            Fight(writer, fight);
            writer.WriteStartArray("findings");
            for (var i = 0; i < findings.Count; i++) WriteFinding(writer, findings[i], i + 1, fight.Result);
            writer.WriteEndArray();
            Health(writer, HealthMeasure.From(fight.Result));
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void Health(Utf8JsonWriter writer, HealthMeasure.Tables tables)
    {
        writer.WriteStartObject("health");
        writer.WriteStartArray("damageTaken");
        foreach (var row in tables.TakenOffTarget())
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", row.Id);
            writer.WriteString("name", row.Name);
            writer.WriteNumber("hits", row.Hits);
            writer.WriteNumber("compared", row.Compared);
            writer.WriteNumber("logMitigated", Math.Round(row.LogMitigated, AmountDigits));
            writer.WriteNumber("engineMitigated", Math.Round(row.EngineMitigated, AmountDigits));
            writer.WriteNumber("logAbsorbed", Math.Round(row.LogAbsorbed, AmountDigits));
            writer.WriteNumber("engineAbsorbed", Math.Round(row.EngineAbsorbed, AmountDigits));
            writer.WriteNumber("logAmount", Math.Round(row.LogAmount, AmountDigits));
            writer.WriteNumber("engineAmount", Math.Round(row.EngineAmount, AmountDigits));
            writer.WriteNumber("calibration", Math.Round(row.Calibration, RatioDigits));
            writer.WriteNumber("withinTwoPercent", row.WithinTwoPercent);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteStartArray("healing");
        foreach (var row in tables.HealingOffTarget())
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", row.Id);
            writer.WriteString("name", row.Name);
            writer.WriteNumber("logHeals", row.LogHeals);
            writer.WriteNumber("engineHeals", row.EngineHeals);
            writer.WriteNumber("pairs", row.Paired);
            writer.WriteNumber("logRaw", Math.Round(row.LogRaw, AmountDigits));
            writer.WriteNumber("engineRaw", Math.Round(row.EngineRaw, AmountDigits));
            writer.WriteNumber("calibration", Math.Round(row.Calibration, RatioDigits));
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteStartArray("absorbs");
        foreach (var row in tables.AbsorbsOffTarget())
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", row.Id);
            writer.WriteString("name", row.Name);
            writer.WriteNumber("logApplications", row.LogApplications);
            writer.WriteNumber("engineApplications", row.EngineApplications);
            writer.WriteNumber("logApplied", Math.Round(row.LogApplied, AmountDigits));
            writer.WriteNumber("engineApplied", Math.Round(row.EngineApplied, AmountDigits));
            writer.WriteNumber("calibration", Math.Round(row.Calibration, RatioDigits));
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteNumber("corrections", tables.Health.Corrections);
        writer.WriteNumber("hitsTaken", tables.Health.HitsTaken);
        writer.WriteNumber("correctionShare", Math.Round(tables.Health.CorrectionShare, RatioDigits));
        writer.WriteBoolean("healthOnTarget", tables.HealthOnTarget());
        writer.WriteEndObject();
    }

    private static void Thresholds(Utf8JsonWriter writer, ReplayOptions options)
    {
        writer.WriteStartObject("thresholds");
        writer.WriteNumber("calibrationTolerance", ReplayFindings.CalibrationTolerance);
        writer.WriteNumber("targetDamageShare", ReplayFindings.TargetDamageShare);
        writer.WriteNumber("hitCountTolerance", ReplayFindings.HitCountTolerance);
        writer.WriteNumber("damageSpread", options.DamageSpread);
        writer.WriteNumber("tickTimeToleranceSeconds", options.TickTimeToleranceSeconds);
        writer.WriteNumber("auraToleranceSeconds", options.AuraToleranceSeconds);
        writer.WriteNumber("castTimeToleranceSeconds", options.CastTimeToleranceSeconds);
        writer.WriteNumber("globalCooldownToleranceSeconds", options.GlobalCooldownToleranceSeconds);
        writer.WriteEndObject();
    }

    private static void Totals(Utf8JsonWriter writer, ReplayResult result, IReadOnlyList<Finding> findings)
    {
        var (engine, log) = ReplayReportWriter.DamageTotals(result);
        writer.WriteStartObject("totals");
        Number(writer, "logDamage", log, AmountDigits);
        Number(writer, "engineDamage", engine, AmountDigits);
        writer.WriteNumber("logHits", result.LogHits);
        writer.WriteNumber("matchedLogHits", result.MatchedLogHits);
        writer.WriteNumber("steps", result.Steps.Count);
        writer.WriteNumber("passedSteps", result.PassedSteps);
        writer.WriteNumber("forcedCasts", result.ForcedCasts.Count);
        writer.WriteNumber("issues", ReplayFindings.IssuesOf(result).Count);
        writer.WriteNumber("findings", findings.Count);
        Number(writer, "impact", findings.Where(f => f.Group != FindingGroup.WithinTargets).Sum(f => f.Impact ?? 0), RatioDigits);
        writer.WriteStartObject("groups");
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

        writer.WriteStartObject("unmodeled");
        Counts("abilities", result.UnmodeledAbilities);
        writer.WriteStartArray("customizations");
        foreach (var customization in result.UnmodeledCustomizations.Distinct().Order()) writer.WriteStringValue(customization);
        writer.WriteEndArray();
        Counts("externalAuras", result.UnmodeledExternalAuras);
        Counts("untrackedLogAuras", result.UntrackedLogAuras);
        writer.WriteEndObject();
    }

    private static void Fight(Utf8JsonWriter writer, ReviewedFight fight)
    {
        var id = fight.ReviewId;
        writer.WriteStartObject("fight");
        writer.WriteString("review", id);
        writer.WriteString("reportCode", fight.Script.ReportCode);
        writer.WriteNumber("fightId", fight.Script.FightId);
        writer.WriteString("fightName", fight.Script.FightName);
        if (fight.Script.FightDate is { } date) writer.WriteString("fightDate", date);
        writer.WriteString("player", fight.Result.PlayerName);
        writer.WriteNumber("playerId", fight.PlayerId);
        Number(writer, "durationSeconds", fight.Result.DurationSeconds, SecondsDigits);
        writer.WriteStartObject("files");

        writer.WriteString("summary", $"data/reviews/{id}.summary.txt");
        writer.WriteString("hits", $"data/reviews/{id}.hits.csv");
        writer.WriteString("page", $"data/reviews/{id}.html");
        writer.WriteString("script", $"data/scripts/{id}.replay.json");
        writer.WriteString("rawFight", $"data/fights/{id}.raw.json");
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteFinding(Utf8JsonWriter writer, Finding finding, int rank, ReplayResult result)
    {
        writer.WriteStartObject();
        writer.WriteNumber("rank", rank);
        writer.WriteString("key", finding.Entity.KeyText);
        writer.WriteString("group", finding.Group.ToString());
        writer.WriteString("kind", finding.Entity.Kind.ToString());
        writer.WriteNumber("id", finding.Entity.Id);
        writer.WriteString("name", finding.Name);
        Number(writer, "impact", finding.Impact, ImpactDigits);
        writer.WriteNumber("issues", finding.Issues.Count);
        writer.WriteStartObject("issueKinds");
        foreach (var kind in finding.Issues.GroupBy(ReplayFindings.Kind).OrderByDescending(g => g.Count())) writer.WriteNumber(kind.Key, kind.Count());
        writer.WriteEndObject();
        if (finding.Damage is { } damage) Damage(writer, damage);
        if (finding.Drift is { } drift) Drift(writer, drift);
        if (finding.Proc is { } proc)
        {
            writer.WriteStartObject("proc");
            writer.WriteNumber("rolls", proc.Rolls);
            Number(writer, "expectedProcs", proc.ExpectedProcs, AmountDigits);
            writer.WriteNumber("procs", proc.Procs);
            writer.WriteEndObject();
        }
        if (finding.Group != FindingGroup.WithinTargets)
        {
            Splits(writer, finding.Splits);
            writer.WriteStartArray("examples");
            var kinds = new HashSet<string>();
            foreach (var example in finding.Examples) Example(writer, example, result, kinds.Add(ReplayFindings.Kind(example)));
            writer.WriteEndArray();
            writer.WriteStartArray("sampleHits");
            foreach (var hit in finding.SampleHits) Hit(writer, hit);
            writer.WriteEndArray();
        }
        writer.WriteEndObject();
    }

    private static void Damage(Utf8JsonWriter writer, DamageMetrics metrics)
    {
        writer.WriteStartObject("damage");
        Number(writer, "logDamage", metrics.LogDamage, AmountDigits);
        Number(writer, "share", metrics.Share, RatioDigits);
        writer.WriteNumber("logHits", metrics.LogHits);
        writer.WriteNumber("matched", metrics.Matched);
        Ratios(writer, "normal", metrics.Normal);
        Ratios(writer, "crit", metrics.Crit);
        writer.WriteNumber("outOfRange", metrics.OutOfRange);
        writer.WriteNumber("engineOnly", metrics.EngineOnly);
        writer.WriteNumber("engineOnlyGroups", metrics.EngineOnlyGroups);
        writer.WriteNumber("missing", metrics.Missing);
        writer.WriteNumber("missingGroups", metrics.MissingGroups);
        Number(writer, "ratioDeviation", metrics.RatioDeviation, RatioDigits);
        Number(writer, "spreadDeviation", metrics.SpreadDeviation, RatioDigits);
        writer.WriteNumber("releaseFits", metrics.ReleaseFits);
        Ratios(writer, "releases", metrics.Releases);
        Number(writer, "lagMedianSeconds", metrics.LagMedian, SecondsDigits);
        Number(writer, "lag90Seconds", metrics.Lag90, SecondsDigits);
        if (metrics.Ticks is { } ticks)
        {
            writer.WriteStartObject("tickOffsets");
            writer.WriteNumber("count", ticks.Count);
            Number(writer, "medianSeconds", ticks.MedianSeconds, SecondsDigits);
            Number(writer, "lateShare", ticks.LateShare, RatioDigits);
            writer.WriteEndObject();
        }
        writer.WriteStartObject("gates");
        writer.WriteBoolean("inScope", metrics.Gates.InScope);
        writer.WriteBoolean("normalOff", metrics.Gates.NormalOff);
        writer.WriteBoolean("critOff", metrics.Gates.CritOff);
        writer.WriteBoolean("scattered", metrics.Gates.Scattered);
        writer.WriteBoolean("engineOnlyOff", metrics.Gates.EngineOnlyOff);
        writer.WriteBoolean("missingOff", metrics.Gates.MissingOff);
        writer.WriteBoolean("mispaired", metrics.Gates.Mispaired);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void Ratios(Utf8JsonWriter writer, string name, RatioStats ratios)
    {
        writer.WriteStartObject(name);
        writer.WriteNumber("count", ratios.Count);
        Number(writer, "mean", ratios.Mean, RatioDigits);
        Number(writer, "deviation", ratios.Deviation, RatioDigits);
        writer.WriteEndObject();
    }

    private static void Drift(Utf8JsonWriter writer, DriftMetrics drift)
    {
        writer.WriteStartObject("drift");
        writer.WriteNumber("checks", drift.Checks);
        Number(writer, "net", drift.Net, ResourceDigits);
        Number(writer, "gross", drift.Gross, ResourceDigits);
        writer.WriteNumber("cancelling", drift.Cancelling);
        writer.WriteStartArray("afterAbilities");
        foreach (var ability in drift.Abilities)
        {
            writer.WriteStartObject();
            writer.WriteString("ability", ability.Ability);
            writer.WriteNumber("steps", ability.Steps);
            Number(writer, "net", ability.Net, ResourceDigits);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void Splits(Utf8JsonWriter writer, IReadOnlyList<DamageSplit> splits)
    {
        writer.WriteStartArray("splits");
        foreach (var split in splits)
        {
            writer.WriteStartObject();
            writer.WriteString("condition", split.Condition);
            writer.WriteNumber("hitsWith", split.HitsWith);
            Number(writer, "ratioWith", split.RatioWith, RatioDigits);
            writer.WriteNumber("hitsWithout", split.HitsWithout);
            Number(writer, "ratioWithout", split.RatioWithout, RatioDigits);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void Example(Utf8JsonWriter writer, ReplayIssue issue, ReplayResult result, bool withState)
    {
        writer.WriteStartObject();
        Number(writer, "time", issue.Time, SecondsDigits);
        writer.WriteNumber("step", issue.Step);
        if (issue.Step >= 1 && issue.Step <= result.Steps.Count) writer.WriteString("ability", result.Steps[issue.Step - 1].AbilityName);
        writer.WriteString("issueKind", ReplayFindings.Kind(issue));
        writer.WriteString("category", issue.Category.ToString());
        writer.WriteString("message", issue.Message);
        if (issue.Expected is { } expected)
        {
            Number(writer, "expectedLow", expected.Low, SecondsDigits);
            Number(writer, "expectedHigh", expected.High, SecondsDigits);
            writer.WriteString("unit", expected.Unit);
        }
        Number(writer, "observed", issue.Observed, SecondsDigits);
        Number(writer, "deviation", issue.Deviation, SecondsDigits);
        Number(writer, "relativeDeviation", issue.RelativeDeviation, RatioDigits);
        if (withState && issue.State is { } state) State(writer, state);
        writer.WriteEndObject();
    }

    private static void Hit(Utf8JsonWriter writer, HitPair hit)
    {
        writer.WriteStartObject();
        Number(writer, "engineTime", hit.EngineTime, SecondsDigits);
        Number(writer, "logTime", hit.Log?.Time, SecondsDigits);
        if (hit.Target is { } target) writer.WriteString("target", $"{target.Id}.{target.Instance}");
        Number(writer, "engineAmount", hit.EngineAmount, AmountDigits);
        Number(writer, "expectedLow", hit.ExpectedLow, AmountDigits);
        Number(writer, "expectedHigh", hit.ExpectedHigh, AmountDigits);
        Number(writer, "logAmount", hit.Log?.UnblockedAmount, AmountDigits);
        Number(writer, "ratio", hit.Ratio, RatioDigits);
        writer.WriteBoolean("crit", hit.Crit);
        Number(writer, "critChance", hit.CritChance, RatioDigits);
        Number(writer, "tickFraction", hit.TickFraction, RatioDigits);
        Number(writer, "targetHealthFraction", hit.TargetHealthFraction, RatioDigits);
        if (hit.State is { } state) State(writer, state);
        writer.WriteEndObject();
    }

    private static void State(Utf8JsonWriter writer, EngineState state)
    {
        writer.WriteStartObject("state");
        var hero = state.Hero;
        writer.WriteStartObject("hero");
        Number(writer, "primaryAttribute", hero.PrimaryAttribute, AmountDigits);
        Number(writer, "critChance", hero.CritChance, RatioDigits);
        Number(writer, "critMultiplier", hero.CritMultiplier, RatioDigits);
        Number(writer, "haste", hero.Haste, RatioDigits);
        Number(writer, "expertise", hero.Expertise, RatioDigits);
        Number(writer, "spirit", hero.Spirit, RatioDigits);
        Number(writer, "damageScale", hero.DamageScale, RatioDigits);
        writer.WriteNumber("activeEnemies", hero.ActiveEnemies);
        writer.WriteStartObject("resources");
        foreach (var resource in hero.Resources) Number(writer, resource.Name, resource.Current, ResourceDigits);
        writer.WriteEndObject();
        Auras(writer, hero.Auras);
        writer.WriteEndObject();
        if (state.Target is { } target)
        {
            writer.WriteStartObject("target");
            writer.WriteString("name", target.Name);
            writer.WriteString("unit", $"{target.Id}.{target.InstanceId}");
            Number(writer, "healthFraction", target.HealthFraction, RatioDigits);
            Number(writer, "incomingDamageMultiplier", target.IncomingDamageMultiplier, RatioDigits);
            Auras(writer, target.Auras);
            writer.WriteEndObject();
        }
        if (state.Hit is { } hit)
        {
            writer.WriteStartObject("hit");
            Number(writer, "baseDamage", hit.BaseDamage, AmountDigits);
            Number(writer, "hitDamageMultiplier", hit.HitDamageMultiplier, RatioDigits);
            Number(writer, "abilityDamageMultiplier", hit.AbilityDamageMultiplier, RatioDigits);
            Number(writer, "targetDamageMultiplier", hit.TargetDamageMultiplier, RatioDigits);
            Number(writer, "critChance", hit.CritChance, RatioDigits);
            Number(writer, "castCritChance", hit.CastCritChance, RatioDigits);
            Number(writer, "extraCritChance", hit.ExtraCritChance, RatioDigits);
            Number(writer, "critMultiplier", hit.CritMultiplier, RatioDigits);
            Number(writer, "tickFraction", hit.TickFraction, RatioDigits);
            if (hit.Snapshot is { } snapshot) writer.WriteBoolean("snapshot", snapshot);
            Number(writer, "releaseTime", hit.ReleaseTime, SecondsDigits);
            Number(writer, "landingTime", hit.LandingTime, SecondsDigits);
            writer.WriteEndObject();
        }
        if (state.Cast is { } cast)
        {
            writer.WriteStartObject("cast");
            writer.WriteString("ability", cast.Ability);
            Number(writer, "castTime", cast.CastTime, SecondsDigits);
            Number(writer, "globalCooldown", cast.GlobalCooldown, SecondsDigits);
            writer.WriteBoolean("globalCooldownScalesWithHaste", cast.GlobalCooldownScalesWithHaste);
            Number(writer, "cooldownLeft", cast.CooldownLeft, SecondsDigits);
            writer.WriteNumber("charges", cast.Charges);
            Number(writer, "cooldownRate", cast.CooldownRate, RatioDigits);
            if (cast.Refusal != null) writer.WriteString("refusal", cast.Refusal);
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }

    private static void Auras(Utf8JsonWriter writer, IReadOnlyList<EngineAura> auras)
    {
        writer.WriteStartArray("auras");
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
            text.Append(": ").AppendJoin(", ", aura.Modifiers.Select(m => string.Create(CultureInfo.InvariantCulture, $"{m.Type} {m.Op} {m.Value:0.####}")));
        }
        return text.ToString();
    }

    private static void Number(Utf8JsonWriter writer, string name, double? value, int digits)
    {
        if (value is { } number && double.IsFinite(number)) writer.WriteNumber(name, Math.Round(number, digits));
    }
}
