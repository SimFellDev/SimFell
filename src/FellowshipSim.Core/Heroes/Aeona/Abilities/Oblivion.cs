namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1970: "Instantly unleash a concentrated pulse of destructive temporal energy at the target ... Deals (789.6% of
/// Intellect) magic damage to the target. CONVERGING TIMELINES ... DEFERRED FATE: MASS RELAY 50% of any damage dealt by
/// Oblivion heals all allies within your Aura of Deferred Fate." Instant, 30 Chrona: Round(MaxResources ×
/// <c>Constants.ResourceCostInPercentage</c>) (game data <c>GMMC_Lisa_ResourceManager</c> on effect 2747). Each hit heals every
/// living member for <c>Constants.DamageToHealModifier</c> of its damage (<see cref="Aeona.MassRelay"/>).
/// </summary>
public partial class Oblivion : AeonaAbility
{
    /// <summary>Raised as each Oblivion hit lands (Erasure), with its target and damage.</summary>
    public event Action<SimulationContext, EnemyTarget, double>? Landed;

    public Oblivion(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.IntellectCoefficient;
        ChronaCost = Math.Round(Aeona.HeroMaxResources * Constants.ResourceCostInPercentage);
        Dealt += (ctx, target, dealt, _) =>
        {
            Aeona.MassRelay(ctx, this, dealt, Constants.DamageToHealModifier);
            Landed?.Invoke(ctx, target, dealt);
        };
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayCosts(ctx);
        if (target is { IsSleeping: false }) DealReported(ctx, target);
    }
}
