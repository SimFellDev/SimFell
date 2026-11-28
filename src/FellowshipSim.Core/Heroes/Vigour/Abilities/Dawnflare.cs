namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 1004: "Deals (379.5% of Intellect) magic damage to target enemy. Each cast of Dawnflare generates 20% of a Radiant
/// Rune." Cast 1.5 s (hasted), 1 Mana.
/// </summary>
public partial class Dawnflare : VigourAbility
{
    /// <summary>Raised as a cast resolves (Expansive Mind, Beacon in the Dark).</summary>
    public event Action<SimulationContext>? Cast;

    /// <summary>Raised with the damage of a cast's hit (Resplendent Dawn).</summary>
    public event Action<SimulationContext, double>? Dealt;

    /// <summary>Multipliers on the damage (Resplendent Dawn).</summary>
    public List<Func<SimulationContext, double>> DamageMultipliers { get; } = new();

    /// <summary>Seconds off the cast time before Haste (Resplendent Dawn).</summary>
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
        double seconds = Math.Max(0.0, AbilityCastTime - reduction(now));
        return SimTime.FromSeconds(seconds / (1.0 + Owner.GetHaste(now)));
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        if (target is { IsSleeping: false })
        {
            double multiplier = 1.0;
            foreach (var m in DamageMultipliers) multiplier *= m(ctx);
            double damage = DealDamage(ctx, target, multiplier);
            Dealt?.Invoke(ctx, damage);
        }
        Vigour.GainRunes(Constants.MetaResourceCastedSingleTargetDamageResourceFractionGainPerHit, ctx);
        Cast?.Invoke(ctx);
    }
}
