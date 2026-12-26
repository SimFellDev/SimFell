using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class ModifierValues
{
    private static readonly RankStage DpsStage = new(TargetError: 0.2, MostFights: 20_000, MostSurvivors: int.MaxValue);

    private static readonly RankStage EhrpsStage = new(TargetError: 0.7, MostFights: 6_000, MostSurvivors: int.MaxValue);

    private static readonly RankStage HpsStage = new(TargetError: 1.5, MostFights: 10_000, MostSurvivors: int.MaxValue);

    public static RankStage StageFor(RankMeasure measure) => measure switch
    {
        RankMeasure.Ehrps => EhrpsStage,
        RankMeasure.Hps => HpsStage,
        _ => DpsStage,
    };

    public static IReadOnlyList<ModifierChange> Changes(CharacterBuild build, IReadOnlySet<ModifierKind>? kinds = null)
    {
        var worn = new BuildModifiers(build).All();
        return [.. worn.Keys.Where(Measured).Select(m => new ModifierChange(m, -1)),
            .. BuildModifiers.Options(build.Hero).Where(o => o.Value > 0 && !worn.ContainsKey(o.Key) && Measured(o.Key)).Select(o => new ModifierChange(o.Key, 1))];

        bool Measured(Modifier modifier) => kinds == null || kinds.Contains(modifier.Kind);
    }

    public static async Task<IReadOnlyDictionary<Modifier, double>> MeasureAsync(ISimEngine engine, SimcProfile profile, SimSettings settings,
        RankMeasure measure, IProgress<RankProgress>? progress = null, CancellationToken ct = default, IReadOnlySet<ModifierKind>? kinds = null)
    {
        var changes = Changes(profile.Build, kinds);
        var candidates = changes.Select((change, i) => new RankCandidate(i, new BuildChange(Modifiers: [change]))).ToList();
        var result = await engine.RankAsync(new RankRequest(profile, settings with { Iterations = 1, TargetError = 0 }, candidates,
            new RankOptions([StageFor(measure)], measure, FullResults: 0)), progress, ct);
        return result.Rows.ToDictionary(row => changes[row.CandidateId!.Value].Modifier,
            row => changes[row.CandidateId!.Value].Count * RankComparison.Gain(measure, row, result.Base));
    }
}
