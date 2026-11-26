namespace FellowshipSim.Core.APL.Expressions;

/// <summary>
/// A value of the party member <c>member.*</c> reads (<see cref="PropertyExpression.MemberValues"/>): its health, role or
/// whether it is the hero, which change only in events.
/// </summary>
internal sealed class BoundMemberValue(Func<PartyMember, SimulationContext, double> read) : BoundEventValue
{
    public override double EvaluateNumeric(SimulationContext ctx) => read(PropertyExpression.MemberOf(ctx), ctx);
}
