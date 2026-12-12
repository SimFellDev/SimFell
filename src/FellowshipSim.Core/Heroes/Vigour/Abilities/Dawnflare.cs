namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class Dawnflare : VigourAbility
{
    public event Action<SimulationContext>? Cast;

    public event Action<SimulationContext, double>? Dealt;

    public List<Func<SimulationContext, double>> DamageMultipliers { get; } = new();

    public Func<SimTime, double>? CastTimeReduction { get; set; }

    public Dawnflare(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.IntellectDamageCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
    }

    public override SimTime GetAdjustedCastTime(SimTime now = default)
    {
        if (CastTimeReduction is not { } reduction) return base.GetAdjustedCastTime(now);
        var seconds = Math.Max(0.0, AbilityCastTime - reduction(now));
        return SimTime.FromSeconds(seconds / (1.0 + Owner.GetHaste(now)));
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        if (target is { IsSleeping: false })
        {
            var multiplier = 1.0;
            foreach (var damageMultiplier in DamageMultipliers) multiplier *= damageMultiplier(ctx);
            var damage = DealDamage(ctx, target, multiplier);
            Dealt?.Invoke(ctx, damage);
        }
        Vigour.GainRunes(Constants.MetaResourceCastedSingleTargetDamageResourceFractionGainPerHit, ctx);
        Cast?.Invoke(ctx);
    }
}
