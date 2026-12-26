using FellowshipSim.Core.Engine;

namespace FellowshipSim.Core.Import;

public sealed record RewardCurve(params IReadOnlyList<RewardPoint> Points)
{
    public double At(int difficulty)
    {
        if (difficulty <= Points[0].Difficulty) return Points[0].Value;
        foreach (var (from, to) in Points.Zip(Points.Skip(1)))
        {
            if (difficulty > to.Difficulty) continue;
            return from.Value + (to.Value - from.Value) * (difficulty - from.Difficulty) / (to.Difficulty - from.Difficulty);
        }
        return Points[^1].Value;
    }

    public int WholeAt(int difficulty) => (int)Math.Floor(At(difficulty) + Tolerance.Rounding);
}
