using System.Globalization;
using System.Text;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// The rows of the measure and its file (docs/ENEMY_ACCURACY.md): for each creature of the sim, a row for each ability,
/// the log beside the sim; then the party's unmitigated damage taken a second by role, the tank's by class, the damage
/// with no creature of the sim, and the rows outside a target, worst damage share first.
/// </summary>
public static class EnemyAccuracyReport
{
    /// <summary>The share of the dungeon's unmitigated damage at which an ability has targets.</summary>
    public const double TargetShare = 0.01;

    /// <summary>The target of casts a minute: within 10% of the log's.</summary>
    public const double CastsTolerance = 0.10;

    /// <summary>The target of the hit: within 5% of the log's median.</summary>
    public const double HitTolerance = 0.05;

    /// <summary>The target of each role share: within 10 points of the log's.</summary>
    public const double RoleSharePoints = 0.10;

    /// <summary>The target of members a cast: within 0.3 of the log's.</summary>
    public const double MembersTolerance = 0.3;

    /// <summary>The dungeon's target of the party's unmitigated damage taken a second by role: within 10% of the log's.</summary>
    public const double DamageTolerance = 0.10;

    public static double CastsPerMinute(EnemyAbilityTally t, double seconds) => seconds > 0 ? t.Casts / seconds * 60 : 0;

    public static double MembersACast(EnemyAbilityTally t) => t.HitCasts > 0 ? (double)t.HitCastMembers / t.HitCasts : double.NaN;

    public static double RoleShare(EnemyAbilityTally t, Role role) => t.Hits > 0 ? (double)t.RoleHits[(int)role] / t.Hits : double.NaN;

    public static double StoppedShare(EnemyAbilityTally t) => t.Begun > 0 ? (double)t.Stopped / t.Begun : double.NaN;

    public static double DpsStoppedShare(EnemyAbilityTally t) => t.Stopped > 0 ? (double)t.DpsStopped / t.Stopped : double.NaN;

    /// <summary>The ability's hit size: the median of its hits that are not periodic, or of its periodic hits with none.</summary>
    public static double Hit(EnemyAbilityTally t) => t.DirectHits.Count > 0 ? EnemyLog.Median(t.DirectHits) : EnemyLog.Median(t.PeriodicHits);

    /// <summary>Every row of the fights merged: each creature's abilities on either side.</summary>
    public static List<EnemyAccuracyRow> Rows(IReadOnlyList<EnemyAccuracyFight> fights)
    {
        var log = new EnemySideTally();
        var sim = new EnemySideTally();
        var inSim = new HashSet<int>();
        var terms = new Dictionary<(int, int), List<(int, string, double, int)>>();
        foreach (var fight in fights)
        {
            log.Add(fight.Log.Side);
            sim.Add(fight.Sim);
            inSim.UnionWith(fight.Creatures);
            foreach (var (creatureId, creature) in fight.Log.Side.Creatures)
            {
                if (!fight.Sim.Creatures.TryGetValue(creatureId, out var simCreature)) continue;
                foreach (var (abilityId, ability) in creature.Abilities)
                {
                    if (ability.DirectHits.Count == 0 || !simCreature.Abilities.TryGetValue(abilityId, out var simAbility) || simAbility.DirectHits.Count == 0) continue;
                    if (!terms.TryGetValue((creatureId, abilityId), out var list)) terms[(creatureId, abilityId)] = list = [];
                    list.Add((fight.Level, fight.TankHero, EnemyLog.Median(ability.DirectHits) / EnemyLog.Median(simAbility.DirectHits), ability.DirectHits.Count));
                }
            }
        }
        double logTotal = log.Creatures.Values.Sum(c => c.Abilities.Values.Sum(a => a.Unmitigated));
        double simTotal = sim.Creatures.Values.Sum(c => c.Abilities.Values.Sum(a => a.Unmitigated));
        var rows = new List<EnemyAccuracyRow>();
        foreach (int creatureId in log.Creatures.Keys.Union(sim.Creatures.Keys))
        {
            var logCreature = log.Creatures.GetValueOrDefault(creatureId) ?? new EnemyCreatureTally();
            var simCreature = sim.Creatures.GetValueOrDefault(creatureId) ?? new EnemyCreatureTally();
            string name = logCreature.Name.Length > 0 ? logCreature.Name : simCreature.Name;
            foreach (int abilityId in logCreature.Abilities.Keys.Union(simCreature.Abilities.Keys))
            {
                var l = logCreature.Abilities.GetValueOrDefault(abilityId) ?? new EnemyAbilityTally();
                var s = simCreature.Abilities.GetValueOrDefault(abilityId) ?? new EnemyAbilityTally();
                var row = new EnemyAccuracyRow(creatureId, name, abilityId, inSim.Contains(creatureId), l, s, logCreature.Seconds, simCreature.Seconds,
                    logTotal > 0 ? l.Unmitigated / logTotal : 0, simTotal > 0 ? s.Unmitigated / simTotal : 0,
                    terms.GetValueOrDefault((creatureId, abilityId)) ?? []);
                rows.Add(row with { Misses = Misses(row) });
            }
        }
        return rows;
    }

