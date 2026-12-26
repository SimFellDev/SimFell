namespace FellowshipSim.Core.Engine;

internal sealed class GuardedOutcomes(FightGuard guard, IOutcomeSource outcomes) : IOutcomeSource
{
    private IOutcomeSource At(SimulationContext ctx)
    {
        guard.Count(ctx.CurrentTime);
        return outcomes;
    }

    public bool RollProc(ProcKey procKey, double chance, SimulationContext ctx, EnemyTarget? target = null) => At(ctx).RollProc(procKey, chance, ctx, target);

    public IReadOnlyList<EnemyTarget> SelectTargets(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx) =>
        At(ctx).SelectTargets(damageLogId, candidates, ctx);

    public EnemyTarget? ChooseTarget(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx, EnemyTarget? preferred = null) =>
        At(ctx).ChooseTarget(damageLogId, candidates, ctx, preferred);

    public IReadOnlyList<EnemyTarget> SelectApplicationTargets(int effectLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx) =>
        At(ctx).SelectApplicationTargets(effectLogId, candidates, ctx);

    public HitOutcome ResolveHit(in HitRequest hit, SimulationContext ctx) => At(ctx).ResolveHit(hit, ctx);

    public double Land(in HitRequest landed, HitOutcome outcome, SimulationContext ctx) => outcomes.Land(landed, outcome, ctx);

    public SimTime TickAt(in TickRequest tick, SimulationContext ctx) => At(ctx).TickAt(tick, ctx);

    public double RollDuration(in EffectDurationRequest application, SimulationContext ctx) => At(ctx).RollDuration(application, ctx);

    public double RollDelay(double maxSeconds, SimulationContext ctx) => At(ctx).RollDelay(maxSeconds, ctx);

    public void HitFinished(SimulationContext ctx) => outcomes.HitFinished(ctx);

    public SimTime ReactionDelay(ReactionHold hold, ReactionDelays reactions, SimulationContext ctx) => At(ctx).ReactionDelay(hold, reactions, ctx);

    public double LoggedHitAmount(int damageLogId, EnemyTarget target, SimulationContext ctx) => At(ctx).LoggedHitAmount(damageLogId, target, ctx);

    public IncomingHitOutcome ResolveIncomingHit(in IncomingHit hit, PartyMember member, in IncomingHitChances chances, SimulationContext ctx) =>
        At(ctx).ResolveIncomingHit(hit, member, chances, ctx);

    public double RollIncomingSpread(double spread, SimulationContext ctx) => At(ctx).RollIncomingSpread(spread, ctx);

    public HealOutcome ResolveHeal(in HealRequest heal, SimulationContext ctx) => At(ctx).ResolveHeal(heal, ctx);

    public bool RollAbsorbCrit(Absorb absorb, double chance, SimulationContext ctx) => At(ctx).RollAbsorbCrit(absorb, chance, ctx);

    public double RollDeathPrevention(double lowest, double highest, SimulationContext ctx) => At(ctx).RollDeathPrevention(lowest, highest, ctx);

    public IReadOnlyList<PartyMember> SelectMembers(int healLogId, IReadOnlyList<PartyMember> candidates, double members, SimulationContext ctx) =>
        At(ctx).SelectMembers(healLogId, candidates, members, ctx);
}
