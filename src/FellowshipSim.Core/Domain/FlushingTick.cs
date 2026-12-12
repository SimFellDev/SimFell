namespace FellowshipSim.Core.Domain;

public readonly record struct FlushingTick(int DamageLogId, HastedTimer Timer);
