using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class HarshWinds : Talent
{
    public const int BuffEffectId = 2454;
    public const int MaxStacks = 3;
    public const double BuffSeconds = 12;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId, t.Of<Tuning>().BuffSeconds, t.Of<Tuning>().MaxStacks,
        StatModifier.Add(StatType.DodgeChance, t.Of<Tuning>().FinisherIncreasedDodgeChanceAdditionalDodgeChance)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.GetAbility<SpiritedVortex>()?.AddDamageMultiplier(Tuned.DurationalAoeDamageBuffTalentIncreasedDamageDamageMultiplier);
        if (hero is not Meiko meiko) return;
        meiko.Finished += (ctx, _, _) =>
        {
            if (hero.Auras.HasAura(SpiritedVortex.Buff, ctx.CurrentTime)) hero.Auras.Apply(Buff, ctx.CurrentTime);
        };
        hero.OnDamageTaken += (taken, _, ctx) =>
        {
            if (taken.Outcome == IncomingHitOutcome.Dodge) hero.Auras.Remove(Buff, ctx.CurrentTime);
        };
    }
}
