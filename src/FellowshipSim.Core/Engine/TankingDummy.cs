namespace FellowshipSim.Core.Engine;

/// <summary>
/// The Tanking Dummy (creature 4, <see cref="TankingDummyGameCreature"/>), each training dummy of a training fight with the
/// setting <c>incoming_damage</c> and no <c>enemy</c>: Dummy Slap, a hit back on the hero for each of the hero's hits on it.
/// Game data (<c>BP_TrainingDummyAI_Damager</c>, passive ability 518 <c>GA_Shared_TargetDummy_Passive_DamageMonitor</c>):
/// the dummy's behaviour asset <c>AIBC_Misc_TargetDummy</c> has no ability slot. The passive waits on
/// <c>Event.Incoming.Damage</c> (ubergraph offset 2233) and, for each damage event with a health change below 0 (offset 903)
/// that is no damage over time (offset 808), from a source within <see cref="MaxRange"/> (offsets 953 to 1250), applies
/// <c>GE_Shared_TargetDummy_Damage</c> (effect 613, Dummy Slap) to that source at once (offset 1847) with
/// <see cref="DamageFraction"/> of the hit's health change (offsets 1538 to 1737). The slap's preset is
/// <c>FlatTrue</c>: physical, no spread, no difficulty multiplier, no miss, dodge, parry, block or crit. So its size is
/// the hero's hit's, at every difficulty.
/// <para>The hit's health change is the hit before the dummy's <c>GE_Shared_TargetDummy_MinHealthIsMaxHealth</c> (effect
/// 2367) keeps its health full: the damage driver writes <c>TotalHealthChange</c> = −(health damage + absorbed) at binary
/// 0x1450DD6F9, before the MinHealth clamp at 0x1450C4E47. The dummy has no Expertise (it has no
/// <c>CRHeroAttributeSet</c>), so <c>FlatTrue</c>'s (Expertise + 1) is 1. UNVERIFIED: no log has a Dummy Slap.</para>
/// </summary>
public static class TankingDummy
{
    /// <summary>Dummy Slap's share of the hit on the dummy: <c>BP_TrainingDummyAI_Damager</c> CDO <c>OutGoing Damage Multiplier</c>.</summary>
    public const double DamageFraction = 0.5;

    /// <summary>The most distance of the hit's source from the dummy, in game units: the CDO's <c>Max Range</c>. The engine has no distance, so every hit counts.</summary>
    public const double MaxRange = 500;

    /// <summary>The slap's effect: <c>GE_Shared_TargetDummy_Damage</c>, display name "Dummy Slap".</summary>
    public const int DummySlapEffectId = 613;

    public const string DummySlapName = "Dummy Slap";

    /// <summary>The slap's ability in a result's damage taken: the passive that applies it, ability 518.</summary>
    public const int DamageMonitorAbilityId = 518;

    /// <summary>Dummy Slap's school and preset (<c>GE_Shared_TargetDummy_Damage</c> asset tags <c>EffectType.Physical</c>; preset <c>FlatTrue</c>).</summary>
    public const DamageSchool School = DamageSchool.Physical;

    /// <summary>The flags of preset <c>FlatTrue</c>.</summary>
    public static EffectCalculationFlags Flags => EffectCalculationPresets.FlatTrue.Flags;

    /// <summary>
    /// The hero's training dummies with <see cref="EnemyTarget.Creature"/> the Tanking Dummy slap the hero back from now until
    /// the returned handler is unsubscribed from <see cref="Hero.OnDamageDealt"/>.
    /// </summary>
    internal static DamageDealtHandler Begin(SimulationContext ctx)
    {
        void Slap(in DamageContext hit)
        {
            if (hit.Target is not { Creature.Id: TankingDummyGameCreature.ID } dummy || hit.Amount <= 0) return;
            // A damage over time's tick gives no slap.
            if (ctx.CurrentPeriodicEffect != null) return;
            ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(dummy, DamageMonitorAbilityId, DummySlapName, hit.Amount * DamageFraction, School, Flags));
        }
        DamageDealtHandler handler = Slap;
        ctx.Player.OnDamageDealt += handler;
        return handler;
    }
}
