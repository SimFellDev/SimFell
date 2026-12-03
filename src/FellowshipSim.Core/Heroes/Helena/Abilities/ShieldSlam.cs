namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class ShieldSlam : HelenaAbility
{
    public const double ToughnessShare = 0.15;
    public const double ShockwaveReductionSeconds = 3.0;
    public const int LingeringConcussionEffectId = 2478;

    public static readonly AuraDef LingeringConcussion = AuraDef.Effect("Lingering Concussion", LingeringConcussionEffectId,
        Constants.ReducedIncomingDamageFromTargetDuration, Constants.ReducedIncomingDamageFromTargetMaxStackCount);

    public double ArmorDamageShare { get; set; }

    public event Action<SimulationContext>? Slammed;

    public ShieldSlam(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.StrengthCoefficient;
        SetCooldown(AbilityCooldown, AbilityCharges, scalesWithHaste: true);
        AoeTargetThreshold = Constants.TargetCountThreshold;
        VeteranOfWarReductions.Add((typeof(Shockwave), ShockwaveReductionSeconds));
    }

    public override double BaseDamage(SimulationContext ctx, EnemyTarget? target, double damageMultiplier = 1.0)
    {
        double damage = base.BaseDamage(ctx, target, damageMultiplier);
        if (ArmorDamageShare <= 0) return damage;
        double strengthPart = BaseCoefficient * Owner.PrimaryAttribute(ctx.CurrentTime);
        return damage * (strengthPart + ArmorDamageShare * Helena.Armor(ctx.CurrentTime)) / strengthPart;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var now = ctx.CurrentTime;
        var targets = ctx.Outcomes.SelectTargets(DamageLogId, Enemies(ctx, target), ctx);
        double falloff = targets.Count > Constants.TargetCountThreshold ? Math.Sqrt((double)Constants.TargetCountThreshold / targets.Count) : 1.0;
        double strength = Owner.PrimaryAttribute(now);
        double armorPart = ArmorDamageShare * Helena.Armor(now);
        double otherShare = (Constants.CleaveDamageStrengthCoefficient * strength + armorPart) / (Constants.StrengthCoefficient * strength + armorPart);
        for (int i = 0; i < targets.Count; i++)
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
