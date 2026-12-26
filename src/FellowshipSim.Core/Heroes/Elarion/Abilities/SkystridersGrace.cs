namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class SkystridersGrace : ElarionAbility
{
    public const int BuffEffectId = 1869;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Skystrider's Grace", BuffEffectId, t.Of<Tuning>().AbilityDuration,
        modifiers: StatModifier.Add(StatType.Haste, t.Of<Tuning>().HasteIncrease)));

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
