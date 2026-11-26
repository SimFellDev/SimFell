using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

/// <summary>
/// Talent 415: "The Sibling of Earth created by your Twin Souls: Bulwark ability has 50% increased health and duration. The
/// Sibling of Earth accumulates 15% of all damage it takes and pulses it out to nearby enemies up to 3 times, when reaching
/// 65% Health, 30% Health, and finally upon being destroyed. If Sibling of Earth expires due to its duration, it deals 15% of
/// any remaining health it has. ... Damage is reduced beyond 1 targets." The pulse is the Sibling of Earth's ability 1551,
/// effect 2261 (Magic.Wind).
/// <para>
/// In a sim the Sibling's max health and duration are × <see cref="Constants.TauntTotemTalentIncreasedHealthAndDurationMaxHealthMultiplier"/>
/// and × <see cref="Constants.TauntTotemTalentIncreasedHealthAndDurationDurationMultiplier"/>, it gathers
/// <see cref="Constants.IncomingDamageToDamagePercentageOfDamageTaken"/> of each hit it takes, and a pulse deals what it
/// gathered on every enemy, × sqrt(<see cref="Constants.IncomingDamageToDamageTargetCountDamageScalingThreshold"/> / N) beyond
/// it, with no crit: at 1 − <see cref="Constants.IncomingDamageToDamageHealthThresholdDifference"/> (65%) and 1 − 2 × it (30%)
/// of its health, and at its destruction; at its duration's end, the same share of the health it has left. In a replay the
/// pulse is a defensive proc at the log's pulses, each hit the log's amount (Hero.DealDefensiveProcHit).
/// UNVERIFIED: no combat log has the talent, so the pulse's log ID (effect 2261) and the sim's pulses are unconfirmed.
/// </para>
/// </summary>
public partial class ShatteringObelisk : Talent
{
    public const string ProcKey = "shattering_obelisk";
    public const int PulseEffectId = 2261;

    /// <summary>The pulse's damage ID in the combat logs. UNVERIFIED.</summary>
    public static int PulseLogId => LogIds.Effect(PulseEffectId);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.AddDefensiveProc(ProcKey, (ctx, _) =>
        {
            foreach (var enemy in ctx.Outcomes.SelectTargets(PulseLogId, ctx.ActiveEnemies, ctx))
            {
                hero.DealDefensiveProcHit(ctx, enemy, PulseLogId, TalentName);
            }
        });
        if (hero.GetAbility<TwinSoulsBulwark>() is not { } bulwark) return;
        bulwark.SiblingScale = Constants.TauntTotemTalentIncreasedHealthAndDurationMaxHealthMultiplier;
        double gathered = 0;
        int pulses = 0;
        hero.OnCastCompleted += (ability, _, _) =>
        {
            if (ability != bulwark) return;
            gathered = 0;
            pulses = 0;
        };
        bulwark.SiblingHit += (ctx, taken) =>
        {
            gathered += Constants.IncomingDamageToDamagePercentageOfDamageTaken * taken;
            double share = bulwark.SiblingHealth / bulwark.SiblingMaxHealth;
            if (pulses < 2 && share > 0 && share <= 1 - (pulses + 1) * Constants.IncomingDamageToDamageHealthThresholdDifference)
            {
                pulses++;
                Pulse(hero, ctx, gathered);
                gathered = 0;
            }
        };
        bulwark.SiblingEnded += (ctx, _, left) =>
        {
            Pulse(hero, ctx, left > 0 ? Constants.IncomingDamageToDamagePercentageOfDamageTaken * left : gathered);
            gathered = 0;
        };
    }

    /// <summary>A pulse of a sim, with the amount the Sibling gathered for it.</summary>
    public event Action<SimulationContext, double>? Pulsed;

    // A pulse of amount on every enemy in combat, with the falloff beyond the threshold and no crit.
    private void Pulse(Hero hero, SimulationContext ctx, double amount)
    {
        if (amount <= 0) return;
        Pulsed?.Invoke(ctx, amount);
        var enemies = ctx.Outcomes.SelectTargets(PulseLogId, ctx.ActiveEnemies, ctx);
        if (enemies.Count == 0) return;
        double threshold = Constants.IncomingDamageToDamageTargetCountDamageScalingThreshold;
        double falloff = enemies.Count > threshold ? Math.Sqrt(threshold / enemies.Count) : 1.0;
        foreach (var enemy in enemies) ctx.ApplyDamage(hero, enemy, amount * falloff, PulseLogId, TalentName, canCrit: false, 0.0, 1.0);
    }
}
