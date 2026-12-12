using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Core.Engine;

public sealed record FightOptions(double LengthVariance = 0, bool HealthFollowsTime = false, double StartingSpirit = 0, bool Boss = true,
    DungeonProfile? Dungeon = null, bool ReactionDelays = false, double ProcReactionSeconds = 0)
{
    public static readonly FightOptions Default = new();

    public IReadOnlyList<PartyMemberSpec> Party { get; init { field = value; PartyRecords = RecordsOf(value); } } = [];

    internal IReadOnlyList<GameHeroRecord?> PartyRecords { get; private init; } = [];

    private static IReadOnlyList<GameHeroRecord?> RecordsOf(IReadOnlyList<PartyMemberSpec> party) =>
        [.. party.Select(member => Import.GameHeroData.ByName(member.Hero))];

    public bool Deaths { get; init; } = true;

    public bool IncomingDamage { get; init; }

    public int EnemyDifficulty { get; init; } = DefaultEnemyDifficulty;

    public const int DefaultEnemyDifficulty = 38;

    public double ExternalHealingInterval { get; init; } = ExternalHealing.DefaultInterval;

    public DamagePattern Pattern { get; init; } = DamagePattern.Default;

    public SimTime Length(SimTime duration, int seed)
    {
        var seconds = BaseSeconds(duration);
        if (LengthVariance <= 0 || Dungeon != null) return SimTime.FromSeconds(seconds);
        return SimTime.FromSeconds(Math.Max(1.0, seconds * VarianceScale(seed)));
    }

    public double VarianceScale(int seed) => LengthVariance <= 0 ? 1.0 : 1 + LengthVariance * (2 * Uniform(seed) - 1);

    private static double Uniform(int seed) => (SimulationRng.SeedHash(seed) >> SimulationRng.DoubleShift) * SimulationRng.DoubleUnit;

    public SimTime LongestLength(SimTime duration) => Dungeon != null
        ? SimTime.FromSeconds(Dungeon.TimeLimitSeconds)
        : SimTime.FromSeconds(BaseSeconds(duration) * (1 + Math.Max(0, LengthVariance)));

    public double BaseSeconds(SimTime duration) => Dungeon?.TimeLimitSeconds ?? duration.TotalSeconds;
}
