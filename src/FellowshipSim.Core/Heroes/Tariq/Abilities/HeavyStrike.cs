using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class HeavyStrike : TariqAbility
{
    public const int AbilityId = 1929;
    public const string AbilityName = "Heavy Strike";
    public const double Coefficient = 5.66;
    public const double CleaveCoefficient = 1.698;
    public const double LightningCoefficient = 1.98;
    public const double CooldownSeconds = 8.0;
    public const double FuryGain = 12.0;
    public const double TargetThreshold = 8;

    public const int TargetEffectId = 1776;
    public const int CleaveEffectId = 2755;
    public const int LightningEffectId = 1779;
    public const string LightningName = "Thunder Call: Heavy Strike";
    private static readonly TallyName LightningTallyName = TallyName.Of(LightningName);

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public event Action<SimulationContext, EnemyTarget>? Struck;

    public HeavyStrike(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Core)
    {
        TargetedOffensive = true;
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = Coefficient;
        SetCooldown(tuned.CooldownSeconds, scalesWithHaste: true);
        AoeTargetThreshold = tuned.TargetThreshold;
        DamageLogId = LogIds.Effect(TargetEffectId);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Tariq;
        TriggerCooldown(ctx);
        hero.GainFury(Tuned.FuryGain, ctx, target);

        DealDamage(ctx, target);
        DealAoeDamage(ctx, ctx.ActiveEnemiesExcept(target), damageMultiplier: Tuned.CleaveCoefficient / Coefficient,
            overrideId: LogIds.Effect(CleaveEffectId));
        if (hero.IsCharged(ctx.CurrentTime))
        {
            DealAoeDamage(ctx, WildSwing.AreaAround(ctx, target), damageMultiplier: Tuned.LightningCoefficient / Coefficient,
                overrideName: LightningTallyName, overrideId: LogIds.Effect(LightningEffectId));
        }
        Struck?.Invoke(ctx, target);
    }
}
