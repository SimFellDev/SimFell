using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Aeona.Abilities;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class EpochBreakPauseLogTests(ITestOutputHelper output)
{
    [Fact]
    public async Task A_Hit_Under_The_Pause_Reads_The_Held_Health()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var pauseId = LogIds.Effect(EpochBreak.MemberEffectId);
        var hits = 0;
        var held = 0;
        var heldLessLoss = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Aeona", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null)) continue;
                var events = script.Observations.Auras.Where(a => a.AbilityId == pauseId && a.Target.Id == playerId).OrderBy(a => a.Time).ToList();
                var heals = script.Observations.Heals.Where(h => h.Target == playerId && h.Hp != null).OrderBy(h => h.Time).ToList();
                for (var i = 0; i < events.Count; i++)
                {
                    if (!events[i].IsGain) continue;
                    var from = events[i].Time;
                    var to = events.Skip(i + 1).FirstOrDefault(a => a.IsLoss)?.Time ?? from + EpochBreak.AbilityDuration;
                    foreach (var hit in script.Observations.HitsTaken.Where(h => h.Time > from && h.Time < to && h.Hp != null && h.HealthAmount > 0 && h.Overkill <= 0))
                    {
                        var heal = heals.LastOrDefault(h => h.Time > from && h.Time < hit.Time);
                        if (heal == null || script.Observations.HitsTaken.Any(h => h.Time > heal.Time && h.Time < hit.Time)) continue;
                        hits++;
                        var hp = hit.Hp!.Value;
                        if (Math.Abs(hp + hit.HealthAmount - heal.Hp!.Value) <= 0.01 * (hit.MaxHp ?? 1)) held++;
                        var healthLoss = HitTakenPair.HealthLoss(hit, 0);
                        if (healthLoss > 0.02 * (hit.MaxHp ?? 1) && Math.Abs(hp + hit.HealthAmount - healthLoss - heal.Hp!.Value) <= 0.01 * (hit.MaxHp ?? 1)) heldLessLoss++;
                    }
                }
            }
        }
        output.WriteLine($"hits under the pause after a heal in the span: {hits}; hitPoints + amount at the heal's health within 1% of max: {held}; less H: {heldLessLoss}");
        if (hits == 0) return;
        Assert.Equal(169, hits);
        Assert.Equal(114, held);
        Assert.Equal(0, heldLessLoss);
    }
}
