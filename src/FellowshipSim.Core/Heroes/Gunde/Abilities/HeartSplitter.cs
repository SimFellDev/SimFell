namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class HeartSplitter : GundeAbility
{
    public const double RendShareOfDamage = 1.0;
    public const int ExsanguinateEffectId = 3239;
    public const string ExsanguinateName = "Exsanguinate";
    public static readonly TallyName ExsanguinateTallyName = TallyName.Of(ExsanguinateName);
    public const double ExsanguinateShare = 0.3;

    public List<Func<EnemyTarget, double>> TargetCritChanceBonuses { get; } = new();

    public event Action<SimulationContext, EnemyTarget, double, bool>? Exsanguinated;

    public event Action<SimulationContext, EnemyTarget, RendCast>? Cast;

    private bool _lastHitCrit;

    public HeartSplitter(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.DamageStrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        RendShare = tuned.RendShareOfDamage;
        Hit += (in hit) => _lastHitCrit = hit.IsCrit;
    }

    public void SetCharges(int charges) => ChangeCooldown(addedCharges: charges - DefaultCharges, scalesWithHaste: true);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var rend = BeginRend(ctx);
        Strike(ctx, target, rend);
        Cast?.Invoke(ctx, target, rend);
    }

    public void Strike(SimulationContext ctx, EnemyTarget target, RendCast rend, bool extra = false) =>
        RendingPulse(ctx, rend, Single(target), damageMultiplier: extra ? 1.0 / rend.DamageMultiplier : 1.0, extraCritChance: CritChanceAgainst,
            onLanded: (c, enemy, dealt) => { if (dealt > 0.0) Exsanguinate(c, enemy, _lastHitCrit); });

    private double CritChanceAgainst(EnemyTarget target)
    {
        var bonus = 0.0;
        foreach (var critChanceBonus in TargetCritChanceBonuses) bonus += critChanceBonus(target);
        return bonus;
    }

    private void Exsanguinate(SimulationContext ctx, EnemyTarget target, bool crit)
    {
        var damage = Tuned.ExsanguinateShare * Gunde.Rend.Remaining(target);
        if (damage <= 0.0) return;
        Exsanguinated?.Invoke(ctx, target, damage, crit);
        ctx.ApplyDamage(Owner, target, damage, LogIds.Effect(ExsanguinateEffectId), ExsanguinateTallyName, canCrit: false, 0.0, 1.0,
            abilityGroup: TallyName);
    }
}
