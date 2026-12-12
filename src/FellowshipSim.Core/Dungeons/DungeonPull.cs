namespace FellowshipSim.Core.Dungeons;

public sealed record DungeonPull(
    string Name,
    IReadOnlyList<EnemyGroup> Groups,
    double DurationSeconds,
    double DowntimeSeconds = 0,
    string? ChainWith = null,
    bool Final = false,
    PullJoin? Join = null,
    string? Comment = null)
{
    public static bool IsName(string name) => name.Length > 0 && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    public bool IsBoss => Groups.Any(g => g.Boss);

    public int EnemyCount => Groups.Sum(g => g.Count);

    public double DiesSeconds(EnemyGroup group) => group.DiesSeconds ?? DurationSeconds;

    public double EndSeconds => Groups.Count > 0 ? Groups.Max(DiesSeconds) : DurationSeconds;

    public double EnemySeconds => Groups.Sum(g => g.Count * (DiesSeconds(g) - g.FirstSeenSeconds));

    public double DurationShareAtHealth(double percent)
    {
        var target = percent / Percentage.PerFraction;
        var shares = Groups.SelectMany(g => new[] { g.FirstSeenSeconds / DurationSeconds, DiesSeconds(g) / DurationSeconds })
            .Distinct().Order().ToList();
        var from = shares[0];
        var health = AverageHealth(from);
        foreach (var to in shares.Skip(1))
        {
            var next = AverageHealth(to);
            if (next <= target) return from + (to - from) * (health - target) / (health - next);
            (from, health) = (to, next);
        }
        return shares[^1];
    }

    private double AverageHealth(double share)
    {
        var health = 0.0;
        foreach (var group in Groups)
        {
            var enters = group.FirstSeenSeconds / DurationSeconds;
            var dies = DiesSeconds(group) / DurationSeconds;
            health += group.Count * Math.Clamp(1 - (share - enters) / (dies - enters), 0, 1);
        }
        return health / EnemyCount;
    }

    public string? Problem()
    {
        if (!IsName(Name)) return "the pull name has letters, digits and '_' only";
        if (Groups.Count == 0) return "the pull has at least one enemy group";
        foreach (var group in Groups)
        {
            if (group.Problem() is { } problem) return $"{group.Name}: {problem}";
        }
        if (!(DurationSeconds > 0)) return "the duration is more than 0 seconds";
        foreach (var group in Groups)
        {
            if (group.DiesSeconds > DurationSeconds) return $"{group.Name}: dies is at most the pull's duration";
            if (group.DiesSeconds == null && !(group.FirstSeenSeconds < DurationSeconds))
                return $"{group.Name}: first_seen is less than the pull's duration";
        }
        if (!(DowntimeSeconds >= 0)) return "the downtime is 0 seconds or more";
        if (Final && !IsBoss) return "only a pull with a boss is the final boss";
        if (Join?.Problem() is { } joinProblem) return joinProblem;
        return null;
    }
}
