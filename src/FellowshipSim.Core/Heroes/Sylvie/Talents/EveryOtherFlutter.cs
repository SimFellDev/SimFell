using FellowshipSim.Core.Heroes.Sylvie.Abilities;

namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class EveryOtherFlutter : Talent
{
    public const int BuffEffectId = 3131;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId,
        t.Of<Tuning>().ManaCostReduceBuffOnOtherAbilityCommitBuffDuration));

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
            ? Tuned.PinkButterflyDoubleTalentManaCostReduceBuffOnOtherAbilityCommitManaCostScaler : 1.0);
    }
}
