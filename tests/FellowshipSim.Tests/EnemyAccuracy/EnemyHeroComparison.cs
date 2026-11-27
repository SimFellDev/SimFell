using System.Text;
using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// Each fight's enemies in its tank-hero sim beside its sim with another role's member as the hero
/// (<see cref="EnemyAccuracyMeasure.Run(string?, string, int, int, IEnumerable{string}, string, Action{string}, Role)"/>),
/// ability by ability: casts a minute, members a cast, the median hit and the unmitigated damage a second on each role's
/// member. The rows are the abilities with <see cref="EnemyAccuracyReport.TargetShare"/> of either sim's unmitigated damage
/// on a role or more, and the fight's totals by role close each fight's table.
/// </summary>
public static class EnemyHeroComparison
{
    /// <summary>The share of an ability's unmitigated damage a second on a role at which the two sims are alike.</summary>
    public const double TargetShare = 0.05;

    /// <summary>One ability of one fight in both sims.</summary>
    public sealed record Row(string Creature, int AbilityId, string Name, EnemyAbilityTally Tank, double TankCreatureSeconds,
        EnemyAbilityTally Other, double OtherCreatureSeconds);

    /// <summary>The rows of one fight: every ability of either sim, the tank-hero sim's damage share first.</summary>
    public static List<Row> Rows(EnemySideTally tank, EnemySideTally other)
    {
        var rows = new List<Row>();
        foreach (int creatureId in tank.Creatures.Keys.Union(other.Creatures.Keys))
        {
            var t = tank.Creatures.GetValueOrDefault(creatureId) ?? new EnemyCreatureTally();
            var o = other.Creatures.GetValueOrDefault(creatureId) ?? new EnemyCreatureTally();
            string creature = t.Name.Length > 0 ? t.Name : o.Name;
            foreach (int abilityId in t.Abilities.Keys.Union(o.Abilities.Keys))
            {
                var ta = t.Abilities.GetValueOrDefault(abilityId) ?? new EnemyAbilityTally();
                var oa = o.Abilities.GetValueOrDefault(abilityId) ?? new EnemyAbilityTally();
                rows.Add(new Row(creature, abilityId, ta.Name.Length > 0 ? ta.Name : oa.Name, ta, t.Seconds, oa, o.Seconds));
            }
        }
        return rows.OrderByDescending(r => r.Tank.Unmitigated).ToList();
    }

    /// <summary>Unmitigated damage a second on <paramref name="role"/>'s members, each member alike: summed over the role.</summary>
    public static double PerSecond(EnemyAbilityTally ability, Role role, double seconds) =>
        seconds > 0 ? ability.RoleUnmitigated[(int)role] / seconds : 0;

