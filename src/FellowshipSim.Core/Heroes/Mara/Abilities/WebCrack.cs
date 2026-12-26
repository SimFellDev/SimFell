namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class WebCrack : MaraAbility
{
    public const int StunEffectId = 1583;

    public const double StunSeconds = 4.0;

    public static readonly AuraDef Stun = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, StunEffectId, t.Of<Tuning>().StunSeconds));

    public WebCrack(Mara owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        target?.Auras.Apply(Stun, ctx.CurrentTime);
    }
}
