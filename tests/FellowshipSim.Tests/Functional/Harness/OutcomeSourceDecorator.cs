using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public abstract class OutcomeSourceDecorator(IOutcomeSource inner) : IOutcomeSource
{
    protected IOutcomeSource Inner { get; } = inner;

    public virtual bool RollProc(ProcKey procKey, double chance, SimulationContext ctx, EnemyTarget? target = null) =>
        Inner.RollProc(procKey, chance, ctx, target);

    public virtual IReadOnlyList<EnemyTarget> SelectTargets(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx) =>
        Inner.SelectTargets(damageLogId, candidates, ctx);

    public virtual EnemyTarget? ChooseTarget(int damageLogId, IReadOnlyList<EnemyTarget> candidates, SimulationContext ctx, EnemyTarget? preferred = null) =>
        Inner.ChooseTarget(damageLogId, candidates, ctx, preferred);

    public virtual HitOutcome ResolveHit(in HitRequest hit, SimulationContext ctx) => Inner.ResolveHit(hit, ctx);

    public virtual double Land(in HitRequest landed, HitOutcome outcome, SimulationContext ctx) => Inner.Land(landed, outcome, ctx);

    public virtual SimTime TickAt(in TickRequest tick, SimulationContext ctx) => Inner.TickAt(tick, ctx);

    public virtual void HitFinished(SimulationContext ctx) => Inner.HitFinished(ctx);

    public virtual SimTime ReactionDelay(ReactionHold hold, ReactionDelays reactions, SimulationContext ctx) => Inner.ReactionDelay(hold, reactions, ctx);

    public virtual double LoggedHitAmount(int damageLogId, EnemyTarget target, SimulationContext ctx) => Inner.LoggedHitAmount(damageLogId, target, ctx);

    public virtual double RollDuration(in EffectDurationRequest application, SimulationContext ctx) => Inner.RollDuration(application, ctx);

    public virtual double RollDelay(double maxSeconds, SimulationContext ctx) => Inner.RollDelay(maxSeconds, ctx);

    public virtual IncomingHitOutcome ResolveIncomingHit(in IncomingHit hit, PartyMember member, in IncomingHitChances chances, SimulationContext ctx) =>
        Inner.ResolveIncomingHit(hit, member, chances, ctx);

    public virtual double RollIncomingSpread(double spread, SimulationContext ctx) => Inner.RollIncomingSpread(spread, ctx);

    public virtual HealOutcome ResolveHeal(in HealRequest heal, SimulationContext ctx) => Inner.ResolveHeal(heal, ctx);

    public virtual bool RollAbsorbCrit(Absorb absorb, double chance, SimulationContext ctx) => Inner.RollAbsorbCrit(absorb, chance, ctx);

    public virtual IReadOnlyList<PartyMember> SelectMembers(int healLogId, IReadOnlyList<PartyMember> candidates, double members, SimulationContext ctx) =>
        Inner.SelectMembers(healLogId, candidates, members, ctx);
}
