using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Aeona.Talents;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Oblivion's Embrace's cap against the combat logs, over the Aeona slices of data/fights. Each <c>applybuff</c> of effect
/// 2736 by the Aeona at an Oblivion heal on a player with the shield running (the player's last 1002736 event of the
/// Aeona's no earlier <c>removebuff</c>): its <c>absorb</c> against 0.15 × the heal's <c>maxHitPoints</c> × (1 + Expertise),
/// the Expertise of the replayed Aeona at the heal. Of 56,406 running shields, 27,523 are at it within 1%, 455 above it, and
/// 35,616 above 0.15 × max health. Without the fights it does nothing.
/// </summary>
public class OblivionsEmbraceLogTests(ITestOutputHelper output)
{
    private const int AbsorbLogId = 1_000_000 + OblivionsEmbrace.AbsorbEffectId;

    [Fact]
    public async Task A_Running_Shield_Stops_At_Its_Max_Health_Share_Times_One_Plus_Expertise()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        int added = 0, atCap = 0, aboveCap = 0, aboveHealthShare = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Aeona", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = (Aeona)ReplayDriver.CreateHero(script);
                var heals = new List<(double Time, double Expertise)>();
                hero.OnHealingDone += (_, ability, _, ctx) =>
                {
                    if (ability == hero.Oblivion) heals.Add((ctx.CurrentTime.TotalSeconds, hero.Expertise(ctx.CurrentTime)));
                };
                new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                var events = script.Observations.Absorbs.Where(a => a.AbilityId == AbsorbLogId && a.Source == playerId).ToList();
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    if (e.Type != "applybuff" || e.Absorb is not > 0) continue;
                    var previous = events.Take(i).LastOrDefault(p => p.Target == e.Target);
                    if (previous == null || (previous.Type == "removebuff" && previous.Time < e.Time - 0.0015)) continue;
                    var logHeal = script.Observations.Heals.FirstOrDefault(h => h.Source == playerId && h.Target == e.Target
                        && h.AbilityName == hero.Oblivion.Name && Math.Abs(h.Time - e.Time) <= 0.0015 && h.MaxHp is > 0);
                    var heal = heals.Where(p => Math.Abs(p.Time - e.Time) <= 0.05).OrderBy(p => Math.Abs(p.Time - e.Time)).FirstOrDefault();
                    if (logHeal == null || heal.Time == 0) continue;
                    double share = OblivionsEmbrace.Constants.MaxHealthBasedAbsorbLimit * logHeal.MaxHp!.Value;
                    double cap = share * (1.0 + heal.Expertise);
                    added++;
                    if (Math.Abs(e.Absorb.Value / cap - 1) <= 0.01) atCap++;
                    else if (e.Absorb.Value > cap * 1.01) aboveCap++;
                    if (e.Absorb.Value > share * 1.01) aboveHealthShare++;
                }
            }
        }
        output.WriteLine($"running shields {added}, at 0.15 x max health x (1 + Expertise) {atCap}, above it {aboveCap}, above 0.15 x max health {aboveHealthShare}");
        if (added == 0) return;
        // Entropic Burst's stacks relay their ticks as Entropy's Claim's heals, so the replayed Aeona's heals before each
        // Oblivion heal moved: 56,406 shields, 27,523 at the cap (27,519 with the eruption's enemies from the nearest group of
        // its tick hits, before LoggedApplications).
        Assert.Equal((56406, 27523, 455, 35616), (added, atCap, aboveCap, aboveHealthShare));
    }
}
