namespace FellowshipSim.Core.Engine;

public static class IncomingRolls
{
    public static IncomingHitOutcome Outcome(SimulationRng rng, in IncomingHitChances chances)
    {
        if (chances.Miss <= 0 && chances.Dodge <= 0 && chances.Parry <= 0 && chances.Block <= 0 && chances.Crit <= 0) return IncomingHitOutcome.Hit;
        var roll = rng.NextDouble();
        if ((roll -= Math.Max(chances.Miss, 0)) < 0) return IncomingHitOutcome.Miss;
        if ((roll -= Math.Max(chances.Dodge, 0)) < 0) return IncomingHitOutcome.Dodge;
        if ((roll -= Math.Max(chances.Parry, 0)) < 0) return IncomingHitOutcome.Parry;
        if ((roll -= Math.Max(chances.Block, 0)) < 0) return IncomingHitOutcome.Block;
        if ((roll -= Math.Max(chances.Crit, 0)) < 0) return IncomingHitOutcome.Crit;
        return IncomingHitOutcome.Hit;
    }

    public const double SpreadRollHalfWidth = 0.5;

    public static double Spread(SimulationRng rng, double spread) =>
        spread <= 0 ? 1.0 : 1.0 + spread * (2.0 * rng.NextDouble() - 1.0) * SpreadRollHalfWidth;

    public static double LogNormal(SimulationRng rng, double sigma)
    {
        if (sigma <= 0) return 1.0;
        var standardNormal = Math.Sqrt(-2.0 * Math.Log(1.0 - rng.NextDouble())) * Math.Cos(2.0 * Math.PI * rng.NextDouble());
        return Math.Exp(sigma * standardNormal - sigma * sigma / 2);
    }
}
