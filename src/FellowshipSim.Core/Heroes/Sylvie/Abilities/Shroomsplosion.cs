namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class Shroomsplosion : SylvieAbility
{
    public const int ExplosionEffectId = 1474;

    public Shroomsplosion(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.IntellectCoefficient;
        AoeTargetThreshold = Constants.TargetCountDamageScalingThreshold;
        DamageLogId = LogIds.Effect(ExplosionEffectId);
    }

    public event Action<SimulationContext, EnemyTarget>? Exploded;

    public const double GrowthScale = 0.5;

    public static readonly AuraDef Mature = AuraDef.Internal("Boomshrooms", 0, maxStacks: 999);

    public void Bud(SimulationContext ctx, int count)
    {
        Sylvie.Garden.AddBoomshrooms(ctx.CurrentTime, count, Constants.GrowthDuration * GrowthScale, Constants.LifeTime);
        ctx.Schedule(SimTime.FromSeconds(Constants.GrowthDuration * GrowthScale), ShowMature, "Boomshrooms mature");
        ctx.Schedule(SimTime.FromSeconds(Constants.LifeTime), ShowMature, "Boomshrooms wither");
    }

    private void ShowMature(SimulationContext ctx)
    {
        int mature = Sylvie.Garden.MatureBoomshrooms(ctx.CurrentTime);
        if (mature > 0) Owner.Auras.Apply(Mature, ctx.CurrentTime, setStacks: mature);
        else Owner.Auras.Remove(Mature, ctx.CurrentTime);
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        if (Sylvie.Garden.MatureBoomshrooms(ctx.CurrentTime) == 0)
        {
            reason = explain ? $"{Name} needs a mature Boomshroom" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        int shrooms = Sylvie.Garden.TakeMatureBoomshrooms(ctx.CurrentTime);
        Owner.Auras.Remove(Mature, ctx.CurrentTime);
        for (int i = 0; i < shrooms; i++)
        {
            void Explode(SimulationContext c)
            {
                var at = target is { IsSleeping: false } && c.ActiveEnemies.Contains(target) ? target : c.ActiveEnemies.Count > 0 ? c.ActiveEnemies[0] : null;
                if (at == null) return;
                DealAoeDamage(c, c.ActiveEnemies.Count > 0 ? c.ActiveEnemies : [at]);
                Exploded?.Invoke(c, at);
            }
            if (i == 0) Explode(ctx);
            else ctx.Schedule(SimTime.FromSeconds(i * Constants.SendOutDelayBetweenMinion), Explode, AbilityName);
        }
    }
}
