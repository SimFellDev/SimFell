namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class OmegaReprieval : XavianAbility
{
    public const int BuffEffectId = 2574;
    public const int BuffMaxStacks = 99;
    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, Constants.BuffDuration, BuffMaxStacks);

    public OmegaReprieval(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Xavian.Auras.Apply(Buff, ctx.CurrentTime, Constants.Stacks);
    }
}
