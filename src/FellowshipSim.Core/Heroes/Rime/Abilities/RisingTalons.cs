using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class RisingTalons : IceComet
{
    public const double Coefficient = 2.114;

    public const double TargetThreshold = 12;

    public const double FirstWaveDelaySeconds = 0.30;
    public const double WaveIntervalSeconds = 4.0 / 30.0;

    public RisingTalons(Rime owner) : base(owner, AbilityId, AbilityName)
    {
        BaseCoefficient = Coefficient;
        AoeTargetThreshold = TargetThreshold;
    }

    protected override bool MeetsRequirements(bool explain, out string? reason)
    {
        if (!Rime.HasIcyTalons)
        {
            reason = explain ? $"{Name} needs Icy Talons" : null;
            return false;
        }
        if (Rime.WinterOrbs < 1)
        {
            reason = explain ? $"{Name} needs a Winter Orb" : null;
            return false;
        }
        reason = null;
        return true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        int spikes = Math.Max(1, Rime.WinterOrbs);
        Rime.SpendWinterOrbs(spikes, ctx);

        var now = ctx.CurrentTime;
        int enemiesAtCast = Math.Max(1, ctx.ActiveEnemies.Count);
        double falloff = enemiesAtCast > TargetThreshold ? Math.Sqrt(TargetThreshold / enemiesAtCast) : 1.0;
        double damage = BaseDamage(ctx, null) * CastDamageMultiplier * falloff;
        double critChance = Owner.CritChance(now) + CritChanceBonus + (CurrentCast?.CritChance ?? 0.0);
        double critMultiplier = CritMultiplierAt(now);
        for (int i = 0; i < spikes; i++)
        {
            bool first = i == 0;
            ctx.Schedule(SimTime.FromSeconds(FirstWaveDelaySeconds + i * WaveIntervalSeconds), c =>
            {
                double impactCrit = 0.0;
                if (first) foreach (var bonus in ImpactCritChanceBonuses) impactCrit += bonus(c);
                Impact(c, target, damage, critChance + impactCrit, critMultiplier, fixedFalloff: 1.0);
                if (first) RaiseStruck(c, target);
            }, Name);
        }
    }
}
