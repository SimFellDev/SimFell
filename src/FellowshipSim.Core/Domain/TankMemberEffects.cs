using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using Bash = FellowshipSim.Core.Heroes.Helena.Abilities.Bash;
using GrandMelee = FellowshipSim.Core.Heroes.Helena.Abilities.GrandMelee;
using MartialCommand = FellowshipSim.Core.Heroes.Helena.Talents.MartialCommand;
using XavianInterrupt = FellowshipSim.Core.Heroes.Xavian.Abilities.Interrupt;

namespace FellowshipSim.Core.Domain;

/// <summary>
/// Each tank hero's effects on the enemies as a party member (<see cref="TankMemberEffect"/>), from the tank players of the
/// whole-fight files of data/fights, the fights of <see cref="TankMemberShares"/>
/// (data/research/tank-healer/party-tank-effects/tank-effects.txt). An enemy instance is in combat from its first damage event
/// with a member, dealt or taken, to its death or its last such event.
/// <list type="bullet">
/// <item>Al'zerac's Shackle's Slow (effect 65, log ID 1000065) from the tank: the share of the combat time of the enemies with
/// no crowd control immunity under it, over the hero's fights with a Shackle cast. A member with the weapon has
/// <see cref="TankMemberEffect.EnemyAttackSpeed"/> 1 − (1 − <see cref="AlzeracsShackle.SlowAttackSpeedMultiplier"/>) × that
/// share: an enemy's auto attack casts at its attack speed, so the mean attack speed over the time in combat gives the
/// casts a minute.</item>
/// <item>Meiko's Enfeebled (effect 2487, log ID 1002487): the share of the enemies' hits on members from an enemy under it.
/// <see cref="TankMemberEffect.EnemyDamageScale"/> is 1 − (1 − <see cref="SpiritedVortex.Constants.EnfeebleTargetDamageScaleMultiplier"/>)
/// × that share.</item>
/// <item>The tank's interrupts: the <c>interrupt</c> events of the tank over the enemies' <c>begincast</c> events of abilities
/// with <see cref="CreatureAbilitySlot.CastInterruptible"/> and <c>beginchannel</c> events of abilities with
/// <see cref="CreatureAbilitySlot.ChannelInterruptible"/>, and the median seconds from the begin to the interrupt. The member
/// interrupts no cast within its hero's interrupt ability's cooldown of its last interrupt (game data: Bash, Stagger and
/// Interrupt each 12 s).</item>
/// <item>Helena's auras on the other players: the share of their unmitigated damage from the enemies under Martial Command's
/// party buff and under Grand Melee's friendly aura. <see cref="TankMemberEffect.AllyDamageTaken"/> and
/// <see cref="TankMemberEffect.AllyMagicDamageTaken"/> are 1 − (1 − the aura's multiplier) × that share.</item>
/// </list>
/// </summary>
public static class TankMemberEffects
{
    /// <summary>
    /// Helena's Slow share: 1,849.5 enemy minutes in combat with no crowd control immunity, 0.5397 under Slow, in the 19 fights
    /// of <see cref="TankMemberShares.Helena"/> with a Shackle cast (1p7AXmHfwV9CYMxR fight 30 has none). D1fBhVPkwYKXWbpr
    /// fight 1 0.472, xkGbdm8aNDwTcgjF fight 17 0.494.
    /// </summary>
    public const double HelenaSlowShare = 0.5397;

    /// <summary>
    /// Meiko's Slow share: 1,338.8 enemy minutes, 0.5910 under Slow, in the 13 fights of <see cref="TankMemberShares.Meiko"/>
    /// with a Shackle cast (2NwV9b6jdhFnzXJk fight 2, 3M2vWr8taxVfTQFY fight 53 and DYL3Ph6Fkgp8jVbw fight 1 have none).
    /// GXFz3pZ94aQr2chV fight 3 0.751, Hzc78X3TFPvMVnhb fight 3 0.535.
    /// </summary>
    public const double MeikoSlowShare = 0.5910;

    /// <summary>
    /// Xavian's Slow share: 2,090.3 enemy minutes, 0.5827 under Slow, in the 19 fights of <see cref="TankMemberShares.Xavian"/>
    /// with a Shackle cast (n7zxK8harZT2wjDB fight 9 has none). d1LvbCpBWXRM8Hcm fight 14 0.796, Fc8v6yWxD14GQMnV fight 19 0.398.
    /// </summary>
    public const double XavianSlowShare = 0.5827;

    /// <summary>
    /// Meiko's Enfeebled share: 0.8615 of 49,630 enemy hits on members are from an enemy under Enfeebled, in the 16 fights
    /// of <see cref="TankMemberShares.Meiko"/>. GXFz3pZ94aQr2chV fight 3 0.940, Hzc78X3TFPvMVnhb fight 3 0.664.
    /// </summary>
    public const double MeikoEnfeebledShare = 0.8615;

    /// <summary>Helena's interrupts: 331 of 1,735 interruptible casts and channels begun (0.1908) in her 20 fights.</summary>
    public const double HelenaInterruptShare = 0.1908;

    /// <summary>Helena's interrupts: the median of 328 is 1.17 s after the begin.</summary>
    public const double HelenaInterruptSeconds = 1.17;

    /// <summary>Meiko's interrupts: 300 of 1,540 (0.1948) in her 16 fights.</summary>
    public const double MeikoInterruptShare = 0.1948;

    /// <summary>Meiko's interrupts: the median of 299 is 1.23 s after the begin.</summary>
    public const double MeikoInterruptSeconds = 1.23;

    /// <summary>Xavian's interrupts: 381 of 1,981 (0.1923) in his 20 fights.</summary>
    public const double XavianInterruptShare = 0.1923;

    /// <summary>Xavian's interrupts: the median of 378 is 1.20 s after the begin.</summary>
    public const double XavianInterruptSeconds = 1.20;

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

    /// <summary>The enemies' AttackSpeed multiplier of a Slow share.</summary>
    public static double AttackSpeedOf(double slowShare) => 1 - (1 - AlzeracsShackle.SlowAttackSpeedMultiplier) * slowShare;

    /// <summary>
    /// The effects of a tank member of hero <paramref name="hero"/> (a hero record's name, any case) with weapon ability
    /// <paramref name="weaponAbilityId"/> (0 for none); null for a hero with none.
    /// </summary>
    public static TankMemberEffect? For(string hero, int weaponAbilityId)
    {
        bool shackle = weaponAbilityId == AlzeracsShackle.AbilityId;
        return hero.ToLowerInvariant() switch
        {
            "helena" => new(shackle ? AttackSpeedOf(HelenaSlowShare) : 1, 1, HelenaInterruptShare, HelenaInterruptSeconds, Bash.AbilityCooldown,
                MeanMultiplier(MartialCommand.AllyMultiplierAtTopLevel, HelenaMartialCommandShare),
                MeanMultiplier(GrandMelee.Constants.FriendlyAuraIncomingMagicDamageScaler, HelenaGrandMeleeShare)),
            "meiko" => new(shackle ? AttackSpeedOf(MeikoSlowShare) : 1,
                1 - (1 - SpiritedVortex.Constants.EnfeebleTargetDamageScaleMultiplier) * MeikoEnfeebledShare, MeikoInterruptShare, MeikoInterruptSeconds, Stagger.AbilityCooldown),
            "xavian" => new(shackle ? AttackSpeedOf(XavianSlowShare) : 1, 1, XavianInterruptShare, XavianInterruptSeconds, XavianInterrupt.AbilityCooldown),
            _ => null,
        };
    }
}
