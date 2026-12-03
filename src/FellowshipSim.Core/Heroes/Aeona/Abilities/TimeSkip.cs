namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class TimeSkip : AeonaAbility
{
    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, 3151, Constants.BuffDuration);

    public TimeSkip(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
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
