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
        AoeTargetThreshold = Tunings.Of<Tuning>().TargetThreshold;
    }

    protected override bool MeetsRequirements(bool explain, out CastRefusal refusal)
    {
        if (!Rime.HasIcyTalons)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs Icy Talons" : null);
            return false;
        }
        if (Rime.WinterOrbs < 1)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs a Winter Orb" : null);
            return false;
        }
        refusal = default;
        return true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var spikes = Math.Max(1, Rime.WinterOrbs);
        Rime.SpendWinterOrbs(spikes, ctx);

        var now = ctx.CurrentTime;
        var enemiesAtCast = Math.Max(1, ctx.ActiveEnemies.Count);
        var falloff = enemiesAtCast > Tuned.TargetThreshold ? Math.Sqrt(Tuned.TargetThreshold / enemiesAtCast) : 1.0;
        var damage = BaseDamage(ctx, null) * CastDamageMultiplier * falloff;
        var critChance = Owner.CritChance(now) + CritChanceBonus + (CurrentCast?.CritChance ?? 0.0);
        var critMultiplier = CritMultiplierAt(now);
        for (var i = 0; i < spikes; i++)
        {
            var first = i == 0;
            ctx.Schedule(SimTime.FromSeconds(Tuned.FirstWaveDelaySeconds + i * Tuned.WaveIntervalSeconds), c =>
            {
                var impactCrit = 0.0;
                if (first) foreach (var bonus in ImpactCritChanceBonuses) impactCrit += bonus(c);
                Impact(c, target, damage, critChance + impactCrit, critMultiplier, fixedFalloff: 1.0);
                if (first) RaiseStruck(c, target);
            }, Name);
        }
    }
}
