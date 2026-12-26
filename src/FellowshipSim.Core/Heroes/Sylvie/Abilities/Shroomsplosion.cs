namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class Shroomsplosion : SylvieAbility
{
    public const int ExplosionEffectId = 1474;

    public Shroomsplosion(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.IntellectCoefficient;
        AoeTargetThreshold = tuned.TargetCountDamageScalingThreshold;
        DamageLogId = LogIds.Effect(ExplosionEffectId);
    }

    public event Action<SimulationContext, EnemyTarget>? Exploded;

    public const double GrowthScale = 0.5;

    public static readonly int MostMatureShown = 999;

    public static readonly AuraDef Mature = AuraDef.Internal("Boomshrooms", 0, maxStacks: MostMatureShown);

    public void Bud(SimulationContext ctx, int count)
    {
        Sylvie.Garden.AddBoomshrooms(ctx.CurrentTime, count, Tuned.GrowthDuration * Tuned.GrowthScale, Tuned.LifeTime);
        ctx.Schedule(SimTime.FromSeconds(Tuned.GrowthDuration * Tuned.GrowthScale), ShowMature, "Boomshrooms mature");
        ctx.Schedule(SimTime.FromSeconds(Tuned.LifeTime), ShowMature, "Boomshrooms wither");
    }

    private void ShowMature(SimulationContext ctx)
    {
        var mature = Sylvie.Garden.MatureBoomshrooms(ctx.CurrentTime);
        if (mature > 0) Owner.Auras.Apply(Mature, ctx.CurrentTime, setStacks: mature);
        else Owner.Auras.Remove(Mature, ctx.CurrentTime);
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Sylvie.Garden.MatureBoomshrooms(ctx.CurrentTime) == 0)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs a mature Boomshroom" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var shrooms = Sylvie.Garden.TakeMatureBoomshrooms(ctx.CurrentTime);
        Owner.Auras.Remove(Mature, ctx.CurrentTime);
        for (var i = 0; i < shrooms; i++)
        {
            void Explode(SimulationContext explodeContext)
            {
                var at = target is { IsSleeping: false } && explodeContext.ActiveEnemies.Contains(target) ? target : explodeContext.ActiveEnemies.Count > 0 ? explodeContext.ActiveEnemies[0] : null;
                if (at == null) return;
                DealAoeDamage(explodeContext, explodeContext.ActiveEnemies.Count > 0 ? explodeContext.ActiveEnemies : [at]);
                Exploded?.Invoke(explodeContext, at);
            }
            if (i == 0) Explode(ctx);
            else ctx.Schedule(SimTime.FromSeconds(i * Tuned.SendOutDelayBetweenMinion), Explode, AbilityName);
        }
    }
}
