using FellowshipSim.Core.Heroes.Aeona.Abilities;

namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 592: "When your Entropy's Claim expires it erupts, applying Entropic Burst on all enemies near the target, dealing
/// 246% Intellect magic damage over 9 seconds to them. Damage is reduced beyond 5 targets." Ability 1957, granted to the
/// enemy by each instance of effect 2603, erupts as that instance is removed: it runs out, or the enemy dies or leaves
/// combat. The eruption applies effect 2819 on each enemy within <c>Constants.DotAoeAoeRadius</c> of the Claim's target (the
/// target among them while it lives; the sim has no positions and takes every enemy in combat): one stack each, up to
/// <see cref="MaxStacks"/>. Each tick is <c>Constants.DotAoeDotIntellectCoefficient</c> × Intellect × the stacks, every
/// <c>Constants.DotAoeDotTickInterval</c> s for <c>Constants.DotAoeDotDuration</c> s, times sqrt(5/N) beyond
/// <c>Constants.DotAoeAoeTargetCountDamageThreshold</c> enemies. Each application restarts the duration and the period timer,
/// and its Intellect, DamageScale and falloff are every stack's (game data: <c>GE_Lisa_Talent_SingleTargetDot_DotAoe_Dot</c>,
/// <c>AggregateBySource</c>; the gather 0x1450DB595 reads the spec's StackCount and the formula 0x145107A48 multiplies by it).
/// Its ticks relay as Entropy's Claim's (combat logs, n7zxK8harZT2wjDB fight 9: 2,642 heals of 1876 at 325 paired Entropy's
/// Claim ticks).
/// </summary>
public partial class EntropicBurst : Talent
{
    public const int EffectId = 2819;

    /// <summary>
    /// Game data: <c>StackCountMax</c> of <c>GE_Lisa_Talent_SingleTargetDot_DotAoe_Dot</c> (effect 2819). Combat logs: the
    /// <c>applydebuffstack</c> lines of 1002819 reach stack 10 in c6ga1PKVfJNb2yHA fight 1 and dA8yNqRDHchtX2xG fight 5.
    /// </summary>
    public const int MaxStacks = 10;

    /// <summary>
    /// Game data: <c>stackPeriodResetPolicy</c> ResetOnSuccessfulApplication of effect 2819: each application restarts the
    /// period timer at one full hasted period. Absent from the generated data of 2026-10-30; a generated field replaces it.
    /// </summary>
    public const bool ResetsPeriodOnApplication = true;

    public override string Name => TalentName;
    public override int Id => TalentId;

    /// <summary>Effect 2819 on the enemies, once the talent is bound.</summary>
    public AeonaDot? Burst { get; private set; }

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var claim = aeona.EntropysClaim;
        var burst = Burst = new AeonaDot(aeona, EffectId, TalentName, Constants.DotAoeDotIntellectCoefficient, Constants.DotAoeDotTickInterval,
            Constants.DotAoeDotDuration, MaxStacks)
        {
            RestartsPeriodOnApplication = ResetsPeriodOnApplication,
            SnapshotsSource = true,
        };
        burst.Dealt += (ctx, _, dealt, _) =>
        {
            if (claim.MassRelayShare > 0) aeona.MassRelay(ctx, claim, dealt, claim.MassRelayShare);
            else aeona.Relay(ctx, claim, dealt);
        };
        claim.Erosion.Removed += (ctx, target, leaving) => Erupt(ctx, burst, target, leaving);
    }

    /// <summary>
    /// The eruption of one Claim instance on <paramref name="target"/>: Entropic Burst on the enemies in combat, the target
    /// among them unless it is <paramref name="leaving"/> combat. A replay takes the enemies of the log's group of 1002819 hits.
    /// </summary>
    private static void Erupt(SimulationContext ctx, AeonaDot burst, EnemyTarget target, bool leaving)
    {
        // A dying target is still in combat as its effects come off (SimulationContext.EnemyDemising).
        IReadOnlyList<EnemyTarget> near = leaving ? ctx.ActiveEnemiesExcept(target)
            : ctx.ActiveEnemies.Count > 0 ? ctx.ActiveEnemies : [target];
        // An eruption inside a tick of a burst is no tick of it: a replay picks its enemies from the log's hit groups.
        var outerEffect = ctx.CurrentPeriodicEffect;
        double outerFraction = ctx.CurrentTickFraction;
        ctx.CurrentPeriodicEffect = null;
        ctx.CurrentTickFraction = 1.0;
        IReadOnlyList<EnemyTarget> struck;
        try { struck = near.Count > 0 ? ctx.Outcomes.SelectTargets(burst.DamageLogId, near, ctx) : []; }
        finally
        {
            ctx.CurrentPeriodicEffect = outerEffect;
            ctx.CurrentTickFraction = outerFraction;
        }
        double threshold = Constants.DotAoeAoeTargetCountDamageThreshold;
        double falloff = struck.Count > threshold ? Math.Sqrt(threshold / struck.Count) : 1.0;
        for (int i = 0; i < struck.Count; i++)
        {
            if (!struck[i].IsSleeping) burst.Apply(ctx, struck[i], multiplier: falloff);
        }
    }
}
