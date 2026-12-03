using FellowshipSim.Core.APL.Expressions;

namespace FellowshipSim.Core.APL;

public sealed class BoundAplSwitchTarget : BoundAplStep
{
    private readonly BoundTargetIf _targetIf;

    internal BoundAplSwitchTarget(BoundTargetIf targetIf, BoundExpression? condition) : base(condition) => _targetIf = targetIf;

    internal AplTargetSelection TargetSelection => _targetIf.Selection;

    internal EnemyTarget? Pick(SimulationContext ctx)
    {
        var active = ctx.ActiveEnemies;
        return active.Count == 0 ? null : _targetIf.Select(ctx, active);
    }

    public bool Run(SimulationContext ctx)
    {
        if (Pick(ctx) is not { } pick || pick == ctx.Player.CurrentTarget) return false;
        if (Condition != null && !BoundTargetIf.EvaluateAt(ctx, pick, Condition)) return false;
        ctx.Player.CurrentTarget = pick;
        return true;
    }

    internal SimTime NextChange(SimulationContext ctx)
    {
        var next = SimTime.Infinite;
        var active = ctx.ActiveEnemies;
        if (active.Count > 0) next = _targetIf.NextChange(ctx, active);
        if (Condition != null) next = Crossing.Earlier(next, BoundTargetIf.ChangeAt(ctx, Pick(ctx), Condition));
        return next;
    }

    public override string ToString() => AplSwitchTarget.ActionName;
}
