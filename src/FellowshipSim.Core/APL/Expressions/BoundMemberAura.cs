namespace FellowshipSim.Core.APL.Expressions;

/// <summary>
/// An aura on the party member <c>member.*</c> reads (<c>member.buff.&lt;aura&gt;.up</c>, or with <paramref name="remains"/>
/// <c>.remains</c>), found as <see cref="PropertyExpression.MemberAura"/> finds it. Its remaining time falls a second per
/// second to its expiry; another aura of the name appears only in an event, or as the action lists see a proc's gain on the
/// hero.
/// </summary>
internal sealed class BoundMemberAura(string slug, bool remains) : BoundNumeric
{
    // Speed: the aura of the name is searched for again only once its container's auras change, or the member changes.
    private AuraSearch _search;

    private TargetEffect? Find(SimulationContext ctx, SimTime now, out SimTime seenGainAt)
    {
        seenGainAt = SimTime.Infinite;
        var actor = PropertyExpression.MemberOf(ctx).Actor;
        if (_search.Find(actor.Auras, slug, now) is not { } aura) return null;
        if (actor is not Hero) return TargetEffect.Of(aura);
        seenGainAt = aura.SeenGainAt(now, ctx.ProcReactionTime);
        return aura.Seen(now, ctx.ProcReactionTime);
    }

    private double Read(TargetEffect? aura, SimTime time) =>
        !remains ? (aura != null ? 1.0 : 0.0)
        : aura is not { } a ? 0.0
        : a.ExpiresAt == SimTime.Infinite ? double.MaxValue
        : (a.ExpiresAt - time).TotalSeconds;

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
        IsLevel(ctx) ? TimeCurve.Constant(EvaluateNumeric(ctx)) : TimeCurve.Line(EvaluateNumeric(ctx), -0.001);

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        var aura = Find(ctx, ctx.CurrentTime, out _);
        return Read(aura is { } a && time >= a.ExpiresAt ? null : aura, time);
    }
}
