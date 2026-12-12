using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Benchmarks;

public readonly record struct MidFightState(Hero Hero, SimulationContext Context, AplActionLists Actions);
