namespace FellowshipSim.Engine.Ranking;

public readonly record struct SideValues(double Dps, double Survival)
{
    public double Of(RankMeasure side) => side == RankMeasure.Dps ? Dps : Survival;
}