    public static string Format(Role heroRole, int iterations, IReadOnlyList<EnemyAccuracyFight> tankFights, IReadOnlyList<EnemyAccuracyFight> otherFights)
    {
        string role = heroRole.ToString().ToLowerInvariant();
        var sb = new StringBuilder();
        sb.AppendLine();
        sb.AppendLine($"Each fight's tank-hero sim (T) beside its {role}-hero sim (H), the abilities with {EnemyAccuracyReport.TargetShare:P0} of T's or H's unmitigated");
        sb.AppendLine($"damage on a role or more. Casts a minute over the creature's minutes in combat; members a cast; the median direct hit; unmitigated damage a second on");
        sb.AppendLine($"the tank, the healer and the DPS heroes (both DPS members summed), and H / T. '*' marks a role's H / T outside {TargetShare:P0}.");
        var total = (Tank: new double[3], Other: new double[3], TankSeconds: 0.0, OtherSeconds: 0.0);
        foreach (var other in otherFights)
        {
            var tank = tankFights.First(f => f.Name == other.Name);
            double ts = tank.Sim.Seconds, os = other.Sim.Seconds;
            total.TankSeconds += ts;
            total.OtherSeconds += os;
            sb.AppendLine();
            sb.AppendLine($"{other.Name}: difficulty {other.Level}, tank {tank.TankHero}; sim mean {ts / Math.Max(1, iterations):F1} s (T) and {os / Math.Max(1, iterations):F1} s (H);"
                + $" enemies' minutes in combat a sim fight {tank.Sim.Creatures.Values.Sum(c => c.Seconds) / Math.Max(1, iterations) / 60:F1} (T) and {other.Sim.Creatures.Values.Sum(c => c.Seconds) / Math.Max(1, iterations) / 60:F1} (H)");
            long autos = tank.Sim.Creatures.Values.Sum(c => c.AutoCasts), slowed = tank.Sim.Creatures.Values.Sum(c => c.SlowedAutoCasts);
            double f = autos > 0 ? (double)slowed / autos : 0;
            sb.AppendLine($"  T: {f:P1} of the auto attacks of enemies with no crowd control immunity under an AttackSpeed below 1, so {SlowTimeShare(f):F3} of"
                + " their time in combat under Al'zerac's Shackle's Slow");
            sb.AppendLine($"  {"creature / ability",-44} casts/min T      H  members T    H  hit T        H         tank T       H  H/T     healer T     H  H/T     DPS T       H  H/T");
            var rows = Rows(tank.Sim, other.Sim);
            var sums = (Tank: new double[3], Other: new double[3]);
            foreach (var row in rows)
            {
                for (int i = 0; i < 3; i++)
                {
                    sums.Tank[i] += PerSecond(row.Tank, (Role)i, ts);
                    sums.Other[i] += PerSecond(row.Other, (Role)i, os);
                }
            }
            foreach (var row in rows)
            {
                if (!Enumerable.Range(0, 3).Any(i => sums.Tank[i] > 0 && PerSecond(row.Tank, (Role)i, ts) / sums.Tank[i] >= EnemyAccuracyReport.TargetShare
                    || sums.Other[i] > 0 && PerSecond(row.Other, (Role)i, os) / sums.Other[i] >= EnemyAccuracyReport.TargetShare)) continue;
                sb.Append($"  {Fit($"{row.Creature} / {row.Name} ({row.AbilityId})", 44)}");
                sb.Append($" {CastsPerMinute(row.Tank, row.TankCreatureSeconds),11:F2} {CastsPerMinute(row.Other, row.OtherCreatureSeconds),6:F2}");
                sb.Append($" {Members(row.Tank),9:F2} {Members(row.Other),4:F2}");
                sb.Append($" {Median(row.Tank.DirectHits),7:N0} {Median(row.Other.DirectHits),8:N0}");
                for (int i = 0; i < 3; i++)
                {
                    sb.Append(RoleColumns(PerSecond(row.Tank, (Role)i, ts), PerSecond(row.Other, (Role)i, os)));
                }
                sb.AppendLine();
            }
            sb.Append($"  {"every ability",-44} {"",11} {"",6} {"",9} {"",4} {"",7} {"",8}");
            for (int i = 0; i < 3; i++)
            {
                sb.Append(RoleColumns(sums.Tank[i], sums.Other[i]));
                total.Tank[i] += sums.Tank[i] * ts;
                total.Other[i] += sums.Other[i] * os;
            }
            sb.AppendLine();
            for (int i = 0; i < 3; i++)
            {
                var role_ = (Role)i;
                var largest = rows.Select(r => (Row: r, Gap: PerSecond(r.Other, role_, os) - PerSecond(r.Tank, role_, ts)))
                    .OrderByDescending(g => Math.Abs(g.Gap)).Take(3).Where(g => Math.Abs(g.Gap) >= 1).ToList();
                if (largest.Count == 0) continue;
                sb.AppendLine($"  largest H − T on the {role_.ToString().ToLowerInvariant()}: "
                    + string.Join("; ", largest.Select(g => $"{g.Row.Creature} / {g.Row.Name} ({g.Row.AbilityId}) {g.Gap:+#,0;-#,0}")));
            }
        }
        sb.AppendLine();
        sb.Append($"Every fight, unmitigated damage a second:");
        for (int i = 0; i < 3; i++)
        {
            double t = total.TankSeconds > 0 ? total.Tank[i] / total.TankSeconds : 0, o = total.OtherSeconds > 0 ? total.Other[i] / total.OtherSeconds : 0;
            sb.Append($"  {((Role)i).ToString().ToLowerInvariant()} T {t:N0} H {o:N0} H/T {Ratio(o, t):F3}{Mark(o, t)}");
        }
        sb.AppendLine();
        return sb.ToString();
    }

    /// <summary>
    /// The share of time under Slow that has <paramref name="slowedCastShare"/> of the auto attacks cast under it: an auto
    /// attack casts at its attack speed, 0.6 under Slow, so the share f of casts is 0.6 s / (0.6 s + 1 − s) of a time share s.
    /// </summary>
    public static double SlowTimeShare(double slowedCastShare) =>
        slowedCastShare / (AlzeracsShackle.SlowAttackSpeedMultiplier + (1 - AlzeracsShackle.SlowAttackSpeedMultiplier) * slowedCastShare);

    private static string RoleColumns(double tank, double other) => $" {tank,9:N0} {other,8:N0} {Ratio(other, tank),5:F2}{Mark(other, tank)}";

    private static double Ratio(double other, double tank) => tank > 0 ? other / tank : 0;

    private static string Mark(double other, double tank) => tank > 0 && Math.Abs(other / tank - 1) > TargetShare ? "*" : " ";

    private static double CastsPerMinute(EnemyAbilityTally ability, double creatureSeconds) => creatureSeconds > 0 ? ability.Casts / (creatureSeconds / 60) : 0;

    private static double Members(EnemyAbilityTally ability) => ability.HitCasts > 0 ? (double)ability.HitCastMembers / ability.HitCasts : 0;

    private static double Median(List<double> values)
    {
        if (values.Count == 0) return 0;
        var sorted = values.Order().ToList();
        return sorted[sorted.Count / 2];
    }

    private static string Fit(string text, int width) => text.Length <= width ? text.PadRight(width) : text[..width];
}
