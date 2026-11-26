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
            holdTheLine.BarrierConsumptionScaler = Constants.TalentMeleeCleaveAbsorbBuffReducedDamageReflectDamageAbsorbDamageMultiplier;
        hero.AddDefensiveProc(ProcKey, (ctx, enemy) =>
        {
            if (enemy is { IsSleeping: false }) reflect.DealDamage(ctx, enemy);
        });
        // A sim's trigger: an enemy's hit on Helena while her barrier holds. A replay fires the proc at the log's hits.
        hero.OnIncomingHit += (hit, ctx) =>
        {
            if (hero.FollowsLog || hit.Enemy is not { IsSleeping: false } enemy) return;
            if (!ctx.HeroMember.Absorbs.Any(a => a.EffectId == HoldTheLine.BarrierEffectId && a.IsActive(ctx.CurrentTime))) return;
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
