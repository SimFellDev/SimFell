using FellowshipSim.Core.Heroes.Aeona.Abilities;

namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 592: "When your Entropy's Claim expires it erupts, applying Entropic Burst on all enemies near the target, dealing
/// 246% Intellect magic damage over 9 seconds to them. Damage is reduced beyond 5 targets." Effect 2819 on each enemy the
/// eruption strikes: <c>Constants.DotAoeDotIntellectCoefficient</c> every <c>Constants.DotAoeDotTickInterval</c> s for
/// <c>Constants.DotAoeDotDuration</c> s, each tick times sqrt(5/N) beyond <c>Constants.DotAoeAoeTargetCountDamageThreshold</c>
/// enemies. Its ticks relay as Entropy's Claim's (combat logs, n7zxK8harZT2wjDB fight 9: 2,642 heals of 1876 at 325 paired
/// Entropy's Claim ticks).
/// </summary>
public partial class EntropicBurst : Talent
{
    public const int EffectId = 2819;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var claim = aeona.EntropysClaim;
        var burst = new AeonaDot(aeona, EffectId, TalentName, Constants.DotAoeDotIntellectCoefficient, Constants.DotAoeDotTickInterval,
            Constants.DotAoeDotDuration);
        aeona.Register(burst.Debuff);
        burst.Dealt += (ctx, _, dealt, _) =>
        {
            if (claim.MassRelayShare > 0) aeona.MassRelay(ctx, claim, dealt, claim.MassRelayShare);
            else aeona.Relay(ctx, claim, dealt);
        };
        claim.Erosion.Expired += (ctx, target) =>
        {
            IReadOnlyList<EnemyTarget> near = ctx.ActiveEnemies.Count > 0 ? ctx.ActiveEnemies : [target];
            var struck = ctx.Outcomes.SelectTargets(burst.DamageLogId, near, ctx);
            double threshold = Constants.DotAoeAoeTargetCountDamageThreshold;
            double falloff = struck.Count > threshold ? Math.Sqrt(threshold / struck.Count) : 1.0;
            for (int i = 0; i < struck.Count; i++)
            {
                if (!struck[i].IsSleeping) burst.Apply(ctx, struck[i], multiplier: falloff);
            }
        };
    }
}
