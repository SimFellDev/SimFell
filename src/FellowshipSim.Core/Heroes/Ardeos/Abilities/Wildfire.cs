namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public partial class Wildfire : ArdeosAbility
{
    public const int BuffEffectId = 1825;
    public const double BuffSeconds = 9.0;
    public const double TickRateMultiplier = 1.3;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Wildfire", BuffEffectId, t.Of<Tuning>().BuffSeconds));

    public Wildfire(Ardeos owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        owner.Dots.RateMultipliers.Add(now => owner.Auras.HasAura(Buff, now) ? Tuned.TickRateMultiplier : 1.0);
        owner.Dots.RateAuraIds.Add(Buff.Id);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
