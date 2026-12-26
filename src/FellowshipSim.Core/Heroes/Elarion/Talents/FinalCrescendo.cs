using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class FinalCrescendo : Talent
{
    public const int BuffEffectId = 2222;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Final Cresendo", BuffEffectId,
        maxStacks: t.Of<Tuning>().StacksMoreDamageAndBouncesMaxStacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<HighwindArrow>() is not { } highwind) return;
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != highwind) return;
            if (hero.Auras.GetStacks(Buff, cast.Time) < Tuned.StacksMoreDamageAndBouncesMaxStacks)
            {
                hero.Auras.Apply(Buff, cast.Time);
                return;
            }
            hero.Auras.Remove(Buff, cast.Time);
            cast.DamageMultiplier *= Tuned.CastedProjectileHeavyDamageTalentStacksMoreDamageAndBouncesDamageMultiplier;
            highwind.CastRicochets = Tuned.CastedProjectileHeavyDamageTalentStacksMoreDamageAndBouncesMaxBounces - 1;
        };
    }
}
