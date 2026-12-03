namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class AuraOfSolace : XavianAbility
{
    public const int DamageEffectId = 2669;
    public const double PulseSeconds = 1.5;
    public const double TargetThreshold = 8;
    public const string PulseProcKey = "aura_of_solace_pulse";

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, 2667,
        modifiers: StatModifier.Add(StatType.ParryChance, Constants.ParryChanceIncrease));

    private int _aura;

    public AuraOfSolace(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.DotDamageStrengthCoefficient;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        AoeTargetThreshold = TargetThreshold;
        DamageLogId = LogIds.Effect(DamageEffectId);
    }

    public bool IsActive(SimTime now) => Xavian.Auras.HasAura(Buff, now);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var now = ctx.CurrentTime;
        int aura = ++_aura;
        if (IsActive(now))
        {
            Xavian.Auras.Remove(Buff, now);
            return;
        }
        Xavian.Auras.Apply(Buff, now);
        if (Xavian.PulsesFollowLog) return;

        void Chain(SimulationContext c)
        {
            if (aura != _aura || !IsActive(c.CurrentTime)) return;
            Pulse(c);
            c.Schedule(SimTime.FromSeconds(PulseSeconds), Chain, AbilityName);
        }
        ctx.Schedule(SimTime.FromSeconds(PulseSeconds), Chain, AbilityName);
    }

    public void Pulse(SimulationContext ctx)
    {
        Xavian.DrainMana(Constants.ManaCostPerPeriod, ctx);
        if (ctx.ActiveEnemies.Count > 0) DealAoeDamage(ctx, ctx.ActiveEnemies);
    }

    public void ResetState() => _aura = 0;
}
