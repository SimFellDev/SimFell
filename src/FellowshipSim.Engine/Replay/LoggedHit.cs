using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

internal readonly record struct LoggedHit(double Time, IncomingHitPhase Phase, int Target, long Ability, DamageTakenClass Class,
    bool Avoided, double Unmitigated, double Counted, double Amount, double Absorbed, double AbsorbLeft, EffectCalculationFlags Flags,
    bool Immune)
{
    public double BeforeAbsorbs => Avoided || Immune ? 0 : HealthLost + Absorbed;

    public double HealthLost => Avoided || Immune ? 0 : HealthLostOf(Amount, Absorbed, AbsorbLeft);

    public static double HealthLostOf(double amount, double absorbed, double absorbLeft) =>
        absorbLeft > 0 ? 0 : Math.Max(amount - absorbed, 0);
}
