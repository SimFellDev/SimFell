namespace FellowshipSim.Engine.Ranking;

internal static class StudentT
{
    private const double WallaceScale = 8;

    private const double WallaceNumerator = 3;

    public static double ErrorsOf(double normalErrors, double degreesOfFreedom)
    {
        var freedom = Math.Max(1, degreesOfFreedom);
        var errors = normalErrors * (WallaceScale * freedom + WallaceNumerator) / (WallaceScale * freedom + 1);
        return Math.Sqrt(freedom * double.ExpM1(errors * errors / freedom));
    }
}
