namespace FellowshipSim.Engine.Replay;

public class ReplayOptions
{
    /// <summary>
    /// Free dice: the engine rolls its own crits, procs and damage spread with this seed; the log only supplies the
    /// casts, enemies and situational auras, and nothing is compared step by step (see <see cref="FreeDiceReplay"/>).
    /// </summary>
    public int? FreeDiceSeed { get; set; }

    /// <summary>Stop at the first step with any issue, for review.</summary>
    public bool StopOnFirstFailure { get; set; } = true;
    public int? MaxSteps { get; set; }

    /// <summary>Uniform damage spread of the game (+/- fraction of the average roll).</summary>
    public double DamageSpread { get; set; } = 0.10;
    /// <summary>
    /// Extra room on the high side of the damage band for an unexplained offset (0 = none). Rime's class tuning aura
    /// explains the former offset.
    /// </summary>
    public double UnexplainedHighMargin { get; set; } = 0.0;

    /// <summary>Unmatched hits on a target that dies in the log before they would land hit nothing.</summary>
    public bool MissHitsOnDyingTargets { get; set; } = true;

    /// <summary>
    /// Damage IDs whose hits the log never shows landing hit nothing (no damage, procs or counters), on any target.
    /// Combat logs (15 Rime fights): some Frost Bolt casts (1029) complete with no Frost Bolt hit on their living
    /// target, and
    /// The Vehement's counter (effect 3194) does not count them (4Ln6PQZCRzc7Wpta fight 77 @ 116.780, fight 78 @
    /// 1311.371, GWChJ8P7tn6fHgV3 fight 22 @ 597.179, Rzg1nQNHpm2fhYtB fight 23 @ 981.460).
    /// Aeona's Time Shard (1889) is the same: 3ZFzwxmn4JaYqR12 fight 1 has 11 of its 403 completed casts with no hit on
    /// a living target, and zgxBpVKw2m71cDdk fight 5 @ 52.188 and 404.531; the exact replay pairs each of the log's
    /// eruptions of The Vehement with an engine eruption with these casts missing.
    /// </summary>
    public HashSet<int> UnmatchedHitsMissIds { get; set; } = [Core.Heroes.Rime.Abilities.FrostBolt.AbilityId, Core.Heroes.Aeona.Abilities.TimeShard.AbilityId];
    /// <summary>
    /// Abilities whose cast the game ends at its completion with nothing done, by the log ID of the debuff a completed
    /// cast applies: a cast the log completes with no application of it by the player within a server frame is cancelled
    /// as it would complete. Bursting Ice (1031): at the cast's end its target must pass the alignment filters, else the
    /// ability is cancelled before the commit of its cooldown and its one application, 1395. Combat
    /// logs (15 Rime fights): some completed Bursting Ice casts apply no 1395 to their living target, and in some of them
    /// the next Bursting Ice begins inside its cooldown (4Ln6PQZCRzc7Wpta fight 78 @ 252.915,
    /// D1fBhVPkwYKXWbpr fight 1 @ 123.825, GWChJ8P7tn6fHgV3 fight 22 @ 320.357).
    /// </summary>
    public Dictionary<int, int> CastProofDebuffIds { get; set; } = new()
    {
        [Core.Heroes.Rime.Abilities.BurstingIce.AbilityId] = Core.Domain.LogIds.Effect(Core.Heroes.Rime.Abilities.BurstingIce.DebuffEffectId),
    };
    /// <summary>
    /// A partial final tick's fraction depends on where the game's server frames fall;
    /// its damage may differ from the engine's by this fraction of a full tick on top of the spread.
    /// </summary>
    public double PartialTickFractionTolerance { get; set; } = 0.1;
    /// <summary>
    /// A hit that picks its own target takes the free log hit landing closest to its release plus the ID's typical
    /// travel time (learned from matched hits; this until there are any). A log hit on the hero's current target counts
    /// this much further away, leaving it for hits that can only go there (e.g. Cascading Blitz swallows share the
    /// Frost Swallows ID).
    /// </summary>
    public double DefaultTravelSeconds { get; set; } = 0.5;
    /// <summary>
    /// A group dealing under this fraction of the previous hits (median) looks like a partial tick; a partial tick
    /// matching a full-looking group (or the reverse) counts this many seconds further away.
    /// </summary>
    public double PartialTickRatio { get; set; } = 0.6;
    public double PartialMismatchPenaltySeconds { get; set; } = 0.05;
    /// <summary>
    /// Cast everything the log casts, 1:1: when the engine would refuse (cooldown, resources, global cooldown, still
    /// casting) the cast is made anyway and listed as forced, without failing the step.
    /// </summary>
    public bool ForceCasts { get; set; } = true;
    /// <summary>A cast may come this much before the engine's global cooldown ends (server frames and latency).</summary>
    public double GlobalCooldownToleranceSeconds { get; set; } = 0.1;
    /// <summary>Enemies join this long before their first event in the log (their arrival is only known from it).</summary>
    public double EnemyAriseLeadSeconds { get; set; } = 0.1;
    /// <summary>
    /// A channel stops this long before its endchannel event: the stop is logged shortly into its server frame
    /// and the frame's tick does not happen. Combat logs (15 Rime fights of patch 0.5.0.0, Freezing Torrent ticks the
    /// engine had within a frame before a logged stop): ticks just before the stop have no log tick, and ticks earlier
    /// in the frame do.
    /// </summary>
    public double ChannelStopLeadSeconds { get; set; } = 0.010;
    public double AvoidedTargetPenaltySeconds { get; set; } = 0.2;
    /// <summary>Absolute slack for integer rounding of small hits.</summary>
    public double DamageAbsoluteTolerance { get; set; } = 1.0;

