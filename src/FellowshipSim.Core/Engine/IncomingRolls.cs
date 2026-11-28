namespace FellowshipSim.Core.Engine;

/// <summary>
/// The rolls of an enemy's hit on a party member, on a fight's <see cref="SimulationContext.PartyRng"/>: the
/// <see cref="IOutcomeSource"/> members of an incoming hit in <see cref="RandomOutcomeSource"/> and in a replay's sources.
/// </summary>
public static class IncomingRolls
{
    /// <summary>
    /// One roll over the hit's table (native 0x14510C4D0): a miss, a dodge, a parry, a block and a crit, in that order, each
    /// over its chance; a hit past them all. A roll under a slot's chance is that slot's outcome, and otherwise the chance
    /// comes off the roll. A hit with every chance 0 rolls nothing.
    /// </summary>
    public static IncomingHitOutcome Outcome(SimulationRng rng, in IncomingHitChances chances)
    {
        if (chances.Miss <= 0 && chances.Dodge <= 0 && chances.Parry <= 0 && chances.Block <= 0 && chances.Crit <= 0) return IncomingHitOutcome.Hit;
        double roll = rng.NextDouble();
        if ((roll -= Math.Max(chances.Miss, 0)) < 0) return IncomingHitOutcome.Miss;
        if ((roll -= Math.Max(chances.Dodge, 0)) < 0) return IncomingHitOutcome.Dodge;
        if ((roll -= Math.Max(chances.Parry, 0)) < 0) return IncomingHitOutcome.Parry;
        if ((roll -= Math.Max(chances.Block, 0)) < 0) return IncomingHitOutcome.Block;
        if ((roll -= Math.Max(chances.Crit, 0)) < 0) return IncomingHitOutcome.Crit;
        return IncomingHitOutcome.Hit;
    }

    /// <summary>
    /// The half width of the spread roll: SpreadRoll is (rand() &amp; 0x7FFF) / 32767 − 0.5 (native 0x14510C5D0 to
    /// 0x14510C5F2), so a <c>DefaultSpread</c> of 0.2 is a band of ±10%.
    /// </summary>
    public const double SpreadRollHalfWidth = 0.5;

    /// <summary>
    /// The multiplier of a raw amount with <paramref name="spread"/>: SpreadRoll × spread + 1 (native 0x145107A0D,
    /// 0x145107A17), SpreadRoll uniform in [−0.5, 0.5). A spread of 0 rolls nothing.
    /// </summary>
    public static double Spread(SimulationRng rng, double spread) =>
        spread <= 0 ? 1.0 : 1.0 + spread * (2.0 * rng.NextDouble() - 1.0) * SpreadRollHalfWidth;

    /// <summary>
    /// A log-normal multiplier of mean 1 and log standard deviation <paramref name="sigma"/>: exp(sigma × z − sigma² / 2), z a
    /// standard normal draw (Box and Muller, 1958) of two rolls. Its coefficient of variation is sqrt(exp(sigma²) − 1). A sigma of
    /// 0 rolls nothing.
    /// </summary>
    public static double LogNormal(SimulationRng rng, double sigma)
    {
        if (sigma <= 0) return 1.0;
        double z = Math.Sqrt(-2.0 * Math.Log(1.0 - rng.NextDouble())) * Math.Cos(2.0 * Math.PI * rng.NextDouble());
        return Math.Exp(sigma * z - sigma * sigma / 2);
    }
}
