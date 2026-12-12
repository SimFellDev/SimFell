using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests;

internal readonly record struct EnemyFightSetup(SimulationContext Context, EnemyTarget Enemy);
