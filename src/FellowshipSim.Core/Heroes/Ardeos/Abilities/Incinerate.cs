namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public partial class Incinerate : ArdeosAbility
{
    public IncinerateDot Dot { get; }

    public Incinerate(Ardeos owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.IntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        GlobalCooldownSeconds = tuned.AbilityGlobalCooldown;
        UsableDuringGcd = true;
        SetChannel(tuned.AbilityChannelTime, tuned.AbilityChannelTick);
        ChannelTicksOnStart = true;
        ChannelPartialFinalTick = true;
        AoeTargetThreshold = tuned.TargetCountDamageScalingThreshold;
        Dot = new IncinerateDot(owner);
        Hit += (in DamageContext hit) =>
        {
            if (hit.Target == null || hit.SimContext is not { } ctx) return;
            var dots = owner.Dots;
            foreach (var dot in dots.On(hit.Target).Where(d => d.Effect != Dot).ToList())
            {
                dots.Extend(ctx, dot, Tuned.DotDurationIncrease, maxRemainingSeconds: dot.FullDurationSeconds);
            }
            dots.Apply(ctx, Dot, hit.Target);
        };
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var points = Owner.ResourceAmount(Hero.SpiritPoints);
        if (points < Owner.SpiritAbilityCost)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {Owner.SpiritAbilityCost:0} Spirit Points (have {points:0.#})" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Owner.Resources.Consume(Hero.SpiritPoints, Math.Min(Owner.SpiritAbilityCost, Owner.ResourceAmount(Hero.SpiritPoints)));
        Owner.ActivateSpiritOfHeroism(ctx);
    }

    public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction)
    {
        var enemies = ctx.ActiveEnemies.Count == 0 && target != null ? [target] : ctx.ActiveEnemies;
        DealAoeDamage(ctx, enemies, damageMultiplier: fraction);
    }
}
