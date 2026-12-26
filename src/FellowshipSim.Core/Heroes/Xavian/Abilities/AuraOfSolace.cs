namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class AuraOfSolace : XavianAbility
{
    public const int DamageEffectId = 2669;
    public const double PulseSeconds = 1.5;
    public const double TargetThreshold = 8;
    public static readonly ProcKey PulseProcKey = ProcKey.Of("aura_of_solace_pulse");

    public const int BuffEffectId = 2667;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId,
        modifiers: StatModifier.Add(StatType.ParryChance, t.Of<Tuning>().ParryChanceIncrease)));

    private int _aura;

    public AuraOfSolace(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.DotDamageStrengthCoefficient;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        AoeTargetThreshold = tuned.TargetThreshold;
        DamageLogId = LogIds.Effect(DamageEffectId);
    }

    public bool IsActive(SimTime now) => Xavian.Auras.HasAura(Buff, now);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var now = ctx.CurrentTime;
        var aura = ++_aura;
        if (IsActive(now))
        {
            Xavian.Auras.Remove(Buff, now);
            return;
        }
        Xavian.Auras.Apply(Buff, now);
        if (Xavian.PulsesFollowLog) return;

        void Chain(SimulationContext chainContext)
        {
            if (aura != _aura || !IsActive(chainContext.CurrentTime)) return;
            Pulse(chainContext);
            chainContext.Schedule(SimTime.FromSeconds(Tuned.PulseSeconds), Chain, AbilityName);
        }
        ctx.Schedule(SimTime.FromSeconds(Tuned.PulseSeconds), Chain, AbilityName);
    }

    public void Pulse(SimulationContext ctx)
    {
        Xavian.DrainMana(Tuned.ManaCostPerPeriod, ctx);
        if (ctx.ActiveEnemies.Count > 0) DealAoeDamage(ctx, ctx.ActiveEnemies);
    }

    public void ResetState() => _aura = 0;
}
