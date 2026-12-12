namespace FellowshipSim.Core.APL.Expressions;

public enum AplEnemyAggregate
{
    Min,
    Max,
}

public static class AplEnemyAggregates
{
    public const string Property = "remains";

    public static IReadOnlyDictionary<string, AplEnemyAggregate> ByPrefix { get; } =
        Enum.GetValues<AplEnemyAggregate>().ToDictionary(Prefix, a => a, StringComparer.OrdinalIgnoreCase);

    public static string Prefix(this AplEnemyAggregate aggregate) => aggregate.ToString().ToLowerInvariant();

    public static AplSyntaxDoc Doc(this AplEnemyAggregate aggregate) => aggregate switch
    {
        AplEnemyAggregate.Min => new AplSyntaxDoc($"min:{PropertyExpression.DotScope}.<aura>.{Property}", new("Shortest time remaining on any enemy",
            "Seconds until the first application of the debuff on any enemy in combat expires. Each application counts on its own, and enemies without the debuff are left out. A very large number if no enemy has the debuff.")),
        AplEnemyAggregate.Max => new AplSyntaxDoc($"max:{PropertyExpression.DotScope}.<aura>.{Property}", new("Longest time remaining on any enemy",
            "Seconds until the last application of the debuff on any enemy in combat expires. Enemies without the debuff are left out. 0 if no enemy has the debuff.")),
        _ => throw new ArgumentOutOfRangeException(nameof(aggregate), aggregate, null),
    };
}
