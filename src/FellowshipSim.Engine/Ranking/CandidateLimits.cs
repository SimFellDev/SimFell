namespace FellowshipSim.Engine.Ranking;

public sealed record CandidateLimits(int Dps, int Ehrps, int Hps)
{
    public static CandidateLimits Desktop { get; } = new(18_000, 13_000, 9_000);

    public static CandidateLimits Server { get; } = new(18_000, 12_300, 7_800);

    public static CandidateLimits Browser { get; } = new(3_900, 2_400, 2_400);

    public const int Smallest = 230;

    public int For(RankFocus focus) => focus.Survival switch
    {
        RankMeasure.Ehrps => Ehrps,
        RankMeasure.Hps => Hps,
        _ => Dps,
    };
}
