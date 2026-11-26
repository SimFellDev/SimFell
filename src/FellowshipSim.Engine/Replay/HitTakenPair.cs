using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// One logged hit on the player and the engine's result of it (<see cref="SimulationContext.DealDamageTo"/>): the school and
/// preset flags the replay gave it, and the chances of the hit's outcomes the engine had (<see cref="SimulationContext.IncomingChances"/>).
/// </summary>
public sealed record HitTakenPair(LogHitTaken Log, DamageTaken Engine, DamageSchool School, EffectCalculationFlags Flags, IncomingHitChances Chances,
    bool ByLogRule = false);
