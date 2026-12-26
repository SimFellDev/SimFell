using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record DungeonGain(string Name, GearRolls Rolls, double ExpectedGain, double Chance, bool Offered = true);
