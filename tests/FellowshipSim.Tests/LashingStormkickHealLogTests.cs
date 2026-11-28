using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Heroes.Meiko.Talents;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Lashing Stormkick's heal (1106) against the combat logs, over the Meiko slices of data/fights. A kick's hits straddle up
/// to 3 ms, and its one heal on Meiko is at the last of them: of the 3,767 heals, 3,715 are 0.5 × the summed <c>amount</c>
/// of the kick hits (1106 and 2310) in the 4 ms up to the heal within 1%, and 3,295 with the hits of the 2 ms up to it. The
/// exact replay's heal waits for the kick's hits that land after the kick (<see cref="LashingStormkick.ReplayHealGatherSeconds"/>):
/// 3,753 of its heals pair with a log heal, 11 have none, and 3,734 pairs are within 1% of the log's. Without the fights it
/// does nothing.
/// </summary>
public class LashingStormkickHealLogTests(ITestOutputHelper output)
{
    [Fact]
    public async Task A_Kicks_Heal_Is_Half_Of_All_Its_Hits()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        int logHeals = 0, fitting = 0, fitting2 = 0, paired = 0, engineOnly = 0, pairedWithin = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Meiko", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var kicks = script.Observations.Damage.Where(d => d.AbilityId is LashingStormkick.AbilityId or PerfectStorm.DamageId).ToList();
                foreach (var heal in script.Observations.Heals.Where(h => h.AbilityId == LashingStormkick.AbilityId && h.Source == playerId && h.Target == playerId))
                {
                    logHeals++;
                    double Within(double seconds) => kicks.Where(k => k.Time <= heal.Time + 0.0005 && k.Time >= heal.Time - seconds).Sum(k => k.Amount);
                    if (Math.Abs(heal.Raw / (LashingStormkick.HealDamageShare * Within(0.004)) - 1) < 0.01) fitting++;
                    if (Math.Abs(heal.Raw / (LashingStormkick.HealDamageShare * Within(0.002)) - 1) < 0.01) fitting2++;
                }
                var hero = ReplayDriver.CreateHero(script);
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (var pair in result.Heals.Where(h => h.Id == LashingStormkick.AbilityId && h.Target == playerId))
                {
                    if (pair.Log == null) { engineOnly++; continue; }
                    paired++;
                    if (Math.Abs(pair.Engine.Raw / pair.Log.Raw - 1) < 0.01) pairedWithin++;
                }
            }
        }
        output.WriteLine($"log heals {logHeals}: half the hits of 4 ms {fitting}, of 2 ms {fitting2}; replay pairs {paired}, engine only {engineOnly}, within 1% {pairedWithin}");
        if (logHeals == 0) return;
        Assert.Equal((3767, 3715, 3295), (logHeals, fitting, fitting2));
        Assert.Equal((3753, 11, 3734), (paired, engineOnly, pairedWithin));
    }
}