    /// <summary>The targets <paramref name="row"/> misses, for an ability with <see cref="TargetShare"/> of the log's damage or more.</summary>
    public static List<string> Misses(EnemyAccuracyRow row)
    {
        var misses = new List<string>();
        if (row.LogShare < TargetShare) return misses;
        double logCasts = CastsPerMinute(row.Log, row.LogSeconds), simCasts = CastsPerMinute(row.Sim, row.SimSeconds);
        if (row.Log.Casts > 0 && !Within(simCasts, logCasts, CastsTolerance)) misses.Add("casts a minute");
        // The hit is each fight's term against 1, where a fight has the row's direct hits on both sides; else the pooled medians.
        if (HitTerm(row) is { } term)
        {
            if (Math.Abs(term - 1) > HitTolerance) misses.Add("hit");
        }
        else
        {
            double logHit = Hit(row.Log), simHit = Hit(row.Sim);
            if (logHit > 0 && !Within(simHit, logHit, HitTolerance)) misses.Add("hit");
        }
        if (row.Log.Hits > 0)
        {
            foreach (var role in Enum.GetValues<Role>())
            {
                double s = RoleShare(row.Sim, role);
                if (Math.Abs((double.IsNaN(s) ? 0 : s) - RoleShare(row.Log, role)) > RoleSharePoints) misses.Add($"{RoleName(role)} share");
            }
        }
        double logMembers = MembersACast(row.Log), simMembers = MembersACast(row.Sim);
        if (!double.IsNaN(logMembers) && (double.IsNaN(simMembers) || Math.Abs(simMembers - logMembers) > MembersTolerance)) misses.Add("members a cast");
        return misses;
    }

    /// <summary>
    /// The row's hit term: the median of its fights' terms (the log's median hit over the sim's in the fight), each fight
    /// weighed by its log hits of the row, by nearest rank; null for a row with no fight of direct hits on both sides.
    /// </summary>
    public static double? HitTerm(EnemyAccuracyRow row)
    {
        var terms = row.DifficultyTerms.Where(t => t.Hits > 0 && double.IsFinite(t.Term)).OrderBy(t => t.Term).ToList();
        long total = terms.Sum(t => (long)t.Hits);
        if (total == 0) return null;
        long rank = total / 2, seen = 0;
        foreach (var t in terms)
        {
            seen += t.Hits;
            if (seen > rank) return t.Term;
        }
        return terms[^1].Term;
    }

    private static bool Within(double value, double target, double share) => target > 0 && Math.Abs(value / target - 1) <= share;

