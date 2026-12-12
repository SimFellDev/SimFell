using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Heroes.Meiko.Talents;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class LashingStormkickHealLogTests(ITestOutputHelper output)
{
    [Fact]
    public async Task A_Kicks_Heal_Is_Half_Of_All_Its_Hits_Raised_By_The_Mystic()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var logHeals = 0;
        var fittingAtFour = 0;
        var fittingAtTwo = 0;
        var paired = 0;
        var engineOnly = 0;
        var pairedWithin = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Meiko", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = ReplayDriver.CreateHero(script);
                var kick = hero.Abilities.OfType<LashingStormkick>().Single();
                var share = LashingStormkick.HealDamageShare * hero.AbilityHealMultiplier(kick, SimTime.Zero);
                var kicks = script.Observations.Damage.Where(d => d.AbilityId is LashingStormkick.AbilityId or PerfectStorm.DamageId).ToList();
                foreach (var heal in script.Observations.Heals.Where(h => h.AbilityId == LashingStormkick.AbilityId && h.Source == playerId && h.Target == playerId))
                {
                    logHeals++;
                    double Within(double seconds) => kicks.Where(k => k.Time <= heal.Time + 0.0005 && k.Time >= heal.Time - seconds).Sum(k => k.Amount);
                    if (Math.Abs(heal.Raw / (share * Within(0.004)) - 1) < 0.01) fittingAtFour++;
                    if (Math.Abs(heal.Raw / (share * Within(0.002)) - 1) < 0.01) fittingAtTwo++;
                }
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (var pair in result.Heals.Where(h => h.Id == LashingStormkick.AbilityId && h.Target == playerId))
                {
                    if (pair.Log == null) { engineOnly++; continue; }
                    paired++;
                    if (Math.Abs(pair.Engine.Raw / pair.Log.Raw - 1) < 0.01) pairedWithin++;
                }
            }
        }
        output.WriteLine($"log heals {logHeals}: half the hits of 4 ms {fittingAtFour}, of 2 ms {fittingAtTwo}; replay pairs {paired}, engine only {engineOnly}, within 1% {pairedWithin}");
        if (logHeals == 0) return;
        Assert.Equal(2890, logHeals);
        Assert.Equal(2849, fittingAtFour);
        Assert.Equal(2669, fittingAtTwo);
        Assert.Equal(2883, paired);
        Assert.Equal(3, engineOnly);
        Assert.Equal(2875, pairedWithin);
    }
}
