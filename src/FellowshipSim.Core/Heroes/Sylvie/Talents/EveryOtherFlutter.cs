using FellowshipSim.Core.Heroes.Sylvie.Abilities;

namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 662: "Your Fluttercall: Heal, Nettlebolt, Prickly Vine, Shroomsplosion, Life Petal, and Heart Bloom casts grant you
/// Every Other Flutter for 8 seconds. Every Other Flutter causes your next cast of Fluttercall: Restore Life to have 25%
/// reduced Mana cost." Effect 3131.
/// </summary>
public partial class EveryOtherFlutter : Talent
{
    public const int BuffEffectId = 3131;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.ManaCostReduceBuffOnOtherAbilityCommitBuffDuration);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        var granting = new HashSet<Ability> { sylvie.FluttercallHeal, sylvie.Nettlebolt, sylvie.PricklyVine, sylvie.Shroomsplosion, sylvie.LifePetal, sylvie.HeartBloom };
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (granting.Contains(ability)) hero.Auras.Apply(Buff, now);
            else if (ability == sylvie.RestoreLife) hero.Auras.Remove(Buff, now);
        };
        sylvie.ManaCostMultipliers.Add((ability, now) => ability is FluttercallRestoreLife && hero.Auras.HasAura(Buff, now)
            ? Constants.PinkButterflyDoubleTalentManaCostReduceBuffOnOtherAbilityCommitManaCostScaler : 1.0);
    }
}
