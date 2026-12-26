namespace FellowshipSim.Engine.Ranking;

internal readonly record struct FightScale(double Dps, double Survival, double Constant = 0)
{
    public const double WornBalance = Percentage.PerFraction;

    private const double HalfOfTheBalance = WornBalance / 2;

    public static FightScale OfDps { get; } = new(1, 0);

    public static FightScale OfSurvival { get; } = new(0, 1);

    public static FightScale OfHealersBalance(double wornDps, double wornHps) => Balance(ShareOf(wornDps), ShareOf(wornHps), wornDps, wornHps);

    public static FightScale OfTanksBalance(double wornDps, double wornEhrps, double wornDtps) => Balance(ShareOf(wornDps), -ShareOf(wornDtps), wornDps, wornEhrps);

    private static FightScale Balance(double dps, double survival, double wornDps, double wornSurvival) =>
        new(dps, survival, WornBalance - dps * wornDps - survival * wornSurvival);

    private static double ShareOf(double wornMean) => wornMean > 0 ? HalfOfTheBalance / wornMean : 0;
}