    /// <summary>A log hit may land this long before the engine hit (server tick quantization).</summary>
    public double HitEarlySeconds { get; set; } = 0.15;
    /// <summary>A log hit may land this long after the engine hit (projectile travel).</summary>
    public double HitLateSeconds { get; set; } = 2.0;
    /// <summary>
    /// Damage IDs that do not travel, with how late their log hits may land instead of <see cref="HitLateSeconds"/>: a
    /// longer window lets an engine hit with no log hit of its own take a later cast's. Combat logs (q3y7pWgXrjN2dftw fight
    /// 12): Chain Lightning lands at the engine's time, a free one's chain a fixed delay later.
    /// Mara's Arachnid Assault does not travel: over the paired hits in 23 Mara fights, few land noticeably after the
    /// engine's. A shadowy clone's next sweep starts shortly after the last hit, and a clone's sweep skips a
    /// frame at times, so with <see cref="HitLateSeconds"/> a clone's last hit took the next sweep's or the next cast's
    /// (3M2vWr8taxVfTQFY fight 53 @ 172.949, T2qLPpmMkrAtJ9B1 fight 18 @ 182.831).
    /// Mara's Skittering Blades does not travel: over its log hits in 23 Mara fights, the latest lands shortly after
    /// its cast. A cast with no hit took the next cast's hits with <see cref="HitLateSeconds"/>
    /// (T2qLPpmMkrAtJ9B1 fight 18 @ 1139.361). Any window from the latest landing to the next cast's hits keeps such a
    /// cast off them; Arachnid Assault's window is the same.
    /// </summary>
    public Dictionary<int, double> HitLateSecondsById { get; set; } = new()
    {
        [Core.Domain.LogIds.Effect(Core.Heroes.Tariq.Abilities.ChainLightning.DamageEffectId)] = 0.25,
        [Core.Heroes.Mara.Abilities.ArachnidAssault.AbilityId] = 0.25,
        [Core.Heroes.Mara.Abilities.SkitteringBlades.AbilityId] = 0.25,
        [Core.Heroes.Mara.Abilities.StealthSkitteringBlades.AbilityId] = 0.25,
    };
    /// <summary>How late a log hit with damage ID <paramref name="logId"/> may land after the engine hit.</summary>
    public double LateSecondsOf(int logId) => HitLateSecondsById.TryGetValue(logId, out double seconds) ? seconds : HitLateSeconds;
    /// <summary>Log hits with the same damage ID landing within this window belong to one multi-target hit.</summary>
    /// <remarks>
    /// Combat logs (Y4wpb2f3gc8LqJDX fight 25, Gunde): a pulse on many enemies is logged over a few milliseconds; separate pulses
    /// land at least a server frame apart.
    /// </remarks>
    public double HitGroupSeconds { get; set; } = 0.010;

