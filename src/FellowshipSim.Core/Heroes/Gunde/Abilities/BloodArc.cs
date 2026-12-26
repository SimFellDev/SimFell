namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class BloodArc : GundeAbility
{

    public const int SerratedEdgeEffectId = 3232;
    public const double SerratedEdgeSeconds = 8.0;
    public const double SerratedEdgeShare = 0.2;

    public static readonly AuraDef SerratedEdge = AuraDef.Tuned(t => AuraDef.Effect("Serrated Edge", SerratedEdgeEffectId,
        t.Of<Tuning>().SerratedEdgeSeconds));

    public event Action<SimulationContext, EnemyTarget>? Arced;

    public BloodArc(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.DamageStrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        AoeTargetThreshold = tuned.DamageScalingTargetCountThreshold;
        RendShare = tuned.PerTargetAccumulatedBleedDamageToDotScaler;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var rend = BeginRend(ctx);
        RendingPulse(ctx, rend, AreaTargets(ctx, target));
        Gunde.Auras.Apply(SerratedEdge, ctx.CurrentTime);
        Arced?.Invoke(ctx, target);
    }
}
