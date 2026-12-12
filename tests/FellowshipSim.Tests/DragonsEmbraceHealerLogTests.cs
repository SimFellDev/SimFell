using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class DragonsEmbraceHealerLogTests(ITestOutputHelper output)
{
    private readonly record struct AppliedAbsorb(double Time, double Amount);

    [Theory]
    [InlineData("Sylvie", 91, 62)]
    [InlineData("Vigour", 2, 2)]
    public async Task The_Dragons_Embrace_Comes_With_The_Logs_Applications(string heroName, int logged, int within)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var applications = 0;
        var same = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals(heroName, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = ReplayDriver.CreateHero(script);
                var applied = new List<AppliedAbsorb>();
                hero.OnAbsorbApplied += (absorb, member, ctx) =>
                {
                    if (absorb.EffectId == TheDragon.AbsorbEffectId && ReferenceEquals(member, ctx.HeroMember)) applied.Add(new AppliedAbsorb(ctx.CurrentTime.TotalSeconds, absorb.Amount));
                };
                new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (var logAbsorb in script.Observations.Absorbs.Where(a => a.AbilityId == 1_000_000 + TheDragon.AbsorbEffectId && a.Source == playerId
                    && a.Target == playerId && a.Type == LogAuraType.ApplyBuff && a.Absorb is > 0))
                {
                    applications++;
                    if (applied.Any(a => Math.Abs(a.Time - logAbsorb.Time) <= 0.1 && Math.Abs(a.Amount / logAbsorb.Absorb!.Value - 1) <= 0.01)) same++;
                }
            }
        }
        output.WriteLine($"{heroName}: log applications {applications}, the engine's within 0.1 s and 1% {same}");
        if (applications == 0) return;
        Assert.Equal(logged, applications);
        Assert.Equal(within, same);
    }
}
