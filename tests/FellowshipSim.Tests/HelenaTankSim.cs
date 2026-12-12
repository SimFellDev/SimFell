using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests;

public readonly record struct HelenaTankSim(HelenaTankFights.Rates Rates, MonteCarloResult Result);
