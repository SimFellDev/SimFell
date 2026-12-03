using FellowshipSim.Core.Domain;

namespace FellowshipSim.Engine.Replay;

public sealed record IncomingOutcomes(double Hits, double Misses, double Dodges, double Parries, double Blocks, double Crits)
{
    public static readonly IncomingOutcomes None = new(0, 0, 0, 0, 0, 0);

    public IncomingOutcomes Add(IncomingOutcomes o) =>
        new(Hits + o.Hits, Misses + o.Misses, Dodges + o.Dodges, Parries + o.Parries, Blocks + o.Blocks, Crits + o.Crits);

    public IncomingOutcomes Scale(double factor) =>
        new(Hits * factor, Misses * factor, Dodges * factor, Parries * factor, Blocks * factor, Crits * factor);

    public static IncomingOutcomes Of(IncomingHitOutcome outcome) => new(1,
        outcome == IncomingHitOutcome.Miss ? 1 : 0, outcome == IncomingHitOutcome.Dodge ? 1 : 0, outcome == IncomingHitOutcome.Parry ? 1 : 0,
        outcome == IncomingHitOutcome.Block ? 1 : 0, outcome == IncomingHitOutcome.Crit ? 1 : 0);

    public static IncomingOutcomes Expected(in Core.Engine.IncomingHitChances chances)
    {
        double left = 1.0;
        double Take(double chance)
        {
            double p = Math.Clamp(chance, 0.0, left);
            left -= p;
            return p;
        }
        double miss = Take(chances.Miss), dodge = Take(chances.Dodge), parry = Take(chances.Parry), block = Take(chances.Block), crit = Take(chances.Crit);
        return new(1, miss, dodge, parry, block, crit);
    }

    public static IncomingHitOutcome FromHitType(int? hitType) => hitType switch
    {
        (int)RawHitType.Miss => IncomingHitOutcome.Miss,
        (int)RawHitType.Critical or ReplayScriptBuilder.HitTypeGrievousCrit => IncomingHitOutcome.Crit,
        (int)RawHitType.Block => IncomingHitOutcome.Block,
        (int)RawHitType.Dodge => IncomingHitOutcome.Dodge,
        (int)RawHitType.Parry => IncomingHitOutcome.Parry,
        _ => IncomingHitOutcome.Hit,
    };
}
