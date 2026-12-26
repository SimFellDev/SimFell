using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record RankOptions(IReadOnlyList<RankStage> Stages, RankMeasure Measure, int FullResults)
{
    public const int DefaultFullResults = 10;

    public static IReadOnlyList<RankStage> DpsStages { get; } =
    [
        new(TargetError: 1, MostFights: 10_000, MostSurvivors: 500),
        new(TargetError: 0.2, MostFights: 20_000, MostSurvivors: 40),
        new(TargetError: 0.05, MostFights: 100_000, MostSurvivors: int.MaxValue),
    ];

    public static IReadOnlyList<RankStage> EhrpsStages { get; } =
    [
        new(TargetError: 1.5, MostFights: 2_000, MostSurvivors: 500),
        new(TargetError: 0.7, MostFights: 6_000, MostSurvivors: 20),
        new(TargetError: 0.4, MostFights: 20_000, MostSurvivors: int.MaxValue),
    ];

    public static IReadOnlyList<RankStage> HpsStages { get; } =
    [
        new(TargetError: 4, MostFights: 2_000, MostSurvivors: 500),
        new(TargetError: 2, MostFights: 6_000, MostSurvivors: 15),
        new(TargetError: 1, MostFights: 20_000, MostSurvivors: int.MaxValue),
    ];

    public static IReadOnlyList<RankStage> StagesFor(RankMeasure measure) => measure switch
    {
        RankMeasure.Ehrps => EhrpsStages,
        RankMeasure.Hps => HpsStages,
        _ => DpsStages,
    };

    public static RankOptions For(Role role, bool incomingDamage)
    {
        var measure = MeasureFor(role, incomingDamage);
        return new RankOptions(StagesFor(measure), measure, DefaultFullResults);
    }

    public static RankOptions For(string hero, SimSettings settings)
    {
        var role = GameHeroData.ByName(hero)?.Role ?? Role.Dps;
        return For(role, settings.IncomingDamageFor(role));
    }

    private static RankMeasure MeasureFor(Role role, bool incomingDamage) => role switch
    {
        Role.Healer => RankMeasure.Hps,
        Role.Tank when incomingDamage => RankMeasure.Ehrps,
        _ => RankMeasure.Dps,
    };
}