    /// <summary>
    /// Damage IDs whose multi-target hits land over a longer window than <see cref="HitGroupSeconds"/>, with that window.
    /// Combat logs (fXyzwGcQkTrLD34R fight 4, pWmcV42K39GHTLQX fight 23): a Multishot's arrows land over a longer window, and
    /// casts come a global cooldown apart.
    /// </summary>
    public Dictionary<int, double> HitGroupSecondsById { get; set; } = new() { [Core.Heroes.Elarion.Abilities.Multishot.AbilityId] = 0.2 };

    /// <summary>
    /// Damage IDs whose hits each strike one enemy: each log hit is a group of its own, so hits of two sources landing in one
    /// server frame are two groups. Prickly Vine's throw is one projectile at one enemy (game data, game-data-authority:
    /// <c>BP_Mosse_ProjectileTurret</c> <c>FireProjectile</c> 1527 to 1620 calls <c>SpawnProjectile</c> once, and the
    /// projectile applies effect 1440 to its one target handle). Combat logs, the 21 Sylvie slices: 1,889 groups of two
    /// enemies and 38 of three within <see cref="HitGroupSeconds"/>. Over the 18 current-patch fights, with each hit a group,
    /// the exact replay pairs 66,780 vine hits for 66,144, with 2,020 engine-only for 2,636.
    /// </summary>
    public HashSet<int> SingleTargetHitIds { get; set; } = [Core.Domain.LogIds.Effect(Core.Heroes.Sylvie.Abilities.PricklyVine.VineEffectId)];

    /// <summary>The window of one multi-target hit with damage ID <paramref name="logId"/>.</summary>
    public double GroupSecondsOf(int logId) => HitGroupSecondsById.TryGetValue(logId, out double seconds) ? seconds : HitGroupSeconds;
    /// <summary>A log hit still unmatched this long after it landed is reported as missing from the engine.</summary>
    public double SettleSeconds { get; set; } = 2.1;

    public double ProcEarlySeconds { get; set; } = 0.05;
    /// <summary>An aura a proc applies may appear in the log this long after the roll.</summary>
    public double ProcAuraWindowSeconds { get; set; } = 0.1;
    /// <summary>Events in the same server tick can be logged this far apart.</summary>
    public double SameTickSeconds { get; set; } = 0.005;
    public double CastTimeToleranceSeconds { get; set; } = 0.1;
    /// <summary>Aura state may differ from the log by event ordering within this window.</summary>
    public double AuraToleranceSeconds { get; set; } = 0.1;
    public double ResourceSnapshotWindowSeconds { get; set; } = 0.002;
    /// <summary>A periodic tick may fire this far from the engine's predicted tick time.</summary>
    public double TickTimeToleranceSeconds { get; set; } = PeriodicEffect.ServerFrameSeconds;

    /// <summary>
    /// The engine's health further from the log's than this share of the log's max health is set to the log's (a
    /// correction): the package's rule for the replay of damage taken (WP10).
    /// </summary>
    public double HealthCorrectionShare { get; set; } = 0.05;

    /// <summary>
    /// An absorbed event with no hit at its timestamp pairs with the hit of its attacker and ability this far from it. Combat
    /// logs, 1cAfr4DvZKzMqV76 fight 10: of the absorbed events on the Xavian player (107), 5,761 have a hit of their attacker
    /// and ability at their timestamp and 428 within 50 ms; on the Vigour player (106), 2,238 and 207.
    /// </summary>
    public double AbsorbedPairSeconds { get; set; } = 0.05;

    /// <summary>
    /// An engine heal of the hero's pairs with the log's heal of its ID on its target this far before or after it: the window
    /// of a proc's aura (<see cref="ProcAuraWindowSeconds"/>), since a heal is logged in its server frame or the next.
    /// UNVERIFIED by a heal of an engine ability in two fights.
    /// </summary>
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

/// <summary>The range the engine computes for a logged value. <see cref="Low"/> or <see cref="High"/> is infinite for a one-sided range.</summary>
/// <param name="Unit">The values' unit: "s", "damage", "crit", "stacks", "ticks", "procs" or a resource's name.</param>
public sealed record ExpectedRange(double Low, double High, string Unit)
{
    public bool Contains(double value) => value >= Low && value <= High;