    public static string Format(string dungeon, string label, int iterations, int threads, IReadOnlyList<EnemyAccuracyFight> fights, IReadOnlyList<string> leftOut,
        Role heroRole = Role.Tank)
    {
        var rows = Rows(fights);
        var sb = new StringBuilder();
        double logSeconds = fights.Sum(f => f.Log.Side.Seconds), simSeconds = fights.Sum(f => f.Sim.Seconds);
        sb.AppendLine($"{dungeon} enemy accuracy '{label}': {fights.Count} fights, {iterations} sim fights each at {threads} threads (incoming_damage=true, deaths=false, the {heroRole.ToString().ToLowerInvariant()} as the hero)");
        foreach (var f in fights)
        {
            sb.AppendLine($"  {f.Name}  difficulty {f.Level}  tank {f.TankHero}  log {Clock(f.Log.Side.Seconds)}  sim mean {Clock(f.Sim.Seconds / Math.Max(1, iterations))}");
        }
        foreach (string fight in leftOut) sb.AppendLine($"  left out: {fight}");

        sb.AppendLine();
        sb.AppendLine("Each creature's abilities, the log beside the sim. Casts a minute over the creature's minutes in combat; first cast and interval in seconds,");
        sb.AppendLine("median [10th 90th percentile]; stopped: the share of casts with a cast time begun and stopped, the DPS heroes' share of those and their");
        sb.AppendLine("median seconds into the cast; members a cast; the shares of hits on the tank, the healer and the DPS heroes; the median unmitigated hit");
        sb.AppendLine("and periodic hit; the ability's share of the party's unmitigated damage. '*' marks a row outside a target.");
        var simRows = rows.Where(r => r.InSim && r.HasSlot).ToList();
        foreach (var creature in simRows.GroupBy(r => r.CreatureId).OrderByDescending(g => g.Sum(r => r.LogShare)))
        {
            var first = creature.First();
            sb.AppendLine();
            sb.AppendLine($"{first.Creature} ({first.CreatureId}): log {first.LogSeconds / 60:F1} min in combat, sim {first.SimSeconds / Math.Max(1, iterations) / 60:F1} min a sim fight");
            sb.AppendLine($"  {"ability",-31} side  casts/min  first             interval                 stopped  dps stops     members  tank   healer dps    hit        periodic   share");
            foreach (var row in creature.OrderByDescending(r => Math.Max(r.LogShare, r.SimShare)))
            {
                string head = $"  {Fit($"{row.Name} ({row.AbilityId})", 30)}{(row.Misses.Count > 0 ? "*" : " ")}";
                sb.AppendLine($"{head} log   {Side(row.Log, row.LogSeconds, row.LogShare)}");
                sb.AppendLine($"{new string(' ', head.Length)} sim   {Side(row.Sim, row.SimSeconds, row.SimShare)}");
                if (row.DifficultyTerms.Count > 0)
                {
                    sb.AppendLine($"{new string(' ', head.Length)} hit term (the fights' terms by their log hits): {HitTerm(row):F3} " +
                                  $"[{row.DifficultyTerms.Min(t => t.Term):F3} {row.DifficultyTerms.Max(t => t.Term):F3}]");
                    sb.AppendLine($"{new string(' ', head.Length)} difficulty term (log median hit / sim raw hit): " +
                                  string.Join(", ", row.DifficultyTerms.OrderBy(t => t.Level).Select(t => $"{t.Level} {t.TankHero} {t.Term:F3}")));
                }
            }
        }

        sb.AppendLine();
        sb.AppendLine("The party's unmitigated damage taken a second by role:");
        foreach (var role in Enum.GetValues<Role>())
        {
            double l = rows.Sum(r => r.Log.RoleUnmitigated[(int)role]) / Math.Max(1, logSeconds);
            double s = rows.Sum(r => r.Sim.RoleUnmitigated[(int)role]) / Math.Max(1, simSeconds);
            sb.AppendLine($"  {RoleName(role),-7} log {l,12:N0}  sim {s,12:N0}  sim/log {Ratio(s, l)}{(Within(s, l, DamageTolerance) ? "" : " *")}");
        }

        sb.AppendLine();
        sb.AppendLine("The tank's unmitigated damage taken a second by class (an ability with no slot by its log type):");
        foreach (var c in Enum.GetValues<EnemyDamageClass>())
        {
            double l = rows.Where(r => r.Log.Class == c && r.Log.Hits > 0).Sum(r => r.Log.RoleUnmitigated[(int)Role.Tank]) / Math.Max(1, logSeconds);
            double s = rows.Where(r => r.Sim.Class == c && r.Sim.Hits > 0).Sum(r => r.Sim.RoleUnmitigated[(int)Role.Tank]) / Math.Max(1, simSeconds);
            sb.AppendLine($"  {ClassName(c),-20} log {l,12:N0}  sim {s,12:N0}  sim/log {Ratio(s, l)}");
        }

        sb.AppendLine();
        sb.AppendLine("The damage with no creature of the sim (affix and environment sources, and the abilities of creatures with no slot), the log's:");
        sb.AppendLine("  source / ability                                  hits     unmitigated/s  share");
        foreach (var row in rows.Where(r => r.Log.Hits > 0 && r.Kind.Length > 0).OrderByDescending(r => r.LogShare))
        {
            sb.AppendLine($"  {Fit($"{row.Creature} / {row.Name} ({row.AbilityId}), {row.Kind}", 48)}  {row.Log.Hits,6}  {row.Log.Unmitigated / Math.Max(1, logSeconds),14:N0}  {row.LogShare,6:P1}");
        }

        sb.AppendLine();
        sb.AppendLine($"The rows outside a target, worst damage share first (an ability with {TargetShare:P0} of the log's damage or more: casts a minute within");
        sb.AppendLine($"{CastsTolerance:P0}, the hit within {HitTolerance:P0}, each role share within {RoleSharePoints * 100:F0} points, members a cast within {MembersTolerance}):");
        foreach (var row in rows.Where(r => r.Misses.Count > 0).OrderByDescending(r => r.LogShare))
        {
            string kind = row.Kind.Length > 0 ? $"{row.Kind}: " : "";
            sb.AppendLine($"  {row.LogShare,6:P1}  {Fit($"{row.Creature} / {row.Name} ({row.AbilityId})", 56)}  {kind}{string.Join(", ", row.Misses)}");
        }
        return sb.ToString();
    }

