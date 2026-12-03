namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class ShadowWard : MaraAbility
{
    public const int BuffEffectId = 1592;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.IncomingDamageReduction));

    public double BonusDurationSeconds { get; set; }

    public ShadowWard(Mara owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Mara.Auras.Apply(Buff.WithDuration(AbilityDuration + BonusDurationSeconds), ctx.CurrentTime);
    }
}
