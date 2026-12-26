using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class UnscarredSoul : Talent
{
    public const int ReflectEffectId = 2340;
    public static readonly ProcKey ProcKey = ProcKey.Of("unscarred_soul");

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Helena helena) return;
        var reflect = new Reflect(helena);
        if (hero.GetAbility<HoldTheLine>() is { } holdTheLine)
            holdTheLine.BarrierConsumptionScaler = holdTheLine.Tuned.BarrierLoggedConsumptionScaler * Tuned.TalentMeleeCleaveAbsorbBuffReducedDamageReflectDamageAbsorbDamageMultiplier;
        hero.AddDefensiveProc(ProcKey, (ctx, enemy) =>
        {
            if (enemy is { IsSleeping: false }) reflect.DealDamage(ctx, enemy);
        });
        var barrier = hero.GetAbility<HoldTheLine>();
        hero.OnDamageTaken += (taken, hit, ctx) =>
        {
            if (hero.FollowsLog || hit.Enemy is not { IsSleeping: false } enemy || taken.Amount + taken.Absorbed <= 0) return;
            if (barrier?.BarrierAbsorb is not { } absorb || absorb.EndTime <= ctx.CurrentTime) return;
            if (absorb.Amount <= 0 && taken.Absorbed <= 0) return;
            reflect.DealDamage(ctx, enemy);
        };
    }

    private sealed class Reflect : Ability
    {
        public Reflect(Helena owner) : base(owner, LogIds.Effect(ReflectEffectId), TalentName)
        {
            BaseCoefficient = Tunings.Of<Tuning>().StrengthCoefficient;
            DamageLogId = LogIds.Effect(ReflectEffectId);
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
