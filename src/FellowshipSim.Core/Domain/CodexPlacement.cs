namespace FellowshipSim.Core.Domain;

public sealed record CodexPlacement(int CreatureId, Func<GameCreature> NewCreature, double PositionX, double PositionY, int? Patrol);
