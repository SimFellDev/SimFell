using GrandMelee = FellowshipSim.Core.Heroes.Helena.Abilities.GrandMelee;
using MartialCommand = FellowshipSim.Core.Heroes.Helena.Talents.MartialCommand;

namespace FellowshipSim.Core.Domain;

public static class TankMemberEffects
{
    public const double HelenaMartialCommandShare = 0.3751;

    public const double HelenaGrandMeleeShare = 0.0563;

    public static double MeanMultiplier(double multiplier, double share) => 1 - (1 - multiplier) * share;

    public static TankMemberEffect? For(string hero) => hero.ToLowerInvariant() switch
    {
        "helena" => new(MeanMultiplier(MartialCommand.AllyMultiplierAtTopLevel, HelenaMartialCommandShare),
            MeanMultiplier(GrandMelee.Constants.FriendlyAuraIncomingMagicDamageScaler, HelenaGrandMeleeShare)),
        "meiko" or "xavian" => new(),
        _ => null,
    };
}