    /// <summary>The bound <paramref name="value"/> is outside, or the nearer bound for a value inside.</summary>
    public double NearerBound(double value) =>
        value < Low ? Low : value > High ? High : (value - Low <= High - value ? Low : High);

    public override string ToString() =>
        double.IsNegativeInfinity(Low) && double.IsPositiveInfinity(High) ? "any"
        : double.IsPositiveInfinity(High) ? $"{Format(Low, Unit)} or more"
        : double.IsNegativeInfinity(Low) ? $"{Format(High, Unit)} or less"
        : Low == High ? Format(Low, Unit)
        : $"{Format(Low, Unit)} to {Format(High, Unit)}";

    /// <summary>A value in <paramref name="unit"/>: seconds to the millisecond, everything else to two decimals.</summary>
    public static string Format(double value, string unit) =>
        unit == "s"
            ? value.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "s"
            : value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + (unit is "damage" ? "" : " " + unit);
}

/// <param name="Subject">What the issue is about (ability or aura name), for grouping.</param>
public sealed record ReplayIssue(double Time, int Step, IssueCategory Category, IssueEntity Entity, string Message, string? Subject = null)
{
    /// <summary>The range the engine computes; null for a check with no numeric range.</summary>
    public ExpectedRange? Expected { get; init; }
    /// <summary>The log's value.</summary>
    public double? Observed { get; init; }
    /// <summary>The engine's state at the check.</summary>
    public EngineState? State { get; init; }

    /// <summary><see cref="Observed"/> minus the bound it is outside (0 inside the range); null with no <see cref="Expected"/>.</summary>
    public double? Deviation => Expected is { } e && Observed is { } o
        ? o < e.Low ? o - e.Low : o > e.High ? o - e.High : 0.0
        : null;

    /// <summary><see cref="Deviation"/> over the nearer bound; null when that bound is 0 or infinite.</summary>
    public double? RelativeDeviation
    {
        get
        {
            if (Deviation is not { } deviation || Observed is not { } o) return null;
            double bound = Expected!.NearerBound(o);
            return bound == 0 || double.IsInfinity(bound) ? null : deviation / Math.Abs(bound);
        }
    }

    public override string ToString()
    {
        string text = $"[{Category}] step {Step} @ {Time:F3}s: {Message}";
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
    /// <summary>False when the engine has no model of the ability; the step is skipped.</summary>
    public bool Modeled { get; set; } = true;
    public string? Note { get; set; }

    public List<ResourceCheck> Resources { get; } = new();
    public List<AuraCheck> Auras { get; } = new();
    public List<HitPair> Hits { get; } = new();
    public List<ReplayIssue> Issues { get; } = new();
    public List<string> UntrackedLogAuras { get; set; } = new();
    public List<string> ExternalAurasOnPlayer { get; set; } = new();
    public int ActiveEnemies { get; set; }
    /// <summary>The engine's haste before the step, and the auras contributing to it.</summary>
    public double EngineHaste { get; set; }
    public List<string> HasteSources { get; set; } = new();

    public bool Passed => Issues.Count == 0;
}

public sealed record ResourceCheck(string Resource, double Engine, double Log, double Tolerance)
{
    public bool Matches => Math.Abs(Engine - Log) <= Tolerance + 1e-9;
}

/// <param name="LogId">The aura's log ID (0 when unknown).</param>
public sealed record AuraCheck(string Aura, int EngineStacks, int LogStacks, int LogId = 0)
{
    public bool Matches => EngineStacks == LogStacks;
}

public sealed class ReplayResult
{
    /// <summary>
    /// The engine's damage: the sum of <see cref="HitPair.EngineAmount"/> in an exact replay, the damage dealt in free dice.
    /// </summary>
    public double EngineTotalDamage { get; set; }
    /// <summary>The damage the replay dealt (<see cref="SimulationContext.TotalDamage"/>): the log total in an exact replay.</summary>
    public double DamageDealt { get; set; }
    /// <summary>Log hits no engine hit matched, dealt by the replay (<see cref="SimulationContext.DealLoggedHit"/>).</summary>
    public int LoggedHitsDealt { get; set; }
    /// <summary>Engine hits on a target that dies in the log before they could land (no damage, no issue).</summary>
    public int MissedHits { get; set; }

    /// <summary>The options the replay ran with.</summary>
    public ReplayOptions Options { get; init; } = new();

