namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class StalkerStep : MaraAbility
{
    public const int BuffEffectId = 2190;

    public const double BuffSeconds = 4.0;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().BuffSeconds));

    public StalkerStep(Mara owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, AbilityCharges);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Mara.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
