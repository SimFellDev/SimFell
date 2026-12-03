namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class Chronoshift : Ability
{
    public const int BarrierEffectId = 2279;

    public static readonly AuraDef Barrier = AuraDef.Effect("Asha's Arcane Embrace", BarrierEffectId,
        modifiers: [StatModifier.More(StatType.IncomingDamageMultiplier, Constants.BuffIncomingDamageMultiplier), StatModifier.Increased(StatType.CooldownRecovery, Constants.ChannelWhileActiveAddedCooldownRecovery)]);

    private readonly AuraDef _barrier = Barrier;

    public Chronoshift(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.DamagePrimaryAttributeCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown);
        SetChannel(AbilityChannelTime, AbilityChannelTick);
        ChannelTicksOnStart = true;
        ChannelPartialFinalTick = true;
        AoeTargetThreshold = Constants.DamageTargetCountThreshold;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Owner.Auras.Apply(_barrier, ctx.CurrentTime);
    }

    public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction)
    {
        IReadOnlyList<EnemyTarget> enemies = ctx.ActiveEnemies.Count == 0 && target != null ? [target] : ctx.ActiveEnemies;
        DealAoeDamage(ctx, enemies, damageMultiplier: fraction);
    }

    public override void OnChannelEnd(SimulationContext ctx, EnemyTarget target, bool clipped)
    {
        Owner.Auras.Remove(_barrier, ctx.CurrentTime);
    }
}
