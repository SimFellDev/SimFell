using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Functional;

public static class StatPins
{
    public static Hero Import(CharacterBuild build, double haste = 0, double crit = 0, double spirit = 0, double expertise = 0)
    {
        var hero = HeroImporter.Import(build);
        hero.Stats.BonusHaste += haste;
        hero.Stats.BonusCritChance += crit - StatBlock.BaseCritChance;
        hero.Stats.BonusSpirit += spirit - StatBlock.BaseSpirit;
        hero.Stats.BonusExpertise += expertise;
        return hero;
    }
}
