using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Core.Engine;

/// <summary>
/// A training fight's <see cref="DamagePattern"/>: each kind's hits through <see cref="SimulationContext.DealDamageTo"/>,
/// with the fight's first training dummy as their enemy, so an aura of the hero's on it with the outgoing damage attribute
/// scales a tank's hits and a proc of the hero's on its attacker hits it. A kind repeats each interval, the first one
/// interval after the fight's start, each interval × <see cref="IncomingRolls.Spread"/> of
/// <see cref="DamagePattern.IntervalSpread"/> and each hit × that of <see cref="DamagePattern.Spread"/>. Every roll is on
/// <see cref="SimulationContext.PartyRng"/>.
/// </summary>
public static class DamagePatternHits
{
    /// <summary>
    /// The flags of a healer pattern's hit: the incoming damage multipliers and <see cref="DamagePattern.HealerSchool"/>'s pair,
    /// with no outcome roll, Armor, Avoidance or area term.
    /// </summary>
    public static EffectCalculationFlags HealerHitFlags =>
        EffectCalculationFlags.IncomingMultipliers | DamageTakenFormula.SchoolFlags(DamagePattern.HealerSchool);

    /// <summary>
    /// A healer's pattern: <see cref="DamagePattern.TankHit"/>, <see cref="DamagePattern.PartyPulse"/> and
    /// <see cref="DamagePattern.MemberHit"/>, each a share of the hit member's max health, school
    /// <see cref="DamagePattern.HealerSchool"/> and the flags of <see cref="HealerHitFlags"/>. A kind with no living member of
    /// its role has no hit.
    /// </summary>
    public static void BeginHealer(SimulationContext ctx, DamagePattern pattern, EnemyTarget enemy)
    {
        Repeat(ctx, pattern, pattern.TankHit, pattern.TankHitInterval, DamagePattern.TankHitName, c =>
        {
            foreach (var member in c.Party)
            {
                if (member.Health.IsDead || member.Spec.Role != Role.Tank) continue;
                HealerHit(c, pattern, enemy, member, pattern.TankHit, DamagePattern.TankHitName);
                return;
            }
        });
        Repeat(ctx, pattern, pattern.PartyPulse, pattern.PartyPulseInterval, DamagePattern.PartyPulseName, c =>
        {
            foreach (var member in c.Party)
            {
                if (!member.Health.IsDead) HealerHit(c, pattern, enemy, member, pattern.PartyPulse, DamagePattern.PartyPulseName);
            }
        });
        Repeat(ctx, pattern, pattern.MemberHit, pattern.MemberHitInterval, DamagePattern.MemberHitName, c =>
        {
            int living = 0;
            foreach (var member in c.Party)
            {
                if (!member.Health.IsDead && member.Spec.Role != Role.Tank) living++;
            }
            if (living == 0) return;
            int pick = Math.Min(living - 1, (int)(c.PartyRng.NextDouble() * living));
            foreach (var member in c.Party)
            {
                if (member.Health.IsDead || member.Spec.Role == Role.Tank || pick-- > 0) continue;
                HealerHit(c, pattern, enemy, member, pattern.MemberHit, DamagePattern.MemberHitName);
                return;
            }
        });
    }

    /// <summary>
    /// A tank's pattern on the hero: <see cref="DamagePattern.AutoAttack"/>, <see cref="DamagePattern.PhysicalHit"/> and
    /// <see cref="DamagePattern.MagicHit"/>, each a base amount × <paramref name="difficulty"/>'s
    /// <see cref="DifficultyLevel.Damage"/> × the enemy's <see cref="EnemyTarget.DamageScale"/>, with its kind's school and
    /// preset, so the hero's armor, dodge, parry, block, damage taken modifiers and absorbs act on it.
    /// </summary>
    public static void BeginTank(SimulationContext ctx, DamagePattern pattern, EnemyTarget enemy, DifficultyLevel difficulty)
    {
        TankKind(ctx, pattern, enemy, difficulty, pattern.AutoAttack, pattern.AutoAttackInterval, DamagePattern.AutoAttackName,
            DamageSchool.Physical, DamagePattern.AutoAttackPreset);
        TankKind(ctx, pattern, enemy, difficulty, pattern.PhysicalHit, pattern.PhysicalHitInterval, DamagePattern.PhysicalHitName,
            DamageSchool.Physical, DamagePattern.PhysicalHitPreset);
        TankKind(ctx, pattern, enemy, difficulty, pattern.MagicHit, pattern.MagicHitInterval, DamagePattern.MagicHitName,
            DamageSchool.Magic, DamagePattern.MagicHitPreset);
    }

    private static void TankKind(SimulationContext ctx, DamagePattern pattern, EnemyTarget enemy, DifficultyLevel difficulty, double amount,
        double interval, string name, DamageSchool school, EffectCalculationPreset preset) =>
        Repeat(ctx, pattern, amount, interval, name, c =>
        {
            double raw = amount * pattern.Scale * difficulty.Damage * enemy.DamageScale(c.CurrentTime) * c.Outcomes.RollIncomingSpread(pattern.Spread, c);
            c.DealDamageTo(c.HeroMember, new IncomingHit(enemy, DamagePattern.AbilityId, name, raw, school, preset.Flags));
        });

    private static void HealerHit(SimulationContext ctx, DamagePattern pattern, EnemyTarget enemy, PartyMember member, double share, string name)
    {
        double amount = share * pattern.Scale * member.Health.Max * ctx.Outcomes.RollIncomingSpread(pattern.Spread, ctx);
        ctx.DealDamageTo(member, new IncomingHit(enemy, DamagePattern.AbilityId, name, amount, DamagePattern.HealerSchool, HealerHitFlags));
    }

    // A kind's hits, each interval from now; none for an amount or a scale of 0.
    private static void Repeat(SimulationContext ctx, DamagePattern pattern, double amount, double interval, string name, Action<SimulationContext> hit)
    {
        if (amount * pattern.Scale <= 0 || interval <= 0) return;
        Action<SimulationContext>? next = null;
        next = c =>
        {
            hit(c);
            c.Schedule(Interval(c, pattern, interval), next!, name);
        };
        ctx.Schedule(Interval(ctx, pattern, interval), next, name);
    }

    private static SimTime Interval(SimulationContext ctx, DamagePattern pattern, double interval) =>
        SimTime.FromSeconds(interval * IncomingRolls.Spread(ctx.PartyRng, pattern.IntervalSpread));
}
