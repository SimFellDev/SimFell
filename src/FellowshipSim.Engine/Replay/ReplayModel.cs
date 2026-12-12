namespace FellowshipSim.Engine.Replay;

public class ReplayOptions
{
    public int? FreeDiceSeed { get; set; }

    public bool StopOnFirstFailure { get; set; } = true;
    public int? MaxSteps { get; set; }

    public double DamageSpread { get; set; } = 0.10;
    public double UnexplainedHighMargin { get; set; } = 0.0;

    public bool MissHitsOnDyingTargets { get; set; } = true;

    public HashSet<int> UnmatchedHitsMissIds { get; set; } = [Core.Heroes.Rime.Abilities.FrostBolt.AbilityId, Core.Heroes.Aeona.Abilities.TimeShard.AbilityId];
    public Dictionary<int, int> CastProofDebuffIds { get; set; } = new()
    {
        [Core.Heroes.Rime.Abilities.BurstingIce.AbilityId] = Core.Domain.LogIds.Effect(Core.Heroes.Rime.Abilities.BurstingIce.DebuffEffectId),
    };
    public double PartialTickFractionTolerance { get; set; } = 0.1;
    public double DefaultTravelSeconds { get; set; } = 0.5;
    public double PartialTickRatio { get; set; } = 0.6;
    public double PartialMismatchPenaltySeconds { get; set; } = 0.05;
    public bool ForceCasts { get; set; } = true;
    public double GlobalCooldownToleranceSeconds { get; set; } = 0.1;
    public double SwingToleranceSeconds { get; set; } = PeriodicEffect.ServerFrameSeconds;
    public double EnemyAriseLeadSeconds { get; set; } = 0.1;
    public double ChannelStopLeadSeconds { get; set; } = 0.010;
    public double AvoidedTargetPenaltySeconds { get; set; } = 0.2;
    public double DamageAbsoluteTolerance { get; set; } = 1.0;

    public double HitEarlySeconds { get; set; } = 0.15;
    public double HitLateSeconds { get; set; } = 2.0;
    public Dictionary<int, double> HitLateSecondsById { get; set; } = new()
    {
        [Core.Domain.LogIds.Effect(Core.Heroes.Tariq.Abilities.ChainLightning.DamageEffectId)] = 0.25,
        [Core.Heroes.Mara.Abilities.ArachnidAssault.AbilityId] = 0.25,
        [Core.Heroes.Mara.Abilities.SkitteringBlades.AbilityId] = 0.25,
        [Core.Heroes.Mara.Abilities.StealthSkitteringBlades.AbilityId] = 0.25,
    };
    public double LateSecondsOf(int logId) => HitLateSecondsById.TryGetValue(logId, out var seconds) ? seconds : HitLateSeconds;
    public double HitGroupSeconds { get; set; } = 0.010;

    public Dictionary<int, double> HitGroupSecondsById { get; set; } = new() { [Core.Heroes.Elarion.Abilities.Multishot.AbilityId] = 0.2 };

    public HashSet<int> SingleTargetHitIds { get; set; } = [Core.Domain.LogIds.Effect(Core.Heroes.Sylvie.Abilities.PricklyVine.VineEffectId)];

    public double GroupSecondsOf(int logId) => HitGroupSecondsById.TryGetValue(logId, out var seconds) ? seconds : HitGroupSeconds;
    public double SettleSeconds { get; set; } = 2.1;

    public double ProcEarlySeconds { get; set; } = 0.05;
    public double ProcAuraWindowSeconds { get; set; } = 0.1;
    public double SameTickSeconds { get; set; } = 0.005;
    public double CastTimeToleranceSeconds { get; set; } = 0.1;
    public double AuraToleranceSeconds { get; set; } = 0.1;
    public double ResourceSnapshotWindowSeconds { get; set; } = 0.002;
    public double TickTimeToleranceSeconds { get; set; } = PeriodicEffect.ServerFrameSeconds;

    public double HealthCorrectionShare { get; set; } = 0.05;

    public double AbsorbedPairSeconds { get; set; } = 0.05;

    public double HealMatchSeconds { get; set; } = 0.1;
}

public enum IssueCategory
{
    Casts,
    Hits,
    Damage,
    Resources,
    Auras,
    Procs,
    GlobalCooldown,
    Cooldown,
    Ticks
}

public sealed record ExpectedRange(double Low, double High, string Unit)
{
    public bool Contains(double value) => value >= Low && value <= High;

    public double NearerBound(double value) =>
        value < Low ? Low : value > High ? High : (value - Low <= High - value ? Low : High);

    public override string ToString() =>
        double.IsNegativeInfinity(Low) && double.IsPositiveInfinity(High) ? "any"
        : double.IsPositiveInfinity(High) ? $"{Format(Low, Unit)} or more"
        : double.IsNegativeInfinity(Low) ? $"{Format(High, Unit)} or less"
        : Low == High ? Format(Low, Unit)
        : $"{Format(Low, Unit)} to {Format(High, Unit)}";

    public static string Format(double value, string unit) =>
        unit == "s"
            ? value.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "s"
            : value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + (unit is "damage" ? "" : " " + unit);
}

