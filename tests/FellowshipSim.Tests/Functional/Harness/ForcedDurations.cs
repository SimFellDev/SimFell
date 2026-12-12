using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public sealed class ForcedDurations(IOutcomeSource inner, Func<EffectDurationRequest, double?> force) : OutcomeSourceDecorator(inner)
{
    public List<DurationRoll> Rolls { get; } = new();

    public override double RollDuration(in EffectDurationRequest application, SimulationContext ctx)
    {
        var rolled = Inner.RollDuration(application, ctx);
        var seconds = force(application) ?? rolled;
        Rolls.Add(new DurationRoll(application.MinSeconds, application.MaxSeconds, seconds));
        return seconds;
    }
}
