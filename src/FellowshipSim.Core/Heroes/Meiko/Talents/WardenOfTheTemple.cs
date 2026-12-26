using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class WardenOfTheTemple : Talent
{
    public const int BuffEffectId = 2447;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId,
        maxStacks: t.Of<Tuning>().ConsumedBuffsToDefensiveBuffMaxStacksForActivation));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Meiko meiko) return;
        meiko.ChargeConsumed += (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime);
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability is not (DoublePalmStrike or SpiritedVortex) || hero.Auras.GetStacks(Buff, cast.Time) < Tuned.ConsumedBuffsToDefensiveBuffMaxStacksForActivation) return;
            hero.Auras.Remove(Buff, cast.Time);
            if (cast.Ability is DoublePalmStrike)
            {
                cast.DamageMultiplier *= Tuned.TalentConsumedBuffsToDefensiveBuffMeleeDamageImmediateSelfBuffDamageMultiplier;
                hero.Auras.Apply(Serenity.Stacks, cast.Time, Tuned.NumOfStacks);
            }
            else
            {
                cast.DamageMultiplier *= Tuned.TalentConsumedBuffsToDefensiveBuffDurationalAoeDamageBuffDamageMultiplier;
                ((SpiritedVortex)cast.Ability).NextDodgeScale = Tuned.TalentConsumedBuffsToDefensiveBuffDurationalAoeDamageBuffDodgeChanceMultiplier;
            }
        };
    }
}
