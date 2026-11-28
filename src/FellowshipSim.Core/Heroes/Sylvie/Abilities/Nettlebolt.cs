namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1076: "Cast a bolt of nettles at target enemy, dealing (224.4% of Intellect) damage to them. Nettlebolt
/// replenishes the Mana Cost it spends once it deals damage to an enemy. Petal Germination: The cooldown of your Life Petal
/// is reduced by 1.5 seconds each time you deal damage with Nettlebolt and 3 seconds if it critically strikes." Cast 1.5 s
/// (hasted), 5 Mana. The hit is effect 1480 (<c>HeroMagicalDirect</c>), logged as 1076. The cooldown reductions are ability
/// 1052's <c>CooldownReductionInSecondsDamage</c> 1.5 and <c>CooldownReductionInSecondsCrit</c> 3.
/// </summary>
public partial class Nettlebolt : SylvieAbility
{
    /// <summary>Ability 1052 <c>CooldownReductionInSecondsDamage</c>.</summary>
    public const double PetalGerminationSeconds = 1.5;

    /// <summary>Ability 1052 <c>CooldownReductionInSecondsCrit</c>.</summary>
    public const double PetalGerminationCritSeconds = 3.0;

    /// <summary>Bolts a cast fires (Sprouting Nettles makes a cast fire 3).</summary>
    public Func<SimulationContext, int> BoltsOfCast { get; set; } = _ => 1;

    /// <summary>Raised as a bolt deals damage (Natural Knowledge, Nettle to the Petal).</summary>
    public event Action<SimulationContext, bool>? Damaged;

    // The cast's Mana, given back at its first damage.
    private double _refund;

    public Nettlebolt(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.IntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
        Hit += (in DamageContext hit) =>
        {
            if (hit.SimContext is not { } ctx) return;
            if (_refund > 0) Sylvie.GainMana(_refund, ctx);
            _refund = 0;
            Owner.ReduceCooldown(Sylvie.LifePetal.Name, SimTime.FromSeconds(hit.IsCrit ? PetalGerminationCritSeconds : PetalGerminationSeconds), ctx.CurrentTime);
            Damaged?.Invoke(ctx, hit.IsCrit);
        };
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        _refund = ManaCostNow(ctx.CurrentTime);
        int bolts = BoltsOfCast(ctx);
        DealDamage(ctx, target);
        for (int i = 1; i < bolts; i++)
        {
            ctx.Schedule(SimTime.FromSeconds(i * Talents.SproutingNettles.Constants.DelayBetweenProjectiles), c =>
            {
                if (!target.IsSleeping && c.ActiveEnemies.Contains(target)) DealDamage(c, target);
            }, AbilityName);
        }
    }
}
