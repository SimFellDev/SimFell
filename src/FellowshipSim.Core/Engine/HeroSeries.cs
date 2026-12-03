namespace FellowshipSim.Core.Engine;

public sealed record HeroSeries(IReadOnlyList<double> Healing, IReadOnlyList<double> Taken, IReadOnlyList<double> Mitigated, IReadOnlyList<double> SelfHealing);
