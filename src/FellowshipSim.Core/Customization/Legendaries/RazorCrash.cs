using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class RazorCrash : Legendary
{
    public const double ShareOfHit = 0.4;
    public const int ExtraTargets = 11;
    public const int ShrapnelEffectId = 2357;
    public const int AgonizingWoundEffectId = 2361;

    public static readonly AuraDef AgonizingWound = AuraDef.Tuned(t => AuraDef.Effect("Agonizing Wound", AgonizingWoundEffectId,
        t.Of<Tuning>().FirstHitAoeDamageDebuffDuration));

    public override void Bind(Hero hero)
    {
        if (hero is not Helena helena || hero.GetAbility<ShieldThrow>() is not { } shieldThrow) return;
        var shrapnel = new RazorShrapnel(helena);
        shieldThrow.FirstHitLanded += (ctx, target, dealt) =>
        {
            if (dealt <= 0) return;
            shrapnel.Amount = dealt * Tuned.ShareOfHit;
            var targets = new List<EnemyTarget>();
            if (!target.IsSleeping) targets.Add(target);
            foreach (var other in ctx.ActiveEnemiesExcept(target))
            {
                if (targets.Count > Tuned.ExtraTargets) break;
                targets.Add(other);
            }
            foreach (var enemy in ctx.Outcomes.SelectTargets(shrapnel.DamageLogId, targets, ctx))
            {
                shrapnel.DealDamage(ctx, enemy, canCrit: false);
                enemy.Auras.Apply(AgonizingWound, ctx.CurrentTime);
            }
        };
    }

    private sealed class RazorShrapnel : Ability
    {
        public RazorShrapnel(Helena owner) : base(owner, LogIds.Effect(ShrapnelEffectId), "Razor Shrapnel") =>
            DamageLogId = LogIds.Effect(ShrapnelEffectId);

        public double Amount { get; set; }

        public override double BaseDamage(SimulationContext ctx, EnemyTarget? target, double damageMultiplier = 1.0) =>
            Amount * Owner.DamageMultiplierAgainst(target, ctx.CurrentTime) * damageMultiplier;

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
