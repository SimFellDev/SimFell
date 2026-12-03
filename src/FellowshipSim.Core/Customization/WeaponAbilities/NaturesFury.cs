namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class NaturesFury : Ability
{
    public const double Coefficient = 13.977;
    public const int Hits = 4;
    public const double BounceSeconds = 0.3;

    public NaturesFury(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Coefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown);
        CritChanceBonus = Constants.AbilityAddedCritChance;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var hit = new List<EnemyTarget>(Hits) { target };
        ctx.Schedule(SimTime.Zero, c => DealDamage(c, target, Constants.InitialHitPowerScaler), Name);
        for (int i = 1; i < Hits; i++)
        {
            ctx.Schedule(SimTime.FromSeconds(i * BounceSeconds), c =>
            {
                var candidates = c.ActiveEnemies.Where(e => !hit.Contains(e)).ToList();
                if (candidates.Count == 0 || c.Outcomes.ChooseTarget(DamageLogId, candidates, c) is not { } next) return;
                hit.Add(next);
                DealDamage(c, next);
            }, Name);
        }
    }
}
