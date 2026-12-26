using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class GlacialBlast : RimeAbility
{
    private static readonly TallyName GlacialAssaultName = TallyName.Of("Glacial Assault");

    public const double GlacialAssaultMultiplier = 1.40;
    public const double GlacialAssaultExplosionFraction = 0.30;
    public const int GlacialAssaultExplosionId = 2023;
    public const double GlacialAssaultExplosionTargetThreshold = 12;
    public const int GlacialAssaultExplosionMaxTargets = 40;

    private readonly GlacialAssault.Tuning _glacialAssault;

    public double ExtraCastTimeSeconds { get; set; }

    public List<Func<SimTime, double>> CastHasteBonuses { get; } = new();

    public GlacialBlast(Rime owner) : this(owner, AbilityId, AbilityName)
    {
        BaseCoefficient = Tunings.Of<Tuning>().IntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
    }

    protected GlacialBlast(Rime owner, int id, string name) : base(owner, id, name, AbilityCategory)
    {
        TargetedOffensive = true;
        _glacialAssault = Tunings.Of<GlacialAssault.Tuning>();
    }

    protected bool GlacialAssaultReady => Rime.GlacialAssaultStacks >= _glacialAssault.InstantAndBonusDamageMaxStacks;

    public override SimTime GetAdjustedCastTime(SimTime now = default)
    {
        if (GlacialAssaultReady || Rime.Auras.HasAura(WrathOfWinter.Buff, now)) return SimTime.Zero;
        var seconds = CastTime.TotalSeconds + ExtraCastTimeSeconds;
        var castHaste = CastHasteBonuses.Sum(bonus => bonus(now));
        return SimTime.FromSeconds(seconds / (1.0 + Owner.GetHaste(now) + castHaste));
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal) =>
        MeetsRequirements(explain, out refusal) && base.CanCast(ctx, explain, out refusal);

    protected virtual bool MeetsRequirements(bool explain, out CastRefusal refusal)
    {
        if (Rime.HasIcyTalons)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} is replaced by Talon Strike (Icy Talons)" : null);
            return false;
        }
        if (!Rime.HasWinterOrbs(Tuned.AbilityCost) && !GlacialAssaultReady)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {Tuned.AbilityCost} Winter Orbs (have {Rime.WinterOrbs})" : null);
            return false;
        }
        refusal = default;
        return true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Rime;
        var assault = GlacialAssaultReady;
        var multiplier = 1.0;
        if (assault) multiplier = ConsumeGlacialAssault(ctx);
        else hero.SpendWinterOrbs(Tuned.AbilityCost, ctx);

        DealDamage(ctx, target, damageMultiplier: multiplier, onLanded: assault ? (c, dealt) => Explode(c, target, dealt) : null);
    }

    protected double ConsumeGlacialAssault(SimulationContext ctx)
    {
        Rime.Auras.Remove(GlacialAssault.Buff, ctx.CurrentTime);
        return Tuned.GlacialAssaultMultiplier;
    }

    protected void Explode(SimulationContext ctx, EnemyTarget target, double initialDamage)
    {
        if (initialDamage <= 0.0) return;
        var nearby = ctx.Outcomes.SelectTargets(GlacialAssaultExplosionId, ctx.ActiveEnemiesExcept(target), ctx);
        if (nearby.Count == 0) return;
        if (nearby.Count > Tuned.GlacialAssaultExplosionMaxTargets) nearby = nearby.Take(Tuned.GlacialAssaultExplosionMaxTargets).ToList();
        var falloff = nearby.Count > Tuned.GlacialAssaultExplosionTargetThreshold ? Math.Sqrt(Tuned.GlacialAssaultExplosionTargetThreshold / nearby.Count) : 1.0;
        var damage = initialDamage * Tuned.GlacialAssaultExplosionFraction * falloff;
        foreach (var enemy in nearby)
        {
            ctx.ApplyDamage(Owner, enemy, damage, GlacialAssaultExplosionId, GlacialAssaultName, canCrit: false, 0.0, 1.0);
        }
    }
}
