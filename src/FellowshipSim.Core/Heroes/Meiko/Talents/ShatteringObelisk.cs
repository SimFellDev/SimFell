using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class ShatteringObelisk : Talent
{
    private static readonly TallyName TalentTallyName = TallyName.Of(TalentName);

    public static readonly ProcKey ProcKey = ProcKey.Of("shattering_obelisk");
    public const int PulseEffectId = 2261;
    public const int MaxPulses = 2;

    public static int PulseLogId => LogIds.Effect(PulseEffectId);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.AddDefensiveProc(ProcKey, (ctx, _) =>
        {
            foreach (var enemy in ctx.Outcomes.SelectTargets(PulseLogId, ctx.ActiveEnemies, ctx))
            {
                hero.DealDefensiveProcHit(ctx, enemy, PulseLogId, TalentTallyName);
            }
        });
        if (hero.GetAbility<TwinSoulsBulwark>() is not { } bulwark) return;
        bulwark.SiblingScale = Tuned.TauntTotemTalentIncreasedHealthAndDurationMaxHealthMultiplier;
        bulwark.SiblingDurationScale = Tuned.TauntTotemTalentIncreasedHealthAndDurationDurationMultiplier;
        var gathered = 0.0;
        var pulses = 0;
        hero.OnCastCompleted += (ability, _, _) =>
        {
            if (ability != bulwark) return;
            gathered = 0;
            pulses = 0;
        };
        bulwark.SiblingHit += (ctx, taken) =>
        {
            gathered += Tuned.IncomingDamageToDamagePercentageOfDamageTaken * taken;
            var share = bulwark.SiblingHealth / bulwark.SiblingMaxHealth;
            if (pulses < Tuned.MaxPulses && share > 0 && share <= 1 - (pulses + 1) * Tuned.IncomingDamageToDamageHealthThresholdDifference)
            {
                pulses++;
                Pulse(hero, ctx, gathered);
                gathered = 0;
            }
        };
        bulwark.SiblingEnded += (ctx, _, left) =>
        {
            Pulse(hero, ctx, left > 0 ? Tuned.IncomingDamageToDamagePercentageOfDamageTaken * left : gathered);
            gathered = 0;
        };
    }

    public event Action<SimulationContext, double>? Pulsed;

    private void Pulse(Hero hero, SimulationContext ctx, double amount)
    {
        if (amount <= 0) return;
        Pulsed?.Invoke(ctx, amount);
        var enemies = ctx.Outcomes.SelectTargets(PulseLogId, ctx.ActiveEnemies, ctx);
        if (enemies.Count == 0) return;
        double threshold = Tuned.IncomingDamageToDamageTargetCountDamageScalingThreshold;
        var falloff = enemies.Count > threshold ? Math.Sqrt(threshold / enemies.Count) : 1.0;
        foreach (var enemy in enemies) ctx.ApplyDamage(hero, enemy, amount * falloff, PulseLogId, TalentTallyName, canCrit: false, 0.0, 1.0);
    }
}
