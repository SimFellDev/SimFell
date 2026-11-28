using GrandMelee = FellowshipSim.Core.Heroes.Helena.Abilities.GrandMelee;
using MartialCommand = FellowshipSim.Core.Heroes.Helena.Talents.MartialCommand;

namespace FellowshipSim.Core.Domain;

/// <summary>
/// Each tank hero's effects on the other members as a party member (<see cref="TankMemberEffect"/>), from the tank players of
/// the whole-fight files of data/fights, the fights of <see cref="TankMemberShares"/>
/// (data/research/tank-healer/healer-sim-deaths/tank-auras.txt). Helena's auras on the other players: the share of their
/// unmitigated damage from the enemies under Martial Command's party buff and under Grand Melee's friendly aura.
/// <see cref="TankMemberEffect.AllyDamageTaken"/> and <see cref="TankMemberEffect.AllyMagicDamageTaken"/> are
/// 1 − (1 − the aura's multiplier) × that share.
/// </summary>
public static class TankMemberEffects
{
    /// <summary>
    /// Helena's Martial Command party buff (effect 1240, log ID 1001240) from the tank on the other players: 0.3751 of the
    /// other players' 193.8 M unmitigated damage from the enemies is under it, in her 20 fights
    /// (data/research/tank-healer/healer-sim-deaths/tank-auras.txt). D1fBhVPkwYKXWbpr fight 1 0.153, xkGbdm8aNDwTcgjF fight 17
    /// 0.341, WcTBrQNX46m9axqP fight 12 0.463.
    /// </summary>
    public const double HelenaMartialCommandShare = 0.3751;

    /// <summary>
    /// Helena's Grand Melee friendly aura (effect 2205, log ID 1002205) from the tank on the other players: 0.0563 of the same
    /// damage, in the same fights. 8vb2pTAhFQRcktaD fight 2 0.087, D1fBhVPkwYKXWbpr fight 1 0.025.
    /// </summary>
    public const double HelenaGrandMeleeShare = 0.0563;

    /// <summary>The multiplier of a hit of an aura's <paramref name="multiplier"/> on <paramref name="share"/> of the hits.</summary>
    public static double MeanMultiplier(double multiplier, double share) => 1 - (1 - multiplier) * share;

    /// <summary>
    /// The effects of a tank member of hero <paramref name="hero"/> (a hero record's name, any case); null for a hero with
    /// none. Meiko's and Xavian's effects are 1.
    /// </summary>
    public static TankMemberEffect? For(string hero) => hero.ToLowerInvariant() switch
    {
        "helena" => new(MeanMultiplier(MartialCommand.AllyMultiplierAtTopLevel, HelenaMartialCommandShare),
            MeanMultiplier(GrandMelee.Constants.FriendlyAuraIncomingMagicDamageScaler, HelenaGrandMeleeShare)),
        "meiko" or "xavian" => new(),
        _ => null,
    };
}
