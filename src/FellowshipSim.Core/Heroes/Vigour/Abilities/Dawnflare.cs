namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 1004: "Deals (379.5% of Intellect) magic damage to target enemy. Each cast of Dawnflare generates 20% of a Radiant
/// Rune." Cast 1.5 s (hasted), 1 Mana.
/// </summary>
public partial class Dawnflare : VigourAbility
{
    /// <summary>Raised as a cast resolves (Expansive Mind, Beacon in the Dark).</summary>
    public event Action<SimulationContext>? Cast;

    public Dawnflare(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.IntellectDamageCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        if (target is { IsSleeping: false }) DealDamage(ctx, target);
        Vigour.GainRunes(Constants.MetaResourceCastedSingleTargetDamageResourceFractionGainPerHit, ctx);
        Cast?.Invoke(ctx);
    }
}
