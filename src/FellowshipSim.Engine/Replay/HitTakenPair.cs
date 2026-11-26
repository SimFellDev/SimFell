using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// One logged hit on the player and the engine's result of it (<see cref="SimulationContext.DealDamageTo"/>): the school and
/// preset flags the replay gave it, and the chances of the hit's outcomes the engine had (<see cref="SimulationContext.IncomingChances"/>).
/// <see cref="NotAbsorbed"/> is the hit's logged <c>absorbed</c> parts of effects with no absorb (<see cref="LoggedAbsorbParts.NotAbsorbs"/>).
/// </summary>
public sealed record HitTakenPair(LogHitTaken Log, DamageTaken Engine, DamageSchool School, EffectCalculationFlags Flags, IncomingHitChances Chances,
    bool ByLogRule = false, double NotAbsorbed = 0.0)
{
    /// <summary>The log's health lost to the hit: max(amount + overkill − the absorbs' parts, 0).</summary>
    public double LogHealthLoss => Math.Max(Log.HealthAmount - (Log.Absorbed - NotAbsorbed), 0.0);

    /// <summary>The damage the log's parts prevented: the absorbs' parts ÷ <see cref="LoggedAbsorbParts.ConsumptionScaler"/>, and the other parts.</summary>
    public double LogPrevented => (Log.Absorbed - NotAbsorbed) / LoggedAbsorbParts.ConsumptionScaler + NotAbsorbed;
}
