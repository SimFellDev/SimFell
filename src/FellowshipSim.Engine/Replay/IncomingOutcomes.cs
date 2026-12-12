using FellowshipSim.Core.Domain;

namespace FellowshipSim.Engine.Replay;

public sealed record IncomingOutcomes(double Hits, double Misses, double Dodges, double Parries, double Blocks, double Crits)
{
    public static readonly IncomingOutcomes None = new(0, 0, 0, 0, 0, 0);

    public IncomingOutcomes Add(IncomingOutcomes other) =>
        new(Hits + other.Hits, Misses + other.Misses, Dodges + other.Dodges, Parries + other.Parries, Blocks + other.Blocks, Crits + other.Crits);

    public IncomingOutcomes Scale(double factor) =>
        new(Hits * factor, Misses * factor, Dodges * factor, Parries * factor, Blocks * factor, Crits * factor);

    public static IncomingOutcomes Of(IncomingHitOutcome outcome) => new(1,
        outcome == IncomingHitOutcome.Miss ? 1 : 0, outcome == IncomingHitOutcome.Dodge ? 1 : 0, outcome == IncomingHitOutcome.Parry ? 1 : 0,
        outcome == IncomingHitOutcome.Block ? 1 : 0, outcome == IncomingHitOutcome.Crit ? 1 : 0);

    public static IncomingOutcomes Expected(in Core.Engine.IncomingHitChances chances)
    {
        var left = 1.0;
        double Take(double chance)
        {
            var taken = Math.Clamp(chance, 0.0, left);
            left -= taken;
            return taken;
        }
        var miss = Take(chances.Miss);
        var dodge = Take(chances.Dodge);
        var parry = Take(chances.Parry);
        var block = Take(chances.Block);
        var crit = Take(chances.Crit);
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
