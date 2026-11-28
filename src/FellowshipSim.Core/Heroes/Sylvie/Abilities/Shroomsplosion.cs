namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1073: "Command all mature Boomshrooms to attack causing them to leap at target enemy and explode, dealing (394.77%
/// of Intellect) magic damage to the target and nearby enemies. Each time one of your plants expire, budding Boomshrooms start
/// growing in that location. After 3 seconds, the Boomshroom has reached full maturity." Each explosion is effect 1474
/// (<c>HeroMagicalArea</c>, radius 700, damage falling as sqrt(8/N) beyond <c>TargetCountDamageScalingThreshold</c> 8
/// enemies), logged as 1001474, the Boomshrooms leaving <c>SendOutDelayBetweenMinion</c> 0.1 s apart.
/// </summary>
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

    /// <summary>Raised for each Boomshroom sent, with its target (Bloomin' Boomshrooms).</summary>
    public event Action<SimulationContext, EnemyTarget>? Exploded;

    /// <summary>
    /// The share of <c>GrowthDuration</c> a Boomshroom takes to mature: game data (Boomshroom minion Blueprint,
    /// game-data-authority) grows it in 0.5 × 3 = 1.5 s.
    /// </summary>
    public const double GrowthScale = 0.5;

    /// <summary>The mature Boomshrooms as stacks, for action lists (<c>buff.boomshrooms.stack</c>); the logs show none.</summary>
    public static readonly AuraDef Mature = AuraDef.Internal("Boomshrooms", 0, maxStacks: 999);

    /// <summary><paramref name="count"/> Boomshrooms budding now.</summary>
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
