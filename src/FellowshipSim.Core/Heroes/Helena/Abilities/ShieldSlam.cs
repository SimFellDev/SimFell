namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class ShieldSlam : HelenaAbility, IDefensiveEffect
{
    public const double ShockwaveReductionSeconds = 3.0;
    public const int LingeringConcussionEffectId = 2478;

    public static readonly AuraDef LingeringConcussion = AuraDef.Tuned(t => AuraDef.Effect("Lingering Concussion", LingeringConcussionEffectId,
        t.Of<Tuning>().ReducedIncomingDamageFromTargetDuration, t.Of<Tuning>().ReducedIncomingDamageFromTargetMaxStackCount));

    public double ToughnessShare => Tuned.ToughnessMeleeCleaveStrengthScalerPerHit / Tuned.ToughnessMaxToughnessStrengthScaler;

    public double ArmorDamageShare { get; set; }

    public event Action<SimulationContext>? Slammed;

    public ShieldSlam(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.StrengthCoefficient;
        SetCooldown(AbilityCooldown, AbilityCharges, scalesWithHaste: true);
        AoeTargetThreshold = tuned.TargetCountThreshold;
        VeteranOfWarReductions.Add(new VeteranOfWarReduction(typeof(Shockwave), tuned.ShockwaveReductionSeconds));
    }

    public bool DefensiveUp(SimTime now) => Helena.GetAbility<HoldTheLine>()?.BarrierUp(now) == true;

    public double DamageUnder(double damage, SimulationContext ctx) =>
        Helena.GetAbility<HoldTheLine>() is { } holdTheLine && Helena.Auras.HasAura(HoldTheLine.Empowered, ctx.CurrentTime)
            ? Math.Max(0.0, damage - holdTheLine.BarrierDamage(ctx.CurrentTime))
            : damage;

    public override double BaseDamage(SimulationContext ctx, EnemyTarget? target, double damageMultiplier = 1.0)
    {
        var damage = base.BaseDamage(ctx, target, damageMultiplier);
        if (ArmorDamageShare <= 0 || BaseCoefficient <= 0) return damage;
        var strengthPart = BaseCoefficient * Owner.PrimaryAttribute(ctx.CurrentTime);
        return damage * (strengthPart + ArmorDamageShare * Helena.Armor(ctx.CurrentTime)) / strengthPart;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var now = ctx.CurrentTime;
        var targets = ctx.Outcomes.SelectTargets(DamageLogId, Enemies(ctx, target), ctx);
        var falloff = targets.Count > Tuned.TargetCountThreshold ? Math.Sqrt((double)Tuned.TargetCountThreshold / targets.Count) : 1.0;
        var strength = Owner.PrimaryAttribute(now);
        var armorPart = ArmorDamageShare * Helena.Armor(now);
        var ownPart = BaseCoefficient * strength + armorPart;
        var otherShare = ownPart > 0 ? (Tuned.CleaveDamageStrengthCoefficient * strength + armorPart) / ownPart : 0.0;
        for (var i = 0; i < targets.Count; i++)
        {
            var enemy = targets[i];
            DealDamage(ctx, enemy, damageMultiplier: enemy == target ? 1.0 : otherShare * falloff);
        }
        if (target is { IsSleeping: false }) target.Auras.Apply(LingeringConcussion, now);
        Helena.GainToughness(ToughnessShare, ctx);
        ApplyVeteranOfWar(ctx);
        Slammed?.Invoke(ctx);
    }
}
