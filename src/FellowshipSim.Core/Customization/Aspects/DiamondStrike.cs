using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Core.Customization.Aspects;

public partial class DiamondStrike : Aspect
{
    public const int DamageEffectId = 96;
    public const int AmplifyEffectId = 95;
    public static readonly ProcKey ProcKey = ProcKey.Of("diamond_strike");
    public const double AmplifySeconds = 20.0;
    public const int AmplifyMaxStacks = 5;
    public const double DamagePerAmplifyStack = 0.40;
    public const double DamagePerHarmoniousSoulStack = 0.35;

    public static readonly AuraDef Amplified = AuraDef.Tuned(t => AuraDef.Effect("Diamond Strike: Amplified", AmplifyEffectId,
        t.Of<Tuning>().AmplifySeconds, t.Of<Tuning>().AmplifyMaxStacks));

    public override int Id => AspectId;
    public override string Name => AspectName;

    public override void Bind(Hero hero)
    {
        var beam = new Beam(hero, ForRank(Tuned.DamagePrimaryAttributeCoefficientByRank));
        var rppm = new RealPpm(ProcKey, Tuned.AspectProcsPerMinute);
        hero.OnDamageDealt += (in dmg) =>
        {
            if (dmg.Target is not { } target || dmg.SimContext is not { } ctx || dmg.AbilityId == beam.DamageLogId) return;
            if (!rppm.Roll(hero, ctx, target)) return;
            var now = ctx.CurrentTime;
            var amplified = target.Auras.GetStacks(Amplified, now);
            var harmonious = hero.Gems.OfType<Diamond>().FirstOrDefault()?.HarmoniousSoul;
            var soul = harmonious == null ? 0 : hero.Auras.GetStacks(harmonious, now);
            beam.DealDamage(ctx, target, damageMultiplier: (1.0 + Tuned.DamagePerAmplifyStack * amplified) * (1.0 + Tuned.DamagePerHarmoniousSoulStack * soul));
            target.Auras.Apply(Amplified, now);
        };
    }

    private sealed class Beam : Ability
    {
        public Beam(Hero owner, double coefficient) : base(owner, LogIds.Effect(DamageEffectId), AspectName)
        {
            BaseCoefficient = coefficient;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
