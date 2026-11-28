using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The Dragon's absorb (effect 2854) on Sylvie and Vigour against the combat logs, over their slices of data/fights: each
/// <c>applybuff</c> of 1002854 by the player on itself against the exact replay's applications within 0.1 s, the engine's
/// amount within 1% of the log's. The perk's trigger is Hidden Trail for Sylvie and Levitate for Vigour, and its share 0.10
/// of max health (<c>Hero.PerkRow</c>). Sylvie: 52 of 72 within. Each of the 20 others is late in a fight, the engine's
/// absorb 5% and then 10% above the log's (GbPp3nTCNVyrzxhK fights 17 and 26, HrNZ6wQfFKGxybDR fight 1, XQHxvNmwRp8TcMJG
/// fight 3). Vigour: 2 of 2. Without the fights it does nothing.
/// </summary>
public class DragonsEmbraceHealerLogTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("Sylvie", 72, 52)]
    [InlineData("Vigour", 2, 2)]
    public async Task The_Dragons_Embrace_Comes_With_The_Logs_Applications(string heroName, int logged, int within)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        int n = 0, same = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals(heroName, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = ReplayDriver.CreateHero(script);
                var applied = new List<(double Time, double Amount)>();
                hero.OnAbsorbApplied += (absorb, member, ctx) =>
                {
                    if (absorb.EffectId == TheDragon.AbsorbEffectId && ReferenceEquals(member, ctx.HeroMember)) applied.Add((ctx.CurrentTime.TotalSeconds, absorb.Amount));
                };
                new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (var e in script.Observations.Absorbs.Where(a => a.AbilityId == 1_000_000 + TheDragon.AbsorbEffectId && a.Source == playerId
                    && a.Target == playerId && a.Type == "applybuff" && a.Absorb is > 0))
                {
                    n++;
                    if (applied.Any(a => Math.Abs(a.Time - e.Time) <= 0.1 && Math.Abs(a.Amount / e.Absorb!.Value - 1) <= 0.01)) same++;
                }
            }
        }
        output.WriteLine($"{heroName}: log applications {n}, the engine's within 0.1 s and 1% {same}");
        if (n == 0) return;
        Assert.Equal(logged, n);
        Assert.Equal(within, same);
    }
}
