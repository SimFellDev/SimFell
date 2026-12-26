namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class Nettlebolt : SylvieAbility
{
    public const double PetalGerminationSeconds = 1.5;

    public const double PetalGerminationCritSeconds = 3.0;

    public Func<SimulationContext, int> BoltsOfCast { get; set; } = _ => 1;

    public event Action<SimulationContext, bool>? Damaged;

    private readonly Talents.SproutingNettles.Tuning _sproutingNettles;

    public Nettlebolt(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        _sproutingNettles = Tunings.Of<Talents.SproutingNettles.Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.IntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = tuned.AbilityCost;
        Hit += (in DamageContext hit) =>
        {
            if (hit.SimContext is not { } ctx) return;
            Owner.ReduceCooldown(Sylvie.LifePetal, SimTime.FromSeconds(hit.IsCrit ? Tuned.PetalGerminationCritSeconds : Tuned.PetalGerminationSeconds), ctx.CurrentTime);
            Damaged?.Invoke(ctx, hit.IsCrit);
        };
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        var bolts = BoltsOfCast(ctx);
        DealDamage(ctx, target);
        for (var i = 1; i < bolts; i++)
        {
            ctx.Schedule(SimTime.FromSeconds(i * _sproutingNettles.DelayBetweenProjectiles), c =>
            {
                if (!target.IsSleeping && c.ActiveEnemies.Contains(target)) DealDamage(c, target);
            }, AbilityName);
        }
    }
}
