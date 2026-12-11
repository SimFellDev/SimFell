using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

public sealed record HitTakenPair(LogHitTaken Log, DamageTaken Engine, DamageSchool School, EffectCalculationFlags Flags, IncomingHitChances Chances,
    bool ByLogRule = false, double HookParts = 0.0, double Armor = 0.0)
{
    public double LogHealthLoss => HealthLoss(Log, HookParts);

    public static double HealthLoss(LogHitTaken log, double hookParts) =>
        log.AbsorbLeft > 0 ? 0.0 : Math.Max(log.HealthAmount - (log.Absorbed - hookParts), 0.0);

    public static double HealthAfter(LogHitTaken log, double hp, double hookParts) =>
        log.Overkill > 0 ? hp : hp + log.HealthAmount - HealthLoss(log, hookParts);

    public double LogAbsorbed => Log.Immune ? 0.0 : Log.Absorbed;

    public double LogAfterMitigation => LogAbsorbed + LogHealthLoss;

    public double EngineAfterMitigation => Engine.Unmitigated - Engine.Mitigated;
}
