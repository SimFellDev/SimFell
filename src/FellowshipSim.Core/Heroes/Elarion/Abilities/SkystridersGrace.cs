namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class SkystridersGrace : ElarionAbility
{
    public const int BuffEffectId = 1869;

    public static readonly AuraDef Buff = AuraDef.Effect("Skystrider's Grace", BuffEffectId, AbilityDuration,
        modifiers: StatModifier.Add(StatType.Haste, Constants.HasteIncrease));

    public SkystridersGrace(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
