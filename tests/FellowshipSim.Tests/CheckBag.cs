using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public sealed record CheckBag(string Profile, string Commit, int FirstSampleSeed, IReadOnlyList<RankStage>? Stages, IReadOnlyList<CheckBag.Row> Rows)
{
    public sealed record Row(ulong Choices, double[] Samples, double SampleMargin, double? Mean, double? Margin);

    public static JsonSerializerOptions Json { get; } = SimChunks.Json;

    public static string Folder { get; } = Path.Combine(TestPaths.RepositoryRoot, "tests", "FellowshipSim.Tests", "Fixtures", "check-bags");

    public static string FileOf(string name) => Path.Combine(Folder, $"{name}.json");

    public static string Name(string hero, bool dungeon) => $"{hero.ToLowerInvariant()}-{(dungeon ? "dungeon" : "dummy")}";

    public static CheckBag Load(string name) => JsonSerializer.Deserialize<CheckBag>(File.ReadAllText(FileOf(name)), Json)!;

    public int Samples => Rows[0].Samples.Length;

    public RankRow FullRowOf(Row row, int sampleLeftOut)
    {
        if (row is { Mean: { } mean, Margin: { } margin }) return new RankRow(1, mean, margin, 1, 1);
        var others = row.Samples.Where((_, at) => at != sampleLeftOut).ToList();
        return new RankRow(1, others.Average(), row.SampleMargin / Math.Sqrt(others.Count), 1, 1);
    }

    public SimProfile Sim() => SimProfile.Parse(Profile);

    public static BagRequest Request(SimProfile sim, int limit)
    {
        var role = GameHeroData.ByName(sim.Profile.Build.Hero)!.Role;
        return new BagRequest(sim.Profile.Build, BagPicks.Every.SelectionOf(sim.Profile.Build, 1), role != Role.Dps, limit);
    }

    public static void Fill(CharacterBuild build, bool randomTempers, bool armorCounts, int least, int most)
    {
        var random = new Random(7);
        build.Bag.Clear();
        int Tempers(GearItem item) => randomTempers ? random.Next(item.MaxTempers + 1) : item.MaxTempers;
        var unworn = GearItem.Of(build.Hero).Where(i => build.Gear.All(p => p.ItemId != i.Id)).GroupBy(i => i.Kind).ToDictionary(g => g.Key, g =>
        {
            var items = g.ToArray();
            random.Shuffle(items);
            return new Queue<GearItem>(items.OrderBy(i => i.Legendary));
        });
        void Add(GearKind kind)
        {
            var item = unworn[kind].Dequeue();
            build.AddToBag(new BagItem(item.Id, Tempers(item)));
        }
        if (randomTempers) build.WearGear(build.Gear.Select(p => p with { Tempers = Tempers(GearItem.Find(build.Hero, p.ItemId)!) }).ToList());
        Add(GearKind.Weapon);
        Add(GearKind.Relic);
        Add(GearSlots.Kind(build.Gear.Single(p => GearItem.Find(build.Hero, p.ItemId)!.Legendary).Slot));
        var kinds = unworn.Keys.Where(k => k is not (GearKind.Weapon or GearKind.Relic)).Order().ToArray();
        int Distinct() => BagCombinations.Distinct(BagPicks.Every.SelectionOf(build, 1), armorCounts).Count;
        for (var tries = 0; tries < 200 && Distinct() < least; tries++)
        {
            var kind = kinds[random.Next(kinds.Length)];
            if (unworn[kind].Count == 0 || unworn[kind].Peek().Legendary) continue;
            var before = build.Bag.ToList();
            Add(kind);
            if (Distinct() <= most) continue;
            build.Bag.Clear();
            build.Bag.AddRange(before);
        }
    }
}