public sealed record ReplayIssue(double Time, int Step, IssueCategory Category, IssueEntity Entity, string Message, string? Subject = null)
{
    public ExpectedRange? Expected { get; init; }
    public double? Observed { get; init; }
    public EngineState? State { get; init; }

    public double? Deviation => Expected is { } e && Observed is { } o
        ? o < e.Low ? o - e.Low : o > e.High ? o - e.High : 0.0
        : null;

    public double? RelativeDeviation
    {
        get
        {
            if (Deviation is not { } deviation || Observed is not { } o) return null;
            var bound = Expected!.NearerBound(o);
            return bound == 0 || double.IsInfinity(bound) ? null : deviation / Math.Abs(bound);
        }
    }

    public override string ToString()
    {
        var text = $"[{Category}] step {Step} @ {Time:F3}s: {Message}";
        if (Expected is { } e)
        {
            text += $" (expected {e}, observed {(Observed is { } o ? ExpectedRange.Format(o, e.Unit) : "none")}";
            if (Deviation is { } d) text += $", deviation {(d > 0 ? "+" : "")}{ExpectedRange.Format(d, e.Unit)}";
            if (RelativeDeviation is { } r) text += $" ({r:+0.0%;-0.0%;0.0%})";
            text += ")";
        }
        return text;
    }
}

public sealed class ReplayStep
{
    public int Index { get; init; }
    public double Time { get; init; }
    public string Kind { get; init; } = string.Empty;
    public int AbilityId { get; init; }
    public string AbilityName { get; init; } = string.Empty;
    public string? Target { get; init; }
    public bool Modeled { get; set; } = true;
    public string? Note { get; set; }

    public List<ResourceCheck> Resources { get; } = new();
    public List<AuraCheck> Auras { get; } = new();
    public List<HitPair> Hits { get; } = new();
    public List<ReplayIssue> Issues { get; } = new();
    public List<string> UntrackedLogAuras { get; set; } = new();
    public List<string> ExternalAurasOnPlayer { get; set; } = new();
    public int ActiveEnemies { get; set; }
    public double EngineHaste { get; set; }
    public List<string> HasteSources { get; set; } = new();

    public bool Passed => Issues.Count == 0;
}

public sealed record ResourceCheck(string Resource, double Engine, double Log, double Tolerance)
{
    public bool Matches => Math.Abs(Engine - Log) <= Tolerance + Core.Engine.Tolerance.Comparison;
}

public sealed record AuraCheck(string Aura, int EngineStacks, int LogStacks, int LogId = 0)
{
    public bool Matches => EngineStacks == LogStacks;
}

public sealed class ReplayResult
{
    public double EngineTotalDamage { get; set; }
    public double DamageDealt { get; set; }
    public int LoggedHitsDealt { get; set; }
    public int MissedHits { get; set; }

    public ReplayOptions Options { get; init; } = new();

    public string ReportCode { get; init; } = string.Empty;
    public int FightId { get; init; }
    public string FightName { get; init; } = string.Empty;
    public string PlayerName { get; init; } = string.Empty;
    public string Hero { get; init; } = string.Empty;
    public int PlayerId { get; init; }
    public int TotalSteps { get; init; }

    public List<ReplayStep> Steps { get; } = new();
    public ReplayStep? HaltedAt { get; set; }
    public List<ReplayIssue> HaltIssues { get; } = new();
    public List<ReplayIssue> Issues { get; } = new();
    public Dictionary<string, int> UnmodeledAbilities { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> UntrackedLogAuras { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> UnmodeledExternalAuras { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<ProcRollStats> ProcStats { get; } = new();
    public List<HitPair> AllHits { get; } = new();
    public List<string> UnmodeledCustomizations { get; } = new();
    public int LogHits { get; set; }
    public List<string> ForcedCasts { get; } = new();
    public double DurationSeconds { get; set; }
    public List<LogDamage> LogDamage { get; } = new();
    public Dictionary<string, int> LogCasts { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> EngineCasts { get; } = new(StringComparer.OrdinalIgnoreCase);
    public int MatchedLogHits { get; set; }

    public List<HitTakenPair> HitsTaken { get; } = new();
    public IncomingOutcomes ExpectedOutcomes { get; set; } = IncomingOutcomes.None;
    public List<HealPair> Heals { get; } = new();
    public List<LogHeal> LogHeals { get; } = new();
    public List<AbsorbApplication> AbsorbApplications { get; } = new();
    public List<LogAbsorbAura> LogAbsorbs { get; } = new();
    public List<LogAbsorbed> LogAbsorbed { get; } = new();
    public Dictionary<int, double> ExternalAbsorbed { get; } = new();
    public Dictionary<int, double> EngineAbsorbed { get; } = new();
    public List<int> MemberEffectIds { get; } = new();
    public Dictionary<int, MemberEffectTally> EngineMemberEffects { get; } = new();
    public List<LogSelfDamage> LogSelfDamage { get; } = new();
    public List<HealthReading> HealthReadings { get; } = new();

    public int PassedSteps => Steps.Count(s => s.Passed);
    public bool Completed => HaltedAt == null && Steps.All(s => s.Passed);
}
