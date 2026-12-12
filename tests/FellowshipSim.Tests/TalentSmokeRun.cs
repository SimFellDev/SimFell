using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests;

internal readonly record struct TalentSmokeRun(MonteCarloResult Result, Hero Hero, Dictionary<string, int> Gained);
