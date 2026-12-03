namespace FellowshipSim.Core.Domain;

public sealed record CodexPlacement(int CreatureId, Func<GameCreature> NewCreature, double X, double Y, int? Patrol);
