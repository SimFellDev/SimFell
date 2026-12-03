namespace FellowshipSim.Engine.Replay;

public sealed record DamageGates(bool InScope, bool NormalOff, bool CritOff, bool Scattered, bool EngineOnlyOff, bool MissingOff, bool Mispaired);
