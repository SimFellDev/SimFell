using FellowshipSim.Core.Heroes.Aeona.Abilities;

namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class EntropicBurst : Talent
{
    public const int EffectId = 2819;

    public const int MaxStacks = 10;

    public const bool ResetsPeriodOnApplication = true;

    public override string Name => TalentName;
    public override int Id => TalentId;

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

    private static void Erupt(SimulationContext ctx, AeonaDot burst, EnemyTarget target, bool leaving)
    {
        IReadOnlyList<EnemyTarget> near = leaving ? ctx.ActiveEnemiesExcept(target)
            : ctx.ActiveEnemies.Count > 0 ? ctx.ActiveEnemies : [target];
        var struck = ctx.Outcomes.SelectApplicationTargets(burst.DamageLogId, near, ctx);
        double threshold = Constants.DotAoeAoeTargetCountDamageThreshold;
        double falloff = struck.Count > threshold ? Math.Sqrt(threshold / struck.Count) : 1.0;
        for (int i = 0; i < struck.Count; i++)
        {
            if (!struck[i].IsSleeping && !(leaving && struck[i] == target)) burst.Apply(ctx, struck[i], multiplier: falloff);
        }
    }
}
