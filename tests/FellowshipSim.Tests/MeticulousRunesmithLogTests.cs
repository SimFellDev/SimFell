using FellowshipSim.Core.Heroes.Vigour;
using FellowshipSim.Core.Heroes.Vigour.Abilities;
using FellowshipSim.Core.Heroes.Vigour.Talents;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Meticulous Runesmith's shield against the combat logs, over the Vigour slices of data/fights. Each <c>applybuff</c> of
/// effect 2289 by the Vigour at a Dawnbreaker Orb heal on that player: a first shield (the player's last 1002289 event of the
/// Vigour's an earlier <c>removebuff</c>, or none) is 0.5 × the heal's <c>amount</c> + <c>overheal</c>; a shield added to
/// one running is at most 9 × Intellect × (1 + Expertise), each of the replayed Vigour at the heal. Of 4,729 first shields,
/// 4,725 are half the heal within 1%. Of 17,741 added shields, 14,455 are at 9 × Intellect × (1 + Expertise) within 1% and
/// 17,586 above 9 × Intellect; 2,293 are above the cap, most by 3% or 10% (an Intellect aura of the log's), and 65 of them
/// are half the heal. Of the 7,654 added shields whose half of the heal is above the cap, 6,424 are at the cap and 65 at
/// the half. Without the fights it does nothing.
/// </summary>
public class MeticulousRunesmithLogTests(ITestOutputHelper output)
{
    private const int AbsorbLogId = 1_000_000 + MeticulousRunesmith.AbsorbEffectId;

    [Fact]
    public async Task A_Shield_Is_Half_The_Heal_And_An_Added_Shield_Stops_At_Nine_Intellect_Times_One_Plus_Expertise()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        int bigHalf = 0, bigAtCap = 0, bigAtHalf = 0; int first = 0, firstWithin = 0, added = 0, addedAtCap = 0, addedAboveCap = 0, addedAboveIntellectCap = 0, aboveCapHalf = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Vigour", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = (Vigour)ReplayDriver.CreateHero(script);
                var heals = new List<(double Time, double Expertise, double Intellect)>();
                hero.DawnbreakerOrb.Healed += (ctx, _, _) =>
                    heals.Add((ctx.CurrentTime.TotalSeconds, hero.Expertise(ctx.CurrentTime), hero.PrimaryAttribute(ctx.CurrentTime)));
                new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                var events = script.Observations.Absorbs.Where(a => a.AbilityId == AbsorbLogId && a.Source == playerId).ToList();
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    if (e.Type != "applybuff" || e.Absorb is not > 0) continue;
                    double raw0 = script.Observations.Heals
                        .Where(h => h.Source == playerId && h.Target == e.Target && h.AbilityId == DawnbreakerOrb.AbilityId && Math.Abs(h.Time - e.Time) <= 0.0015)
                        .Sum(h => h.Raw);
                    var heal = heals.Where(p => Math.Abs(p.Time - e.Time) <= 0.1).OrderBy(p => Math.Abs(p.Time - e.Time)).FirstOrDefault();
                    if (raw0 <= 0 || heal.Time == 0) continue;
                    var previous = events.Take(i).LastOrDefault(p => p.Target == e.Target);
                    if (previous == null || (previous.Type == "removebuff" && previous.Time < e.Time - 0.0015))
                    {
                        first++;
                        if (Math.Abs(e.Absorb.Value / (MeticulousRunesmith.Constants.HealToAbsorbScaler * raw0) - 1) <= 0.01) firstWithin++;
                        continue;
                    }
                    double intellectCap = MeticulousRunesmith.Constants.AbsorbValueIntellectLimit * heal.Intellect;
                    double cap = intellectCap * (1.0 + heal.Expertise);
                    added++;
                    if (Math.Abs(e.Absorb.Value / cap - 1) <= 0.01) addedAtCap++;
                    else if (e.Absorb.Value > cap * 1.01) { addedAboveCap++; if (Math.Abs(e.Absorb.Value / (MeticulousRunesmith.Constants.HealToAbsorbScaler * raw0) - 1) <= 0.01) aboveCapHalf++; }
                    if (e.Absorb.Value > intellectCap * 1.01) addedAboveIntellectCap++;
                    if (0.5 * raw0 > cap * 1.01) { bigHalf++; if (Math.Abs(e.Absorb.Value / cap - 1) <= 0.01) bigAtCap++; else if (Math.Abs(e.Absorb.Value / (0.5 * raw0) - 1) <= 0.01) bigAtHalf++; }
                }
            }
        }
        output.WriteLine($"first {first}, within 1% of half the heal {firstWithin}; added {added}, at 9 x Intellect x (1 + Expertise) {addedAtCap}, above it {addedAboveCap} (half the heal {aboveCapHalf}), above 9 x Intellect {addedAboveIntellectCap}");
        output.WriteLine($"half above cap {bigHalf}: log at cap {bigAtCap}, at half {bigAtHalf}");
        if (first == 0) return;
        Assert.Equal((4729, 4725), (first, firstWithin));
        Assert.Equal((7654, 6424, 65), (bigHalf, bigAtCap, bigAtHalf));
        Assert.Equal((17741, 14455, 2293, 65, 17586), (added, addedAtCap, addedAboveCap, aboveCapHalf, addedAboveIntellectCap));
    }
}
