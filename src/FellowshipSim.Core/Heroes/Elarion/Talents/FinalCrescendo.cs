using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class FinalCrescendo : Talent
{
    public const int BuffEffectId = 2222;

    public static readonly AuraDef Buff = AuraDef.Effect("Final Cresendo", BuffEffectId, maxStacks: Constants.StacksMoreDamageAndBouncesMaxStacks);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<HighwindArrow>() is not { } highwind) return;
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != highwind) return;
            if (hero.Auras.GetStacks(Buff, cast.Time) < Constants.StacksMoreDamageAndBouncesMaxStacks)
            {
                hero.Auras.Apply(Buff, cast.Time);
                return;
            }
            hero.Auras.Remove(Buff, cast.Time);
            cast.DamageMultiplier *= Constants.CastedProjectileHeavyDamageTalentStacksMoreDamageAndBouncesDamageMultiplier;
            highwind.CastRicochets = Constants.CastedProjectileHeavyDamageTalentStacksMoreDamageAndBouncesMaxBounces - 1;
        };
    }
}
