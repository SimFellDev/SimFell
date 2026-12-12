using FellowshipSim.Core.Import;
using GrandMelee = FellowshipSim.Core.Heroes.Helena.Abilities.GrandMelee;
using Helena = FellowshipSim.Core.Heroes.Helena.Helena;
using MartialCommand = FellowshipSim.Core.Heroes.Helena.Talents.MartialCommand;
using Meiko = FellowshipSim.Core.Heroes.Meiko.Meiko;
using Xavian = FellowshipSim.Core.Heroes.Xavian.Xavian;

namespace FellowshipSim.Core.Domain;

public static class TankMemberEffects
{
    public const double HelenaMartialCommandShare = 0.3751;

    public const double HelenaGrandMeleeShare = 0.0563;

    public static double MeanMultiplier(double multiplier, double share) => 1 - (1 - multiplier) * share;

    public static TankMemberEffect? For(string hero) => GameHeroData.ByName(hero)?.Id switch
    {
        Helena.HeroId => new(MeanMultiplier(MartialCommand.AllyMultiplierAtTopLevel, HelenaMartialCommandShare),
            MeanMultiplier(GrandMelee.Constants.FriendlyAuraIncomingMagicDamageScaler, HelenaGrandMeleeShare)),
        Meiko.HeroId or Xavian.HeroId => new(),
        _ => null,
    };
}
