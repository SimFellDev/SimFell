using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

/// <summary>
/// Talent 390: "The absorb shield from your Empowered Shield Slams takes 20% reduced damage &amp; enemies that attack you while
/// it is active take 100% Strength physical damage." The barrier loses 0.8 of each part it takes (tuning
/// <c>MeleeCleaveAbsorbBuff.ReducedDamageReflectDamage.AbsorbDamageMultiplier</c> 0.8, effect 2339:
/// <see cref="HoldTheLine.BarrierConsumptionScaler"/>). The reflect is ability 1591, its hits effect 2340: in a sim each enemy
/// hit on Helena while the barrier holds deals it to the enemy; a replay deals each reflect hit the log has.
/// UNVERIFIED: no logged Helena has the talent.
/// </summary>
public partial class UnscarredSoul : Talent
{
    public const int ReflectEffectId = 2340;
    public const string ProcKey = "unscarred_soul";

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Helena helena) return;
        var reflect = new Reflect(helena);
        if (hero.GetAbility<HoldTheLine>() is { } holdTheLine)
            holdTheLine.BarrierConsumptionScaler = HoldTheLine.BarrierLoggedConsumptionScaler * Constants.TalentMeleeCleaveAbsorbBuffReducedDamageReflectDamageAbsorbDamageMultiplier;
        hero.AddDefensiveProc(ProcKey, (ctx, enemy) =>
        {
            if (enemy is { IsSleeping: false }) reflect.DealDamage(ctx, enemy);
        });
        // A sim's trigger: each enemy damage event on Helena with damage (the health lost plus the absorbed part,
        // DamageTaken.Amount + DamageTaken.Absorbed, above 0: Event.Incoming.Damage with TotalHealthChange below 0) while
        // her barrier holds, the hit that uses it up included. A replay fires the proc
        // at the log's hits.
        var barrier = hero.GetAbility<HoldTheLine>();
        hero.OnDamageTaken += (taken, hit, ctx) =>
        {
            if (hero.FollowsLog || hit.Enemy is not { IsSleeping: false } enemy || taken.Amount + taken.Absorbed <= 0) return;
            if (barrier?.BarrierAbsorb is not { } absorb || absorb.EndTime <= ctx.CurrentTime) return;
            if (absorb.Amount <= 0 && taken.Absorbed <= 0) return;
            reflect.DealDamage(ctx, enemy);
        };
    }

    /// <summary>The reflect's hit: 100% of Strength.</summary>
    private sealed class Reflect : Ability
    {
        public Reflect(Helena owner) : base(owner, LogIds.Effect(ReflectEffectId), TalentName)
        {
            BaseCoefficient = Constants.StrengthCoefficient;
            DamageLogId = LogIds.Effect(ReflectEffectId);
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
