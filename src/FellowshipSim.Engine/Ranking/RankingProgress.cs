using System.Globalization;

namespace FellowshipSim.Engine.Ranking;

public sealed record RankingProgress(RankingStep Step, IReadOnlyList<RankPrecision> Stages, double Fraction, RankPrecision? Stage = null, double Share = 0,
    long FightsDone = 0, long FightsExpected = 0, int CandidatesDone = 0, int Candidates = 0, RankingRound? Round = null, IReadOnlyList<RankingStep>? Steps = null)
{
    public bool IsComplete(RankPrecision stage) => Step is RankingStep.FullResults or RankingStep.WholeGain || stage < Stage;

    public IReadOnlyList<RankingPart> Parts
    {
        get
        {
            var steps = Steps ?? [RankingStep.Candidates];
            var current = steps.Index().FirstOrDefault(s => s.Item == Step).Index;
            return [.. steps.Index().SelectMany(s => PartsOf(s.Item, s.Index.CompareTo(current)))];
        }
    }

    public string Text => Step == RankingStep.Combinations ? NameText : $"{RoundPrefix}{NameText}: {DoneText}";

    public string NameText => Step switch
    {
        RankingStep.Combinations => "Finding the combinations with different stats",
        RankingStep.Candidates when Stage is { } stage => RankPrecisions.StageTextOf(stage),
        _ => RankingSteps.NameOf(Step),
    };

    public string? RoundText => Round is { } round ? $"Round {round.Number} of at most {round.Most}" : null;

    public string CountText => Step switch
    {
        RankingStep.Combinations => "",
        RankingStep.Candidates => string.Create(CultureInfo.InvariantCulture, $"{CandidatesDone:N0} of {Candidates:N0} candidates"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{FightsDone:N0} of about {FightsExpected:N0} fights"),
    };

    public int SharePercent => (int)(Share * Percentage.PerFraction);

    private string RoundPrefix => RoundText is { } round ? $"{round}, " : "";

    private string DoneText => Step == RankingStep.Candidates ? $"{CountText}, {SharePercent}%" : CountText;

    private IReadOnlyList<RankingPart> PartsOf(RankingStep step, int order)
    {
        if (step != RankingStep.Candidates) return [new RankingPart(RankingSteps.NameOf(step), null, StateOf(order))];
        return [.. Stages.Select(s => new RankingPart(RankPrecisions.NameOf(s), s, StateOf(order != 0 || Stage == null ? order : s.CompareTo(Stage.Value))))];
    }

    private static RankingPartState StateOf(int order) => order switch
    {
        < 0 => RankingPartState.Complete,
        0 => RankingPartState.Current,
        _ => RankingPartState.Waiting,
    };
}