    public string ReportCode { get; init; } = string.Empty;
    public int FightId { get; init; }
    public string FightName { get; init; } = string.Empty;
    public string PlayerName { get; init; } = string.Empty;
    public string Hero { get; init; } = string.Empty;
    /// <summary>The player's actor ID.</summary>
    public int PlayerId { get; init; }
    public int TotalSteps { get; init; }

    public List<ReplayStep> Steps { get; } = new();
    public ReplayStep? HaltedAt { get; set; }
    public List<ReplayIssue> HaltIssues { get; } = new();
    /// <summary>Every issue the verifier reported, in the order reported (those before the first step too).</summary>
    public List<ReplayIssue> Issues { get; } = new();
    public Dictionary<string, int> UnmodeledAbilities { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> UntrackedLogAuras { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> UnmodeledExternalAuras { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<ProcRollStats> ProcStats { get; } = new();
    public List<HitPair> AllHits { get; } = new();
    /// <summary>Talents, augmentations, glyphs, gem nodes and relic passive of the character the engine does not model.</summary>
    public List<string> UnmodeledCustomizations { get; } = new();
    public int LogHits { get; set; }
    /// <summary>Casts the engine would have refused but made to follow the log (with the reason).</summary>
    public List<string> ForcedCasts { get; } = new();
    /// <summary>Fight length in seconds.</summary>
    public double DurationSeconds { get; set; }
    /// <summary>Every damage hit the player dealt according to the log (for the damage overview).</summary>
    public List<LogDamage> LogDamage { get; } = new();
    /// <summary>Completed casts per ability name: in the log, and in the engine.</summary>
    public Dictionary<string, int> LogCasts { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> EngineCasts { get; } = new(StringComparer.OrdinalIgnoreCase);
    public int MatchedLogHits { get; set; }

    /// <summary>Each logged hit on the hero and the engine's result of it (an exact replay's).</summary>
    public List<HitTakenPair> HitsTaken { get; } = new();
    /// <summary>The expected outcomes of the hits on the hero: the sum of each hit's chances, in an exact replay and in free dice.</summary>
    public IncomingOutcomes ExpectedOutcomes { get; set; } = IncomingOutcomes.None;
    /// <summary>Each heal of the hero's in the engine, with the log's heal it pairs with (an exact replay's).</summary>
    public List<HealPair> Heals { get; } = new();
    /// <summary>The log's heals of the hero's.</summary>
    public List<LogHeal> LogHeals { get; } = new();
    /// <summary>The absorbs' applications in the replay: the hero's in the engine, and the log's of other casters on the hero.</summary>
    public List<AbsorbApplication> AbsorbApplications { get; } = new();
    /// <summary>The absorbs' applications, refreshes and removals in the log, with the hero as caster or target.</summary>
    public List<LogAbsorbAura> LogAbsorbs { get; } = new();
    /// <summary>The log's absorbed events with the hero as caster or target.</summary>
    public List<LogAbsorbed> LogAbsorbed { get; } = new();
    /// <summary>The amount each of the other casters' absorbs on the hero took in the engine, by its log ID: the log's parts.</summary>
    public Dictionary<int, double> ExternalAbsorbed { get; } = new();
    /// <summary>The amount each absorb of the hero's took in the engine, by its log ID.</summary>
    public Dictionary<int, double> EngineAbsorbed { get; } = new();
    /// <summary>The hero's member effect IDs (<see cref="Core.Domain.Hero.MemberEffectLogIds"/>).</summary>
    public List<int> MemberEffectIds { get; } = new();
    /// <summary>The engine's amount and count of each member effect ID of the hero's.</summary>
    public Dictionary<int, (double Amount, int Count)> EngineMemberEffects { get; } = new();
    /// <summary>The log's damage of the hero's member effect IDs that each member dealt itself.</summary>
    public List<LogSelfDamage> LogSelfDamage { get; } = new();
    /// <summary>The hero's health in the log against the engine's, at each hit and heal of another's with a reading.</summary>
    public List<HealthReading> HealthReadings { get; } = new();

    public int PassedSteps => Steps.Count(s => s.Passed);
    /// <summary>The whole fight replayed and every step passed.</summary>
    public bool Completed => HaltedAt == null && Steps.All(s => s.Passed);
}
