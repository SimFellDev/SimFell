using FellowshipSim.Core.APL;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Sims of three imported Helena fights of dungeons with a merged WP16 run (Cithrel's Fall, Empyrean Sands), each with the
/// log's party, against the log's rates. With <c>HELENA_TANK_REPORT</c> set, it writes the rates to
/// <c>data/research/tank-healer/wp14-helena/&lt;label&gt;.txt</c> (<c>HELENA_TANK_REPORT</c> is the label). Without the
/// files it does nothing.
/// </summary>
public class HelenaTankFightTests(ITestOutputHelper output)
{
    /// <summary>The fights: the whole-fight file, Helena's actor ID, the dungeon.</summary>
    public static readonly (string Fight, int Player, string Dungeon)[] Fights =
    [
        ("Prvc4XmbdHBaVRKy_fight12", 2, "Cithrel's Fall"),
        ("xkGbdm8aNDwTcgjF_fight17", 2, "Cithrel's Fall"),
        ("xkGbdm8aNDwTcgjF_fight2", 2, "Empyrean Sands"),
    ];

    private const int Iterations = 500;
    private const int Threads = 4;

    private static string FightPath(string name) => Path.Combine(TestPaths.RepositoryRoot, "data", "fights", name + ".raw.json");

    [Fact]
    public void Report()
    {
        if (Environment.GetEnvironmentVariable("HELENA_TANK_REPORT") is not { Length: > 0 } label) return;
        int iterations = int.TryParse(Environment.GetEnvironmentVariable("HELENA_TANK_ITERATIONS"), out int n) ? n : Iterations;
        var lines = new List<string> { $"label {label}, {iterations} fights a file at {Threads} threads" };
        foreach (var (fight, player, dungeon) in Fights)
        {
            string whole = FightPath(fight), slice = FightPath($"{fight}_p{player}");
            if (!File.Exists(whole) || !File.Exists(slice)) continue;
            var log = HelenaTankFights.Log(slice, player);
            var (sim, result) = HelenaTankFights.Sim(whole, player, DefaultActionLists.Read("Helena", DefaultActionLists.DefaultName)!, iterations, Threads);
            lines.Add($"{fight} ({dungeon})");
            var logAmount = HelenaTankFights.Log(slice, player, amountIsHealth: true);
            lines.Add($"  log, L = sum of max(amount - absorbed, 0): {log}");
            lines.Add($"  log, L = sum of amount: {logAmount}");
            lines.Add($"  sim: {sim}");
            lock (HelenaTankFights.HitsByTier)
            {
                long all = HelenaTankFights.HitsByTier.Values.Sum();
                lines.Add("  sim hits by Toughness tier: " + string.Join(", ", HelenaTankFights.HitsByTier.OrderBy(t => t.Key).Select(t => $"{t.Key} {100.0 * t.Value / all:F1}%")));
                HelenaTankFights.HitsByTier.Clear();
            }
            double logUnmitigated = HelenaTankFights.LogUnmitigatedDtps(slice, player);
            lines.Add($"  unmitigated damage taken a second: log {logUnmitigated:F0}, sim {result.MeanUnmitigatedDtps ?? 0:F0}, sim/log {(result.MeanUnmitigatedDtps ?? 0) / logUnmitigated:F3}");
            lines.Add($"  sim/log with L = sum of amount: external healing required / net damage {sim.NetDamage / logAmount.NetDamage:F3}, DTPS {sim.Dtps / logAmount.Dtps:F3}");
            lines.Add($"  sim/log with L = sum of max(amount - absorbed, 0): external healing required / net damage {sim.NetDamage / log.NetDamage:F3}, DTPS {sim.Dtps / log.Dtps:F3}, " +
                $"raw self-healing {sim.RawSelfHealing / log.RawSelfHealing:F3}, own absorbed {sim.OwnAbsorbed / log.OwnAbsorbed:F3}, DPS {sim.Dps / log.Dps:F3}");
        }
        foreach (var line in lines) output.WriteLine(line);
        string folder = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "wp14-helena");
        Directory.CreateDirectory(folder);
        File.WriteAllLines(Path.Combine(folder, label + ".txt"), lines);
    }

    /// <summary>The defensive abilities whose lines the training check takes out of the default list.</summary>
    private static readonly string[] DefensiveLines = ["shields_up", "iron_wall", "grand_melee", "hold_the_line"];

    /// <summary>
    /// Training fights of 300 s of the Helena of Prvc4XmbdHBaVRKy fight 12 (its <c>combatantinfo</c> build), 500 fights at 4
    /// threads, against the Tanking Dummy and against <c>enemy=pattern</c>: the default list casts Shields Up and Hold the Line
    /// Iron Wall and Grand Melee against the pattern, and its external healing required is lower than the
    /// same fights' with the defensive abilities' lines taken out.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Training_Fight_Casts_The_Defensive_Abilities_And_Needs_Less_External_Healing(bool pattern)
    {
        var (fight, player, _) = Fights[0];
        string whole = FightPath(fight);
        if (!File.Exists(whole)) return;
        string list = DefaultActionLists.Read("Helena", DefaultActionLists.DefaultName)!;
        string without = string.Join('\n', list.Split('\n').Where(l => !DefensiveLines.Any(d => l.StartsWith($"actions+=/{d}", StringComparison.Ordinal))));
        var with = HelenaTankFights.Training(whole, player, list, pattern, Iterations, Threads);
        var bare = HelenaTankFights.Training(whole, player, without, pattern, Iterations, Threads);
        output.WriteLine($"{(pattern ? "enemy=pattern" : "Tanking Dummy")}: with the defensive lines {with}");
        output.WriteLine($"  without them: {bare}");
        Assert.True(with.CastsAMinute.GetValueOrDefault(ShieldsUpId) > 0);
        Assert.True(with.CastsAMinute.GetValueOrDefault(HoldTheLineId) > 0);
        if (pattern)
        {
            Assert.True(with.CastsAMinute.GetValueOrDefault(IronWallId) > 0);
            Assert.True(with.CastsAMinute.GetValueOrDefault(GrandMeleeId) > 0);
        }
        Assert.Equal(0, bare.CastsAMinute.GetValueOrDefault(ShieldsUpId));
        Assert.True(with.NetDamage < bare.NetDamage, $"external healing required {with.NetDamage:F0} with, {bare.NetDamage:F0} without");
    }

    private const int ShieldsUpId = Core.Heroes.Helena.Abilities.ShieldsUp.AbilityId;
    private const int HoldTheLineId = Core.Heroes.Helena.Abilities.HoldTheLine.AbilityId;
    private const int IronWallId = Core.Heroes.Helena.Abilities.IronWall.AbilityId;
    private const int GrandMeleeId = Core.Heroes.Helena.Abilities.GrandMelee.AbilityId;
}
