using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

/// <summary>
/// A live Ruby power change (Anomalous Residue: Ruby) moves max health through Champion's Heart's Stamina and Titan's Blood's
/// Stamina multiplier: a Xavian with no Ruby at 3 stacks (1,440) has Champion's Heart - II (+18 Stamina) and Titan's
/// Blood - II (× 1.09).
/// </summary>
public class RubyLiveStaminaTests
{
    [Fact]
    public void Residue_Ruby_Raises_The_Stamina_Part_Of_Max_Health()
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Xavian", Name = "Xavian" });
        var ctx = new SimulationContext(hero);
        hero.BeginFight(ctx);
        Assert.DoesNotContain(hero.Gems, g => g.Color == GemColor.Ruby);
        double before = ctx.HeroMember.Health.Max, stamina = hero.Stats.Stamina, baseHealth = hero.Stats.Record!.BaseHealth;

        AnomalousOrbs.SetResidue(hero, GemColor.Ruby, 3, ctx.CurrentTime);
        Assert.Equal(1440, hero.Gems.Single(g => g.Color == GemColor.Ruby).Power, 6);
        double factor = 1.09 * (stamina + 18) / stamina;
        Assert.Equal(baseHealth + (before - baseHealth) * factor, ctx.HeroMember.Health.Max, 6);

        AnomalousOrbs.SetResidue(hero, GemColor.Ruby, 0, ctx.CurrentTime);
        Assert.Equal(before, ctx.HeroMember.Health.Max, 6);
    }
}
