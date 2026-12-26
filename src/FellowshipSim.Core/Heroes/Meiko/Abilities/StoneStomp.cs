namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class StoneStomp : MeikoAbility
{
    public const int DamageEffectId = 1542;

    public StoneStomp(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Tunings.Of<Tuning>().AgilityCoefficient;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        DamageLogId = LogIds.Effect(DamageEffectId);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        DealAoeDamage(ctx, ctx.ActiveEnemies.Count == 0 ? [target] : ctx.ActiveEnemies);
    }
}
