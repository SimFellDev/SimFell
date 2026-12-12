using FellowshipSim.Core.Heroes.Vigour;
using FellowshipSim.Core.Heroes.Vigour.Abilities;
using FellowshipSim.Core.Heroes.Vigour.Talents;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class MeticulousRunesmithLogTests(ITestOutputHelper output)
{
    private readonly record struct HealSample(double Time, double Expertise, double Intellect);

    private const int AbsorbLogId = 1_000_000 + MeticulousRunesmith.AbsorbEffectId;

    [Fact]
    public async Task A_Shield_Is_Half_The_Heal_And_An_Added_Shield_Stops_At_Nine_Intellect_Times_One_Plus_Expertise()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var bigHalf = 0;
        var bigAtCap = 0;
        var bigAtHalf = 0;
        var first = 0;
        var firstWithin = 0;
        var added = 0;
        var addedAtCap = 0;
        var addedAboveCap = 0;
        var addedAboveIntellectCap = 0;
        var aboveCapHalf = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Vigour", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = (Vigour)ReplayDriver.CreateHero(script);
                var heals = new List<HealSample>();
                hero.DawnbreakerOrb.Healed += (ctx, _, _) =>
                    heals.Add(new(ctx.CurrentTime.TotalSeconds, hero.Expertise(ctx.CurrentTime), hero.PrimaryAttribute(ctx.CurrentTime)));
                new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                var events = script.Observations.Absorbs.Where(a => a.AbilityId == AbsorbLogId && a.Source == playerId).ToList();
                for (var i = 0; i < events.Count; i++)
                {
                    var absorb = events[i];
                    if (absorb.Type != LogAuraType.ApplyBuff || absorb.Absorb is not > 0) continue;
                    var rawHeal = script.Observations.Heals
                        .Where(h => h.Source == playerId && h.Target == absorb.Target && h.AbilityId == DawnbreakerOrb.AbilityId && Math.Abs(h.Time - absorb.Time) <= 0.0015)
                        .Sum(h => h.Raw);
                    var heal = heals.Where(p => Math.Abs(p.Time - absorb.Time) <= 0.1).OrderBy(p => Math.Abs(p.Time - absorb.Time)).FirstOrDefault();
                    if (rawHeal <= 0 || heal.Time == 0) continue;
                    var previous = events.Take(i).LastOrDefault(p => p.Target == absorb.Target);
                    if (previous == null || (previous.Type == LogAuraType.RemoveBuff && previous.Time < absorb.Time - 0.0015))
                    {
                        first++;
                        if (Math.Abs(absorb.Absorb.Value / (MeticulousRunesmith.Constants.HealToAbsorbScaler * rawHeal) - 1) <= 0.01) firstWithin++;
                        continue;
                    }
                    var intellectCap = MeticulousRunesmith.Constants.AbsorbValueIntellectLimit * heal.Intellect;
                    var cap = intellectCap * (1.0 + heal.Expertise);
                    added++;
                    if (Math.Abs(absorb.Absorb.Value / cap - 1) <= 0.01) addedAtCap++;
                    else if (absorb.Absorb.Value > cap * 1.01) { addedAboveCap++; if (Math.Abs(absorb.Absorb.Value / (MeticulousRunesmith.Constants.HealToAbsorbScaler * rawHeal) - 1) <= 0.01) aboveCapHalf++; }
                    if (absorb.Absorb.Value > intellectCap * 1.01) addedAboveIntellectCap++;
                    if (0.5 * rawHeal > cap * 1.01) { bigHalf++; if (Math.Abs(absorb.Absorb.Value / cap - 1) <= 0.01) bigAtCap++; else if (Math.Abs(absorb.Absorb.Value / (0.5 * rawHeal) - 1) <= 0.01) bigAtHalf++; }
                }
            }
        }
        output.WriteLine($"first {first}, within 1% of half the heal {firstWithin}; added {added}, at 9 x Intellect x (1 + Expertise) {addedAtCap}, above it {addedAboveCap} (half the heal {aboveCapHalf}), above 9 x Intellect {addedAboveIntellectCap}");
        output.WriteLine($"half above cap {bigHalf}: log at cap {bigAtCap}, at half {bigAtHalf}");
        if (first == 0) return;
        Assert.Equal(4729, first);
        Assert.Equal(4725, firstWithin);
        Assert.Equal(7552, bigHalf);
        Assert.Equal(7313, bigAtCap);
        Assert.Equal(11, bigAtHalf);
        Assert.Equal(17741, added);
        Assert.Equal(16391, addedAtCap);
        Assert.Equal(314, addedAboveCap);
        Assert.Equal(11, aboveCapHalf);
        Assert.Equal(17582, addedAboveIntellectCap);
    }
}
