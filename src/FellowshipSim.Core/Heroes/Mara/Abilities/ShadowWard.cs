namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class ShadowWard : MaraAbility
{
    public const int BuffEffectId = 1592;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().AbilityDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().IncomingDamageReduction)));

    public double BonusDurationSeconds { get; set; }

    public ShadowWard(Mara owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Mara.Auras.Apply(Tunings.Aura(Buff).WithDuration(Tuned.AbilityDuration + BonusDurationSeconds), ctx.CurrentTime);
    }
}