    private static string Side(EnemyAbilityTally t, double seconds, double share)
    {
        string casts = t.Casts > 0 ? CastsPerMinute(t, seconds).ToString("F2", CultureInfo.InvariantCulture) : "-";
        string first = t.FirstCasts.Count > 0 ? Spread(t.FirstCasts) : "-";
        string interval = t.Intervals.Count > 0 ? Spread(t.Intervals) : "-";
        string stopped = t.Begun > 0 ? StoppedShare(t).ToString("P0", CultureInfo.InvariantCulture) : "-";
        string dps = t.Stopped > 0 ? $"{DpsStoppedShare(t):P0} {(t.DpsStopSeconds.Count > 0 ? EnemyLog.Median(t.DpsStopSeconds).ToString("F2", CultureInfo.InvariantCulture) : "-")}" : "-";
        string members = t.HitCasts > 0 ? MembersACast(t).ToString("F2", CultureInfo.InvariantCulture) : "-";
        string roles = t.Hits > 0 ? string.Join(" ", Enum.GetValues<Role>().Select(r => $"{RoleShare(t, r),5:P0}")) : "  -     -     -  ";
        string hit = t.DirectHits.Count > 0 ? EnemyLog.Median(t.DirectHits).ToString("N0", CultureInfo.InvariantCulture) : "-";
        string periodic = t.PeriodicHits.Count > 0 ? EnemyLog.Median(t.PeriodicHits).ToString("N0", CultureInfo.InvariantCulture) : "-";
        return $"{casts,9}  {first,-16}  {interval,-23}  {stopped,7}  {dps,-12}  {members,7}  {roles}  {hit,9}  {periodic,9}  {share,6:P1}";
    }

    private static string Spread(List<double> values) =>
        $"{EnemyLog.Median(values):F1} [{EnemyLog.Percentile(values, 0.1):F1} {EnemyLog.Percentile(values, 0.9):F1}]";

    private static string Ratio(double value, double target) => target > 0 ? (value / target).ToString("F3", CultureInfo.InvariantCulture) : "-";

    private static string RoleName(Role role) => role switch
    {
        Role.Tank => "tank",
        Role.Healer => "healer",
        _ => "DPS",
    };

    private static string ClassName(EnemyDamageClass c) => c switch
    {
        EnemyDamageClass.PhysicalAutoAttack => "physical auto attack",
        EnemyDamageClass.Physical => "physical",
        _ => "magic",
    };

    private static string Fit(string text, int width) => text.Length > width ? text[..width] : text.PadRight(width);

    private static string Clock(double seconds) => $"{(int)(seconds / 60)}:{(int)(seconds % 60):00}";
}
