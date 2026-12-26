namespace FellowshipSim.Engine.Ranking;

internal readonly record struct FightSample(double Mean, double Variance, int Fights)
{
    public double SquaredError => Variance / Fights;
}
