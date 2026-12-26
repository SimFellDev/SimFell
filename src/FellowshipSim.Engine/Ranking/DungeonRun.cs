using System.Text.Json.Serialization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record DungeonRun(League League, int Difficulty, GearRarity CasualRarity = GearRarity.Epic)
{
    public const int DefaultDifficulty = 7;

    public static DungeonRun Default { get; } = new(League.Eternal, DefaultDifficulty);

    [JsonIgnore]
    public RunReward Reward => RunReward.For(League, Difficulty);

    [JsonIgnore]
    public bool DropsItsDungeonsItems => League == League.Eternal;

    [JsonIgnore]
    public bool RaisesTheLowestSlot => Reward.ItemLevelIncreases != null;

    [JsonIgnore]
    public string Title => $"{League} {DifficultyName(League, Difficulty)}";

    [JsonIgnore]
    public IReadOnlyDictionary<GearRarity, double> RarityWeights =>
        Reward.RarityWeights is { Count: > 0 } weights ? weights : new Dictionary<GearRarity, double> { [CasualRarity] = 1 };

    public static DungeonRun DefaultOf(League league) =>
        league == Default.League ? Default : new DungeonRun(league, RunRewards.Tables[league].Difficulties[0]);

    public IReadOnlyList<string> OfferedTo(string hero) => [.. GearItem.DungeonsOf(hero).Where(Offers)];

    public bool Offers(string dungeon) =>
        !DropsItsDungeonsItems || RunRewards.EternalDifficulties.TryGetValue(dungeon, out var difficulties) && difficulties.Contains(Difficulty);

    public static string DifficultyName(League league, int difficulty) =>
        RunRewards.Tables[league].Leagues is { Count: > 1 } leagues ? leagues.First(l => l.Difficulties.Contains(difficulty)).Name : $"{difficulty}";
}
