namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class Nettlebolt : SylvieAbility
{
    public const double PetalGerminationSeconds = 1.5;

    public const double PetalGerminationCritSeconds = 3.0;

    public Func<SimulationContext, int> BoltsOfCast { get; set; } = _ => 1;

    public event Action<SimulationContext, bool>? Damaged;

    public Nettlebolt(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.IntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
        Hit += (in DamageContext hit) =>
        {
            if (hit.SimContext is not { } ctx) return;
            Owner.ReduceCooldown(Sylvie.LifePetal.Name, SimTime.FromSeconds(hit.IsCrit ? PetalGerminationCritSeconds : PetalGerminationSeconds), ctx.CurrentTime);
            Damaged?.Invoke(ctx, hit.IsCrit);
        };
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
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
