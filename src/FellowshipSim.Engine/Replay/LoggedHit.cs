using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// One enemy hit on a party member that <see cref="PatternReader"/> counts (<see cref="PatternReader.Hits"/>): its time in
/// seconds from the log's start, phase, member, ability and class, whether it was avoided, its <c>unmitigatedAmount</c>, the
/// amount it counts at (an avoided hit at the mean of its ability's landed hits on its member), its <c>amount</c>, its
/// <c>absorbed</c>, the member's absorb pool left after it, and its preset's flags.
/// </summary>
internal readonly record struct LoggedHit(double Time, IncomingHitPhase Phase, int Target, long Ability, DamageTakenClass Class,
    bool Avoided, double Unmitigated, double Counted, double Amount, double Absorbed, double AbsorbLeft, EffectCalculationFlags Flags)
{
    /// <summary>
    /// The hit after the member's mitigation and before every absorb and heal: <see cref="HealthLost"/> + <c>absorbed</c>, 0 for
    /// an avoided hit. The log's <c>amount</c> has the absorbed part in it: over the 41 whole-fight files of 0.5.1.0, the 11,574
    /// absorbed hits with no pool left have an <c>amount</c> of 0.982 of the unabsorbed rate of their member and ability, and
    /// <c>amount</c> + <c>absorbed</c> 1.499; the 48,092 with a pool left have an <c>absorbed</c> of 0.948 of it
    /// (PartyTermMeasureTests, pattern-model/party-terms.txt).
    /// </summary>
    public double BeforeAbsorbs => Avoided ? 0 : HealthLost + Absorbed;

    /// <summary>
    /// The member's health lost to the hit: 0 with an absorb pool left after it, else max(<c>amount</c> − <c>absorbed</c>, 0)
    /// (data/research/tank-healer/absorb-driver/answer.md).
    /// </summary>
    public double HealthLost => Avoided ? 0 : HealthLostOf(Amount, Absorbed, AbsorbLeft);

    /// <summary>
    /// The health a logged damage event takes: 0 with <paramref name="absorbLeft"/> above 0, else
    /// max(<paramref name="amount"/> − <paramref name="absorbed"/>, 0), since the log's <c>amount</c> has the absorbed part in it.
    /// </summary>
    public static double HealthLostOf(double amount, double absorbed, double absorbLeft) =>
        absorbLeft > 0 ? 0 : Math.Max(amount - absorbed, 0);
}
