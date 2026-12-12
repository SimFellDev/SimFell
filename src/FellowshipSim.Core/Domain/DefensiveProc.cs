namespace FellowshipSim.Core.Domain;

public sealed record DefensiveProc(ProcKey ProcKey, Action<SimulationContext, EnemyTarget?> Fire, bool SimTriggered = false);
