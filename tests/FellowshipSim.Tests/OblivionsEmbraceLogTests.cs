using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Aeona.Talents;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class OblivionsEmbraceLogTests(ITestOutputHelper output)
{
    private readonly record struct HealSample(double Time, double Expertise);

    private const int AbsorbLogId = 1_000_000 + OblivionsEmbrace.AbsorbEffectId;

    [Fact]
    public async Task A_Running_Shield_Stops_At_Its_Max_Health_Share_Times_One_Plus_Expertise()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var added = 0;
        var atCap = 0;
        var aboveCap = 0;
        var aboveHealthShare = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Aeona", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = (Aeona)ReplayDriver.CreateHero(script);
                var heals = new List<HealSample>();
                hero.OnHealingDone += (_, ability, _, ctx) =>
                {
                    if (ability == hero.Oblivion) heals.Add(new(ctx.CurrentTime.TotalSeconds, hero.Expertise(ctx.CurrentTime)));
                };
                new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                var events = script.Observations.Absorbs.Where(a => a.AbilityId == AbsorbLogId && a.Source == playerId).ToList();
                for (var i = 0; i < events.Count; i++)
                {
                    var absorb = events[i];
                    if (absorb.Type != LogAuraType.ApplyBuff || absorb.Absorb is not > 0) continue;
                    var previous = events.Take(i).LastOrDefault(p => p.Target == absorb.Target);
                    if (previous == null || (previous.Type == LogAuraType.RemoveBuff && previous.Time < absorb.Time - 0.0015)) continue;
                    var logHeal = script.Observations.Heals.FirstOrDefault(h => h.Source == playerId && h.Target == absorb.Target
                        && h.AbilityName == hero.Oblivion.Name && Math.Abs(h.Time - absorb.Time) <= 0.0015 && h.MaxHp is > 0);
                    var heal = heals.Where(p => Math.Abs(p.Time - absorb.Time) <= 0.05).OrderBy(p => Math.Abs(p.Time - absorb.Time)).FirstOrDefault();
                    if (logHeal == null || heal.Time == 0) continue;
                    var share = OblivionsEmbrace.Constants.MaxHealthBasedAbsorbLimit * logHeal.MaxHp!.Value;
                    var cap = share * (1.0 + heal.Expertise);
                    added++;
                    if (Math.Abs(absorb.Absorb.Value / cap - 1) <= 0.01) atCap++;
                    else if (absorb.Absorb.Value > cap * 1.01) aboveCap++;
                    if (absorb.Absorb.Value > share * 1.01) aboveHealthShare++;
                }
            }
        }
        output.WriteLine($"running shields {added}, at 0.15 x max health x (1 + Expertise) {atCap}, above it {aboveCap}, above 0.15 x max health {aboveHealthShare}");
        if (added == 0) return;
        Assert.Equal(56405, added);
        Assert.Equal(27527, atCap);
        Assert.Equal(452, aboveCap);
        Assert.Equal(35616, aboveHealthShare);
    }
}
