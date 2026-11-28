namespace FellowshipSim.Core.Engine;

/// <summary>
/// One kind of hit of a <see cref="DamagePattern"/>: a generic enemy hit on the party, its profile line
/// <c>incoming_hit=&lt;name&gt;,...</c>.
/// <list type="bullet">
/// <item><see cref="Name"/> is the kind's row in a result's damage taken.</item>
/// <item>Each cast hits the members of <see cref="Target"/>: <see cref="Count"/> of them for <see cref="IncomingHitTarget.Random"/>
/// and <see cref="IncomingHitTarget.NotTank"/>.</item>
/// <item>A hit is <see cref="Amount"/> × the fight's <see cref="Dungeons.DifficultyLevel.Damage"/> × the pattern's
/// <see cref="DamagePattern.Scale"/> × the enemy's <see cref="EnemyTarget.DamageScale"/> × a spread roll of
/// <see cref="Spread"/>: an unmitigated amount of school <see cref="School"/>, which each member's own terms take under the
/// flags of the <see cref="EffectCalculationPresets"/> row <see cref="Preset"/> (<see cref="SimulationContext.DealDamageTo"/>).
/// The spread roll has a mean of 1, so <see cref="Amount"/> is the mean hit.</item>
/// <item>The kind's events are <see cref="Interval"/> seconds apart on average, the first <see cref="First"/> seconds into the
/// kind's phase (one rolled interval when null). Each interval is <see cref="Interval"/> × a log-normal roll of
/// <see cref="IntervalSigma"/> (<see cref="IncomingRolls.LogNormal"/>), or with none × a spread roll of
/// <see cref="IntervalSpread"/>; both rolls have a mean of 1. Each event is <see cref="Burst"/> casts <see cref="BurstGap"/>
/// seconds apart.</item>
/// <item>With a <see cref="Period"/> and a <see cref="Duration"/> above 0 the kind is a damage over time: a cast puts it on
/// each of its members, ticking a periodic hit every <see cref="Period"/> seconds for <see cref="Duration"/> seconds, and a
/// cast on a member that has it refreshes its duration.</item>
/// <item>The kind hits in its <see cref="Phase"/> alone, and its events wait out the time outside it.</item>
/// </list>
/// A <see cref="Spread"/> or <see cref="IntervalSpread"/> of null is the pattern's.
/// </summary>
public sealed record IncomingHitKind(string Name, IncomingHitTarget Target, DamageSchool School, string Preset, double Amount, double Interval,
    int Count = 1, double? First = null, int Burst = 1, double BurstGap = 0, double Period = 0, double Duration = 0,
    IncomingHitPhase Phase = IncomingHitPhase.Any, double? Spread = null, double? IntervalSpread = null, double? IntervalSigma = null)
{
    /// <summary>True for a damage over time: a <see cref="Period"/> and a <see cref="Duration"/> above 0.</summary>
    public bool Periodic => Period > 0 && Duration > 0;

    /// <summary>The flags of <see cref="Preset"/>; none for a name no row has.</summary>
    public EffectCalculationFlags Flags => EffectCalculationPresets.ByName(Preset)?.Flags ?? EffectCalculationFlags.None;

    /// <summary>The hits a member takes from one event: <see cref="Burst"/>, times the ticks of a damage over time.</summary>
    public double HitsAnEvent => Burst * (Periodic ? Math.Floor(Duration / Period + 1e-9) : 1);
}
