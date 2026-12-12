namespace FellowshipSim.Core.APL.Expressions;

internal sealed class BoundMemberAura(AuraName name, bool remains) : BoundNumeric
{
    private AuraSearch _search;

    private TargetEffect? Find(SimulationContext ctx, SimTime now, out SimTime seenGainAt)
    {
        seenGainAt = SimTime.Infinite;
        var actor = PropertyExpression.MemberOf(ctx).Actor;
        if (_search.Find(actor.Auras, name, now) is not { } aura) return null;
        if (actor is not Hero) return TargetEffect.Of(aura);
        seenGainAt = aura.SeenGainAt(now, ctx.ProcReactionTime);
        return aura.Seen(now, ctx.ProcReactionTime);
    }

    private double Read(TargetEffect? aura, SimTime time) =>
        !remains ? (aura != null ? 1.0 : 0.0)
        : aura is not { } effect ? 0.0
        : effect.ExpiresAt == SimTime.Infinite ? double.MaxValue
        : (effect.ExpiresAt - time).TotalSeconds;

    public override double EvaluateNumeric(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        return Read(Find(ctx, now, out _), now);
    }

    internal override SimTime Until(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        var seen = Find(ctx, now, out var seenGainAt);
        return Crossing.Earlier(seenGainAt, seen?.ExpiresAt ?? SimTime.Infinite);
    }

    internal override bool IsLevel(SimulationContext ctx) =>
        !remains || Find(ctx, ctx.CurrentTime, out _) is not { } aura || aura.ExpiresAt == SimTime.Infinite;

    internal override TimeCurve Curve(SimulationContext ctx) =>
        IsLevel(ctx) ? TimeCurve.Constant(EvaluateNumeric(ctx)) : TimeCurve.Line(EvaluateNumeric(ctx), -SimTime.SecondsPerMillisecond);

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        var aura = Find(ctx, ctx.CurrentTime, out _);
        return Read(aura is { } effect && time >= effect.ExpiresAt ? null : aura, time);
    }
}
