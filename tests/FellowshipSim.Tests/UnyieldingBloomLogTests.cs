using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Sylvie;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Unyielding Bloom's absorb against the combat logs, over the Sylvie slices of data/fights. A first absorb on a player (the
/// player's last 1002172 event of the Sylvie's an earlier <c>removebuff</c>, or none) at a Heart Bloom pulse with overhealing on
/// that player is 0.5 × the pulse's overhealing × (1 + Expertise) × OutgoingAbsorptionMultiplier, each of the replayed Sylvie at
/// the pulse. A first absorb at the cap 10 × Intellect × (1 + Expertise) × (1 + Expertise) is out of the count. Of 2,316 first
/// absorbs, 2,286 are within 1% and none is within 1% of 0.5 × the overhealing. The 30 others are at a cap of another moment's
/// Intellect, or a few points apart on an absorb under 100, or 1.11 to 1.15 of it (8vb2pTAhFQRcktaD fight 2 at 200.537 s,
/// v8rhNxVc3PwDqzBA fight 4 at 11.656 s). Without the fights it does nothing.
/// </summary>
public class UnyieldingBloomLogTests(ITestOutputHelper output)
{
    private const int AbsorbLogId = 1_000_000 + UnyieldingBloom.AbsorbEffectId;

    [Fact]
    public async Task A_First_Absorb_Is_Half_The_Overhealing_Times_One_Plus_Expertise()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        int compared = 0, within = 0, withinWithoutExpertise = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Sylvie", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = (Sylvie)ReplayDriver.CreateHero(script);
                var pulses = new List<(double Time, double Expertise, double Intellect, double Outgoing)>();
                hero.HeartBloom.PulseHealed += (ctx, _, _) =>
                    pulses.Add((ctx.CurrentTime.TotalSeconds, hero.Expertise(ctx.CurrentTime), hero.PrimaryAttribute(ctx.CurrentTime), hero.OutgoingAbsorptionMultiplier(ctx.CurrentTime)));
                new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                var events = script.Observations.Absorbs.Where(a => a.AbilityId == AbsorbLogId && a.Source == playerId).ToList();
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    if (e.Type != "applybuff" || e.Absorb is not > 0) continue;
                    var previous = events.Take(i).LastOrDefault(p => p.Target == e.Target);
                    if (previous != null && (previous.Type != "removebuff" || previous.Time > e.Time - 0.0015)) continue;
                    double overheal = script.Observations.Heals
                        .Where(h => h.Source == playerId && h.Target == e.Target && h.AbilityId == HeartBloom.AbilityId && Math.Abs(h.Time - e.Time) <= 0.0015)
                        .Sum(h => h.Overheal);
                    var pulse = pulses.Where(p => Math.Abs(p.Time - e.Time) <= 0.05).OrderBy(p => Math.Abs(p.Time - e.Time)).FirstOrDefault();
                    if (overheal <= 0 || pulse.Time == 0) continue;
                    double scale = 1.0 + pulse.Expertise;
                    if (e.Absorb.Value >= 0.99 * UnyieldingBloom.Constants.MaxAbsorbMainStatFraction * pulse.Intellect * scale * scale) continue;
                    double expected = UnyieldingBloom.Constants.OverhealScaler * overheal * scale * pulse.Outgoing;
                    compared++;
                    if (Math.Abs(e.Absorb.Value / expected - 1) <= 0.01) within++;
                    if (Math.Abs(e.Absorb.Value / (expected / scale) - 1) <= 0.01) withinWithoutExpertise++;
                }
            }
        }
        output.WriteLine($"first absorbs compared {compared}, within 1% of 0.5 x overheal x (1 + Expertise) {within}, of 0.5 x overheal {withinWithoutExpertise}");
        if (compared == 0) return;
        Assert.Equal(2316, compared);
        Assert.Equal(2286, within);
        Assert.Equal(0, withinWithoutExpertise);
    }
}
