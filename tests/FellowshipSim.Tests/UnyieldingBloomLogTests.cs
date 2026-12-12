using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Sylvie;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class UnyieldingBloomLogTests(ITestOutputHelper output)
{
    private const int AbsorbLogId = 1_000_000 + UnyieldingBloom.AbsorbEffectId;

    private readonly record struct Pulse(double Time, double Expertise, double Intellect, double Outgoing);

    [Fact]
    public async Task A_First_Absorb_Is_Half_The_Overhealing_Times_One_Plus_Expertise()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var compared = 0;
        var within = 0;
        var withinWithoutExpertise = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Sylvie", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = (Sylvie)ReplayDriver.CreateHero(script);
                var pulses = new List<Pulse>();
                hero.HeartBloom.PulseHealed += (ctx, _, _) =>
                    pulses.Add(new Pulse(ctx.CurrentTime.TotalSeconds, hero.Expertise(ctx.CurrentTime), hero.PrimaryAttribute(ctx.CurrentTime), hero.OutgoingAbsorptionMultiplier(ctx.CurrentTime)));
                new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                var events = script.Observations.Absorbs.Where(a => a.AbilityId == AbsorbLogId && a.Source == playerId).ToList();
                for (var i = 0; i < events.Count; i++)
                {
                    var absorb = events[i];
                    if (absorb.Type != LogAuraType.ApplyBuff || absorb.Absorb is not > 0) continue;
                    var previous = events.Take(i).LastOrDefault(p => p.Target == absorb.Target);
                    if (previous != null && (previous.Type != LogAuraType.RemoveBuff || previous.Time > absorb.Time - 0.0015)) continue;
                    var overheal = script.Observations.Heals
                        .Where(h => h.Source == playerId && h.Target == absorb.Target && h.AbilityId == HeartBloom.AbilityId && Math.Abs(h.Time - absorb.Time) <= 0.0015)
                        .Sum(h => h.Overheal);
                    var pulse = pulses.Where(p => Math.Abs(p.Time - absorb.Time) <= 0.05).OrderBy(p => Math.Abs(p.Time - absorb.Time)).FirstOrDefault();
                    if (overheal <= 0 || pulse.Time == 0) continue;
                    var scale = 1.0 + pulse.Expertise;
                    if (absorb.Absorb.Value >= 0.99 * UnyieldingBloom.Constants.MaxAbsorbMainStatFraction * pulse.Intellect * scale * scale) continue;
                    var expected = UnyieldingBloom.Constants.OverhealScaler * overheal * scale * pulse.Outgoing;
                    compared++;
                    if (Math.Abs(absorb.Absorb.Value / expected - 1) <= 0.01) within++;
                    if (Math.Abs(absorb.Absorb.Value / (expected / scale) - 1) <= 0.01) withinWithoutExpertise++;
                }
            }
        }
        output.WriteLine($"first absorbs compared {compared}, within 1% of 0.5 x overheal x (1 + Expertise) {within}, of 0.5 x overheal {withinWithoutExpertise}");
        if (compared == 0) return;
        Assert.Equal(3593, compared);
        Assert.Equal(3558, within);
        Assert.Equal(0, withinWithoutExpertise);
    }
}
