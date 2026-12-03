namespace FellowshipSim.Core.APL.Expressions;

internal sealed class BoundMemberValue(Func<PartyMember, SimulationContext, double> read) : BoundEventValue
{
    public override double EvaluateNumeric(SimulationContext ctx) => read(PropertyExpression.MemberOf(ctx), ctx);
}
