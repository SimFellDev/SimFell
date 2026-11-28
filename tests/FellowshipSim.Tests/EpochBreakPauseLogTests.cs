using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Aeona.Abilities;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Epoch Break's pause (1002613, a Health Override snapshot) against the combat logs, over the Aeona slices of data/fights.
/// While it is on the player, the health holds: a hit's <c>hitPoints</c> is the held health less the hit's <c>amount</c>, so
/// <c>hitPoints + amount</c> is the health the heal before it in the span reads (114 of 169 hits within 1% of max health),
/// and that health less H is it at none of them. The replay reads
/// a hit under the pause as <c>hitPoints + amount</c>, and Aeona's corrections go from 375 to 324. Without the fights it does
/// nothing.
/// </summary>
public class EpochBreakPauseLogTests(ITestOutputHelper output)
{
    [Fact]
    public async Task A_Hit_Under_The_Pause_Reads_The_Held_Health()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        int pauseId = LogIds.Effect(EpochBreak.MemberEffectId);
        int hits = 0, held = 0, lessH = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Aeona", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null)) continue;
                var events = script.Observations.Auras.Where(a => a.AbilityId == pauseId && a.Target.Id == playerId).OrderBy(a => a.Time).ToList();
                var heals = script.Observations.Heals.Where(h => h.Target == playerId && h.Hp != null).OrderBy(h => h.Time).ToList();
                for (int i = 0; i < events.Count; i++)
                {
                    if (!events[i].IsGain) continue;
                    double from = events[i].Time, to = events.Skip(i + 1).FirstOrDefault(a => a.IsLoss)?.Time ?? from + EpochBreak.AbilityDuration;
                    foreach (var hit in script.Observations.HitsTaken.Where(h => h.Time > from && h.Time < to && h.Hp != null && h.HealthAmount > 0 && h.Overkill <= 0))
                    {
                        // The heal before the hit in the span, with no hit between them.
                        var heal = heals.LastOrDefault(h => h.Time > from && h.Time < hit.Time);
                        if (heal == null || script.Observations.HitsTaken.Any(h => h.Time > heal.Time && h.Time < hit.Time)) continue;
                        hits++;
                        double hp = hit.Hp!.Value;
                        if (Math.Abs(hp + hit.HealthAmount - heal.Hp!.Value) <= 0.01 * (hit.MaxHp ?? 1)) held++;
                        double h = HitTakenPair.HealthLoss(hit, 0);
                        if (h > 0.02 * (hit.MaxHp ?? 1) && Math.Abs(hp + hit.HealthAmount - h - heal.Hp!.Value) <= 0.01 * (hit.MaxHp ?? 1)) lessH++;
                    }
                }
            }
        }
        output.WriteLine($"hits under the pause after a heal in the span: {hits}; hitPoints + amount at the heal's health within 1% of max: {held}; less H: {lessH}");
        if (hits == 0) return;
        Assert.Equal((169, 114, 0), (hits, held, lessH));
    }
}
