namespace FellowshipSim.Engine.Ranking;

public sealed record RankPlan(IReadOnlyList<RankStage> Stages, long ExpectedFights)
{
    public const int MostAfterLow = 500;

    public const int MostAfterMedium = 40;

    public const int MostCustomizationsAfterMedium = 5;

    public const int FightsLostAtAStagesEnd = 800;

    private const double TopUpsOfTheFirstStage = 1.3;

    private readonly record struct Kept(double Share, double SharePerPercent)
    {
        public double ShareAt(double percent) => Math.Min(1, Share + SharePerPercent * percent);
    }

    private static readonly Kept GainsOfDrops = new(0.25, 0.145);

    private static readonly Kept BestOfDpsChanges = new(0, 0.03);

    private static readonly Kept BestOfSurvivalChanges = new(0.02, 0.28);

    private static readonly Kept BestOfCombinations = new(0, 0.05);

    public static RankPlan For(RankingKind kind, string hero, SimSettings settings, int candidates, RankFocus focus) =>
        Of(kind, focus, MeasuredFights.Of(hero, focus).DeviationPercentAt(settings.DurationSeconds), candidates);

    public static RankPlan Of(RankingKind kind, RankFocus focus, double deviationPercent, int candidates) =>
        RankPrecisions.All.Select(first => StartingAt(first, kind, focus, deviationPercent, candidates)).MinBy(p => p.ExpectedFights)!;

    private static RankPlan StartingAt(RankPrecision first, RankingKind kind, RankFocus focus, double deviationPercent, int candidates)
    {
        IReadOnlyList<RankPrecision> precisions = [.. RankPrecisions.All.Where(p => p >= first)];
        var stages = new List<RankStage>();
        var (cost, chance, left, before, wornBefore) = (0.0, 1.0, (double)candidates, 0, 0);
        foreach (var precision in precisions)
        {
            var inStage = (int)Math.Ceiling(Math.Max(1, left));
            var stage = RankStage.Of(focus.PrecisionMeasure, precision, deviationPercent, inStage, MostKept(kind, precision), ReachOf(kind, precision));
            stages.Add(stage);
            var (fights, wornFights) = (Math.Max(before, stage.FirstFights), Math.Max(wornBefore, stage.WornBlock(inStage)));
            var topUps = before == 0 && fights > RankPrecisions.LeastFights ? TopUpsOfTheFirstStage : 1;
            cost += chance * (topUps * (Math.Max(1, left) * (fights - before) + wornFights - wornBefore) + FightsLostAtAStagesEnd);
            (before, wornBefore) = (fights, wornFights);
            var error = deviationPercent * Math.Sqrt(1.0 / fights + 1.0 / (stage.SurvivorsReach == RankReach.Base ? wornFights : fights));
            var behindPercent = RankRun.ClearErrors(candidates, precisions.Count, fights - 1) * error;
            left = Math.Min(stage.MostSurvivors, KeptBy(stage.SurvivorsReach, kind, focus.Measure).ShareAt(behindPercent) * candidates);
            chance = 1 - Math.Pow(1 - GainsOfDrops.ShareAt(behindPercent), candidates);
        }
        return new RankPlan(stages, (long)cost);
    }

    private static Kept KeptBy(RankReach reach, RankingKind kind, RankMeasure measure) => kind switch
    {
        RankingKind.Droptimizer when reach == RankReach.Base => GainsOfDrops,
        RankingKind.BestInBag => BestOfCombinations,
        _ when measure == RankMeasure.Dps => BestOfDpsChanges,
        _ => BestOfSurvivalChanges,
    };

    private static int MostKept(RankingKind kind, RankPrecision precision) => precision switch
    {
        RankPrecision.Low => MostAfterLow,
        RankPrecision.Medium => kind == RankingKind.Customizations ? MostCustomizationsAfterMedium : MostAfterMedium,
        _ => int.MaxValue,
    };

    private static RankReach ReachOf(RankingKind kind, RankPrecision precision) =>
        kind == RankingKind.Droptimizer && precision == RankPrecision.Low ? RankReach.Base : RankReach.Leader;
}
