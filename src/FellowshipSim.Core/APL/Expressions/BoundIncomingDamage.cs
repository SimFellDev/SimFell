namespace FellowshipSim.Core.APL.Expressions;

/// <summary>
/// The health the hero lost to hits in the last <paramref name="window"/> (<c>incoming_damage_&lt;n&gt;s</c>), or with
/// <paramref name="percent"/> that amount in percent of its max health (<c>.pct</c>). A hit adds to it in an event, and a
/// hit leaves it <paramref name="window"/> after it landed with no event, so the value breaks there.
/// </summary>
internal sealed class BoundIncomingDamage(SimTime window, bool percent) : BoundNumeric
{
    public override double EvaluateNumeric(SimulationContext ctx) => NumericAt(ctx, ctx.CurrentTime);

    internal override SimTime Until(SimulationContext ctx) => ctx.HeroMember.DamageHistory.Leaves(ctx.CurrentTime, window);

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        double taken = ctx.HeroMember.DamageHistory.Taken(time, window);
        return percent ? PropertyExpression.IncomingDamageShare(ctx, taken) : taken;
    }
}
