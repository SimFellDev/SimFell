using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class RubyLiveStaminaTests
{
    [Fact]
    public void Residue_Ruby_Raises_The_Stamina_Part_Of_Max_Health()
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Xavian", Name = "Xavian" });
        var ctx = new SimulationContext(hero);
        hero.BeginFight(ctx);
        Assert.DoesNotContain(hero.Gems, g => g.Color == GemColor.Ruby);
        var before = ctx.HeroMember.Health.Max;
        var stamina = hero.Stats.Stamina;
        var baseHealth = hero.Stats.BaseHealth;

        AnomalousOrbs.SetResidue(hero, GemColor.Ruby, 3, ctx.CurrentTime);
        Assert.Equal(1440, hero.Gems.Single(g => g.Color == GemColor.Ruby).Power, 6);
        var factor = 1.09 * (stamina + 18) / stamina;
        Assert.Equal(baseHealth + (before - baseHealth) * factor, ctx.HeroMember.Health.Max, 6);

        AnomalousOrbs.SetResidue(hero, GemColor.Ruby, 0, ctx.CurrentTime);
        Assert.Equal(before, ctx.HeroMember.Health.Max, 6);
    }
}
